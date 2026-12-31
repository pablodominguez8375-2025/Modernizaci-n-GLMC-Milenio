using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using PMGM.Api.Data;
using PMGM.Api.Modules.Audit;
using PMGM.Api.Modules.Membership;

namespace PMGM.Api.Modules.Authorization;

public static class SessionEndpoints
{
    public static IEndpointRouteBuilder MapSessionEndpoints(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapGet("/api/session/me", GetCurrentSession)
            .WithTags("Sesión institucional")
            .RequireAuthorization();

        // #812: asignación técnica virtual y predeterminada al Taller 00 para
        // Máster/superusuarios. No es una claim institucional, membresía ni cargo.
        endpoints.MapGet("/api/session/support-workshop", async (
            HttpContext ctx, PmgmDbContext db, IInstitutionalAccessService access, CancellationToken ct) =>
        {
            ctx.Response.Headers.CacheControl = "private, no-store";
            if (!access.IsPlatformOperator(ctx.User)) return Results.Forbid();
            var candidates = await db.Organizations.AsNoTracking()
                .Where(o => o.Type.ToLower() == PMGM.Api.Modules.Core.SupportWorkshopPolicy.OrganizationType)
                .Select(o => new { o.Id, o.Name, o.Type, o.Number })
                .Take(2).ToListAsync(ct);
            if (candidates.Count != 1 ||
                !PMGM.Api.Modules.Core.SupportWorkshopPolicy.IsConfiguredSupportWorkshop(candidates[0].Type, candidates[0].Number))
            {
                return Results.Json(new
                {
                    code = "SUPPORT_WORKSHOP_00_UNAVAILABLE",
                    message = "El Taller 00 técnico de soporte no está configurado correctamente."
                }, statusCode: StatusCodes.Status503ServiceUnavailable);
            }
            return Results.Ok(new
            {
                organizationId = candidates[0].Id,
                number = candidates[0].Number,
                name = candidates[0].Name,
                type = candidates[0].Type,
                technicalOnly = true,
                institutionalMembership = false
            });
        }).WithTags("Sesión institucional").RequireAuthorization();

        endpoints.MapGet("/api/session/treasury-access", async (Guid organizationId, HttpContext ctx, PmgmDbContext db, IInstitutionalAccessService access, CancellationToken ct) =>
        {
            ctx.Response.Headers.CacheControl = "private, no-store";
            if (!access.CanReadOrganization(ctx.User, organizationId)) return Results.Forbid();
            return Results.Ok(await DynamicTreasuryAccess.ProjectAsync(db, ctx.User, organizationId, access, ct));
        }).WithTags("Sesión institucional").RequireAuthorization();

        // #1035 T2c: consulta histórica PROPIA mínima de los Talleres de baja del usuario (identidad y fecha de baja). Las claims
        // pmgm_retired_org solo las pone RetiredWorkshopScopeMiddleware; aquí se revalida en BD que el Taller siga de baja.
        // Solo lectura y solo los Talleres propios: nunca otros Talleres ni registros internos (eso requiere definición del PO).
        endpoints.MapGet("/api/session/retired-workshops", async (HttpContext ctx, PmgmDbContext db, CancellationToken ct) =>
        {
            ctx.Response.Headers.CacheControl = "private, no-store";
            var own = ctx.User.FindAll(RetiredWorkshopScope.RetiredOrg).Select(x => Guid.TryParse(x.Value, out var id) ? id : (Guid?)null)
                .Where(x => x is not null).Select(x => x!.Value).Distinct().ToList();
            if (own.Count == 0) return Results.Ok(new { items = Array.Empty<object>() });
            var items = await db.Organizations.AsNoTracking()
                .Where(o => own.Contains(o.Id) && o.Type == "workshop" && o.Status == PMGM.Api.Modules.SystemConfiguration.WorkshopRegistryCodes.Retired)
                .OrderBy(o => o.Name).Select(o => new { id = o.Id, name = o.Name, number = o.Number, retiredAtUtc = o.RetiredAtUtc }).ToListAsync(ct);
            return Results.Ok(new { items });
        }).WithTags("Sesión institucional").RequireAuthorization();

        // Detalle de UN Taller de baja propio: 200 si es suyo (claim del middleware + de baja en BD); 403 si no es suyo; 404 si no existe/ya no es de baja.
        endpoints.MapGet("/api/session/retired-workshops/{organizationId:guid}", async (Guid organizationId, HttpContext ctx, PmgmDbContext db, CancellationToken ct) =>
        {
            ctx.Response.Headers.CacheControl = "private, no-store";
            if (!ctx.User.HasClaim(RetiredWorkshopScope.RetiredOrg, organizationId.ToString())) return Results.Forbid();
            var item = await db.Organizations.AsNoTracking()
                .Where(o => o.Id == organizationId && o.Type == "workshop" && o.Status == PMGM.Api.Modules.SystemConfiguration.WorkshopRegistryCodes.Retired)
                .Select(o => new { id = o.Id, name = o.Name, number = o.Number, retiredAtUtc = o.RetiredAtUtc }).SingleOrDefaultAsync(ct);
            return item is null ? Results.NotFound() : Results.Ok(item);
        }).WithTags("Sesión institucional").RequireAuthorization();

        return endpoints;
    }

