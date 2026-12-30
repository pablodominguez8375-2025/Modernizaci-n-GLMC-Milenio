using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using PMGM.Api.Data;
using PMGM.Api.Modules.Audit;
using PMGM.Api.Modules.Authorization;
using PMGM.Api.Modules.Membership.Entities;

namespace PMGM.Api.Modules.Membership;

public static class WithdrawalLetterKinds
{
    public const string MemberRequest = "solicitud_hermano";
    public const string LodgeLetter = "carta_taller";
    public static bool IsValid(string? kind) => kind is MemberRequest or LodgeLetter;
}

public static class WithdrawalEndpoints
{
    public static IEndpointRouteBuilder MapWithdrawalEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var group = endpoints.MapGroup("/api/gestion-logial/retiros")
            .WithTags("Gestión Logial - Retiros")
            .RequireAuthorization();

        group.MapPost("/", CreateAsync);
        group.MapGet("/", ListAsync);
        group.MapGet("/situacion", ClearanceAsync);
        group.MapPost("/{requestId:guid}/decision", DecideAsync);
        group.MapPost("/{requestId:guid}/firmar-orador", SignByOratorAsync);
        group.MapPost("/{requestId:guid}/cartas/{kind}", UploadLetterAsync).DisableAntiforgery();
        group.MapGet("/{requestId:guid}/cartas/{kind}", DownloadLetterAsync);
        return endpoints;
    }

    private static async Task<IResult> CreateAsync(
        CreateWithdrawalRequest request,
        HttpContext httpContext,
        PmgmDbContext db,
        IInstitutionalAccessService access,
        IAuditService audit,
        PMGM.Api.Modules.Notifications.IInstitutionalNotificationService notifications,
        ILoggerFactory loggers,
        CancellationToken cancellationToken)
    {
        if (!access.CanManageOrganization(httpContext.User, request.OrganizationId)) return Results.Forbid();
        if (!MembershipCodes.WithdrawalType.IsValid(request.WithdrawalType))
            return Results.BadRequest(new { message = "El tipo de retiro debe ser voluntario o forzoso." });
        if (string.IsNullOrWhiteSpace(request.Reason) || request.Reason.Trim().Length is < 10 or > 1000)
            return Results.BadRequest(new { message = "La causal o fundamento debe contener entre 10 y 1000 caracteres." });
        if (string.IsNullOrWhiteSpace(request.EvidenceReference) || request.EvidenceReference.Trim().Length is < 3 or > 500)
            return Results.BadRequest(new { message = "Debe indicar la referencia de la carta o antecedente oficial." });

        var activeMembership = await db.Memberships.AsNoTracking().OrderByDescending(x => x.StartDate).FirstOrDefaultAsync(
            x => x.MemberId == request.MemberId && x.OrganizationId == request.OrganizationId &&
                 x.Status == MembershipCodes.MembershipStatus.Active && x.EndDate == null,
            cancellationToken);
        if (activeMembership is null)
            return Results.Conflict(new { message = "El hermano no posee una pertenencia activa en este Taller." });
        if (request.RequestedEffectiveDate < activeMembership.StartDate)
            return Results.BadRequest(new { message = "La fecha efectiva no puede ser anterior al inicio de la pertenencia." });

        var hasPending = await db.MemberWithdrawalRequests.AnyAsync(
            x => x.MemberId == request.MemberId && x.Status == MembershipCodes.WithdrawalRequestStatus.Pending,
            cancellationToken);
        if (hasPending) return Results.Conflict(new { message = "El hermano ya tiene un retiro pendiente de resolución." });

        var withdrawal = new MemberWithdrawalRequest
        {
            MemberId = request.MemberId,
            OriginOrganizationId = request.OrganizationId,
            WithdrawalType = request.WithdrawalType,
            RequestedEffectiveDate = request.RequestedEffectiveDate,
            Reason = request.Reason.Trim(),
            EvidenceReference = request.EvidenceReference.Trim(),
            Status = MembershipCodes.WithdrawalRequestStatus.Pending,
            RequestedBySubject = Subject(httpContext.User)
        };
        db.MemberWithdrawalRequests.Add(withdrawal);
        audit.Add(httpContext, "membership.withdrawal.requested", nameof(MemberWithdrawalRequest), withdrawal.Id.ToString(), request.OrganizationId,
            AuditResults.Success, new { withdrawal.MemberId, withdrawal.WithdrawalType, withdrawal.RequestedEffectiveDate });
        await db.SaveChangesAsync(cancellationToken);

        // Retiro voluntario: se avisa a la Secretaría y al Venerable si el Hermano no está al día. Es una alerta; no bloquea.
        if (withdrawal.WithdrawalType == MembershipCodes.WithdrawalType.Voluntary)
        {
            var today = DynamicAccessEndpoints.Today();
            var pending = (await WithdrawalClearance.ReadAsync(db, withdrawal.MemberId, request.OrganizationId, today, cancellationToken)).Where(x => !x.Ok).ToList();
            await WithdrawalClearance.NotifyAsync(db, notifications, request.OrganizationId, withdrawal.MemberId, withdrawal.Id, pending, today, loggers.CreateLogger("WithdrawalClearance"), cancellationToken);
        }
        return Results.Created($"/api/gestion-logial/retiros/{withdrawal.Id}", ToDto(withdrawal));
    }

    /// <summary>Situación del Hermano con Tesorería, Hospitalaria y Biblioteca física, para mostrarla antes de la carta de retiro.</summary>
    private static async Task<IResult> ClearanceAsync(Guid memberId, Guid organizationId, HttpContext httpContext, PmgmDbContext db, IInstitutionalAccessService access, CancellationToken ct)
    {
        if (!access.CanManageOrganization(httpContext.User, organizationId)) return Results.Forbid();
        var belongs = await db.Memberships.AsNoTracking().AnyAsync(x => x.MemberId == memberId && x.OrganizationId == organizationId && x.Status == MembershipCodes.MembershipStatus.Active && x.EndDate == null, ct);
        if (!belongs) return Results.NotFound(new { message = "El hermano no posee una pertenencia activa en este Taller." });
        httpContext.Response.Headers.CacheControl = "private, no-store";
        var items = await WithdrawalClearance.ReadAsync(db, memberId, organizationId, DynamicAccessEndpoints.Today(), ct);
        return Results.Ok(new { upToDate = items.All(x => x.Ok), items });
    }

    private static async Task<IResult> ListAsync(
        Guid? organizationId,
        string? status,
        HttpContext httpContext,
        PmgmDbContext db,
        IInstitutionalAccessService access,
        CancellationToken cancellationToken)
    {
        var canReviewOrder = access.CanRunRegimenInteriorReports(httpContext.User) || access.CanManageGrandSecretariat(httpContext.User);
        if (organizationId is null && !canReviewOrder) return Results.Forbid();
        if (organizationId is not null && !canReviewOrder && !access.CanManageOrganization(httpContext.User, organizationId.Value)) return Results.Forbid();

        var query = db.MemberWithdrawalRequests.AsNoTracking().AsQueryable();
        if (organizationId is not null) query = query.Where(x => x.OriginOrganizationId == organizationId.Value);
        if (!string.IsNullOrWhiteSpace(status)) query = query.Where(x => x.Status == status);
        var items = await query.OrderByDescending(x => x.CreatedAtUtc).Take(250).Select(x => new
        {
            x.Id, x.MemberId, x.OriginOrganizationId, x.WithdrawalType, x.RequestedEffectiveDate,
            x.Reason, x.EvidenceReference, x.Status, x.Resolution, x.CreatedAtUtc, x.DecidedAtUtc,
            hasMemberRequestLetter = db.MemberWithdrawalDocuments.Any(d => d.WithdrawalRequestId == x.Id && d.Kind == WithdrawalLetterKinds.MemberRequest),
            hasLodgeLetter = db.MemberWithdrawalDocuments.Any(d => d.WithdrawalRequestId == x.Id && d.Kind == WithdrawalLetterKinds.LodgeLetter)
        }).ToListAsync(cancellationToken);
        return Results.Ok(new { total = items.Count, items });
    }

    public const long MaxLetterBytes = 15 * 1024 * 1024;

    private static readonly Dictionary<string, string> LetterContentTypes = new(StringComparer.OrdinalIgnoreCase)
    {
        [".pdf"] = "application/pdf",
        [".docx"] = "application/vnd.openxmlformats-officedocument.wordprocessingml.document"
    };

    private static bool CanTouchLetters(IInstitutionalAccessService access, System.Security.Claims.ClaimsPrincipal user, Guid organizationId)
        => access.CanManageOrganization(user, organizationId) || access.CanRunRegimenInteriorReports(user) || access.CanManageGrandSecretariat(user);

    /// <summary>
    /// Carta del Hermano pidiendo el retiro o carta de retiro del Taller (PDF o Word, hasta 15 MB, con revisión antimalware).
    /// La sube la Secretaría del Taller mientras el retiro esté pendiente; reemplazar borra el archivo anterior.
    /// </summary>
    private static async Task<IResult> UploadLetterAsync(
        Guid requestId,
        string kind,
        HttpContext httpContext,
        PmgmDbContext db,
        IInstitutionalAccessService access,
        IAuditService audit,
        PMGM.Api.Modules.DocumentManagement.IDocumentObjectStore objectStore,
        PMGM.Api.Modules.DocumentManagement.IDocumentMalwareScanner scanner,
        CancellationToken cancellationToken)
    {
        if (!WithdrawalLetterKinds.IsValid(kind)) return Results.BadRequest(new { message = "El tipo de carta debe ser solicitud_hermano o carta_taller." });
        var withdrawal = await db.MemberWithdrawalRequests.AsNoTracking().SingleOrDefaultAsync(x => x.Id == requestId, cancellationToken);
        if (withdrawal is null) return Results.NotFound();
        if (!access.CanManageOrganization(httpContext.User, withdrawal.OriginOrganizationId)) return Results.Forbid();
        if (withdrawal.Status != MembershipCodes.WithdrawalRequestStatus.Pending)
            return Results.Conflict(new { message = "El retiro ya fue resuelto; no admite nuevas cartas." });
        if (!httpContext.Request.HasFormContentType) return Results.BadRequest(new { message = "Adjunte la carta en PDF o Word." });
        var form = await httpContext.Request.ReadFormAsync(cancellationToken);
        var file = form.Files.GetFile("file");
        if (file is null || file.Length == 0) return Results.BadRequest(new { message = "Adjunte la carta en PDF o Word." });
        if (file.Length > MaxLetterBytes) return Results.Json(new { message = "El archivo excede 15 MB." }, statusCode: StatusCodes.Status413PayloadTooLarge);
        var extension = Path.GetExtension(file.FileName);
        if (!LetterContentTypes.TryGetValue(extension ?? string.Empty, out var contentType))
            return Results.Json(new { message = "Solo se aceptan archivos PDF o Word (.docx)." }, statusCode: StatusCodes.Status415UnsupportedMediaType);

        var buffer = new MemoryStream((int)file.Length);
        await using (var input = file.OpenReadStream()) await input.CopyToAsync(buffer, cancellationToken);
        buffer.Position = 0;
        if (!await PMGM.Api.Modules.DocumentManagement.DocumentContentTypePolicy.MatchesContentAsync(buffer, contentType, cancellationToken))
            return Results.Json(new { message = "El contenido del archivo no corresponde a un PDF o Word válido." }, statusCode: StatusCodes.Status415UnsupportedMediaType);
        try
        {
            buffer.Position = 0;
            var scan = await scanner.ScanAsync(buffer, cancellationToken);
            if (!scan.IsClean) return Results.Json(new { message = "El archivo fue rechazado por el análisis de seguridad." }, statusCode: StatusCodes.Status422UnprocessableEntity);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            return Results.Json(new { message = "No fue posible analizar el archivo. Intente nuevamente más tarde." }, statusCode: StatusCodes.Status503ServiceUnavailable);
        }

        buffer.Position = 0;
        var integrity = await PMGM.Api.Modules.DocumentManagement.DocumentContentIntegrity.ComputeAsync(buffer, cancellationToken);
        var key = $"withdrawal-letters/{requestId:N}/{Guid.NewGuid():N}";
        buffer.Position = 0;
        await objectStore.StoreAsync(key, buffer, contentType, cancellationToken);

        var name = Path.GetFileName(file.FileName);
        if (string.IsNullOrWhiteSpace(name)) name = $"{kind}{extension}";
        if (name.Length > 255) name = name[..255];
        string? previousKey = null;
        try
        {
            var existing = await db.MemberWithdrawalDocuments.SingleOrDefaultAsync(x => x.WithdrawalRequestId == requestId && x.Kind == kind, cancellationToken);
            if (existing is not null)
            {
                previousKey = existing.ObjectKey;
                existing.ObjectKey = key; existing.FileName = name; existing.ContentType = contentType;
                existing.SizeBytes = buffer.Length; existing.Sha256 = integrity.Sha256;
                existing.UploadedBySubject = Subject(httpContext.User); existing.UploadedAtUtc = DateTimeOffset.UtcNow;
            }
            else
            {
                db.MemberWithdrawalDocuments.Add(new MemberWithdrawalDocument
                {
                    WithdrawalRequestId = requestId, Kind = kind, ObjectKey = key, FileName = name, ContentType = contentType,
                    SizeBytes = buffer.Length, Sha256 = integrity.Sha256, UploadedBySubject = Subject(httpContext.User)
                });
            }
            audit.Add(httpContext, "membership.withdrawal.letter_uploaded", nameof(MemberWithdrawalRequest), requestId.ToString(),
                withdrawal.OriginOrganizationId, AuditResults.Success, new { kind, sha256 = integrity.Sha256, replaced = previousKey is not null });
            await db.SaveChangesAsync(cancellationToken);
        }
        catch
        {
            try { await objectStore.DeleteAsync(key, CancellationToken.None); } catch (Exception) { /* huérfano sin efecto */ }
            throw;
        }
        if (previousKey is not null)
        {
            try { await objectStore.DeleteAsync(previousKey, CancellationToken.None); } catch (Exception) { /* huérfano sin efecto */ }
        }
        return Results.Ok(new { requestId, kind, fileName = name, sizeBytes = buffer.Length });
    }

    /// <summary>Descarga de la carta: Secretaría del Taller de origen, Régimen Interior y Gran Secretaría. Ningún otro Taller.</summary>
    private static async Task<IResult> DownloadLetterAsync(
        Guid requestId,
        string kind,
        HttpContext httpContext,
        PmgmDbContext db,
        IInstitutionalAccessService access,
        IAuditService audit,
        PMGM.Api.Modules.DocumentManagement.IDocumentObjectStore objectStore,
        CancellationToken cancellationToken)
    {
        if (!WithdrawalLetterKinds.IsValid(kind)) return Results.BadRequest(new { message = "El tipo de carta debe ser solicitud_hermano o carta_taller." });
        var withdrawal = await db.MemberWithdrawalRequests.AsNoTracking().SingleOrDefaultAsync(x => x.Id == requestId, cancellationToken);
        if (withdrawal is null) return Results.NotFound();
        if (!CanTouchLetters(access, httpContext.User, withdrawal.OriginOrganizationId)) return Results.Forbid();
        var document = await db.MemberWithdrawalDocuments.AsNoTracking().SingleOrDefaultAsync(x => x.WithdrawalRequestId == requestId && x.Kind == kind, cancellationToken);
        if (document is null || !await objectStore.ExistsAsync(document.ObjectKey, cancellationToken)) return Results.NotFound();
        audit.Add(httpContext, "membership.withdrawal.letter_downloaded", nameof(MemberWithdrawalRequest), requestId.ToString(),
            withdrawal.OriginOrganizationId, AuditResults.Success, new { kind });
        await db.SaveChangesAsync(cancellationToken);
        var content = await objectStore.OpenReadAsync(document.ObjectKey, cancellationToken);
        httpContext.Response.Headers.CacheControl = "private, no-store";
        httpContext.Response.Headers["X-Content-Type-Options"] = "nosniff";
        return Results.File(content, document.ContentType, document.FileName);
    }

    private static async Task<IResult> DecideAsync(
        Guid requestId,
        WithdrawalDecisionRequest request,
        HttpContext httpContext,
        PmgmDbContext db,
        IInstitutionalAccessService access,
        IAuditService audit,
        CancellationToken cancellationToken)
    {
        if (!access.CanRunRegimenInteriorReports(httpContext.User) && !access.CanManageGrandSecretariat(httpContext.User)) return Results.Forbid();
        if (request.Decision is not MembershipCodes.WithdrawalRequestStatus.Approved and not MembershipCodes.WithdrawalRequestStatus.Rejected)
            return Results.BadRequest(new { message = "La decisión debe ser approved o rejected." });
        if (string.IsNullOrWhiteSpace(request.Resolution) || request.Resolution.Trim().Length is < 10 or > 2000)
            return Results.BadRequest(new { message = "La resolución debe contener entre 10 y 2000 caracteres." });

        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        var withdrawal = await db.MemberWithdrawalRequests.SingleOrDefaultAsync(x => x.Id == requestId, cancellationToken);
        if (withdrawal is null) return Results.NotFound();
        if (withdrawal.Status != MembershipCodes.WithdrawalRequestStatus.Pending)
            return Results.Conflict(new { message = "Este retiro ya fue resuelto." });

        withdrawal.Status = request.Decision;
        withdrawal.Resolution = request.Resolution.Trim();
        withdrawal.DecidedAtUtc = DateTimeOffset.UtcNow;
        withdrawal.DecidedBySubject = Subject(httpContext.User);

        if (request.Decision == MembershipCodes.WithdrawalRequestStatus.Approved)
        {
            var memberships = await db.Memberships.Where(x => x.MemberId == withdrawal.MemberId && x.Status == MembershipCodes.MembershipStatus.Active && x.EndDate == null).ToListAsync(cancellationToken);
            if (memberships.Any(x => x.StartDate > withdrawal.RequestedEffectiveDate))
                return Results.Conflict(new { message = "Existe una pertenencia activa iniciada después de la fecha efectiva solicitada." });
            foreach (var membership in memberships)
            {
                membership.EndDate = withdrawal.RequestedEffectiveDate;
                membership.Status = MembershipCodes.MembershipStatus.Closed;
                membership.EndReason = withdrawal.WithdrawalType == MembershipCodes.WithdrawalType.Voluntary ? "Retiro voluntario — sueño" : "Retiro forzoso — inhabilitación en la Orden";
                membership.EvidenceReference = withdrawal.EvidenceReference;
            }

            db.InstitutionalStatusEvents.Add(new InstitutionalStatusEvent
            {
                MemberId = withdrawal.MemberId,
                OrganizationId = withdrawal.OriginOrganizationId,
                EventType = withdrawal.WithdrawalType == MembershipCodes.WithdrawalType.Voluntary
                    ? MembershipCodes.InstitutionalStatus.VoluntaryWithdrawal
                    : MembershipCodes.InstitutionalStatus.ForcedWithdrawal,
                EffectiveDate = withdrawal.RequestedEffectiveDate,
                Reason = withdrawal.Reason,
                EvidenceReference = withdrawal.EvidenceReference,
                Notes = withdrawal.Resolution
            });
        }

        audit.Add(httpContext, $"membership.withdrawal.{request.Decision}", nameof(MemberWithdrawalRequest), withdrawal.Id.ToString(), withdrawal.OriginOrganizationId,
            AuditResults.Success, new { withdrawal.MemberId, withdrawal.WithdrawalType, withdrawal.Status, withdrawal.RequestedEffectiveDate });
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return Results.Ok(ToDto(withdrawal));
    }

    private static object ToDto(MemberWithdrawalRequest value) => new
    {
        value.Id, value.MemberId, value.OriginOrganizationId, value.WithdrawalType,
        value.RequestedEffectiveDate, value.Status, value.Resolution, value.CreatedAtUtc, value.DecidedAtUtc,
        value.OratorSignatureSubject, value.OratorSignedAtUtc
    };

    private static async Task<IResult> SignByOratorAsync(Guid requestId, HttpContext httpContext, PmgmDbContext db,
        IInstitutionalAccessService access, IAuditService audit, CancellationToken cancellationToken)
    {
        var withdrawal = await db.MemberWithdrawalRequests.SingleOrDefaultAsync(x => x.Id == requestId, cancellationToken);
        if (withdrawal is null) return Results.NotFound();
        if (!access.CanSignLodgeDocuments(httpContext.User, withdrawal.OriginOrganizationId)) return Results.Forbid();
        if (withdrawal.Status != MembershipCodes.WithdrawalRequestStatus.Approved) return Results.Conflict(new { message = "El retiro debe estar aprobado antes de firmarse." });
        if (withdrawal.OratorSignatureSubject is not null) return Results.Conflict(new { message = "La carta ya cuenta con firma del Orador." });
        withdrawal.OratorSignatureSubject = Subject(httpContext.User);
        withdrawal.OratorSignedAtUtc = DateTimeOffset.UtcNow;
        audit.Add(httpContext, "membership.withdrawal.orator_signed", nameof(MemberWithdrawalRequest), withdrawal.Id.ToString(), withdrawal.OriginOrganizationId, AuditResults.Success, new { withdrawal.WithdrawalType });
        await db.SaveChangesAsync(cancellationToken);
        return Results.Ok(ToDto(withdrawal));
    }

    private static string Subject(ClaimsPrincipal user) => user.FindFirst("sub")?.Value ?? "unknown";
}

public sealed record CreateWithdrawalRequest(Guid MemberId, Guid OrganizationId, string WithdrawalType, DateOnly RequestedEffectiveDate, string Reason, string EvidenceReference);
public sealed record WithdrawalDecisionRequest(string Decision, string Resolution);
