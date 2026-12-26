using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using PMGM.Api.Data;
using PMGM.Api.Modules.Audit;
using PMGM.Api.Modules.Authorization;
using PMGM.Api.Modules.Ceremonies;
using PMGM.Api.Modules.Ceremonies.Entities;

namespace PMGM.Api.Modules.GrandSecretariat;

public static class CeremonyProtocolEndpoints
{
    public static IEndpointRouteBuilder MapCeremonyProtocolEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var group = endpoints.MapGroup("/api/gran-secretaria/ceremonias")
            .WithTags("Gran Secretaría — Protocolo ceremonial")
            .RequireAuthorization();

        group.MapGet("/{requestId:guid}/protocolo", GetProtocolAsync);
        group.MapPost("/{requestId:guid}/anexos", RegisterAnnexesAsync);
        group.MapPost("/{requestId:guid}/anexos/verificar", VerifyAnnexesAsync);
        group.MapPost("/{requestId:guid}/anexos/{code}/archivo", UploadAnnexFileAsync).DisableAntiforgery();
        group.MapGet("/{requestId:guid}/anexos/{code}/archivo", DownloadAnnexFileAsync);
        return endpoints;
    }

    private static async Task<IResult> GetProtocolAsync(
        Guid requestId, HttpContext http, PmgmDbContext db,
        IInstitutionalAccessService access, CancellationToken ct)
    {
        var ceremony = await db.CeremonyRequests.AsNoTracking()
            .Include(x => x.Organization)
            .SingleOrDefaultAsync(x => x.Id == requestId, ct);
        if (ceremony is null) return Results.NotFound();
        var isOrderReviewer = access.HasOrderScope(http.User) &&
            access.HasRole(http.User, InstitutionalRoles.GranLogiaAdmin, InstitutionalRoles.GranSecretaria,
                InstitutionalRoles.RegimenInterior, InstitutionalRoles.GranTesoreria,
                InstitutionalRoles.GranHospitalaria, InstitutionalRoles.GranMaestria);
        if (!isOrderReviewer && !access.CanManageLodgeSecretariat(http.User, ceremony.OrganizationId)) return Results.Forbid();
        if (!CeremonyProtocolPolicy.AcceptsAnnexes(ceremony.CeremonyType))
            return Results.BadRequest(new { message = "El protocolo aplica a Iniciación, Aumento de Salario y Exaltación." });

        var validations = await db.CeremonyValidations.AsNoTracking()
            .Where(x => x.CeremonyRequestId == requestId &&
                (x.ValidationType == CeremonyCodes.ValidationType.InternalAffairs ||
                 x.ValidationType == CeremonyCodes.ValidationType.Treasury ||
                 x.ValidationType == CeremonyCodes.ValidationType.Hospitalaria ||
                 x.ValidationType == CeremonyCodes.ValidationType.GrandMaster ||
                 x.ValidationType == CeremonyProtocolPolicy.AnnexValidationType))
            .OrderByDescending(x => x.RecordedAtUtc)
            .ToListAsync(ct);

        var latest = validations.GroupBy(x => x.ValidationType)
            .ToDictionary(x => x.Key, x => x.First());
        var annexes = CeremonyProtocolPolicy.RequiredAnnexes(ceremony.Organization.Country, ceremony.Organization.OrienteCode, ceremony.CeremonyType);
        var supplied = latest.TryGetValue(CeremonyProtocolPolicy.AnnexValidationType, out var annexValidation)
            ? CeremonyProtocolPolicy.Parse(annexValidation.Notes) : new Dictionary<string, ProtocolAnnexState>();
        var files = await db.CeremonyAnnexDocuments.AsNoTracking()
            .Where(x => x.CeremonyRequestId == requestId)
            .Select(x => new { x.AnnexCode, x.FileName, x.SizeBytes, x.UploadedAtUtc }).ToListAsync(ct);
        var annexResult = annexes.Select(x => new
        {
            x.Code, x.Label, x.Required, x.Condition,
            present = (supplied.TryGetValue(x.Code, out var item) && item.Present) || files.Any(f => f.AnnexCode == x.Code),
            reference = supplied.TryGetValue(x.Code, out item) ? item.Reference : null,
            file = files.Where(f => f.AnnexCode == x.Code).Select(f => new { f.FileName, f.SizeBytes, f.UploadedAtUtc }).FirstOrDefault()
        }).ToList();

        var dispensationRow = await db.AdvancementDispensationCases.AsNoTracking()
            .Where(x => x.CeremonyRequestId == requestId).OrderByDescending(x => x.SubmittedAtUtc).FirstOrDefaultAsync(ct);
        var dispensationStatus = dispensationRow?.Status ?? "not_requested";
        var plainDispensation = dispensationRow is null ? null : Ceremonies.AdvancementDispensationDeclarations.Read(dispensationRow);

        http.Response.Headers.CacheControl = "private, no-store";
        return Results.Ok(new
        {
            requestId,
            ceremony.CeremonyType,
            ceremony.Status,
            recipients = new[] { "regimen_interior", "gran_tesoreria", "gran_hospitalaria" },
            annexes = annexResult,
            missingAnnexes = annexResult.Where(x => x.Required && !x.present).Select(x => x.Code).ToArray(),
            approvals = new
            {
                regimenInterior = ValidationDto(latest, CeremonyCodes.ValidationType.InternalAffairs),
                granTesoreria = ValidationDto(latest, CeremonyCodes.ValidationType.Treasury),
                granHospitalaria = ValidationDto(latest, CeremonyCodes.ValidationType.Hospitalaria),
                granMaestria = ValidationDto(latest, CeremonyCodes.ValidationType.GrandMaster)
            },
            dispensation = new
            {
                status = dispensationStatus,
                plainText = plainDispensation is not null,
                instance = plainDispensation?.Instance, actaNumber = plainDispensation?.ActaNumber,
                approvalDate = plainDispensation?.ApprovalDate, types = plainDispensation?.Types,
                text = plainDispensation is null ? null : dispensationRow!.Foundation,
                note = "La dispensa del art. 3.4 la declara el Taller en la solicitud y Régimen Interior la revisa."
            },
            canIssuePlancha = CanIssue(latest, annexResult.All(x => !x.Required || x.present))
        });
    }

    private static async Task<IResult> VerifyAnnexesAsync(
        Guid requestId, ProtocolAnnexVerificationRequest request, HttpContext http,
        PmgmDbContext db, IInstitutionalAccessService access, IAuditService audit, CancellationToken ct)
    {
        if (!access.HasOrderScope(http.User) ||
            !access.HasRole(http.User, InstitutionalRoles.GranLogiaAdmin, InstitutionalRoles.GranSecretaria))
            return Results.Forbid();

        var ceremony = await db.CeremonyRequests.AsNoTracking()
            .Include(x => x.Organization).SingleOrDefaultAsync(x => x.Id == requestId, ct);
        if (ceremony is null) return Results.NotFound();
        if (!CeremonyProtocolPolicy.AcceptsAnnexes(ceremony.CeremonyType))
            return Results.BadRequest(new { message = "El protocolo aplica a Iniciación, Aumento de Salario y Exaltación." });
        if (ceremony.Status is CeremonyCodes.RequestStatus.Authorized or CeremonyCodes.RequestStatus.Completed)
            return Results.Conflict(new { message = "Los anexos no se pueden verificar después de autorizar o realizar la ceremonia." });

        var latest = await db.CeremonyValidations.AsNoTracking()
            .Where(x => x.CeremonyRequestId == requestId &&
                        x.ValidationType == CeremonyProtocolPolicy.AnnexValidationType)
            .OrderByDescending(x => x.RecordedAtUtc).FirstOrDefaultAsync(ct);
        var hasFiles = await db.CeremonyAnnexDocuments.AnyAsync(x => x.CeremonyRequestId == requestId, ct);
        if (latest is null && !hasFiles)
            return Results.Conflict(new { message = "La Secretaría del Taller aún no ha registrado los anexos." });

        var annexes = CeremonyProtocolPolicy.Parse(latest?.Notes);
        var required = CeremonyProtocolPolicy.RequiredAnnexes(ceremony.Organization.Country, ceremony.Organization.OrienteCode, ceremony.CeremonyType);
        var fileCodes = await db.CeremonyAnnexDocuments.AsNoTracking()
            .Where(x => x.CeremonyRequestId == requestId).Select(x => x.AnnexCode).ToListAsync(ct);
        var complete = required.All(x => !x.Required || fileCodes.Contains(x.Code) || (annexes.TryGetValue(x.Code, out var state) && state.Present));
        if (request.Approved && !complete)
            return Results.Conflict(new { message = "No se puede aprobar el protocolo mientras existan anexos obligatorios faltantes." });

        var verification = new CeremonyValidation
        {
            CeremonyRequestId = requestId,
            ValidationType = CeremonyProtocolPolicy.AnnexValidationType,
            Status = request.Approved ? CeremonyCodes.ValidationStatus.Approved : CeremonyCodes.ValidationStatus.Observed,
            AsOfDate = ChileToday(),
            SourceReference = "gran-secretaria-protocolo-2026",
            Notes = latest?.Notes
        };
        db.CeremonyValidations.Add(verification);
        // El auditor descarta «Notes»: el motivo de la verificación se conserva en un registro propio (visible en el historial de revisión).
        if (!string.IsNullOrWhiteSpace(request.Notes))
            db.CeremonyValidations.Add(new CeremonyValidation
            {
                CeremonyRequestId = requestId,
                ValidationType = CeremonyReviewDecisionPolicy.ReviewNoteValidationType,
                Status = request.Approved ? CeremonyCodes.ValidationStatus.Approved : CeremonyCodes.ValidationStatus.Observed,
                AsOfDate = ChileToday(),
                SourceReference = request.Approved ? "annexes_verified" : "annexes_observed",
                Notes = request.Notes.Trim()
            });
        audit.Add(http, "ceremony.protocol.annexes.verified", nameof(CeremonyValidation),
            verification.Id.ToString(), ceremony.OrganizationId, request.Approved ? AuditResults.Success : AuditResults.Observed,
            new { requestId, approved = request.Approved, notes = request.Notes?.Trim(), complete });
        await db.SaveChangesAsync(ct);
        return Results.Ok(new { verification.Id, verification.ValidationType, verification.Status, complete });
    }

    private static async Task<IResult> RegisterAnnexesAsync(
        Guid requestId, ProtocolAnnexSubmission request, HttpContext http, PmgmDbContext db,
        IInstitutionalAccessService access, IAuditService audit, CancellationToken ct)
    {
        var ceremony = await db.CeremonyRequests.AsNoTracking()
            .Include(x => x.Organization).SingleOrDefaultAsync(x => x.Id == requestId, ct);
        if (ceremony is null) return Results.NotFound();
        if (!CeremonyProtocolPolicy.AcceptsAnnexes(ceremony.CeremonyType))
            return Results.BadRequest(new { message = "El protocolo aplica a Iniciación, Aumento de Salario y Exaltación." });
        if (!access.CanManageLodgeSecretariat(http.User, ceremony.OrganizationId)) return Results.Forbid();
        if (ceremony.Status is CeremonyCodes.RequestStatus.Authorized or CeremonyCodes.RequestStatus.Completed or CeremonyCodes.RequestStatus.Rejected)
            return Results.Conflict(new { message = "Los anexos no se pueden modificar después de autorizar, realizar o rechazar la solicitud." });
        if (request.Annexes is null || request.Annexes.Count == 0)
            return Results.BadRequest(new { message = "Debe informar el estado de los anexos del protocolo." });

        var allowed = CeremonyProtocolPolicy.RequiredAnnexes(ceremony.Organization.Country, ceremony.Organization.OrienteCode, ceremony.CeremonyType)
            .Select(x => x.Code).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var annexes = request.Annexes
            .Where(x => !string.IsNullOrWhiteSpace(x.Code))
            .Select(x => new ProtocolAnnexState(x.Code.Trim(), x.Present, x.Reference?.Trim()))
            .ToList();
        if (annexes.Count != annexes.Select(x => x.Code).Distinct(StringComparer.OrdinalIgnoreCase).Count() ||
            annexes.Any(x => !allowed.Contains(x.Code) || x.Reference is { Length: > 500 }))
            return Results.BadRequest(new { message = "La lista de anexos contiene códigos repetidos, desconocidos o referencias inválidas." });

        var existing = await db.CeremonyValidations
            .Where(x => x.CeremonyRequestId == requestId && x.ValidationType == CeremonyProtocolPolicy.AnnexValidationType)
            .OrderByDescending(x => x.RecordedAtUtc).FirstOrDefaultAsync(ct);
        var validation = new CeremonyValidation
        {
            CeremonyRequestId = requestId,
            ValidationType = CeremonyProtocolPolicy.AnnexValidationType,
            Status = CeremonyCodes.ValidationStatus.Pending,
            AsOfDate = ChileToday(),
            SourceReference = "protocolo-ceremonias-2026",
            Notes = JsonSerializer.Serialize(annexes)
        };
        db.CeremonyValidations.Add(validation);
        audit.Add(http, "ceremony.protocol.annexes.registered", nameof(CeremonyValidation),
            validation.Id.ToString(), ceremony.OrganizationId, AuditResults.Success,
            new { requestId, replacedValidationId = existing?.Id, annexCodes = annexes.Select(x => x.Code).ToArray() });
        await db.SaveChangesAsync(ct);
        return Results.Ok(new { validation.Id, validation.ValidationType, annexes });
    }

    private static readonly Dictionary<string, string> AnnexContentTypes = new(StringComparer.OrdinalIgnoreCase)
    {
        [".pdf"] = "application/pdf",
        [".docx"] = "application/vnd.openxmlformats-officedocument.wordprocessingml.document",
        [".jpg"] = "image/jpeg",
        [".jpeg"] = "image/jpeg",
        [".png"] = "image/png"
    };

    /// <summary>Archivo de un anexo del Protocolo (PDF, Word o imagen, hasta 15 MB, con antimalware). La sube la Secretaría del Taller; reemplazar borra el anterior.</summary>
    private static async Task<IResult> UploadAnnexFileAsync(
        Guid requestId, string code, HttpContext http, PmgmDbContext db, IInstitutionalAccessService access, IAuditService audit,
        PMGM.Api.Modules.DocumentManagement.IDocumentObjectStore objectStore,
        PMGM.Api.Modules.DocumentManagement.IDocumentMalwareScanner scanner, CancellationToken ct)
    {
        var ceremony = await db.CeremonyRequests.AsNoTracking().Include(x => x.Organization).SingleOrDefaultAsync(x => x.Id == requestId, ct);
        if (ceremony is null) return Results.NotFound();
        if (!CeremonyProtocolPolicy.AcceptsAnnexes(ceremony.CeremonyType))
            return Results.BadRequest(new { message = "El protocolo aplica a Iniciación, Aumento de Salario y Exaltación." });
        if (!access.CanManageLodgeSecretariat(http.User, ceremony.OrganizationId)) return Results.Forbid();
        if (ceremony.Status is CeremonyCodes.RequestStatus.Authorized or CeremonyCodes.RequestStatus.Completed or CeremonyCodes.RequestStatus.Rejected)
            return Results.Conflict(new { message = "Los anexos no se pueden modificar después de autorizar, realizar o rechazar la solicitud." });
        var allowed = CeremonyProtocolPolicy.RequiredAnnexes(ceremony.Organization.Country, ceremony.Organization.OrienteCode, ceremony.CeremonyType)
            .Select(x => x.Code).ToHashSet(StringComparer.OrdinalIgnoreCase);
        if (!allowed.Contains(code)) return Results.BadRequest(new { message = "El anexo indicado no existe para esta solicitud." });
        if (!http.Request.HasFormContentType) return Results.BadRequest(new { message = "Adjunte el documento en PDF, Word o imagen." });
        var form = await http.Request.ReadFormAsync(ct);
        var file = form.Files.GetFile("file");
        if (file is null || file.Length == 0) return Results.BadRequest(new { message = "Adjunte el documento en PDF, Word o imagen." });
        if (file.Length > CeremonyProtocolPolicy.MaxAnnexFileBytes)
            return Results.Json(new { message = "El archivo excede 15 MB." }, statusCode: StatusCodes.Status413PayloadTooLarge);
        var extension = Path.GetExtension(file.FileName);
        if (!AnnexContentTypes.TryGetValue(extension ?? string.Empty, out var contentType))
            return Results.Json(new { message = "Solo se aceptan archivos PDF, Word (.docx), JPG o PNG." }, statusCode: StatusCodes.Status415UnsupportedMediaType);

        var buffer = new MemoryStream((int)file.Length);
        await using (var input = file.OpenReadStream()) await input.CopyToAsync(buffer, ct);
        buffer.Position = 0;
        if (!await PMGM.Api.Modules.DocumentManagement.DocumentContentTypePolicy.MatchesContentAsync(buffer, contentType, ct))
            return Results.Json(new { message = "El contenido del archivo no corresponde al formato indicado." }, statusCode: StatusCodes.Status415UnsupportedMediaType);
        try
        {
            buffer.Position = 0;
            var scan = await scanner.ScanAsync(buffer, ct);
            if (!scan.IsClean) return Results.Json(new { message = "El archivo fue rechazado por el análisis de seguridad." }, statusCode: StatusCodes.Status422UnprocessableEntity);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            return Results.Json(new { message = "No fue posible analizar el archivo. Intente nuevamente más tarde." }, statusCode: StatusCodes.Status503ServiceUnavailable);
        }

        buffer.Position = 0;
        var integrity = await PMGM.Api.Modules.DocumentManagement.DocumentContentIntegrity.ComputeAsync(buffer, ct);
        var key = $"ceremony-annexes/{requestId:N}/{Guid.NewGuid():N}";
        buffer.Position = 0;
        await objectStore.StoreAsync(key, buffer, contentType, ct);
        var name = Path.GetFileName(file.FileName);
        if (string.IsNullOrWhiteSpace(name)) name = $"{code}{extension}";
        if (name.Length > 255) name = name[..255];
        var subject = http.User.FindFirst("sub")?.Value ?? "unknown";
        string? previousKey = null;
        try
        {
            var existing = await db.CeremonyAnnexDocuments.SingleOrDefaultAsync(x => x.CeremonyRequestId == requestId && x.AnnexCode == code, ct);
            if (existing is not null)
            {
                previousKey = existing.ObjectKey;
                existing.ObjectKey = key; existing.FileName = name; existing.ContentType = contentType;
                existing.SizeBytes = buffer.Length; existing.Sha256 = integrity.Sha256;
                existing.UploadedBySubject = subject; existing.UploadedAtUtc = DateTimeOffset.UtcNow;
            }
            else
            {
                db.CeremonyAnnexDocuments.Add(new CeremonyAnnexDocument
                {
                    CeremonyRequestId = requestId, AnnexCode = code, ObjectKey = key, FileName = name, ContentType = contentType,
                    SizeBytes = buffer.Length, Sha256 = integrity.Sha256, UploadedBySubject = subject
                });
            }
            audit.Add(http, "ceremony.protocol.annex_file.uploaded", nameof(CeremonyAnnexDocument), requestId.ToString(),
                ceremony.OrganizationId, AuditResults.Success, new { requestId, code, sha256 = integrity.Sha256, replaced = previousKey is not null });
            await db.SaveChangesAsync(ct);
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
        return Results.Ok(new { requestId, code, fileName = name, sizeBytes = buffer.Length });
    }

    /// <summary>Descarga del anexo: Secretaría del Taller de la solicitud y los departamentos de la Orden que la revisan.</summary>
    private static async Task<IResult> DownloadAnnexFileAsync(
        Guid requestId, string code, HttpContext http, PmgmDbContext db, IInstitutionalAccessService access, IAuditService audit,
        PMGM.Api.Modules.DocumentManagement.IDocumentObjectStore objectStore, CancellationToken ct)
    {
        var ceremony = await db.CeremonyRequests.AsNoTracking().SingleOrDefaultAsync(x => x.Id == requestId, ct);
        if (ceremony is null) return Results.NotFound();
        var isOrderReviewer = access.HasOrderScope(http.User) &&
            access.HasRole(http.User, InstitutionalRoles.GranLogiaAdmin, InstitutionalRoles.GranSecretaria, InstitutionalRoles.RegimenInterior,
                InstitutionalRoles.GranTesoreria, InstitutionalRoles.GranHospitalaria, InstitutionalRoles.GranMaestria);
        if (!isOrderReviewer && !access.CanManageLodgeSecretariat(http.User, ceremony.OrganizationId)) return Results.Forbid();
        var document = await db.CeremonyAnnexDocuments.AsNoTracking().SingleOrDefaultAsync(x => x.CeremonyRequestId == requestId && x.AnnexCode == code, ct);
        if (document is null || !await objectStore.ExistsAsync(document.ObjectKey, ct)) return Results.NotFound();
        audit.Add(http, "ceremony.protocol.annex_file.downloaded", nameof(CeremonyAnnexDocument), requestId.ToString(),
            ceremony.OrganizationId, AuditResults.Success, new { requestId, code });
        await db.SaveChangesAsync(ct);
        var content = await objectStore.OpenReadAsync(document.ObjectKey, ct);
        http.Response.Headers.CacheControl = "private, no-store";
        http.Response.Headers["X-Content-Type-Options"] = "nosniff";
        return Results.File(content, document.ContentType, document.FileName);
    }

    private static object? ValidationDto(Dictionary<string, CeremonyValidation> latest, string type)
        => latest.TryGetValue(type, out var x)
            ? new { x.Status, x.AsOfDate, x.SourceReference, x.Notes, x.RecordedAtUtc }
            : null;

    public static bool CanIssue(Dictionary<string, CeremonyValidation> latest, bool annexesComplete)
        => latest.TryGetValue(CeremonyCodes.ValidationType.InternalAffairs, out var ri) && Approved(ri.Status) &&
           latest.TryGetValue(CeremonyCodes.ValidationType.Treasury, out var gt) && Approved(gt.Status) &&
           latest.TryGetValue(CeremonyCodes.ValidationType.Hospitalaria, out var gh) && Approved(gh.Status) &&
           latest.TryGetValue(CeremonyCodes.ValidationType.GrandMaster, out var gm) && gm.Status == CeremonyCodes.ValidationStatus.Approved &&
           latest.TryGetValue(CeremonyProtocolPolicy.AnnexValidationType, out var annexes) && annexes.Status == CeremonyCodes.ValidationStatus.Approved &&
           annexesComplete;

    private static bool Approved(string status) => status is CeremonyCodes.ValidationStatus.Approved or CeremonyCodes.ValidationStatus.ExceptionApproved;
    private static DateOnly ChileToday() => DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeBySystemTimeZoneId(DateTimeOffset.UtcNow, "America/Santiago").DateTime);
}

public sealed record ProtocolAnnexSubmission(IReadOnlyList<ProtocolAnnexState> Annexes);
public sealed record ProtocolAnnexVerificationRequest(bool Approved, string? Notes);