    private static async Task<IResult> GetCurrentSession(
        HttpContext httpContext,
        IInstitutionalAccessService access,
        IInstitutionalMemberContextResolver memberContextResolver,
        PmgmDbContext db,
        IAuditService audit,
        CancellationToken cancellationToken)
    {
        httpContext.Response.Headers.CacheControl = "no-store";
        httpContext.Response.Headers.Pragma = "no-cache";
        var profile = SessionProfileBuilder.Build(httpContext.User, access);
        var organizationSet = httpContext.User.Claims
            .Where(x => x.Type == InstitutionalClaims.Organization && Guid.TryParse(x.Value, out _))
            .Select(x => Guid.Parse(x.Value))
            .Distinct()
            .ToHashSet();
        var memberContext = await memberContextResolver.ResolveAsync(httpContext.User, cancellationToken);
        if (memberContext is { EffectiveDegree: 3 })
        {
            var delegatedOrganizations = await (from grant in db.LodgeSummaryAccessGrants.AsNoTracking()
                                                join membership in db.Memberships.AsNoTracking() on grant.MemberId equals membership.MemberId
                                                where grant.MemberId == memberContext.MemberId && grant.RevokedAtUtc == null &&
                                                      membership.OrganizationId == grant.OrganizationId &&
                                                      membership.Status == MembershipCodes.MembershipStatus.Active && membership.EndDate == null
                                                select grant.OrganizationId).Distinct().ToListAsync(cancellationToken);
            organizationSet.UnionWith(delegatedOrganizations);
        }
        var canReadLodgeSummary = false;
        var canManageLodgeSummaryAccess = false;
        foreach (var organizationId in organizationSet)
        {
            canReadLodgeSummary |= await LodgeSummaryAccessPolicy.CanReadAsync(
                httpContext.User, organizationId, db, access, memberContextResolver, cancellationToken);
            canReadLodgeSummary |= access.HasOrderScope(httpContext.User) && access.CanReadOrganization(httpContext.User, organizationId);
            canManageLodgeSummaryAccess |= access.CanManageLodgeCouncilSummaryAccess(httpContext.User, organizationId);
        }
        canReadLodgeSummary |= access.HasOrderScope(httpContext.User) && access.HasRole(httpContext.User, InstitutionalRoles.GranOrador);
        profile = profile with
        {
            Capabilities = profile.Capabilities with
            {
                CanReadLodgeCouncilSummary = canReadLodgeSummary,
                CanManageLodgeCouncilSummaryAccess = canManageLodgeSummaryAccess
            }
        };
        if (access.IsPlatformOperator(httpContext.User))
        {
            // El Máster y los Superusuarios administran su propio nombre en «Mi cuenta de plataforma».
            var ownSubject = httpContext.User.FindFirstValue("sub") ?? httpContext.User.FindFirstValue(ClaimTypes.NameIdentifier) ?? "";
            var own = ownSubject.Length == 0 ? null : await db.PlatformAccountProfiles.AsNoTracking()
                .Where(x => x.Subject == ownSubject).Select(x => x.DisplayName).SingleOrDefaultAsync(cancellationToken);
            if (!string.IsNullOrWhiteSpace(own)) profile = profile with { DisplayName = own };
        }
        audit.Add(httpContext, "identity.session.started", "Session", httpContext.TraceIdentifier, null, AuditResults.Success,
            new { profile.AccessScope });
        await db.SaveChangesAsync(cancellationToken);
        return Results.Ok(profile);
    }
}

