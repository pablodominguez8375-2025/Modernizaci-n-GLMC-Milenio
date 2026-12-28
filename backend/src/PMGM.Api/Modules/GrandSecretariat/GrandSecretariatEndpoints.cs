using System.Data;
using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using PMGM.Api.Data;
using PMGM.Api.Modules.Audit;
using PMGM.Api.Modules.Authorization;
using PMGM.Api.Modules.Ceremonies;
using PMGM.Api.Modules.Ceremonies.Entities;
using PMGM.Api.Modules.GrandSecretariat.Entities;

namespace PMGM.Api.Modules.GrandSecretariat;

public static class GrandSecretariatEndpoints
{
    public static IEndpointRouteBuilder MapGrandSecretariatEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var group = endpoints.MapGroup("/api/gran-secretaria")
            .WithTags("Gran Secretaría")
            .RequireAuthorization();

        group.MapPost("/espacios", CreateSpaceAsync);
        group.MapGet("/espacios/disponibilidad", GetAvailabilityAsync);
        group.MapPost("/reservas", CreateReservationAsync);
        group.MapPost("/reservas/{reservationId:guid}/cancelar", CancelReservationAsync);
        group.MapPost("/documentos", IssueInstitutionalDocumentAsync);
        group.MapGet("/documentos", GetDocumentsAsync);
        group.MapPost("/ceremonias/{requestId:guid}/autorizacion", IssueCeremonyAuthorizationAsync);
        group.MapPost("/ceremonias/{requestId:guid}/autorizacion-firmada", IssueSignedCeremonyAuthorizationAsync)
            .DisableAntiforgery();
        group.MapGet("/documentos/{documentId:guid}/archivo", DownloadSignedDocumentAsync);

