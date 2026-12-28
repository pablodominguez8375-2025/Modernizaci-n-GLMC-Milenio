using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using PMGM.Api.Data;
using PMGM.Api.Modules.Audit;
using PMGM.Api.Modules.Authorization;
using PMGM.Api.Modules.GrandSecretariat;
using PMGM.Api.Modules.LodgeManagement.Entities;
using PMGM.Api.Modules.Membership;
using PMGM.Api.Modules.SecretariatOperations;
using PMGM.Api.Modules.SystemConfiguration;

namespace PMGM.Api.Modules.LodgeManagement;

public static class LodgeManagementEndpoints
{
    public static IEndpointRouteBuilder MapLodgeManagementEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var group = endpoints.MapGroup("/api/gestion-logial")
            .WithTags("Gestión Logial")
            .RequireAuthorization();

        group.MapGet("/talleres/{organizationId:guid}/miembros/opciones", GetMemberOptionsAsync);
        group.MapGet("/talleres/{organizationId:guid}/visitantes/opciones", GetVisitorOptionsAsync);
        group.MapPost("/talleres/{organizationId:guid}/tenidas", CreateMeetingAsync);
        group.MapGet("/talleres/{organizationId:guid}/tenidas", GetMeetingsAsync);
        group.MapPost("/tenidas/{meetingId:guid}/cancelar", CancelMeetingAsync);
        group.MapPost("/tenidas/{meetingId:guid}/realizar", MarkMeetingHeldAsync);
        group.MapPost("/tenidas/{meetingId:guid}/cerrar", CloseMeetingAsync);
        group.MapPost("/tenidas/{meetingId:guid}/asistencia", RecordAttendanceAsync);
        group.MapGet("/tenidas/{meetingId:guid}/asistencia", GetCurrentAttendanceAsync);
        group.MapPost("/tenidas/{meetingId:guid}/votaciones", RecordAnonymousBallotAsync);
        group.MapGet("/tenidas/{meetingId:guid}/votaciones", GetAnonymousBallotsAsync);
        group.MapGet("/tenidas/{meetingId:guid}/extracto-acta", GenerateMinuteExtractAsync);
        group.MapPost("/tenidas/{meetingId:guid}/actas", CreateMinuteVersionAsync);
        group.MapGet("/tenidas/{meetingId:guid}/actas", GetMinutesAsync);
        group.MapPost("/tenidas/{meetingId:guid}/actas/{minuteId:guid}/aprobar", ApproveMinuteAsync);