public sealed record SessionProfileDto(
    string DisplayName,
    string AccessScope,
    SessionCapabilitiesDto Capabilities,
    bool CanChangeOwnEmail = false);

public sealed record SessionCapabilitiesDto(
    bool CanBootstrapInstitutional,
    bool CanApproveTransfers,
    bool CanRunRegimenInteriorReports,
    bool CanManageGrandSecretariat,
    bool CanManageTreasuryRegularity,
    bool CanManageHospitalariaRegularity,
    bool CanManageGrandArchive,
    bool CanEvaluateCeremonies,
    bool CanReviewCeremonies,
    bool CanValidateCeremonyInternalAffairs,
    bool CanAuthorizeCeremonies,
    bool CanManageLodgeOperations,
    bool CanReadLodgeSecretariat,
    bool CanManageLodgeSecretariat,
    bool CanManageLodgeTreasury,
    bool CanReadLodgeTreasury,
    bool CanReadLodgeHospitalaria,
    bool CanManageLodgeHospitalaria,
    bool CanApproveLodgeExpenses,
    bool CanConfirmCeremonyAgreement,
    bool CanManageDocuments,
    bool CanReadLibrary,
    bool CanManagePrivacy,
    bool CanConfigureSystem,
    bool CanManageAccessProfiles,
    bool CanReadLodgeCouncilSummary,
    bool CanManageLodgeCouncilSummaryAccess,
    bool CanManageAnyWorkshopProfile,
    bool CanManageApprenticeInstruction,
    bool CanManageFellowcraftInstruction,
    bool CanManageMasterInstruction,
    bool CanReadOrderApprenticeInstructions,
    bool CanReadOrderFellowcraftInstructions,
    bool CanReadOrderMasterInstructions,
    bool CanReadAllOrderInstructions,
    bool CanManageLibrary = false,
    bool CanManageCommunications = false,
    bool CanManageMuseum = false,
    bool CanViewDelegatedWorkshops = false,
    bool CanManagePhysicalLibrary = false,
    bool CanReadMuseum = false,
    bool CanReadOfficialDocuments = false,
    bool CanPublishOfficialDocuments = false,
    bool CanReadLodgeInventory = false,
    bool CanManageLodgeInventory = false,
    bool CanEditLodgeOffices = false,
    bool CanEditOrderOffices = false,
    bool CanReadOrderOffices = false,
    bool CanManageAdvancementRules = false);

