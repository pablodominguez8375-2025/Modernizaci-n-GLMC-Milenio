using System.Security.Claims;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using PMGM.Api.Data;
using PMGM.Api.Modules.Audit;
using PMGM.Api.Modules.UserAccounts;

namespace PMGM.Api.Modules.Authorization;

public static class DynamicAccessEndpoints
{
    public static readonly string[] AllowedActions = ["view", "create", "write", "edit", "delete", "search", "print"];
    public static readonly string[] CatalogCategories = ["magazine", "bulletin", "book", "work_paper", "official_document", "video"];
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);
    private const long CatalogLock = 26620261004;

    public static IEndpointRouteBuilder MapDynamicAccessEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var group = endpoints.MapGroup("/api/system/access").WithTags("Sistema — Acceso dinámico").RequireAuthorization();
        group.MapGet("/catalog", async (HttpContext ctx, PmgmDbContext db, IInstitutionalAccessService access, CancellationToken ct) =>
        {
            if (!access.IsPlatformOperator(ctx.User)) return Results.Forbid();
            ctx.Response.Headers.CacheControl = "private, no-store";
            return Results.Ok(await LoadRawAsync(db, ct));
        });
        group.MapPost("/profiles", (CreateDynamicProfileRequest request, HttpContext ctx, PmgmDbContext db, IInstitutionalAccessService access, IAuditService audit, CancellationToken ct) =>
        {
            var sensitive = Array.Empty<string>();
            return MutateAsync(request.ExpectedVersion, ctx, db, access, audit, "profile_created", catalog =>
            {
                var error = ValidateProfile(request.Code, request.Name, request.Scope);
                if (error is not null) return Results.BadRequest(new { message = error });
                if (catalog.Profiles.Any(p => Eq(p.Code, request.Code))) return Conflict("El código del perfil ya existe.");
                if (!ValidMenus(catalog, request.MenuCodes) || IsLodgeScoped(request.Scope) && (request.MenuCodes ?? []).Any(m => Eq(m, "system"))) return Results.BadRequest(new { message = "Menú inexistente o inactivo." });
                var roles = Normalize(request.BaseRoles);
                var roleError = DynamicRoleConferral.Validate(roles, request.Scope);
                if (roleError is not null) return Results.BadRequest(new { message = roleError });
                var created = DynamicRoleConferral.NewSensitive(null, roles);
                if (created.Length > 0 && !DynamicRoleConferral.ValidReason(request.SensitiveReason)) return Results.BadRequest(new { message = DynamicRoleConferral.ReasonMessage });
                sensitive = created;
                var profile = new DynamicProfile(Guid.NewGuid(), request.Code.Trim().ToLowerInvariant(), request.Name.Trim(), request.Scope, false, true, Normalize(request.MenuCodes), [], roles);
                catalog.Profiles.Add(profile);
                return Results.Ok(profile);
            }, ct, () => sensitive.Length == 0 ? null : new { profile = request.Code.Trim().ToLowerInvariant(), roles = sensitive, reason = request.SensitiveReason!.Trim() });
        });
        group.MapPut("/profiles/{profileCode}", (string profileCode, UpdateDynamicProfileRequest request, HttpContext ctx, PmgmDbContext db, IInstitutionalAccessService access, IAuditService audit, CancellationToken ct) =>
        {
            var sensitive = Array.Empty<string>();
            return MutateAsync(request.ExpectedVersion, ctx, db, access, audit, "profile_updated", catalog =>
            {
                var index = catalog.Profiles.FindIndex(p => Eq(p.Code, profileCode));
                if (index < 0) return Results.NotFound();
                var current = catalog.Profiles[index];
                if (current.IsSystem || !current.IsActive) return Conflict("El perfil está protegido o inactivo.");
                var error = ValidateProfile(current.Code, request.Name, request.Scope);
                if (error is not null) return Results.BadRequest(new { message = error });
                if (!ValidMenus(catalog, request.MenuCodes) || IsLodgeScoped(request.Scope) && (request.MenuCodes ?? []).Any(m => Eq(m, "system"))) return Results.BadRequest(new { message = "Menú inexistente o inactivo." });
                if (current.Scope != request.Scope && catalog.Assignments.Any(a => a.IsActive && Eq(a.ProfileCode, current.Code))) return Conflict("Revoque las asignaciones antes de cambiar el alcance.");
                var menus = Normalize(request.MenuCodes);
                var views = catalog.Menus.Where(m => menus.Contains(m.Code)).SelectMany(m => m.Views).Select(v => v.Code).ToHashSet();
                var roles = request.BaseRoles is null ? current.BaseRoles ?? [] : Normalize(request.BaseRoles);
                var roleError = DynamicRoleConferral.Validate(roles, request.Scope);
                if (roleError is not null) return Results.BadRequest(new { message = roleError });
                var added = DynamicRoleConferral.NewSensitive(current.BaseRoles, roles);
                if (added.Length > 0 && !DynamicRoleConferral.ValidReason(request.SensitiveReason)) return Results.BadRequest(new { message = DynamicRoleConferral.ReasonMessage });
                sensitive = added;
                var profile = current with { Name = request.Name.Trim(), Scope = request.Scope, MenuCodes = menus, Grants = current.Grants.Where(g => views.Contains(g.ViewCode)).ToList(), BaseRoles = roles };
                catalog.Profiles[index] = profile;
                return Results.Ok(profile);
            }, ct, () => sensitive.Length == 0 ? null : new { profile = profileCode.Trim().ToLowerInvariant(), roles = sensitive, reason = request.SensitiveReason!.Trim() });
        });
        group.MapDelete("/profiles/{profileCode}", (string profileCode, int expectedVersion, HttpContext ctx, PmgmDbContext db, IInstitutionalAccessService access, IAuditService audit, CancellationToken ct) =>
            MutateAsync(expectedVersion, ctx, db, access, audit, "profile_deleted_logically", catalog =>
            {
                var index = catalog.Profiles.FindIndex(p => Eq(p.Code, profileCode));
                if (index < 0) return Results.NotFound();
                if (catalog.Profiles[index].IsSystem) return Conflict("Los perfiles de sistema son protegidos.");
                catalog.Profiles[index] = catalog.Profiles[index] with { IsActive = false };
                for (var i = 0; i < catalog.Assignments.Count; i++)
                    if (Eq(catalog.Assignments[i].ProfileCode, profileCode)) catalog.Assignments[i] = catalog.Assignments[i] with { IsActive = false };
                return Results.Ok(new { deleted = true });
            }, ct));
        group.MapPut("/profiles/{profileCode}/grants", (string profileCode, ReplaceDynamicGrantsRequest request, HttpContext ctx, PmgmDbContext db, IInstitutionalAccessService access, IAuditService audit, CancellationToken ct) =>
            MutateAsync(request.ExpectedVersion, ctx, db, access, audit, "profile_grants_replaced", catalog =>
            {
                var index = catalog.Profiles.FindIndex(p => Eq(p.Code, profileCode));
                if (index < 0) return Results.NotFound();
                var profile = catalog.Profiles[index];
                if (profile.IsSystem || !profile.IsActive) return Conflict("El perfil está protegido o inactivo.");
                var grants = new List<DynamicGrant>();
                foreach (var grant in request.Grants ?? [])
                {
                    var menu = catalog.Menus.FirstOrDefault(m => m.IsActive && m.Views.Any(v => v.IsActive && Eq(v.Code, grant.ViewCode)));
                    var actions = Normalize(grant.Actions);
                    if (menu is null || !profile.MenuCodes.Contains(menu.Code) || actions.Any(a => !AllowedActions.Contains(a)) || grants.Any(g => Eq(g.ViewCode, grant.ViewCode)))
                        return Results.BadRequest(new { message = "Vista duplicada, fuera del menú seleccionado o acción inválida." });
                    if (actions.Any(a => a != "view") && !actions.Contains("view")) return Results.BadRequest(new { message = "Las acciones requieren permiso de ver la misma vista." });
                    if (IsLodgeScoped(profile.Scope) && menu.Code == "system") return Results.BadRequest(new { message = "Un perfil de Taller no puede configurar el sistema." });
                    var categories = Normalize(grant.Categories);
                    if (categories.Length > 0 && (
                        grant.ViewCode.Trim().ToLowerInvariant() is not ("library" or "documentmanager") ||
                        categories.Any(category => !CatalogCategories.Contains(category))))
                        return Results.BadRequest(new { message = "Categorías documentales fuera del área o desconocidas." });
                    grants.Add(new DynamicGrant(
                        grant.ViewCode.Trim().ToLowerInvariant(), actions,
                        categories.Length == 0 ? null : categories));
                }
                catalog.Profiles[index] = profile with { Grants = grants };
                return Results.Ok(catalog.Profiles[index]);
            }, ct));
        group.MapPost("/assignments", async (AssignDynamicProfileRequest request, HttpContext ctx, PmgmDbContext db, IInstitutionalAccessService access, IAccountIdentityProvider identity, IConfiguration configuration, IAuditService audit, CancellationToken ct) =>
        {
            // Un Superusuario no asigna perfiles al Máster ni a otro Superusuario (solo el Máster puede hacerlo).
            if (access.IsPlatformOperator(ctx.User) && !access.IsPlatformSuperAdmin(ctx.User) && !string.IsNullOrWhiteSpace(request.Subject))
            {
                var target = request.Subject.Trim();
                var denied = string.Equals(target, configuration["InitialLoad:MasterSubject"], StringComparison.OrdinalIgnoreCase);
                if (!denied)
                {
                    if (!identity.Configured)
                        return Results.Json(new { message = "No se puede comprobar el tipo de cuenta de destino; solo el Máster puede asignar este perfil." }, statusCode: StatusCodes.Status403Forbidden);
                    var user = await identity.FindManagedAsync(target, ct);
                    denied = user is { Kind: "platform" or "superuser" };
                }
                if (denied)
                    return Results.Json(new { message = "Solo el Máster puede asignar perfiles al Máster o a otro Superusuario." }, statusCode: StatusCodes.Status403Forbidden);
            }
            return await MutateAsync(request.ExpectedVersion, ctx, db, access, audit, "profile_assigned", catalog =>
            {
                if (string.IsNullOrWhiteSpace(request.Subject) || request.Subject.Length > 320 || request.Subject != request.Subject.Trim()) return Results.BadRequest(new { message = "Indique el identificador exacto del sujeto OIDC (hasta 320 caracteres)." });
                // Un Superusuario no se asigna perfiles a sí mismo (no se otorga cargos); el Máster no ejerce cargos por diseño.
                if (!access.IsPlatformSuperAdmin(ctx.User) && string.Equals(request.Subject, DynamicTreasuryAccess.Subject(ctx.User), StringComparison.OrdinalIgnoreCase))
                    return Results.Json(new { message = "No puede asignarse un perfil a sí mismo." }, statusCode: StatusCodes.Status403Forbidden);
                var profile = catalog.Profiles.FirstOrDefault(p => Eq(p.Code, request.ProfileCode) && p.IsActive);
                if (profile is null || profile.IsSystem && !profile.IsAssignable) return Results.BadRequest(new { message = "Seleccione un perfil técnico o institucional asignable activo." });
                if (profile.Scope == "order")
                {
                    if (string.IsNullOrWhiteSpace(request.Reason) || request.Reason.Trim().Length is < 10 or > 500)
                        return Results.BadRequest(new { message = "Indique un motivo de 10 a 500 caracteres para asignar un perfil de la Orden." });
                    if (request.SupportType is not ("decreto" or "resolucion" or "acta" or "autorizacion"))
                        return Results.BadRequest(new { message = "Seleccione el tipo de respaldo de la designación." });
                    if (string.IsNullOrWhiteSpace(request.SupportReference) || request.SupportReference.Trim().Length > 160)
                        return Results.BadRequest(new { message = "Indique el número o referencia del respaldo." });
                    if (request.SupportDate is null || string.IsNullOrWhiteSpace(request.SupportAuthority) || request.SupportAuthority.Trim().Length > 200)
                        return Results.BadRequest(new { message = "Indique fecha y autoridad emisora del respaldo." });
                }
                if (request.EffectiveTo < request.EffectiveFrom || (profile.Scope == "lodge" ? request.OrganizationId is null || request.OrganizationId == Guid.Empty : request.OrganizationId is not null)) return Results.BadRequest(new { message = "Alcance o vigencia no válidos." });
                if (request.OrganizationId is Guid org && !db.Organizations.Any(o => o.Id == org && o.Type == "workshop")) return Results.BadRequest(new { message = "El Taller no existe." });
                if (catalog.Assignments.Any(a => a.IsActive && a.Subject == request.Subject && Eq(a.ProfileCode, profile.Code) && a.OrganizationId == request.OrganizationId && a.EffectiveFrom <= (request.EffectiveTo ?? DateOnly.MaxValue) && (a.EffectiveTo ?? DateOnly.MaxValue) >= request.EffectiveFrom)) return Conflict("La asignación se superpone con una ya vigente o programada.");
                var assignment = new DynamicAssignment(Guid.NewGuid(), request.Subject, profile.Code, request.OrganizationId, request.EffectiveFrom, request.EffectiveTo, true,
                    request.Reason?.Trim(), request.SupportType, request.SupportReference?.Trim(), request.SupportDate, request.SupportAuthority?.Trim());
                catalog.Assignments.Add(assignment);
                return Results.Ok(assignment);
            }, ct);
        });
        group.MapDelete("/assignments/{assignmentId:guid}", (Guid assignmentId, int expectedVersion, HttpContext ctx, PmgmDbContext db, IInstitutionalAccessService access, IAuditService audit, CancellationToken ct) =>
            MutateAsync(expectedVersion, ctx, db, access, audit, "profile_assignment_revoked", catalog =>
            {
                var index = catalog.Assignments.FindIndex(a => a.Id == assignmentId);
                if (index < 0) return Results.NotFound();
                catalog.Assignments[index] = catalog.Assignments[index] with { IsActive = false };
                return Results.Ok(new { revoked = true });
            }, ct));
        group.MapGet("/evaluate", async (string viewCode, string action, Guid? organizationId, HttpContext ctx, PmgmDbContext db, IInstitutionalAccessService access, CancellationToken ct) =>
        {
            if (!AllowedActions.Contains(action)) return Results.BadRequest(new { message = "Acción inválida." });
            ctx.Response.Headers.CacheControl = "private, no-store";
            var subject = ctx.User.FindFirstValue("sub") ?? ctx.User.FindFirstValue(ClaimTypes.NameIdentifier);
            var boundary = organizationId is Guid org ? access.CanReadOrganization(ctx.User, org) : access.HasOrderScope(ctx.User) || access.IsPlatformSuperAdmin(ctx.User);
            var catalog = await LoadAsync(db, ct);
            return Results.Ok(new { allowed = boundary && IsGranted(catalog, subject, viewCode.Trim().ToLowerInvariant(), action, organizationId, Today()), catalog.Version });
        });
        group.MapPost("/print", async (HttpContext ctx, PmgmDbContext db, IInstitutionalAccessService access, IAuditService audit, CancellationToken ct) =>
        {
            if (!access.IsPlatformOperator(ctx.User)) return Results.Forbid();
            audit.Add(ctx, "system.access.review_print_requested", "DynamicAccessCatalog", "review", null, AuditResults.Success);
            await db.SaveChangesAsync(ct);
            return Results.Ok(new { allowed = true });
        });
        return endpoints;
    }

    public static bool IsGranted(DynamicAccessCatalog catalog, string? subject, string view, string action, Guid? organizationId, DateOnly today)
    {
        if (string.IsNullOrWhiteSpace(subject) || !AllowedActions.Contains(action)) return false;
        var menu = catalog.Menus.FirstOrDefault(m => m.IsActive && m.Views.Any(v => v.IsActive && v.Code == view));
        if (menu is null) return false;
        return catalog.Assignments.Where(a => a.IsActive && a.Subject == subject && a.OrganizationId == organizationId && a.EffectiveFrom <= today && (a.EffectiveTo is null || a.EffectiveTo >= today))
            .Join(catalog.Profiles.Where(p => p.IsActive && !p.IsSystem && p.MenuCodes.Contains(menu.Code) && (IsLodgeScoped(p.Scope) ? organizationId is not null : organizationId is null)), a => a.ProfileCode, p => p.Code, (_, p) => p)
            .SelectMany(p => p.Grants).Any(g =>
                g.ViewCode == view && g.Actions.Contains("view") && g.Actions.Contains(action) &&
                // Un grant restringido por categoría no da permisos genéricos de escritura.
                (g.Categories is null || g.Categories.Length == 0 || action == "view"));
    }

    /// <summary>
    /// Comprueba permisos de un documento concreto sin promocionar grants
    /// restringidos por categoría a permisos genéricos por vista.
    /// Si no hay categoría explícita en el grant, no se considera colaborador
    /// de categoría: ese privilegio pertenece a roles institucionales separados.
    /// </summary>
    public static bool IsCategoryGranted(
        DynamicAccessCatalog catalog, string? subject, string view,
        string action, string? category, Guid? organizationId, DateOnly today)
    {
        if (string.IsNullOrWhiteSpace(subject) ||
            view is not ("library" or "documentmanager") ||
            !AllowedActions.Contains(action) ||
            string.IsNullOrWhiteSpace(category) ||
            !CatalogCategories.Contains(category))
            return false;
        var menu = catalog.Menus.FirstOrDefault(m =>
            m.IsActive && m.Views.Any(v => v.IsActive && v.Code == view));
        if (menu is null) return false;
        return catalog.Assignments
            .Where(a => a.IsActive && a.Subject == subject &&
                a.OrganizationId == organizationId &&
                a.EffectiveFrom <= today &&
                (a.EffectiveTo is null || a.EffectiveTo >= today))
            .Join(catalog.Profiles.Where(p =>
                p.IsActive && !p.IsSystem &&
                p.MenuCodes.Contains(menu.Code) &&
                (IsLodgeScoped(p.Scope) ? organizationId is not null : organizationId is null)),
                a => a.ProfileCode, p => p.Code, (_, p) => p)
            .SelectMany(p => p.Grants)
            .Any(g => g.ViewCode == view &&
                g.Categories is { Length: > 0 } &&
                g.Categories.Contains(category) &&
                g.Actions.Contains("view") && g.Actions.Contains(action));
    }

    private static async Task<IResult> MutateAsync(int expectedVersion, HttpContext ctx, PmgmDbContext db, IInstitutionalAccessService access, IAuditService audit, string action, Func<DynamicAccessCatalog, IResult> mutate, CancellationToken ct, Func<object?>? extraAudit = null)
    {
        if (!access.IsPlatformOperator(ctx.User)) return Results.Forbid();
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        await db.Database.ExecuteSqlInterpolatedAsync($"SELECT pg_advisory_xact_lock({CatalogLock})", ct);
        var catalog = await LoadRawAsync(db, ct);
        if (expectedVersion != catalog.Version) return Conflict("El catálogo cambió. Recargue antes de guardar.");
        var result = mutate(catalog);
        if (result is IStatusCodeHttpResult status && status.StatusCode is >= 400) return result;
        var next = catalog with { Version = catalog.Version + 1 };
        db.DynamicAccessSnapshots.Add(new DynamicAccessSnapshot { Version = next.Version, Payload = JsonSerializer.Serialize(next, JsonOptions) });
        audit.Add(ctx, "system.access." + action, "DynamicAccessCatalog", next.Version.ToString(), null, AuditResults.Success, new { previousVersion = catalog.Version, version = next.Version });
        if (extraAudit?.Invoke() is { } extra)
            audit.Add(ctx, "system.access.sensitive_roles_conferred", "DynamicAccessCatalog", next.Version.ToString(), null, AuditResults.Success, extra);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return Results.Ok(next);
    }
    /// <summary>Perfiles que se evalúan por Taller: específico, el propio (según la ficha) o todos.</summary>
    public static bool IsLodgeScoped(string? scope) => scope is "lodge" or "own-lodge" or "all-lodges";
    public static bool IsDerivedScope(string? scope) => scope is "own-lodge" or "all-lodges";

    /// <summary>Catálogo para evaluar accesos del usuario en curso: los alcances «su Taller» y «todos los Talleres» se resuelven al momento.</summary>
    public static async Task<DynamicAccessCatalog> LoadAsync(PmgmDbContext db, CancellationToken ct)
        => await DynamicScopeExpansion.ApplyAsync(db, await LoadRawAsync(db, ct), ct);

    /// <summary>Catálogo tal como está guardado (para edición y auditoría); nunca contiene asignaciones derivadas.</summary>
    public static async Task<DynamicAccessCatalog> LoadRawAsync(PmgmDbContext db, CancellationToken ct)
    {
        var snapshot = await db.DynamicAccessSnapshots.AsNoTracking().OrderByDescending(x => x.Version).FirstOrDefaultAsync(ct);
        if (snapshot is null) return CreateCatalog();
        // A malformed stored snapshot is a fault, never a silent reset of grants.
        var stored = JsonSerializer.Deserialize<DynamicAccessCatalog>(snapshot.Payload, JsonOptions) ?? throw new InvalidOperationException("Catálogo de accesos inválido.");
        return WithMissingDefaults(stored);
    }
    /// <summary>
    /// Un catálogo guardado antes de que existiera una vista nueva la recibe sin tocar perfiles ni asignaciones
    /// (en memoria; se persiste en la próxima mutación del Master). Nunca quita ni modifica lo guardado.
    /// </summary>
    public static DynamicAccessCatalog WithMissingDefaults(DynamicAccessCatalog stored)
    {
        var defaults = CreateCatalog();
        var menus = stored.Menus.Select(m => m).ToList();
        var profiles = stored.Profiles.Select(p => p).ToList();
        var changed = false;
        foreach (var d in defaults.Menus)
        {
            var i = menus.FindIndex(m => m.Code == d.Code);
            if (i < 0) { menus.Add(d); changed = true; continue; }
            var missing = d.Views.Where(v => menus[i].Views.All(x => x.Code != v.Code)).ToList();
            if (missing.Count == 0) continue;
            menus[i] = menus[i] with { Views = [.. menus[i].Views, .. missing] };
            changed = true;
        }
        foreach (var d in defaults.Profiles.Where(p => p.IsAssignable))
        {
            if (profiles.Any(p => Eq(p.Code, d.Code))) continue;
            profiles.Add(d);
            changed = true;
        }
        return changed ? stored with { Menus = menus, Profiles = profiles } : stored;
    }

    private static List<DynamicProfile> CreateDefaultProfiles()
    {
        var profiles = new List<DynamicProfile>();
        var nextId = 1;
        var systemIndex = 0;
        var id = () => Guid.Parse($"00000000-0000-0000-0000-{nextId++:000000000000}");
        DynamicProfile System(string name, string scope)
            => new(id(), "system-" + systemIndex++, name, scope, true, true, [], []);
        DynamicProfile Order(string code, string name, string role, params (string menu, string view)[] access)
        {
            var menus = access.Select(x => x.menu).Distinct().ToArray();
            var grants = access.GroupBy(x => x.view).Select(x => new DynamicGrant(x.Key, ["view"])).ToList();
            return new DynamicProfile(id(), code, name, "order", true, true, menus, grants, [role], true);
        }

        foreach (var (name, scope) in new[] {
            ("Venerable Maestro", "lodge"), ("Secretaría del Taller", "lodge"),
            ("Tesorería del Taller", "lodge"), ("Hospitalaria del Taller", "lodge"),
            ("Orador del Taller", "lodge"), ("Primer Vigilante", "lodge"),
            ("Segundo Vigilante", "lodge"), ("Inmediato Ex-Venerable Maestro", "lodge"),
            ("Administrador del Sistema", "order") })
            profiles.Add(System(name, scope));

        profiles.Add(Order("order-comunicaciones", "Comunicaciones", InstitutionalRoles.Communications,
            ("documents", "officialdocuments"), ("order", "ceremonies")));
        profiles.Add(Order("order-bibliotecario", "Bibliotecario", InstitutionalRoles.Librarian,
            ("documents", "library")));
        profiles.Add(Order("order-gran-archivero", "Gran Archivero", InstitutionalRoles.GrandArchivist,
            ("documents", "grandarchive")));
        profiles.Add(Order("order-gestion-documental", "Gestión Documental", InstitutionalRoles.DocumentManager,
            ("documents", "documentmanager")));
        profiles.Add(Order("order-jefatura-docencia", "Jefatura de Docencia", InstitutionalRoles.JefaturaDepartamentoDocencia,
            ("order", "ceremonies")));
        profiles.Add(Order("order-gran-primer-vigilante", "Gran Primer Vigilante", InstitutionalRoles.GranPrimerVigilante,
            ("order", "ceremonies")));
        profiles.Add(Order("order-gran-segundo-vigilante", "Gran Segundo Vigilante", InstitutionalRoles.GranSegundoVigilante,
            ("order", "ceremonies")));
        profiles.Add(Order("order-inmediato-ex-gran-maestro", "Inmediato Ex Gran Maestro", InstitutionalRoles.InmediatoExGranMaestro,
            ("order", "ceremonies")));
        profiles.Add(Order("order-gran-orador", "Gran Orador", InstitutionalRoles.GranOrador,
            ("order", "ceremonies")));
        profiles.Add(Order("order-gran-maestro", "Gran Maestro", InstitutionalRoles.GranMaestria,
            ("order", "secretariat"), ("order", "regimen"), ("order", "ceremonies")));
        profiles.Add(Order("order-gran-secretaria", "Gran Secretaría", InstitutionalRoles.GranSecretaria,
            ("order", "secretariat")));
        profiles.Add(Order("order-regimen-interior", "Régimen Interior", InstitutionalRoles.RegimenInterior,
            ("order", "regimen")));
        profiles.Add(Order("order-gran-tesoreria", "Gran Tesorería", InstitutionalRoles.GranTesoreria,
            ("treasury", "treasury")));
        profiles.Add(Order("order-gran-hospitalaria", "Gran Hospitalaria", InstitutionalRoles.GranHospitalaria,
            ("hospitalaria", "hospitalaria")));
        profiles.Add(Order("order-privacidad", "Privacidad", InstitutionalRoles.PrivacyOfficer,
            ("system", "access-review")));
        return profiles;
    }

    public static DynamicAccessCatalog CreateCatalog()
    {
        DynamicMenu Menu(string code, string name, params (string code, string name)[] views) => new(code, name, true, views.Select(v => new DynamicView(v.code.ToLowerInvariant(), v.name, true)).ToList());
        var menus = new List<DynamicMenu> {
            Menu("personal", "Mi espacio", ("member", "Mi ficha"), ("calendar", "Agenda"), ("notifications", "Avisos")),
            Menu("admissions", "Insinuaciones e Iniciación", ("candidates", "Publicados"), ("candidateProfile", "Carga y revisión"), ("initiationCircuit", "Circuito de Iniciación"), ("admissions", "Afiliación e Incorporación")),
            Menu("lodge", "Taller", ("lodge", "Gestión Logial"), ("lodgeProfile", "Ficha del Taller"), ("members", "Fichas de miembros"), ("inventory", "Inventario del Taller")),
            Menu("treasury", "Tesorería", ("lodgeTreasury", "Tesorería del Taller"), ("treasury", "Gran Tesorería")),
            Menu("hospitalaria", "Hospitalaria", ("hospitalaria", "Hospitalaria")),
            Menu("documents", "Documentos", ("library", "Biblioteca"), ("officialDocuments", "Documentos oficiales"), ("documentManager", "Gestor documental"), ("grandArchive", "Gran Archivo")),
            Menu("order", "Gran Logia", ("secretariat", "Gran Secretaría"), ("regimen", "Régimen Interior"), ("ceremonies", "Ceremonias")),
            Menu("system", "Sistema", ("system", "Parámetros"), ("access-review", "Revisión de accesos")) };
        return new DynamicAccessCatalog(0, AllowedActions, menus, CreateDefaultProfiles(), []);
    }
    public static DateOnly Today() => DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeBySystemTimeZoneId(DateTimeOffset.UtcNow, "America/Santiago").DateTime);
    private static bool Eq(string? left, string? right) => string.Equals(left?.Trim(), right?.Trim(), StringComparison.OrdinalIgnoreCase);
    internal static string[] Normalize(string[]? values) => (values ?? []).Where(v => !string.IsNullOrWhiteSpace(v)).Select(v => v.Trim().ToLowerInvariant()).Distinct().ToArray();
    private static bool ValidMenus(DynamicAccessCatalog catalog, string[]? menus) => (menus ?? []).All(m => catalog.Menus.Any(x => x.IsActive && Eq(x.Code, m)));
    private static IResult Conflict(string message) => Results.Conflict(new { message });
    private static string? ValidateProfile(string? code, string? name, string scope) => code is null || !Regex.IsMatch(code, "^[a-z][a-z0-9-]{0,79}$") ? "Código: letras minúsculas, números y guiones (máximo 80)." : string.IsNullOrWhiteSpace(name) || name.Length > 240 ? "Nombre obligatorio (máximo 240)." : scope is not ("order" or "lodge" or "own-lodge" or "all-lodges") ? "Alcance inválido." : null;
}
public sealed record DynamicAccessCatalog(int Version, string[] Actions, List<DynamicMenu> Menus, List<DynamicProfile> Profiles, List<DynamicAssignment> Assignments);
public sealed record DynamicMenu(string Code, string Name, bool IsActive, List<DynamicView> Views);
public sealed record DynamicView(string Code, string Name, bool IsActive);
public sealed record DynamicProfile(Guid Id, string Code, string Name, string Scope, bool IsSystem, bool IsActive, string[] MenuCodes, List<DynamicGrant> Grants, string[]? BaseRoles = null, bool IsAssignable = false);
public sealed record DynamicGrant(string ViewCode, string[] Actions, string[]? Categories = null);
public sealed record DynamicAssignment(Guid Id, string Subject, string ProfileCode, Guid? OrganizationId, DateOnly EffectiveFrom, DateOnly? EffectiveTo, bool IsActive,
    string? Reason = null, string? SupportType = null, string? SupportReference = null, DateOnly? SupportDate = null, string? SupportAuthority = null);
public sealed record CreateDynamicProfileRequest(string Code, string Name, string Scope, string[]? MenuCodes, int ExpectedVersion, string[]? BaseRoles = null, string? SensitiveReason = null);
public sealed record UpdateDynamicProfileRequest(string Name, string Scope, string[]? MenuCodes, int ExpectedVersion, string[]? BaseRoles = null, string? SensitiveReason = null);
public sealed record ReplaceDynamicGrantsRequest(List<DynamicGrant>? Grants, int ExpectedVersion);
public sealed record AssignDynamicProfileRequest(string Subject, string ProfileCode, Guid? OrganizationId, DateOnly EffectiveFrom, DateOnly? EffectiveTo, int ExpectedVersion,
    string? Reason = null, string? SupportType = null, string? SupportReference = null, DateOnly? SupportDate = null, string? SupportAuthority = null);