        return endpoints;
    }

    private static async Task<IResult> GetMemberOptionsAsync(
        Guid organizationId,
        string? grade,
        DateOnly? asOf,
        HttpContext httpContext,
        PmgmDbContext institutionalDb,
        IInstitutionalAccessService access,
        CancellationToken cancellationToken)
    {
        // Lectura del cuadro del Taller: quien opera o consulta la Gestión Logial (Venerable, Orador, Vigilantes, Ex Venerable, Gran Orador).
        var canManageAll = access.CanManageOrganization(httpContext.User, organizationId) || access.CanReadLodgeOperations(httpContext.User, organizationId);
        var hasFilter = !string.IsNullOrWhiteSpace(grade) || asOf is not null;
        var normalizedGrade = grade?.Trim().ToLowerInvariant();
        var expectedDegree = normalizedGrade is null ? null : LodgeManagementCodes.Grade.ToNumeric(normalizedGrade);
        if (hasFilter && (expectedDegree is null || asOf is null || normalizedGrade == LodgeManagementCodes.Grade.All))
            return Results.BadRequest(new { message = "Para filtrar asistentes debe indicar un grado específico y la fecha de la instrucción." });
        if (!canManageAll && (!hasFilter || !access.CanManageLodgeInstruction(httpContext.User, organizationId, expectedDegree.GetValueOrDefault())))
            return Results.Forbid();

        var members = await institutionalDb.Memberships
            .AsNoTracking()
            .Where(x => x.OrganizationId == organizationId &&
                        x.EndDate == null &&
                        x.Status == MembershipCodes.MembershipStatus.Active)
            .OrderBy(x => x.Member.Person.LastNames)
            .ThenBy(x => x.Member.Person.FirstNames)
            .Select(x => new LodgeMemberOptionDto(
                x.MemberId,
                (x.Member.Person.FirstNames + " " + x.Member.Person.LastNames).Trim()))
            .Take(1000)
            .ToListAsync(cancellationToken);

        if (hasFilter)
        {
            var instructionDate = asOf.GetValueOrDefault();
            var targetDegree = expectedDegree.GetValueOrDefault();
            var memberIds = members.Select(x => x.Id).ToArray();
            var events = await institutionalDb.DegreeEvents
                .AsNoTracking()
                .Where(x => memberIds.Contains(x.MemberId) && x.EffectiveDate <= instructionDate)
                .OrderByDescending(x => x.EffectiveDate)
                .ThenByDescending(x => x.RecordedAtUtc)
                .Select(x => new { x.MemberId, x.Degree })
                .ToListAsync(cancellationToken);
            var effectiveDegrees = events
                .GroupBy(x => x.MemberId)
                .ToDictionary(
                    group => group.Key,
                    group => group.Select(x => InstitutionalDegree.TryParse(x.Degree, out var parsed) ? parsed : (int?)null)
                        .FirstOrDefault(x => x is not null));

            var anyEventMemberIds = await institutionalDb.DegreeEvents.AsNoTracking()
                .Where(x => memberIds.Contains(x.MemberId)).Select(x => x.MemberId).Distinct().ToListAsync(cancellationToken);
            var loadedDegrees = await PMGM.Api.Modules.Membership.LoadedDegreeFallback.LoadAsync(
                institutionalDb, memberIds.Except(anyEventMemberIds), cancellationToken);
            foreach (var loaded in loadedDegrees)
                effectiveDegrees[loaded.Key] = InstitutionalDegree.TryParse(loaded.Value, out var loadedParsed) ? loadedParsed : (int?)null;

            members = members.Where(member => effectiveDegrees.TryGetValue(member.Id, out var memberDegree) &&
                memberDegree is not null && (targetDegree == 3
                    ? memberDegree.Value >= 3
                    : memberDegree.Value == targetDegree)).ToList();
        }

        httpContext.Response.Headers.CacheControl = "private, no-store";
        return Results.Ok(new LodgeMemberOptionsResponse(members.Count, members));
    }

    private static async Task<IResult> GetVisitorOptionsAsync(
        Guid organizationId,
        HttpContext httpContext,
        PmgmDbContext institutionalDb,
        IInstitutionalAccessService access,
        CancellationToken cancellationToken)
    {
        if (!access.CanManageOrganization(httpContext.User, organizationId)) return Results.Forbid();

        var items = await institutionalDb.Memberships
            .AsNoTracking()
            .Where(x => x.OrganizationId != organizationId &&
                        x.Organization.Type == "workshop" &&
                        x.Organization.Status == WorkshopRegistryCodes.Active &&
                        x.EndDate == null &&
                        x.Status == MembershipCodes.MembershipStatus.Active &&
                        !institutionalDb.Memberships.Any(host => host.MemberId == x.MemberId &&
                            host.OrganizationId == organizationId && host.EndDate == null &&
                            host.Status == MembershipCodes.MembershipStatus.Active))
            .OrderBy(x => x.Member.Person.LastNames)
            .ThenBy(x => x.Member.Person.FirstNames)
            .Select(x => new LodgeVisitorOptionDto(
                x.MemberId,
                (x.Member.Person.FirstNames + " " + x.Member.Person.LastNames).Trim(),
                x.OrganizationId,
                x.Organization.Name,
                x.Organization.Number))
            .Take(1000)
            .ToListAsync(cancellationToken);

        httpContext.Response.Headers.CacheControl = "private, no-store";
        return Results.Ok(new LodgeVisitorOptionsResponse(items.Count, items));
    }

    private static async Task<IResult> CreateMeetingAsync(
        Guid organizationId,
        CreateLodgeMeetingRequest request,
        HttpContext httpContext,
        PmgmDbContext institutionalDb,
        LodgeManagementDbContext db,
        GrandSecretariatDbContext spacesDb,
        IInstitutionalAccessService access,
        CancellationToken cancellationToken)
    {
        if (!access.CanManageLodgeSecretariat(httpContext.User, organizationId)) return Results.Forbid();
        if (!LodgeManagementCodes.MeetingType.IsValid(request.MeetingType) ||
            !LodgeManagementCodes.Grade.IsValid(request.Grade) ||
            !LodgeManagementCodes.MeetingModality.IsValid(request.Modality) ||
            !SecretariatOperationsCodes.CeremonyType.IsValid(request.CeremonyType))
        {
            return Results.BadRequest(new { message = "El tipo, grado, modalidad o ceremonia de la Tenida no es válido." });
        }

        if (request.Modality == LodgeManagementCodes.MeetingModality.InPerson &&
            request.SpaceId is null &&
            string.IsNullOrWhiteSpace(request.LocationReference))
            return Results.BadRequest(new { message = "Una Tenida presencial debe indicar templo, sala o lugar." });

        if (request.Modality == LodgeManagementCodes.MeetingModality.Virtual &&
            string.IsNullOrWhiteSpace(request.VirtualAccessReference))
            return Results.BadRequest(new { message = "Una Tenida virtual debe indicar la referencia de acceso." });

        var organizationExists = await institutionalDb.Organizations
            .AsNoTracking()
            .AnyAsync(x => x.Id == organizationId && x.Type == "workshop", cancellationToken);
        if (!organizationExists) return Results.NotFound(new { message = "El Taller indicado no existe." });

        // Horario y templo (opcionales): con templo elegido hay que indicar hora de inicio; la reserva es automática y directa.
        DateTimeOffset? startsAtUtc = null, endsAtUtc = null;
        if (request.SpaceId is not null && request.Modality != LodgeManagementCodes.MeetingModality.InPerson)
            return Results.BadRequest(new { message = "Solo una Tenida presencial puede reservar un templo." });
        if (request.StartTime is not null || request.SpaceId is not null || request.DurationMinutes is not null)
        {
            if (!LodgeMeetingSpaceReservation.TryBuildPeriod(request.MeetingDate, request.StartTime, request.DurationMinutes,
                    out var builtStart, out var builtEnd, out var periodError))
                return Results.BadRequest(new { message = periodError });
            startsAtUtc = builtStart; endsAtUtc = builtEnd;
        }

        LodgeMeetingSpaceReservation.ReserveResult? reserved = null;
        if (request.SpaceId is not null)
        {
            var organizationCity = await institutionalDb.Organizations.AsNoTracking()
                .Where(x => x.Id == organizationId).Select(x => x.City).SingleOrDefaultAsync(cancellationToken);
            reserved = await LodgeMeetingSpaceReservation.ReserveAsync(spacesDb, httpContext, organizationId, request.SpaceId.Value,
                request.MeetingDate, startsAtUtc!.Value, endsAtUtc!.Value, cancellationToken, organizationCity);
            if (reserved.Error is not null) return reserved.Error;
        }

        var meeting = new LodgeMeeting
        {
            OrganizationId = organizationId,
            StartsAtUtc = startsAtUtc,
            EndsAtUtc = endsAtUtc,
            SpaceId = reserved?.Space?.Id,
            SpaceReservationId = reserved?.Reservation?.Id,
            MeetingDate = request.MeetingDate,
            MeetingType = request.MeetingType,
            Grade = request.Grade,
            CeremonyType = NormalizeOptional(request.CeremonyType),
            Modality = request.Modality,
            LocationReference = request.Modality == LodgeManagementCodes.MeetingModality.InPerson
                ? (reserved?.Space?.Name ?? NormalizeOptional(request.LocationReference))
                : null,
            VirtualAccessReference = request.Modality == LodgeManagementCodes.MeetingModality.Virtual
                ? NormalizeOptional(request.VirtualAccessReference)
                : null,
            Title = NormalizeOptional(request.Title),
            Status = LodgeManagementCodes.MeetingStatus.Scheduled
        };

        db.LodgeMeetings.Add(meeting);
        db.AuditEvents.Add(AuditEventFactory.Create(
            httpContext,
            "lodge.meeting.created",
            nameof(LodgeMeeting),
            meeting.Id.ToString(),
            organizationId,
            AuditResults.Success,
            new { meeting.MeetingDate, meeting.MeetingType, meeting.Grade, meeting.CeremonyType, meeting.Modality, meeting.Status, meeting.StartsAtUtc, meeting.EndsAtUtc, meeting.SpaceId, meeting.SpaceReservationId }));
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch
        {
            // Si no se pudo registrar la Tenida, el templo no puede quedar reservado.
            if (meeting.SpaceReservationId is not null)
                await LodgeMeetingSpaceReservation.ReleaseAsync(spacesDb, httpContext, meeting.SpaceReservationId.Value, "meeting_not_saved", CancellationToken.None);
            throw;
        }

        return Results.Created($"/api/gestion-logial/tenidas/{meeting.Id}", ToMeetingDto(meeting));
    }

    private static async Task<IResult> CancelMeetingAsync(
        Guid meetingId,
        HttpContext httpContext,
        LodgeManagementDbContext db,
        GrandSecretariatDbContext spacesDb,
        IInstitutionalAccessService access,
        CancellationToken cancellationToken)
    {
        var meeting = await db.LodgeMeetings.SingleOrDefaultAsync(x => x.Id == meetingId, cancellationToken);
        if (meeting is null) return Results.NotFound();
        if (!access.CanManageLodgeSecretariat(httpContext.User, meeting.OrganizationId)) return Results.Forbid();
        if (meeting.Status == LodgeManagementCodes.MeetingStatus.Cancelled)
            return Results.Conflict(new { message = "La Tenida ya está cancelada." });
        if (meeting.Status != LodgeManagementCodes.MeetingStatus.Scheduled)
            return Results.Conflict(new { message = "Solo se puede cancelar una Tenida programada que aún no se realiza." });

        // Primero se libera el templo (idempotente) y luego se cancela la Tenida: si algo falla, reintentar es seguro.
        if (meeting.SpaceReservationId is not null)
            await LodgeMeetingSpaceReservation.ReleaseAsync(spacesDb, httpContext, meeting.SpaceReservationId.Value, "meeting_cancelled", cancellationToken);

        meeting.Status = LodgeManagementCodes.MeetingStatus.Cancelled;
        db.AuditEvents.Add(AuditEventFactory.Create(
            httpContext, "lodge.meeting.cancelled", nameof(LodgeMeeting), meeting.Id.ToString(), meeting.OrganizationId,
            AuditResults.Success, new { meeting.MeetingDate, meeting.Status, meeting.SpaceReservationId }));
        await db.SaveChangesAsync(cancellationToken);
        return Results.Ok(ToMeetingDto(meeting));
    }

    private static async Task<IResult> GetMeetingsAsync(
        Guid organizationId,
        DateOnly? from,
        DateOnly? to,
        HttpContext httpContext,
        LodgeManagementDbContext db,
        IInstitutionalAccessService access,
        CancellationToken cancellationToken)
    {
        if (!access.CanReadLodgeOperations(httpContext.User, organizationId)) return Results.Forbid();
        if (from is not null && to is not null && to < from)
            return Results.BadRequest(new { message = "La fecha final no puede ser anterior a la fecha inicial." });

        var query = db.LodgeMeetings.AsNoTracking().Where(x => x.OrganizationId == organizationId);
        if (from is not null) query = query.Where(x => x.MeetingDate >= from.Value);
        if (to is not null) query = query.Where(x => x.MeetingDate <= to.Value);

        var meetings = await query
            .OrderByDescending(x => x.MeetingDate)
            .ThenByDescending(x => x.CreatedAtUtc)
            .Take(250)
            .ToListAsync(cancellationToken);

        httpContext.Response.Headers.CacheControl = "private, no-store";
        return Results.Ok(new LodgeMeetingsResponse(meetings.Count, meetings.Select(ToMeetingDto).ToList()));
    }

    private static async Task<IResult> MarkMeetingHeldAsync(
        Guid meetingId,
        HttpContext httpContext,
        PmgmDbContext institutionalDb,
        LodgeManagementDbContext db,
        IInstitutionalAccessService access,
        CancellationToken cancellationToken)
    {
        var meeting = await db.LodgeMeetings.SingleOrDefaultAsync(x => x.Id == meetingId, cancellationToken);
        if (meeting is null) return Results.NotFound();
        if (!access.CanManageLodgeSecretariat(httpContext.User, meeting.OrganizationId)) return Results.Forbid();
        if (LodgeManagementCodes.MeetingStatus.IsHeld(meeting.Status))
            return Results.Conflict(new { message = "La Tenida ya se encuentra realizada." });
        if (meeting.Status == LodgeManagementCodes.MeetingStatus.Cancelled)
            return Results.Conflict(new { message = "Una Tenida cancelada no puede marcarse como realizada." });

        meeting.Status = LodgeManagementCodes.MeetingStatus.Held;
        meeting.HeldAtUtc = DateTimeOffset.UtcNow;
        meeting.ClosedAtUtc = null;
        db.AuditEvents.Add(AuditEventFactory.Create(
            httpContext,
            "lodge.meeting.held",
            nameof(LodgeMeeting),
            meeting.Id.ToString(),
            meeting.OrganizationId,
            AuditResults.Success,
            new { meeting.MeetingDate, meeting.Status, meeting.HeldAtUtc }));
        await db.SaveChangesAsync(cancellationToken);
        return Results.Ok(ToMeetingDto(meeting));
    }

    private static async Task<IResult> CloseMeetingAsync(
        Guid meetingId,
        HttpContext httpContext,
        PmgmDbContext institutionalDb,
        LodgeManagementDbContext db,
        IInstitutionalAccessService access,
        CancellationToken cancellationToken)
    {
        var meeting = await db.LodgeMeetings.SingleOrDefaultAsync(x => x.Id == meetingId, cancellationToken);
        if (meeting is null) return Results.NotFound();
        if (!access.CanManageLodgeSecretariat(httpContext.User, meeting.OrganizationId)) return Results.Forbid();

        var record = await institutionalDb.LodgeSecretariatRecords
            .AsNoTracking()
            .SingleOrDefaultAsync(
                x => x.RecordType == SecretariatOperationsCodes.RecordType.LodgeMeeting &&
                     x.SourceRecordId == meetingId &&
                     x.OrganizationId == meeting.OrganizationId,
                cancellationToken);

        var validation = LodgeMeetingClosurePolicy.Validate(
            meeting.Status,
            meeting.CeremonyType,
            record?.ExtractDocumentVersionId,
            record?.CeremonyAuthorizationDocumentId);
        if (validation is not null)
            return Results.Conflict(new { message = validation });

        meeting.Status = LodgeManagementCodes.MeetingStatus.Closed;
        meeting.ClosedAtUtc = DateTimeOffset.UtcNow;
        db.AuditEvents.Add(AuditEventFactory.Create(
            httpContext,
            "lodge.meeting.closed",
            nameof(LodgeMeeting),
            meeting.Id.ToString(),
            meeting.OrganizationId,
            AuditResults.Success,
            new
            {
                meeting.MeetingDate,
                meeting.CeremonyType,
                meeting.Status,
                meeting.ClosedAtUtc,
                record!.ExtractDocumentVersionId,
                record.CeremonyAuthorizationDocumentId
            }));
        await db.SaveChangesAsync(cancellationToken);
        return Results.Ok(ToMeetingDto(meeting));
    }

    private static async Task<IResult> RecordAttendanceAsync(
        Guid meetingId,
        LodgeAttendanceRequest request,
        HttpContext httpContext,
        PmgmDbContext institutionalDb,
        LodgeManagementDbContext db,
        IInstitutionalAccessService access,
        CancellationToken cancellationToken)
    {
        var attendanceType = string.IsNullOrWhiteSpace(request.AttendanceType)
            ? LodgeManagementCodes.AttendanceType.Member
            : request.AttendanceType.Trim().ToLowerInvariant();
        if (!LodgeManagementCodes.AttendanceStatus.IsValid(request.Status) ||
            !LodgeManagementCodes.AttendanceType.IsValid(attendanceType))
            return Results.BadRequest(new { message = "El estado de asistencia indicado no es válido." });

        var meeting = await db.LodgeMeetings.AsNoTracking().SingleOrDefaultAsync(x => x.Id == meetingId, cancellationToken);
        if (meeting is null) return Results.NotFound();
        if (!access.CanManageOrganization(httpContext.User, meeting.OrganizationId)) return Results.Forbid();
        if (!LodgeManagementCodes.MeetingStatus.IsHeld(meeting.Status))
            return Results.Conflict(new { message = "La asistencia sólo puede registrarse después de marcar la Tenida como realizada." });

        var memberBelongs = await institutionalDb.Memberships
            .AsNoTracking()
            .AnyAsync(x => x.MemberId == request.MemberId &&
                           x.OrganizationId == meeting.OrganizationId &&
                           x.EndDate == null &&
                           x.Status == MembershipCodes.MembershipStatus.Active,
                cancellationToken);
        Guid? originOrganizationId = null;
        if (attendanceType == LodgeManagementCodes.AttendanceType.Member && !memberBelongs)
            return Results.BadRequest(new { message = "El hermano no registra una pertenencia activa al Taller de la tenida." });
        if (attendanceType == LodgeManagementCodes.AttendanceType.Visitor)
        {
            var visitorMemberships = await institutionalDb.Memberships
                .AsNoTracking()
                .Where(x => x.MemberId == request.MemberId && x.OrganizationId != meeting.OrganizationId &&
                            x.Organization.Type == "workshop" && x.EndDate == null &&
                            x.Status == MembershipCodes.MembershipStatus.Active)
                .Select(x => new { x.OrganizationId })
                .ToListAsync(cancellationToken);
            originOrganizationId = request.OriginOrganizationId;
            if (originOrganizationId is null && visitorMemberships.Count == 1)
                originOrganizationId = visitorMemberships[0].OrganizationId;
            if (originOrganizationId is null || !visitorMemberships.Any(x => x.OrganizationId == originOrganizationId))
                return Results.BadRequest(new { message = "El visitante debe tener un Taller de origen vigente." });
        }

        var record = new LodgeAttendanceRecord
        {
            MeetingId = meeting.Id,
            MemberId = request.MemberId,
            OriginOrganizationId = originOrganizationId,
            AttendanceType = attendanceType,
            Status = request.Status,
            ExcuseReason = request.Status == LodgeManagementCodes.AttendanceStatus.Excused
                ? NormalizeOptional(request.ExcuseReason)
                : null
        };

        db.LodgeAttendanceRecords.Add(record);
        db.AuditEvents.Add(AuditEventFactory.Create(
            httpContext,
            "lodge.attendance.recorded",
            nameof(LodgeAttendanceRecord),
            record.Id.ToString(),
            meeting.OrganizationId,
            AuditResults.Success,
            new { meetingId = meeting.Id, record.Status, record.AttendanceType, record.OriginOrganizationId }));
        await db.SaveChangesAsync(cancellationToken);

        return Results.Created($"/api/gestion-logial/tenidas/{meetingId}/asistencia/{record.Id}", new
        {
            record.Id,
            record.MeetingId,
            record.MemberId,
            record.OriginOrganizationId,
            record.AttendanceType,
            record.Status,
            record.ExcuseReason,
            record.RecordedAtUtc
        });
    }

    private static async Task<IResult> GetCurrentAttendanceAsync(
        Guid meetingId,
        HttpContext httpContext,
        PmgmDbContext institutionalDb,
        LodgeManagementDbContext db,
        IInstitutionalAccessService access,
        CancellationToken cancellationToken)
    {
        var meeting = await db.LodgeMeetings.AsNoTracking().SingleOrDefaultAsync(x => x.Id == meetingId, cancellationToken);
        if (meeting is null) return Results.NotFound();
        if (!access.CanReadLodgeOperations(httpContext.User, meeting.OrganizationId)) return Results.Forbid();

        var rows = await db.LodgeAttendanceRecords
            .AsNoTracking()
            .Where(x => x.MeetingId == meetingId)
            .OrderByDescending(x => x.RecordedAtUtc)
            .ThenByDescending(x => x.Id)
            .ToListAsync(cancellationToken);

        var latest = rows.GroupBy(x => new { x.MemberId, x.AttendanceType }).Select(x => x.First()).ToList();
        var memberIds = latest.Select(x => x.MemberId).ToArray();
        var names = memberIds.Length == 0
            ? new Dictionary<Guid, string>()
            : await institutionalDb.Members
                .AsNoTracking()
                .Where(x => memberIds.Contains(x.Id))
                .Select(x => new
                {
                    x.Id,
                    DisplayName = (x.Person.FirstNames + " " + x.Person.LastNames).Trim()
                })
                .ToDictionaryAsync(x => x.Id, x => x.DisplayName, cancellationToken);

        var items = latest
            .Select(x => new LodgeAttendanceCurrentDto(
                x.Id,
                x.MemberId,
                names.GetValueOrDefault(x.MemberId, "Hermano no disponible"),
                x.AttendanceType,
                x.OriginOrganizationId,
                x.Status,
                x.ExcuseReason,
                x.RecordedAtUtc))
            .OrderBy(x => x.DisplayName)
            .ToList();

        httpContext.Response.Headers.CacheControl = "private, no-store";
        return Results.Ok(new LodgeAttendanceResponse(items.Count, items));
    }

    private static async Task<IResult> RecordAnonymousBallotAsync(
        Guid meetingId,
        LodgeAnonymousBallotRequest request,
        HttpContext httpContext,
        LodgeManagementDbContext db,
        IInstitutionalAccessService access,
        CancellationToken cancellationToken)
    {
        var meeting = await db.LodgeMeetings.AsNoTracking().SingleOrDefaultAsync(x => x.Id == meetingId, cancellationToken);
        if (meeting is null) return Results.NotFound();
        if (!access.CanManageOrganization(httpContext.User, meeting.OrganizationId)) return Results.Forbid();
        if (!LodgeManagementCodes.MeetingStatus.IsHeld(meeting.Status))
            return Results.Conflict(new { message = "El escrutinio sólo puede registrarse después de marcar la Tenida como realizada." });
        if (!LodgeManagementCodes.BallotType.IsValid(request.BallotType) || string.IsNullOrWhiteSpace(request.Subject))
            return Results.BadRequest(new { message = "La modalidad y el asunto de la votación son obligatorios." });
        if (request.BallotType == LodgeManagementCodes.BallotType.WhiteBlack && request.ProcedureNumber is not (1 or 2 or 3))
            return Results.BadRequest(new { message = "El balotaje B/N debe indicar primer, segundo o tercer trámite." });
        if (request.EligibleCount < 0 || request.PositiveCount < 0 || request.NegativeCount < 0)
            return Results.BadRequest(new { message = "Las cantidades del escrutinio no pueden ser negativas." });

        var attendanceHistory = await db.LodgeAttendanceRecords.AsNoTracking()
            .Where(x => x.MeetingId == meetingId)
            .OrderByDescending(x => x.RecordedAtUtc).ThenByDescending(x => x.Id)
            .ToListAsync(cancellationToken);
        var attendeeCount = attendanceHistory.GroupBy(x => x.MemberId).Select(x => x.First())
            .Count(x => x.Status == LodgeManagementCodes.AttendanceStatus.Present);
        var counted = request.PositiveCount + request.NegativeCount;
        if (request.EligibleCount > attendeeCount)
            return Results.BadRequest(new { message = "Las personas habilitadas no pueden superar a las asistentes presentes." });
        var hasDifference = counted != request.EligibleCount;
        if (hasDifference && string.IsNullOrWhiteSpace(request.RecountObservation))
            return Results.BadRequest(new { message = "La diferencia entre habilitados y votos o balotas contabilizados debe explicarse en el acta." });

        var subject = request.Subject.Trim();
        var previous = await db.LodgeAnonymousBallots
            .Where(x => x.MeetingId == meetingId && x.Subject == subject && x.ProcedureNumber == request.ProcedureNumber && x.Status == LodgeManagementCodes.BallotStatus.Closed)
            .ToListAsync(cancellationToken);
        foreach (var item in previous) item.Status = LodgeManagementCodes.BallotStatus.Superseded;
        var version = previous.Count == 0 ? 1 : previous.Max(x => x.Version) + 1;
        var ballot = new LodgeAnonymousBallot
        {
            MeetingId = meetingId, Version = version, BallotType = request.BallotType, ProcedureNumber = request.ProcedureNumber, Subject = subject,
            AttendeeCount = attendeeCount, EligibleCount = request.EligibleCount,
            PositiveCount = request.PositiveCount, NegativeCount = request.NegativeCount,
            RecountObservation = NormalizeOptional(request.RecountObservation), Status = LodgeManagementCodes.BallotStatus.Closed,
            RecordedBySubject = GetSubject(httpContext.User)
        };
        db.LodgeAnonymousBallots.Add(ballot);
        db.AuditEvents.Add(AuditEventFactory.Create(httpContext, "lodge.anonymous_ballot.recorded", nameof(LodgeAnonymousBallot), ballot.Id.ToString(), meeting.OrganizationId, AuditResults.Success,
            new { ballot.MeetingId, ballot.Version, ballot.BallotType, ballot.ProcedureNumber, ballot.Subject, ballot.AttendeeCount, ballot.EligibleCount, ballot.PositiveCount, ballot.NegativeCount, counted, hasDifference }));
        await db.SaveChangesAsync(cancellationToken);
        return Results.Created($"/api/gestion-logial/tenidas/{meetingId}/votaciones/{ballot.Id}", ToBallotDto(ballot));
    }

    private static async Task<IResult> GetAnonymousBallotsAsync(
        Guid meetingId, HttpContext httpContext, LodgeManagementDbContext db,
        IInstitutionalAccessService access, CancellationToken cancellationToken)
    {
        var meeting = await db.LodgeMeetings.AsNoTracking().SingleOrDefaultAsync(x => x.Id == meetingId, cancellationToken);
        if (meeting is null) return Results.NotFound();
        if (!access.CanManageOrganization(httpContext.User, meeting.OrganizationId)) return Results.Forbid();
        var items = await db.LodgeAnonymousBallots.AsNoTracking().Where(x => x.MeetingId == meetingId)
            .OrderByDescending(x => x.RecordedAtUtc).Take(100).ToListAsync(cancellationToken);
        httpContext.Response.Headers.CacheControl = "private, no-store";
        return Results.Ok(new LodgeAnonymousBallotsResponse(items.Count, items.Select(ToBallotDto).ToList()));
    }

    private static async Task<IResult> GenerateMinuteExtractAsync(
        Guid meetingId, HttpContext httpContext, PmgmDbContext institutionalDb, LodgeManagementDbContext db,
        IInstitutionalAccessService access, CancellationToken cancellationToken)
    {
        var meeting = await db.LodgeMeetings.AsNoTracking().SingleOrDefaultAsync(x => x.Id == meetingId, cancellationToken);
        if (meeting is null) return Results.NotFound();
        if (!access.CanReadLodgeOperations(httpContext.User, meeting.OrganizationId)) return Results.Forbid();

        var organization = await institutionalDb.Organizations.AsNoTracking()
            .Where(x => x.Id == meeting.OrganizationId).Select(x => new { x.Name, x.Number }).SingleAsync(cancellationToken);
        var attendanceHistory = await db.LodgeAttendanceRecords.AsNoTracking().Where(x => x.MeetingId == meetingId)
            .OrderByDescending(x => x.RecordedAtUtc).ThenByDescending(x => x.Id).ToListAsync(cancellationToken);
        var attendance = attendanceHistory.GroupBy(x => x.MemberId).Select(x => x.First()).ToList();
        var memberIds = attendance.Select(x => x.MemberId).ToArray();
        var names = await institutionalDb.Members.AsNoTracking().Where(x => memberIds.Contains(x.Id))
            .Select(x => new { x.Id, Name = (x.Person.FirstNames + " " + x.Person.LastNames).Trim() })
            .ToDictionaryAsync(x => x.Id, x => x.Name, cancellationToken);
        var ballots = await db.LodgeAnonymousBallots.AsNoTracking()
            .Where(x => x.MeetingId == meetingId && x.Status == LodgeManagementCodes.BallotStatus.Closed)
            .OrderBy(x => x.ProcedureNumber).ThenBy(x => x.RecordedAtUtc).ToListAsync(cancellationToken);

        var present = attendance.Where(x => x.Status == LodgeManagementCodes.AttendanceStatus.Present).ToList();
        var absent = attendance.Where(x => x.Status == LodgeManagementCodes.AttendanceStatus.Absent).ToList();
        var excused = attendance.Where(x => x.Status == LodgeManagementCodes.AttendanceStatus.Excused).ToList();
        var ballotLines = ballots.Count == 0 ? "Sin balotajes o votaciones registrados."
            : string.Join(Environment.NewLine, ballots.Select((x, index) =>
                $"{index + 1}. {BallotProcedureLabel(x)}{x.Subject}: {BallotPositiveLabel(x.BallotType)} {x.PositiveCount}; {BallotNegativeLabel(x.BallotType)} {x.NegativeCount}; habilitados {x.EligibleCount}; contabilizados {x.PositiveCount + x.NegativeCount}." +
                (string.IsNullOrWhiteSpace(x.RecountObservation) ? "" : $" Observación: {x.RecountObservation}")));
        var content = $"EXTRACTO DE ACTA{Environment.NewLine}" +
            $"Taller: {organization.Name}{(organization.Number is null ? "" : $" N.º {organization.Number}")}{Environment.NewLine}" +
            $"Fecha: {meeting.MeetingDate:dd-MM-yyyy} · Tipo: {meeting.MeetingType} · Grado: {meeting.Grade} · Modalidad: {(meeting.Modality == LodgeManagementCodes.MeetingModality.Virtual ? "Virtual" : "Presencial")}{Environment.NewLine}{Environment.NewLine}" +
            $"ASISTENCIA{Environment.NewLine}Presentes: {present.Count} · Inasistentes: {absent.Count} · Excusados: {excused.Count} · Total registrado: {attendance.Count}{Environment.NewLine}" +
            $"Presentes: {JoinNames(present, names)}{Environment.NewLine}Excusas: {JoinNames(excused, names)}{Environment.NewLine}{Environment.NewLine}" +
            $"BALOTAJE Y VOTACIONES{Environment.NewLine}{ballotLines}{Environment.NewLine}{Environment.NewLine}" +
            "Apertura: __________ · Acta anterior: __________ · Correspondencia: __________ · Decretos: __________" + Environment.NewLine +
            "Trabajo presentado: __________ · Aportes: __________ · Bien general: __________" + Environment.NewLine +
            "Tronco de beneficencia: __________ · Clausura: __________ · Cierre de cadena: __________" + Environment.NewLine +
            "Firmas: Venerable Maestro/a · Secretario/a · Orador/a";

        httpContext.Response.Headers.CacheControl = "private, no-store";
        return Results.Ok(new { meetingId, attendeeCount = present.Count, absentCount = absent.Count, excusedCount = excused.Count, ballotCount = ballots.Count, content });
    }

    private static string JoinNames(IEnumerable<LodgeAttendanceRecord> rows, IReadOnlyDictionary<Guid, string> names)
    {
        var values = rows.Select(x => names.GetValueOrDefault(x.MemberId, "Hermano no disponible")).ToArray();
        return values.Length == 0 ? "Sin registros" : string.Join(", ", values);
    }

    private static string BallotPositiveLabel(string type) => type == LodgeManagementCodes.BallotType.WhiteBlack ? "blancas" : "positivos";
    private static string BallotNegativeLabel(string type) => type == LodgeManagementCodes.BallotType.WhiteBlack ? "negras" : "negativos";
    private static string BallotProcedureLabel(LodgeAnonymousBallot ballot) => ballot.BallotType != LodgeManagementCodes.BallotType.WhiteBlack ? "" : ballot.ProcedureNumber switch { 1 => "Primer trámite · ", 2 => "Segundo trámite · ", 3 => "Tercer trámite · ", _ => "" };

    private static async Task<IResult> CreateMinuteVersionAsync(
        Guid meetingId,
        LodgeMinuteVersionRequest request,
        HttpContext httpContext,
        LodgeManagementDbContext db,
        IInstitutionalAccessService access,
        CancellationToken cancellationToken)
    {
        var meeting = await db.LodgeMeetings.AsNoTracking().SingleOrDefaultAsync(x => x.Id == meetingId, cancellationToken);
        if (meeting is null) return Results.NotFound();
        if (!access.CanManageOrganization(httpContext.User, meeting.OrganizationId)) return Results.Forbid();
        if (string.IsNullOrWhiteSpace(request.Content))
            return Results.BadRequest(new { message = "El contenido del acta es obligatorio." });

        var currentVersion = await db.LodgeMinutes
            .Where(x => x.MeetingId == meetingId)
            .Select(x => (int?)x.Version)
            .MaxAsync(cancellationToken) ?? 0;

        var minute = new LodgeMinute
        {
            MeetingId = meeting.Id,
            Version = currentVersion + 1,
            Content = request.Content.Trim(),
            Status = LodgeManagementCodes.MinuteStatus.Draft,
            CreatedBySubject = GetSubject(httpContext.User)
        };

        db.LodgeMinutes.Add(minute);
        db.AuditEvents.Add(AuditEventFactory.Create(
            httpContext,
            "lodge.minute.version_created",
            nameof(LodgeMinute),
            minute.Id.ToString(),
            meeting.OrganizationId,
            AuditResults.Success,
            new { meetingId = meeting.Id, minute.Version, minute.Status }));
        await db.SaveChangesAsync(cancellationToken);

        return Results.Created($"/api/gestion-logial/tenidas/{meetingId}/actas/{minute.Id}", ToMinuteDto(minute));
    }

    private static async Task<IResult> GetMinutesAsync(
        Guid meetingId,
        HttpContext httpContext,
        LodgeManagementDbContext db,
        IInstitutionalAccessService access,
        CancellationToken cancellationToken)
    {
        var meeting = await db.LodgeMeetings.AsNoTracking().SingleOrDefaultAsync(x => x.Id == meetingId, cancellationToken);
        if (meeting is null) return Results.NotFound();
        if (!access.CanReadLodgeOperations(httpContext.User, meeting.OrganizationId)) return Results.Forbid();

        var minutes = await db.LodgeMinutes
            .AsNoTracking()
            .Where(x => x.MeetingId == meetingId)
            .OrderByDescending(x => x.Version)
            .Take(100)
            .ToListAsync(cancellationToken);

        httpContext.Response.Headers.CacheControl = "private, no-store";
        return Results.Ok(new LodgeMinutesResponse(minutes.Count, minutes.Select(ToMinuteDto).ToList()));
    }

    private static async Task<IResult> ApproveMinuteAsync(
        Guid meetingId,
        Guid minuteId,
        HttpContext httpContext,
        LodgeManagementDbContext db,
        IInstitutionalAccessService access,
        CancellationToken cancellationToken)
    {
        var meeting = await db.LodgeMeetings.AsNoTracking().SingleOrDefaultAsync(x => x.Id == meetingId, cancellationToken);
        if (meeting is null) return Results.NotFound();
        if (!access.CanManageOrganization(httpContext.User, meeting.OrganizationId)) return Results.Forbid();

        var minute = await db.LodgeMinutes.SingleOrDefaultAsync(x => x.Id == minuteId && x.MeetingId == meetingId, cancellationToken);
        if (minute is null) return Results.NotFound(new { message = "La versión de acta indicada no existe." });
        if (minute.Status == LodgeManagementCodes.MinuteStatus.Approved)
            return Results.Conflict(new { message = "Esta versión del acta ya está aprobada." });
        if (minute.Status == LodgeManagementCodes.MinuteStatus.Superseded)
            return Results.Conflict(new { message = "Una versión reemplazada no puede aprobarse nuevamente." });

        var previousApproved = await db.LodgeMinutes
            .Where(x => x.MeetingId == meetingId && x.Status == LodgeManagementCodes.MinuteStatus.Approved)
            .ToListAsync(cancellationToken);
        foreach (var previous in previousApproved)
        {
            previous.Status = LodgeManagementCodes.MinuteStatus.Superseded;
        }

        minute.Status = LodgeManagementCodes.MinuteStatus.Approved;
        minute.ApprovedAtUtc = DateTimeOffset.UtcNow;
        minute.ApprovedBySubject = GetSubject(httpContext.User);

        db.AuditEvents.Add(AuditEventFactory.Create(
            httpContext,
            "lodge.minute.approved",
            nameof(LodgeMinute),
            minute.Id.ToString(),
            meeting.OrganizationId,
            AuditResults.Success,
            new { meetingId = meeting.Id, minute.Version, minute.Status }));
        await db.SaveChangesAsync(cancellationToken);

        return Results.Ok(ToMinuteDto(minute));
    }

    private static LodgeMeetingDto ToMeetingDto(LodgeMeeting meeting)
        => new(
            meeting.Id,
            meeting.OrganizationId,
            meeting.MeetingDate,
            meeting.MeetingType,
            meeting.Grade,
            meeting.CeremonyType,
            meeting.Modality,
            meeting.LocationReference,
            meeting.VirtualAccessReference,
            meeting.Title,
            meeting.Status,
            meeting.CreatedAtUtc,
            meeting.HeldAtUtc,
            meeting.ClosedAtUtc,
            meeting.StartsAtUtc,
            meeting.EndsAtUtc,
            meeting.SpaceId);

    private static LodgeMinuteDto ToMinuteDto(LodgeMinute minute)
        => new(minute.Id, minute.MeetingId, minute.Version, minute.Content, minute.Status, minute.CreatedAtUtc, minute.ApprovedAtUtc);

    private static LodgeAnonymousBallotDto ToBallotDto(LodgeAnonymousBallot ballot)
        => new(ballot.Id, ballot.MeetingId, ballot.Version, ballot.BallotType, ballot.ProcedureNumber, ballot.Subject, ballot.AttendeeCount,
            ballot.EligibleCount, ballot.PositiveCount, ballot.NegativeCount, ballot.RecountObservation, ballot.Status, ballot.RecordedAtUtc);

    private static string GetSubject(ClaimsPrincipal user)
        => user.FindFirstValue("sub")
            ?? user.FindFirstValue(ClaimTypes.NameIdentifier)
            ?? "institutional-user";

    private static string? NormalizeOptional(string? value)
        => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}