public static class SessionProfileBuilder
{
    public static SessionProfileDto Build(
        ClaimsPrincipal user,
        IInstitutionalAccessService access)
    {
        var displayName = user.Identity?.Name
            ?? user.FindFirstValue("name")
            ?? "Usuario institucional";

        var organizationId = user.Claims
            .Where(x => x.Type == InstitutionalClaims.Organization)
            .Select(x => Guid.TryParse(x.Value, out var id) ? id : (Guid?)null)
            .FirstOrDefault(x => x is not null);

        var retiredOnly = user.HasClaim(RetiredWorkshopScope.Marker, "true");
        var accessScope = retiredOnly
            ? "retired_workshop"
            : access.HasOrderScope(user)
            ? "order"
            : organizationId is not null
                ? "organization"
                : "authenticated";

        var canReviewCeremonies = access.CanEvaluateCeremonies(user) || access.CanReviewCeremoniesAsGrandTreasury(user) ||
                                  (access.HasRole(user, InstitutionalRoles.TallerAdmin, InstitutionalRoles.TallerSecretaria) &&
                                   organizationId is not null);

        var canManageDocuments = access.CanManageDocuments(user, null) ||
                                 (organizationId is not null && access.CanManageDocuments(user, organizationId.Value));

        return new SessionProfileDto(
            DisplayName: displayName.Trim(),
            AccessScope: accessScope,
            Capabilities: new SessionCapabilitiesDto(
                CanBootstrapInstitutional: access.IsPlatformSuperAdmin(user),
                CanApproveTransfers: access.CanApproveTransfers(user),
                CanRunRegimenInteriorReports: access.CanRunRegimenInteriorReports(user),
                CanManageGrandSecretariat: access.CanManageGrandSecretariat(user),
                CanManageTreasuryRegularity: access.CanManageTreasuryRegularity(user),
                CanManageHospitalariaRegularity: access.CanManageHospitalariaRegularity(user),
                CanManageGrandArchive: access.CanManageGrandArchive(user),
                CanEvaluateCeremonies: access.CanEvaluateCeremonies(user),
                CanReviewCeremonies: canReviewCeremonies,
                CanValidateCeremonyInternalAffairs: access.CanValidateCeremonyInternalAffairs(user),
                CanAuthorizeCeremonies: access.CanAuthorizeCeremonies(user),
                CanManageLodgeOperations: access.CanViewLodgeManagement(user),
                CanReadLodgeSecretariat: (organizationId is not null && access.CanReadLodgeSecretariat(user, organizationId.Value)) ||
                                         (access.HasOrderScope(user) && access.HasRole(user, InstitutionalRoles.GranOrador)),
                CanManageLodgeSecretariat: organizationId is not null && access.CanManageLodgeSecretariat(user, organizationId.Value),
                CanManageLodgeTreasury: organizationId is not null && access.CanManageLodgeTreasury(user, organizationId.Value),
                CanReadLodgeTreasury: organizationId is not null && access.CanReadLodgeTreasury(user, organizationId.Value),
                CanReadLodgeHospitalaria: organizationId is not null && access.CanReadLodgeHospitalaria(user, organizationId.Value),
                CanManageLodgeHospitalaria: organizationId is not null && access.CanManageLodgeHospitalaria(user, organizationId.Value),
                CanApproveLodgeExpenses: organizationId is not null && access.CanApproveLodgeExpenses(user, organizationId.Value),
                CanConfirmCeremonyAgreement: organizationId is not null && access.CanConfirmLodgeCeremonyAgreement(user, organizationId.Value),
                CanManageDocuments: canManageDocuments,
                CanReadLibrary: user.Identity?.IsAuthenticated == true,
                CanManagePrivacy: access.CanManagePrivacy(user),
                CanConfigureSystem: access.CanConfigureSystem(user),
                CanManageAccessProfiles: access.IsPlatformOperator(user),
                CanReadLodgeCouncilSummary: false,
                CanManageLodgeCouncilSummaryAccess: false,
                CanManageAnyWorkshopProfile: access.CanEditAnyWorkshopProfile(user),
                CanManageApprenticeInstruction: organizationId is not null && access.CanManageLodgeInstruction(user, organizationId.Value, 1),
                CanManageFellowcraftInstruction: organizationId is not null && access.CanManageLodgeInstruction(user, organizationId.Value, 2),
                CanManageMasterInstruction: organizationId is not null && access.CanManageLodgeInstruction(user, organizationId.Value, 3),
                CanReadOrderApprenticeInstructions: access.CanReadOrderLodgeInstructions(user, 1),
                CanReadOrderFellowcraftInstructions: access.CanReadOrderLodgeInstructions(user, 2),
                CanReadOrderMasterInstructions: access.CanReadOrderLodgeInstructions(user, 3),
                CanReadAllOrderInstructions: access.CanReadOrderLodgeInstructions(user, null),
                CanManageLibrary: access.CanManageLibrary(user, null),
                CanManageCommunications: access.CanManageCommunications(user),
                CanManageMuseum: access.CanManageMuseum(user),
                CanViewDelegatedWorkshops: access.HasRole(user, InstitutionalRoles.DelegadoRegional),
                CanManagePhysicalLibrary: PMGM.Api.Modules.DocumentManagement.LibraryMagazineMetadataAuthorization.IsLibrarianProfile(user, access),
                CanReadMuseum: user.Identity?.IsAuthenticated == true,
                CanReadOfficialDocuments: user.Identity?.IsAuthenticated == true,
                CanPublishOfficialDocuments: PMGM.Api.Modules.GrandArchive.GrandArchivePolicy.IsGrandArchivist(user),
                CanReadLodgeInventory: (organizationId is not null && access.CanReadLodgeInventory(user, organizationId.Value)) ||
                                       (access.HasOrderScope(user) && access.HasRole(user, InstitutionalRoles.GranOrador)),
                CanManageLodgeInventory: organizationId is not null && access.CanManageLodgeInventory(user, organizationId.Value),
                CanEditLodgeOffices: organizationId is not null && access.CanEditLodgeOffices(user, organizationId.Value),
                CanEditOrderOffices: access.CanEditOrderOffices(user),
                CanReadOrderOffices: access.CanReadOrderOffices(user),
                CanManageAdvancementRules: PMGM.Api.Modules.Ceremonies.AdvancementRuleAccess.CanManage(access, user)),
            CanChangeOwnEmail: access.IsPlatformOperator(user));
    }
}