        return endpoints;
    }

    private static async Task<IResult> CreateSpaceAsync(
        CreateInstitutionalSpaceRequest request,
        HttpContext httpContext,
        GrandSecretariatDbContext db,
        IInstitutionalAccessService access,
        CancellationToken cancellationToken)
    {
        if (!CanManage(access, httpContext.User))
        {
            return Results.Forbid();
        }

        if (!IsSpaceTypeValid(request.SpaceType) || string.IsNullOrWhiteSpace(request.Code) || string.IsNullOrWhiteSpace(request.Name))
        {
            return Results.BadRequest(new { message = "Código, nombre y tipo de espacio son obligatorios y deben ser válidos." });
        }

        if (SpaceCityPolicy.Normalize(request.City)?.Length > 120)
        {
            return Results.BadRequest(new { message = "La ciudad no puede superar los 120 caracteres." });
        }

        if (request.Capacity is <= 0)
        {
            return Results.BadRequest(new { message = "La capacidad debe ser mayor que cero." });
        }

        var code = request.Code.Trim().ToUpperInvariant();
        if (await db.InstitutionalSpaces.AnyAsync(x => x.Code == code, cancellationToken))
        {
            return Results.Conflict(new { message = "Ya existe un espacio institucional con ese código." });
        }

        var space = new InstitutionalSpace
        {
            Code = code,
            Name = request.Name.Trim(),
            SpaceType = request.SpaceType,
            Location = string.IsNullOrWhiteSpace(request.Location) ? null : request.Location.Trim(),
            City = SpaceCityPolicy.Normalize(request.City),
            Capacity = request.Capacity,
            Status = GrandSecretariatCodes.SpaceStatus.Active
        };

        db.InstitutionalSpaces.Add(space);
        db.AuditEvents.Add(AuditEventFactory.Create(
            httpContext,
            "grand_secretariat.space.created",
            nameof(InstitutionalSpace),
            space.Id.ToString(),
            null,
            AuditResults.Success,
            new { space.Code, space.SpaceType, space.Status }));

        await db.SaveChangesAsync(cancellationToken);

        return Results.Created($"/api/gran-secretaria/espacios/{space.Id}", new
        {
            space.Id,
            space.Code,
            space.Name,
            space.SpaceType,
            space.Location,
            space.City,
            space.Capacity,
            space.Status
        });
    }

    private static async Task<IResult> GetAvailabilityAsync(
        DateTimeOffset fromUtc,
        DateTimeOffset toUtc,
        HttpContext httpContext,
        GrandSecretariatDbContext db,
        IInstitutionalAccessService access,
        CancellationToken cancellationToken)
    {
        if (!CanManage(access, httpContext.User))
        {
            return Results.Forbid();
        }

        if (toUtc <= fromUtc)
        {
            return Results.BadRequest(new { message = "El término del período debe ser posterior al inicio." });
        }

        var spaces = await db.InstitutionalSpaces
            .AsNoTracking()
            .Where(x => x.Status == GrandSecretariatCodes.SpaceStatus.Active)
            .OrderBy(x => x.SpaceType)
            .ThenBy(x => x.Name)
            .ToListAsync(cancellationToken);

        var busySpaceIds = await db.SpaceReservations
            .AsNoTracking()
            .Where(x =>
                x.Status == GrandSecretariatCodes.ReservationStatus.Reserved &&
                x.StartsAtUtc < toUtc &&
                x.EndsAtUtc > fromUtc)
            .Select(x => x.SpaceId)
            .Distinct()
            .ToListAsync(cancellationToken);

        var busy = busySpaceIds.ToHashSet();
        return Results.Ok(new
        {
            fromUtc,
            toUtc,
            total = spaces.Count,
            available = spaces.Count(x => !busy.Contains(x.Id)),
            items = spaces.Select(x => new
            {
                x.Id,
                x.Code,
                x.Name,
                x.SpaceType,
                x.Location,
                x.City,
                x.Capacity,
                isAvailable = !busy.Contains(x.Id)
            })
        });
    }

    private static async Task<IResult> CreateReservationAsync(
        CreateSpaceReservationRequest request,
        HttpContext httpContext,
        PmgmDbContext institutionalDb,
        GrandSecretariatDbContext db,
        IInstitutionalAccessService access,
        CancellationToken cancellationToken)
    {
        if (!CanManage(access, httpContext.User))
        {
            return Results.Forbid();
        }

        if (request.EndsAtUtc <= request.StartsAtUtc || string.IsNullOrWhiteSpace(request.Purpose))
        {
            return Results.BadRequest(new { message = "La reserva requiere un propósito y un período de tiempo válido." });
        }

        var organizationExists = await institutionalDb.Organizations
            .AsNoTracking()
            .AnyAsync(x => x.Id == request.OrganizationId, cancellationToken);
        if (!organizationExists)
        {
            return Results.NotFound(new { message = "El Taller u organización indicado no existe." });
        }

        if (request.CeremonyRequestId is not null)
        {
            var ceremony = await institutionalDb.CeremonyRequests
                .AsNoTracking()
                .SingleOrDefaultAsync(x => x.Id == request.CeremonyRequestId.Value, cancellationToken);

            if (ceremony is null)
            {
                return Results.NotFound(new { message = "La solicitud de ceremonia indicada no existe." });
            }

            if (ceremony.OrganizationId != request.OrganizationId)
            {
                return Results.BadRequest(new { message = "La ceremonia no corresponde al Taller indicado." });
            }

            if (ceremony.Status != CeremonyCodes.RequestStatus.Authorized)
            {
                return Results.Conflict(new { message = "Una reserva vinculada a ceremonia requiere que la ceremonia esté previamente autorizada." });
            }
        }

        var space = await db.InstitutionalSpaces
            .SingleOrDefaultAsync(x => x.Id == request.SpaceId, cancellationToken);
        if (space is null)
        {
            return Results.NotFound(new { message = "El templo o sala indicado no existe." });
        }

        if (space.Status != GrandSecretariatCodes.SpaceStatus.Active)
        {
            return Results.Conflict(new { message = "El espacio institucional no está disponible para reservas." });
        }

        try
        {
            await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken);

            var hasConflict = await db.SpaceReservations.AnyAsync(
                x => x.SpaceId == request.SpaceId &&
                     x.Status == GrandSecretariatCodes.ReservationStatus.Reserved &&
                     x.StartsAtUtc < request.EndsAtUtc &&
                     x.EndsAtUtc > request.StartsAtUtc,
                cancellationToken);

            if (hasConflict)
            {
                db.AuditEvents.Add(AuditEventFactory.Create(
                    httpContext,
                    "grand_secretariat.space_reservation.rejected",
                    nameof(InstitutionalSpaceReservation),
                    Guid.Empty.ToString(),
                    request.OrganizationId,
                    AuditResults.Rejected,
                    new { request.SpaceId, reason = "schedule_conflict" }));
                await db.SaveChangesAsync(cancellationToken);
                await transaction.CommitAsync(cancellationToken);
                return Results.Conflict(new { message = "El templo o sala ya está reservado total o parcialmente en ese horario." });
            }

            var reservation = new InstitutionalSpaceReservation
            {
                SpaceId = request.SpaceId,
                OrganizationId = request.OrganizationId,
                CeremonyRequestId = request.CeremonyRequestId,
                Purpose = request.Purpose.Trim(),
                StartsAtUtc = request.StartsAtUtc,
                EndsAtUtc = request.EndsAtUtc,
                Status = GrandSecretariatCodes.ReservationStatus.Reserved,
                Notes = request.Notes
            };

            db.SpaceReservations.Add(reservation);
            db.AuditEvents.Add(AuditEventFactory.Create(
                httpContext,
                "grand_secretariat.space_reservation.created",
                nameof(InstitutionalSpaceReservation),
                reservation.Id.ToString(),
                reservation.OrganizationId,
                AuditResults.Success,
                new
                {
                    reservation.SpaceId,
                    reservation.CeremonyRequestId,
                    reservation.StartsAtUtc,
                    reservation.EndsAtUtc,
                    reservation.Status
                }));

            await db.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);

            return Results.Created($"/api/gran-secretaria/reservas/{reservation.Id}", new
            {
                reservation.Id,
                reservation.SpaceId,
                reservation.OrganizationId,
                reservation.CeremonyRequestId,
                reservation.Purpose,
                reservation.StartsAtUtc,
                reservation.EndsAtUtc,
                reservation.Status
            });
        }
        catch (PostgresException ex) when (ex.SqlState == PostgresErrorCodes.SerializationFailure)
        {
            return Results.Conflict(new { message = "El horario fue tomado por otra reserva concurrente. Revise disponibilidad e intente nuevamente." });
        }
    }

    private static async Task<IResult> CancelReservationAsync(
        Guid reservationId,
        HttpContext httpContext,
        GrandSecretariatDbContext db,
        IInstitutionalAccessService access,
        CancellationToken cancellationToken)
    {
        if (!CanManage(access, httpContext.User))
        {
            return Results.Forbid();
        }

        var reservation = await db.SpaceReservations.SingleOrDefaultAsync(x => x.Id == reservationId, cancellationToken);
        if (reservation is null)
        {
            return Results.NotFound();
        }

        if (reservation.Status == GrandSecretariatCodes.ReservationStatus.Cancelled)
        {
            return Results.Conflict(new { message = "La reserva ya está cancelada." });
        }

        reservation.Status = GrandSecretariatCodes.ReservationStatus.Cancelled;
        db.AuditEvents.Add(AuditEventFactory.Create(
            httpContext,
            "grand_secretariat.space_reservation.cancelled",
            nameof(InstitutionalSpaceReservation),
            reservation.Id.ToString(),
            reservation.OrganizationId,
            AuditResults.Success,
            new { reservation.SpaceId, reservation.Status }));

        await db.SaveChangesAsync(cancellationToken);
        return Results.Ok(new { reservation.Id, reservation.Status });
    }

    private static async Task<IResult> IssueInstitutionalDocumentAsync(
        IssueSecretariatDocumentRequest request,
        HttpContext httpContext,
        PmgmDbContext institutionalDb,
        GrandSecretariatDbContext db,
        IInstitutionalAccessService access,
        CancellationToken cancellationToken)
    {
        if (!CanManage(access, httpContext.User))
        {
            return Results.Forbid();
        }

        var normalizedDocumentType = request.DocumentType == GrandSecretariatCodes.DocumentType.CommunicationLegacy
            ? GrandSecretariatCodes.DocumentType.Plancha
            : request.DocumentType;
        var normalizedPlanchaKind = normalizedDocumentType == GrandSecretariatCodes.DocumentType.Plancha
            ? (string.IsNullOrWhiteSpace(request.PlanchaKind)
                ? GrandSecretariatCodes.PlanchaKind.FormalCommunication
                : request.PlanchaKind)
            : null;

        if (normalizedDocumentType is not GrandSecretariatCodes.DocumentType.Decree and not GrandSecretariatCodes.DocumentType.Plancha ||
            string.IsNullOrWhiteSpace(request.Title) ||
            string.IsNullOrWhiteSpace(request.Content) ||
            (normalizedDocumentType == GrandSecretariatCodes.DocumentType.Plancha &&
             !GrandSecretariatCodes.PlanchaKind.IsValid(normalizedPlanchaKind!)))
        {
            return Results.BadRequest(new { message = "Debe indicar un Decreto o una Plancha formal válida, con título y contenido." });
        }

        if (normalizedDocumentType == GrandSecretariatCodes.DocumentType.Plancha &&
            normalizedPlanchaKind == GrandSecretariatCodes.PlanchaKind.CeremonyAuthorization)
        {
            return Results.BadRequest(new { message = "Las Planchas de Autorización de Ceremonia se emiten exclusivamente desde el flujo de ceremonia autorizada." });
        }

        if (request.OrganizationId is not null)
        {
            var organizationExists = await institutionalDb.Organizations
                .AsNoTracking()
                .AnyAsync(x => x.Id == request.OrganizationId.Value, cancellationToken);
            if (!organizationExists)
            {
                return Results.NotFound(new { message = "La organización indicada no existe." });
            }
        }

        var document = new SecretariatDocument
        {
            DocumentType = normalizedDocumentType,
            PlanchaKind = normalizedPlanchaKind,
            DocumentCode = NewDocumentCode(normalizedDocumentType, normalizedPlanchaKind),
            Title = request.Title.Trim(),
            Content = request.Content.Trim(),
            OrganizationId = request.OrganizationId,
            Status = GrandSecretariatCodes.DocumentStatus.Issued,
            IssuedAtUtc = DateTimeOffset.UtcNow,
            IssuedBySubject = GetSubject(httpContext.User)
        };

        db.SecretariatDocuments.Add(document);
        db.AuditEvents.Add(AuditEventFactory.Create(
            httpContext,
            "grand_secretariat.document.issued",
            nameof(SecretariatDocument),
            document.Id.ToString(),
            document.OrganizationId,
            AuditResults.Success,
            new { document.DocumentType, document.PlanchaKind, document.DocumentCode, document.Status }));

        await db.SaveChangesAsync(cancellationToken);
        return Results.Created($"/api/gran-secretaria/documentos/{document.Id}", ToDocumentDto(document));
    }

    private static async Task<IResult> GetDocumentsAsync(
        string? documentType,
        HttpContext httpContext,
        GrandSecretariatDbContext db,
        IInstitutionalAccessService access,
        CancellationToken cancellationToken)
    {
        if (!CanManage(access, httpContext.User))
        {
            return Results.Forbid();
        }

        var query = db.SecretariatDocuments.AsNoTracking().AsQueryable();
        if (!string.IsNullOrWhiteSpace(documentType))
        {
            query = query.Where(x => x.DocumentType == documentType);
        }

        var documents = await query
            .OrderByDescending(x => x.IssuedAtUtc)
            .Take(250)
            .ToListAsync(cancellationToken);

        return Results.Ok(new { total = documents.Count, items = documents.Select(ToDocumentDto) });
    }

    private static Task<IResult> IssueCeremonyAuthorizationAsync(
        Guid requestId,
        IssueCeremonyAuthorizationRequest request,
        HttpContext httpContext,
        PmgmDbContext institutionalDb,
        GrandSecretariatDbContext db,
        IInstitutionalAccessService access,
        CancellationToken cancellationToken)
        => IssueCeremonyAuthorizationCoreAsync(requestId, request.SpaceReservationId, null, httpContext, institutionalDb, db, access, cancellationToken);

    public const long MaxSignedDocumentBytes = 15 * 1024 * 1024;

    private sealed record SignedFile(string ObjectKey, string FileName, string ContentType, long SizeBytes, string Sha256);

    /// <summary>
    /// Plancha de Autorización firmada: Gran Secretaría sube el PDF firmado que autoriza la ceremonia. Se aplican las
    /// mismas verificaciones de la emisión (ceremonia autorizada, snapshot, anexos, una sola vigente) y además el
    /// archivo se valida (PDF real, hasta 15 MB) y se analiza con el antimalware antes de guardarse.
    /// </summary>
    private static async Task<IResult> IssueSignedCeremonyAuthorizationAsync(
        Guid requestId,
        HttpContext httpContext,
        PmgmDbContext institutionalDb,
        GrandSecretariatDbContext db,
        IInstitutionalAccessService access,
        PMGM.Api.Modules.DocumentManagement.IDocumentObjectStore objectStore,
        PMGM.Api.Modules.DocumentManagement.IDocumentMalwareScanner scanner,
        CancellationToken cancellationToken)
    {
        if (!CanManage(access, httpContext.User)) return Results.Forbid();
        if (!httpContext.Request.HasFormContentType)
            return Results.BadRequest(new { message = "Adjunte el PDF firmado de la Plancha de Autorización." });
        var form = await httpContext.Request.ReadFormAsync(cancellationToken);
        var file = form.Files.GetFile("file");
        if (file is null || file.Length == 0) return Results.BadRequest(new { message = "Adjunte el PDF firmado de la Plancha de Autorización." });
        if (file.Length > MaxSignedDocumentBytes)
            return Results.Json(new { message = "El PDF excede 15 MB." }, statusCode: StatusCodes.Status413PayloadTooLarge);
        Guid? reservationId = Guid.TryParse(form["spaceReservationId"].ToString(), out var parsedReservation) ? parsedReservation : null;

        var buffer = new MemoryStream((int)file.Length);
        await using (var input = file.OpenReadStream()) await input.CopyToAsync(buffer, cancellationToken);
        buffer.Position = 0;
        if (!await PMGM.Api.Modules.DocumentManagement.DocumentContentTypePolicy.MatchesContentAsync(buffer, "application/pdf", cancellationToken))
            return Results.Json(new { message = "El archivo no es un PDF válido." }, statusCode: StatusCodes.Status415UnsupportedMediaType);
        try
        {
            buffer.Position = 0;
            var scan = await scanner.ScanAsync(buffer, cancellationToken);
            if (!scan.IsClean)
                return Results.Json(new { message = "El PDF fue rechazado por el análisis de seguridad." }, statusCode: StatusCodes.Status422UnprocessableEntity);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            return Results.Json(new { message = "No fue posible analizar el PDF. Intente nuevamente más tarde." }, statusCode: StatusCodes.Status503ServiceUnavailable);
        }

        buffer.Position = 0;
        var integrity = await PMGM.Api.Modules.DocumentManagement.DocumentContentIntegrity.ComputeAsync(buffer, cancellationToken);
        var key = $"secretariat-signed/{requestId:N}/{Guid.NewGuid():N}";
        buffer.Position = 0;
        await objectStore.StoreAsync(key, buffer, "application/pdf", cancellationToken);

        var name = Path.GetFileName(file.FileName);
        if (string.IsNullOrWhiteSpace(name)) name = "plancha-autorizacion.pdf";
        var signed = new SignedFile(key, name.Length > 255 ? name[..255] : name, "application/pdf", buffer.Length, integrity.Sha256);
        IResult result;
        try
        {
            result = await IssueCeremonyAuthorizationCoreAsync(requestId, reservationId, signed, httpContext, institutionalDb, db, access, cancellationToken);
        }
        catch
        {
            await TryDeleteObjectAsync(objectStore, key);
            throw;
        }
        if (result is not IStatusCodeHttpResult { StatusCode: StatusCodes.Status201Created })
            await TryDeleteObjectAsync(objectStore, key);
        return result;
    }

    private static async Task TryDeleteObjectAsync(PMGM.Api.Modules.DocumentManagement.IDocumentObjectStore store, string key)
    {
        try { await store.DeleteAsync(key, CancellationToken.None); }
        catch (Exception) { /* un objeto huérfano no afecta a los documentos emitidos */ }
    }

    /// <summary>Descarga del PDF firmado: Gran Secretaría y la Secretaría del Taller de esa ceremonia; ningún otro Taller.</summary>
    private static async Task<IResult> DownloadSignedDocumentAsync(
        Guid documentId,
        HttpContext httpContext,
        GrandSecretariatDbContext db,
        IInstitutionalAccessService access,
        PMGM.Api.Modules.DocumentManagement.IDocumentObjectStore objectStore,
        CancellationToken cancellationToken)
    {
        var document = await db.SecretariatDocuments.AsNoTracking().SingleOrDefaultAsync(x => x.Id == documentId, cancellationToken);
        if (document?.FileObjectKey is null) return Results.NotFound();
        var allowed = CanManage(access, httpContext.User) ||
                      (document.OrganizationId is { } organizationId && access.CanManageLodgeSecretariat(httpContext.User, organizationId));
        if (!allowed) return Results.Forbid();
        if (!await objectStore.ExistsAsync(document.FileObjectKey, cancellationToken)) return Results.NotFound();

        db.AuditEvents.Add(AuditEventFactory.Create(httpContext, "grand_secretariat.signed_document.downloaded",
            nameof(SecretariatDocument), document.Id.ToString(), document.OrganizationId, AuditResults.Success,
            new { document.DocumentCode }));
        await db.SaveChangesAsync(cancellationToken);
        var content = await objectStore.OpenReadAsync(document.FileObjectKey, cancellationToken);
        httpContext.Response.Headers.CacheControl = "private, no-store";
        httpContext.Response.Headers["X-Content-Type-Options"] = "nosniff";
        return Results.File(content, document.FileContentType ?? "application/pdf", document.FileName ?? $"{document.DocumentCode}.pdf");
    }

    private static async Task<IResult> IssueCeremonyAuthorizationCoreAsync(
        Guid requestId,
        Guid? spaceReservationId,
        SignedFile? signed,
        HttpContext httpContext,
        PmgmDbContext institutionalDb,
        GrandSecretariatDbContext db,
        IInstitutionalAccessService access,
        CancellationToken cancellationToken)
    {
        if (!CanManage(access, httpContext.User)) return Results.Forbid();

        var ceremony = await institutionalDb.CeremonyRequests.AsNoTracking()
            .Include(x => x.Organization)
            .SingleOrDefaultAsync(x => x.Id == requestId, cancellationToken);
        if (ceremony is null) return Results.NotFound();

        if (ceremony.Status != CeremonyCodes.RequestStatus.Authorized)
            return Results.Conflict(new { message = "Gran Secretaría sólo puede emitir una plancha para ceremonias autorizadas formalmente." });

        // No basta modificar el estado del expediente: se exige el evento de autorización
        // registrado después de evaluar los vistos buenos institucionales obligatorios.
        var authorizationAudit = await institutionalDb.AuditEvents.AsNoTracking()
            .Where(x => x.Action == "ceremony.authorization.approved" &&
                        x.EntityType == nameof(CeremonyRequest) &&
                        x.EntityId == requestId.ToString() &&
                        x.OrganizationId == ceremony.OrganizationId &&
                        x.Result == AuditResults.Success)
            .OrderByDescending(x => x.OccurredAtUtc)
            .FirstOrDefaultAsync(cancellationToken);
        if (authorizationAudit is null || string.IsNullOrWhiteSpace(authorizationAudit.MetadataJson))
            return Results.Conflict(new { message = "Falta el registro verificable de autorización institucional y su snapshot. No es posible emitir la plancha." });

        if (CeremonyProtocolPolicy.Applies(ceremony.CeremonyType))
        {
            var latestValidations = await institutionalDb.CeremonyValidations.AsNoTracking()
                .Where(x => x.CeremonyRequestId == requestId &&
                    (x.ValidationType == CeremonyCodes.ValidationType.InternalAffairs ||
                     x.ValidationType == CeremonyCodes.ValidationType.Treasury ||
                     x.ValidationType == CeremonyCodes.ValidationType.Hospitalaria ||
                     x.ValidationType == CeremonyCodes.ValidationType.GrandMaster ||
                     x.ValidationType == CeremonyProtocolPolicy.AnnexValidationType))
                .OrderByDescending(x => x.RecordedAtUtc)
                .ToListAsync(cancellationToken);
            var latest = latestValidations.GroupBy(x => x.ValidationType)
                .ToDictionary(x => x.Key, x => x.First());
            var protocol = await institutionalDb.CeremonyRequests.AsNoTracking()
                .Include(x => x.Organization)
                .SingleAsync(x => x.Id == requestId, cancellationToken);
            var annexes = CeremonyProtocolPolicy.RequiredAnnexes(protocol.Organization.Country, protocol.Organization.OrienteCode);
            var supplied = latest.TryGetValue(CeremonyProtocolPolicy.AnnexValidationType, out var annexValidation)
                ? CeremonyProtocolPolicy.Parse(annexValidation.Notes) : new Dictionary<string, ProtocolAnnexState>();
            var missing = annexes.Where(x => x.Required && (!supplied.TryGetValue(x.Code, out var item) || !item.Present))
                .Select(x => x.Code).ToArray();
            // AuthorizeAsync ya congela la matriz institucional y exige los vistos
            // buenos, incluida la aprobación final de Gran Maestría. La emisión
            // agrega únicamente la verificación de anexos del protocolo.
            if (!latest.TryGetValue(CeremonyProtocolPolicy.AnnexValidationType, out var verifiedAnnexValidation) ||
                verifiedAnnexValidation.Status != CeremonyCodes.ValidationStatus.Approved ||
                missing.Length > 0)
                return Results.Conflict(new
                {
                    message = "No se puede emitir la Plancha: faltan anexos obligatorios o la verificación de Gran Secretaría.",
                    missingAnnexes = missing
                });
        }

        InstitutionalSpaceReservation? reservation = null;
        if (spaceReservationId is not null)
        {
            reservation = await db.SpaceReservations.AsNoTracking()
                .Include(x => x.Space)
                .SingleOrDefaultAsync(x => x.Id == spaceReservationId.Value, cancellationToken);
            if (reservation is null)
                return Results.NotFound(new { message = "La reserva de templo o sala indicada no existe." });
            if (reservation.Status != GrandSecretariatCodes.ReservationStatus.Reserved ||
                reservation.OrganizationId != ceremony.OrganizationId ||
                reservation.CeremonyRequestId != ceremony.Id)
                return Results.BadRequest(new { message = "La reserva indicada no corresponde a esta ceremonia autorizada." });
        }

        // Un solo advisory lock transaccional para todas las emisiones, incluso
        // durante la medianoche de cambio de año: serializa tanto las consultas
        // de duplicado como la asignación del siguiente correlativo anual.
        // El índice único de DocumentCode protege también ante anomalías de BD.
        var chileYear = TimeZoneInfo.ConvertTimeBySystemTimeZoneId(
            DateTimeOffset.UtcNow, "America/Santiago").Year;
        await using var transaction = await db.Database.BeginTransactionAsync(
            IsolationLevel.ReadCommitted, cancellationToken);
        await db.Database.ExecuteSqlRawAsync(
            "SELECT pg_advisory_xact_lock(714125, 1)", cancellationToken);

        var alreadyIssued = await db.SecretariatDocuments.AsNoTracking().AnyAsync(
            x => x.RelatedCeremonyRequestId == requestId &&
                 ((x.DocumentType == GrandSecretariatCodes.DocumentType.Plancha &&
                   x.PlanchaKind == GrandSecretariatCodes.PlanchaKind.CeremonyAuthorization) ||
                  x.DocumentType == GrandSecretariatCodes.DocumentType.CeremonyAuthorizationLegacy ||
                  x.DocumentType == GrandSecretariatCodes.DocumentType.CeremonyAuthorizationPlanchaLegacy) &&
                 x.Status == GrandSecretariatCodes.DocumentStatus.Issued,
            cancellationToken);
        if (alreadyIssued)
            return Results.Conflict(new { message = "La ceremonia ya cuenta con una autorización formal vigente." });

        var prefix = CeremonyAuthorizationPlanchaPolicy.Prefix(chileYear);
        var previousCodes = await db.SecretariatDocuments.AsNoTracking()
            .Where(x => x.DocumentCode.StartsWith(prefix))
            .Select(x => x.DocumentCode)
            .ToListAsync(cancellationToken);
        var code = CeremonyAuthorizationPlanchaPolicy.NextCode(chileYear, previousCodes);
        var dateText = ceremony.ProposedDate?.ToString("dd-MM-yyyy") ?? "fecha por confirmar";
        var spaceText = reservation is null
            ? "sin asignación de templo o sala en esta plancha"
            : $"en {reservation.Space.Name}, desde {reservation.StartsAtUtc:dd-MM-yyyy HH:mm} UTC hasta {reservation.EndsAtUtc:dd-MM-yyyy HH:mm} UTC";
        var snapshotDigest = CeremonyAuthorizationPlanchaPolicy.SnapshotDigest(authorizationAudit.MetadataJson);

        var document = new SecretariatDocument
        {
            DocumentType = GrandSecretariatCodes.DocumentType.Plancha,
            PlanchaKind = GrandSecretariatCodes.PlanchaKind.CeremonyAuthorization,
            DocumentCode = code,
            Title = $"Plancha de Autorización de Ceremonia — {ceremony.CeremonyType}",
            Content = signed is null
                ? CeremonyAuthorizationPlanchaPolicy.Render(
                    code, ceremony.Id, ceremony.Organization.Name, ceremony.CeremonyType,
                    dateText, spaceText, authorizationAudit.Id, snapshotDigest)
                : $"Plancha de Autorización firmada cargada como PDF ({signed.FileName}). Código {code}. {spaceText}.",
            FileObjectKey = signed?.ObjectKey,
            FileName = signed?.FileName,
            FileContentType = signed?.ContentType,
            FileSizeBytes = signed?.SizeBytes,
            FileSha256 = signed?.Sha256,
            OrganizationId = ceremony.OrganizationId,
            RelatedCeremonyRequestId = ceremony.Id,
            SpaceReservationId = reservation?.Id,
            Status = GrandSecretariatCodes.DocumentStatus.Issued,
            IssuedAtUtc = DateTimeOffset.UtcNow,
            IssuedBySubject = GetSubject(httpContext.User)
        };

        db.SecretariatDocuments.Add(document);
        db.AuditEvents.Add(AuditEventFactory.Create(
            httpContext,
            "grand_secretariat.ceremony_authorization.issued",
            nameof(SecretariatDocument),
            document.Id.ToString(),
            ceremony.OrganizationId,
            AuditResults.Success,
            new
            {
                document.DocumentCode,
                document.DocumentType,
                document.RelatedCeremonyRequestId,
                document.SpaceReservationId,
                document.Status,
                sourceAuthorizationAuditId = authorizationAudit.Id,
                sourceAuthorizationSnapshotSha256 = snapshotDigest,
                signedPdf = signed is not null,
                signedPdfSha256 = signed?.Sha256
            }));
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return Results.Created($"/api/gran-secretaria/documentos/{document.Id}", ToDocumentDto(document));
    }

    private static bool CanManage(IInstitutionalAccessService access, ClaimsPrincipal user)
        => access.HasOrderScope(user) &&
           access.HasRole(user, InstitutionalRoles.GranLogiaAdmin, InstitutionalRoles.GranSecretaria);

    private static bool IsSpaceTypeValid(string value)
        => value is GrandSecretariatCodes.SpaceType.Temple or GrandSecretariatCodes.SpaceType.SecretariatRoom;

    private static string GetSubject(ClaimsPrincipal user)
        => user.FindFirstValue("sub")
           ?? user.FindFirstValue(ClaimTypes.NameIdentifier)
           ?? "unknown";

    private static string NewDocumentCode(string type, string? planchaKind = null)
    {
        var prefix = type switch
        {
            GrandSecretariatCodes.DocumentType.Decree => "DEC",
            GrandSecretariatCodes.DocumentType.Plancha
                when planchaKind == GrandSecretariatCodes.PlanchaKind.CeremonyAuthorization => "PLA-AUT-CER",
            GrandSecretariatCodes.DocumentType.Plancha => "PLA-COM",
            GrandSecretariatCodes.DocumentType.CommunicationLegacy => "COM",
            GrandSecretariatCodes.DocumentType.CeremonyAuthorizationLegacy => "AUT-CER",
            GrandSecretariatCodes.DocumentType.CeremonyAuthorizationPlanchaLegacy => "PLA-AUT-CER",
            _ => "DOC"
        };

        return $"{prefix}-{DateTimeOffset.UtcNow:yyyy}-{Guid.NewGuid().ToString("N")[..8].ToUpperInvariant()}";
    }

    private static object ToDocumentDto(SecretariatDocument document)
        => new
        {
            document.Id,
            document.DocumentType,
            document.PlanchaKind,
            document.DocumentCode,
            document.Title,
            document.Content,
            document.OrganizationId,
            document.RelatedCeremonyRequestId,
            document.SpaceReservationId,
            document.Status,
            document.IssuedAtUtc,
            document.IssuedBySubject,
            hasFile = document.FileObjectKey != null,
            document.FileName
        };
}

public sealed record CreateInstitutionalSpaceRequest(
    string Code,
    string Name,
    string SpaceType,
    string? Location,
    int? Capacity,
    string? City = null);

public sealed record CreateSpaceReservationRequest(
    Guid SpaceId,
    Guid OrganizationId,
    Guid? CeremonyRequestId,
    string Purpose,
    DateTimeOffset StartsAtUtc,
    DateTimeOffset EndsAtUtc,
    string? Notes);

public sealed record IssueSecretariatDocumentRequest(
    string DocumentType,
    string? PlanchaKind,
    string Title,
    string Content,
    Guid? OrganizationId);

public sealed record IssueCeremonyAuthorizationRequest(Guid? SpaceReservationId);