public sealed record CreateLodgeMeetingRequest(
    DateOnly MeetingDate,
    string MeetingType,
    string Grade,
    string? CeremonyType,
    string Modality,
    string? LocationReference,
    string? VirtualAccessReference,
    string? Title,
    string? StartTime = null,
    int? DurationMinutes = null,
    Guid? SpaceId = null);

public sealed record LodgeAttendanceRequest(
    Guid MemberId,
    string Status,
    string? ExcuseReason,
    string? AttendanceType = null,
    Guid? OriginOrganizationId = null);

public sealed record LodgeMinuteVersionRequest(string Content);
public sealed record LodgeAnonymousBallotRequest(string BallotType, int? ProcedureNumber, string Subject, int EligibleCount, int PositiveCount, int NegativeCount, string? RecountObservation);

public sealed record LodgeMemberOptionDto(Guid Id, string DisplayName);
public sealed record LodgeMemberOptionsResponse(int Total, IReadOnlyList<LodgeMemberOptionDto> Items);
public sealed record LodgeVisitorOptionDto(Guid Id, string DisplayName, Guid OriginOrganizationId, string OriginOrganizationName, string? OriginOrganizationNumber);
public sealed record LodgeVisitorOptionsResponse(int Total, IReadOnlyList<LodgeVisitorOptionDto> Items);

public sealed record LodgeMeetingDto(
    Guid Id,
    Guid OrganizationId,
    DateOnly MeetingDate,
    string MeetingType,
    string Grade,
    string? CeremonyType,
    string Modality,
    string? LocationReference,
    string? VirtualAccessReference,
    string? Title,
    string Status,
    DateTimeOffset CreatedAtUtc,
    DateTimeOffset? HeldAtUtc,
    DateTimeOffset? ClosedAtUtc,
    DateTimeOffset? StartsAtUtc = null,
    DateTimeOffset? EndsAtUtc = null,
    Guid? SpaceId = null);
public sealed record LodgeMeetingsResponse(int Total, IReadOnlyList<LodgeMeetingDto> Items);

public sealed record LodgeAttendanceCurrentDto(
    Guid RecordId,
    Guid MemberId,
    string DisplayName,
    string AttendanceType,
    Guid? OriginOrganizationId,
    string Status,
    string? ExcuseReason,
    DateTimeOffset RecordedAtUtc);
public sealed record LodgeAttendanceResponse(int Total, IReadOnlyList<LodgeAttendanceCurrentDto> Items);

public sealed record LodgeMinuteDto(
    Guid Id,
    Guid MeetingId,
    int Version,
    string Content,
    string Status,
    DateTimeOffset CreatedAtUtc,
    DateTimeOffset? ApprovedAtUtc);
public sealed record LodgeMinutesResponse(int Total, IReadOnlyList<LodgeMinuteDto> Items);
public sealed record LodgeAnonymousBallotDto(Guid Id, Guid MeetingId, int Version, string BallotType, int? ProcedureNumber, string Subject,
    int AttendeeCount, int EligibleCount, int PositiveCount, int NegativeCount, string? RecountObservation, string Status, DateTimeOffset RecordedAtUtc);
public sealed record LodgeAnonymousBallotsResponse(int Total, IReadOnlyList<LodgeAnonymousBallotDto> Items);
