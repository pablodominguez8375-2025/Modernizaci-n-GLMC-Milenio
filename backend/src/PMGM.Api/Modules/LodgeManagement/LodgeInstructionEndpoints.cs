using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using PMGM.Api.Data;
using PMGM.Api.Modules.Audit;
using PMGM.Api.Modules.Authorization;
using PMGM.Api.Modules.LodgeManagement.Entities;
using PMGM.Api.Modules.Membership;

namespace PMGM.Api.Modules.LodgeManagement;

public static class LodgeInstructionEndpoints
{
    public static IEndpointRouteBuilder MapLodgeInstructionEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var group = endpoints.MapGroup("/api/gestion-logial")
            .WithTags("Gestión Logial — Instrucción")
            .RequireAuthorization();

        group.MapPost("/talleres/{organizationId:guid}/instrucciones", CreateInstructionAsync);
        group.MapGet("/talleres/{organizationId:guid}/instrucciones", GetInstructionsAsync);
        group.MapPut("/talleres/{organizationId:guid}/instrucciones/categorias", RenameInstructionCategoryAsync);
        group.MapGet("/instrucciones/orden", GetOrderInstructionReportAsync);
        group.MapPost("/instrucciones/{instructionId:guid}/realizar", CompleteInstructionAsync);
        group.MapPost("/instrucciones/{instructionId:guid}/asistencia", RecordInstructionAttendanceAsync);
        group.MapGet("/miembros/{memberId:guid}/instrucciones", GetMemberInstructionHistoryAsync);

        return endpoints;
    }

    private static async Task<IResult> GetOrderInstructionReportAsync(
        Guid? organizationId,
        DateOnly? from,
        DateOnly? to,
        string? grade,
        HttpContext httpContext,
        PmgmDbContext institutionalDb,
        LodgeManagementDbContext db,
        IInstitutionalAccessService access,
        CancellationToken cancellationToken)
    {
        if (from is not null && to is not null && to < from)
            return Results.BadRequest(new { message = "La fecha final no puede ser anterior a la fecha inicial." });

        var normalizedGrade = string.IsNullOrWhiteSpace(grade) ? null : grade.Trim().ToLowerInvariant();
        if (normalizedGrade is not null &&
            (!LodgeManagementCodes.Grade.IsValid(normalizedGrade) || normalizedGrade == LodgeManagementCodes.Grade.All))
            return Results.BadRequest(new { message = "El grado de filtro no es válido." });

        var numericGrade = normalizedGrade is null ? null : LodgeManagementCodes.Grade.ToNumeric(normalizedGrade);
        if (!access.CanReadOrderLodgeInstructions(httpContext.User, numericGrade)) return Results.Forbid();

        var workshops = await institutionalDb.Organizations.AsNoTracking()
            .Where(x => x.Type == "workshop")
            .OrderBy(x => x.Number).ThenBy(x => x.Name)
            .Select(x => new { x.Id, x.Name, x.Number })
            .ToListAsync(cancellationToken);
        if (organizationId is not null && workshops.All(x => x.Id != organizationId.Value))
            return Results.NotFound(new { message = "El Taller indicado no existe." });

        var query = db.LodgeInstructionSessions.AsNoTracking()
            .Where(x => x.Status == LodgeManagementCodes.InstructionStatus.Held);
        if (organizationId is not null) query = query.Where(x => x.OrganizationId == organizationId.Value);
        if (normalizedGrade is not null) query = query.Where(x => x.Grade == normalizedGrade);
        if (from is not null) query = query.Where(x => x.InstructionDate >= from.Value);
        if (to is not null) query = query.Where(x => x.InstructionDate <= to.Value);

        var sessions = await query.OrderByDescending(x => x.InstructionDate)
            .ThenBy(x => x.OrganizationId)
            .Select(x => new { x.Id, x.OrganizationId, x.InstructionDate, x.Grade, x.Topic, x.Category, x.ResponsibleOffice })
            .Take(5000).ToListAsync(cancellationToken);
        var sessionIds = sessions.Select(x => x.Id).ToArray();
        var attendanceEvents = await db.LodgeInstructionAttendanceRecords.AsNoTracking()
            .Where(x => sessionIds.Contains(x.InstructionSessionId))
            .OrderByDescending(x => x.RecordedAtUtc)
            .Select(x => new { x.InstructionSessionId, x.MemberId, x.Status, x.RecordedAtUtc })
            .ToListAsync(cancellationToken);
        var latestAttendance = attendanceEvents.GroupBy(x => new { x.InstructionSessionId, x.MemberId })
            .Select(g => g.First()).ToArray();
        var attendanceBySession = latestAttendance.GroupBy(x => x.InstructionSessionId)
            .ToDictionary(g => g.Key, g => new
            {
                Present = g.Count(x => x.Status == LodgeManagementCodes.InstructionAttendanceStatus.Present),
                Excused = g.Count(x => x.Status == LodgeManagementCodes.InstructionAttendanceStatus.Excused),
                Absent = g.Count(x => x.Status == LodgeManagementCodes.InstructionAttendanceStatus.Absent)
            });
        var workshopLookup = workshops.ToDictionary(x => x.Id);
        var items = sessions.Where(x => workshopLookup.ContainsKey(x.OrganizationId)).Select(x =>
        {
            var attendance = attendanceBySession.GetValueOrDefault(x.Id);
            var workshop = workshopLookup[x.OrganizationId];
            return new OrderInstructionReportItemDto(
                x.Id, workshop.Id, workshop.Name, workshop.Number, x.InstructionDate, x.Grade,
                x.Topic, x.Category, x.ResponsibleOffice, attendance?.Present ?? 0, attendance?.Excused ?? 0, attendance?.Absent ?? 0);
        }).ToArray();
        var groupedSummary = items.GroupBy(x => new { x.OrganizationId, x.Grade })
            .ToDictionary(g => (g.Key.OrganizationId, g.Key.Grade), g => new
            {
                SessionCount = g.Count(),
                Present = g.Sum(x => x.Present),
                Excused = g.Sum(x => x.Excused),
                Absent = g.Sum(x => x.Absent)
            });
        var reportGrades = normalizedGrade is null
            ? new[] { LodgeManagementCodes.Grade.Apprentice, LodgeManagementCodes.Grade.Fellowcraft, LodgeManagementCodes.Grade.Master }
            : new[] { normalizedGrade! };
        var summary = workshops
            .Where(x => organizationId is null || x.Id == organizationId.Value)
            .SelectMany(workshop => reportGrades.Select(reportGrade =>
            {
                groupedSummary.TryGetValue((workshop.Id, reportGrade), out var counts);
                return new OrderInstructionWorkshopSummaryDto(
                    workshop.Id, workshop.Name, workshop.Number, reportGrade,
                    counts?.SessionCount ?? 0, counts?.Present ?? 0, counts?.Excused ?? 0, counts?.Absent ?? 0);
            }))
            .OrderBy(x => x.OrganizationNumber).ThenBy(x => x.OrganizationName).ThenBy(x => x.Grade).ToArray();

        httpContext.Response.Headers.CacheControl = "private, no-store";
        var workshopOptions = workshops.Select(x => new OrderInstructionWorkshopOptionDto(x.Id, x.Name, x.Number)).ToArray();
        return Results.Ok(new OrderInstructionReportResponse(items.Length, workshopOptions, summary, items));
    }

    private static async Task<IResult> CreateInstructionAsync(
        Guid organizationId,
        CreateLodgeInstructionRequest request,
        HttpContext httpContext,
        PmgmDbContext institutionalDb,
        LodgeManagementDbContext db,
        IInstitutionalAccessService access,
        CancellationToken cancellationToken)
    {
        var grade = request.Grade?.Trim().ToLowerInvariant() ?? string.Empty;
        if (!LodgeManagementCodes.Grade.IsValid(grade) || grade == LodgeManagementCodes.Grade.All)
            return Results.BadRequest(new { message = "La instrucción debe corresponder a un grado específico." });

        var numericGrade = LodgeManagementCodes.Grade.ToNumeric(grade);
        if (numericGrade is null || !access.CanManageLodgeInstruction(httpContext.User, organizationId, numericGrade.Value))
            return Results.Forbid();

        var responsibleOffice = LodgeManagementCodes.InstructionOffice.ForGrade(grade);
        if (responsibleOffice is null)
            return Results.BadRequest(new { message = "No existe un cargo responsable configurado para el grado indicado." });

        var topic = NormalizeRequired(request.Topic, 500);
        if (topic is null)
            return Results.BadRequest(new { message = "El tema de la instrucción es obligatorio y no puede exceder 500 caracteres." });

        var organizationExists = await institutionalDb.Organizations
            .AsNoTracking()
            .AnyAsync(x => x.Id == organizationId && x.Type == "workshop", cancellationToken);
        if (!organizationExists) return Results.NotFound(new { message = "El Taller indicado no existe." });

        var category = LodgeInstructionCategories.Resolve(request.Category, await UsedCategoriesAsync(db, organizationId, cancellationToken));
        if (category is null)
            return Results.BadRequest(new { message = $"La categoría de la instrucción es obligatoria y no puede exceder {LodgeInstructionCategories.MaxLength} caracteres." });

        if (request.InstructorMemberId is not null)
        {
            var instructorBelongs = await institutionalDb.Memberships
                .AsNoTracking()
                .AnyAsync(x => x.MemberId == request.InstructorMemberId.Value &&
                               x.OrganizationId == organizationId &&
                               x.EndDate == null &&
                               x.Status == MembershipCodes.MembershipStatus.Active,
                    cancellationToken);
            if (!instructorBelongs)
                return Results.BadRequest(new { message = "El instructor indicado no registra pertenencia activa al Taller." });
        }

        var instruction = new LodgeInstructionSession
        {
            OrganizationId = organizationId,
            InstructionDate = request.InstructionDate,
            Grade = grade,
            Topic = topic,
            Category = category,
            ResponsibleOffice = responsibleOffice,
            InstructorMemberId = request.InstructorMemberId,
            Status = LodgeManagementCodes.InstructionStatus.Scheduled,
            CreatedBySubject = GetSubject(httpContext.User)
        };

        db.LodgeInstructionSessions.Add(instruction);
        db.AuditEvents.Add(AuditEventFactory.Create(
            httpContext,
            "lodge.instruction.created",
            nameof(LodgeInstructionSession),
            instruction.Id.ToString(),
            organizationId,
            AuditResults.Success,
            new
            {
                instruction.InstructionDate,
                instruction.Grade,
                instruction.Category,
                instruction.ResponsibleOffice,
                instruction.Status,
                HasInstructor = instruction.InstructorMemberId is not null
            }));
        await db.SaveChangesAsync(cancellationToken);

        httpContext.Response.Headers.CacheControl = "private, no-store";
        return Results.Created(
            $"/api/gestion-logial/instrucciones/{instruction.Id}",
            ToInstructionDto(instruction));
    }

    /// <summary>Corrige el nombre de una categoría creada por el Taller en todas sus instrucciones. Si el nombre nuevo ya existe, quedan unidas.</summary>
    private static async Task<IResult> RenameInstructionCategoryAsync(
        Guid organizationId,
        RenameInstructionCategoryRequest request,
        HttpContext httpContext,
        LodgeManagementDbContext db,
        IInstitutionalAccessService access,
        CancellationToken cancellationToken)
    {
        // La lista es una sola para el Taller: la corrige cualquiera de los tres cargos que registran instrucciones.
        if (!Enumerable.Range(1, 3).Any(degree => access.CanManageLodgeInstruction(httpContext.User, organizationId, degree))) return Results.Forbid();

        var current = request.Name?.Trim() ?? string.Empty;
        if (LodgeInstructionCategories.IsBase(current))
            return Results.Conflict(new { message = "Las categorías base de nuestra Orden no se modifican." });
        var used = await UsedCategoriesAsync(db, organizationId, cancellationToken);
        if (!used.Contains(current)) return Results.NotFound(new { message = "La categoría indicada no existe en el Taller." });
        var newName = LodgeInstructionCategories.Resolve(request.NewName, used.Where(x => x != current));
        if (newName is null)
            return Results.BadRequest(new { message = $"El nombre nuevo es obligatorio y no puede exceder {LodgeInstructionCategories.MaxLength} caracteres." });
        if (newName == current) return Results.BadRequest(new { message = "El nombre nuevo es igual al actual." });

        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        var updated = await db.LodgeInstructionSessions
            .Where(x => x.OrganizationId == organizationId && x.Category == current)
            .ExecuteUpdateAsync(s => s.SetProperty(x => x.Category, newName), cancellationToken);
        db.AuditEvents.Add(AuditEventFactory.Create(
            httpContext, "lodge.instruction.category_renamed", nameof(LodgeInstructionSession), organizationId.ToString(),
            organizationId, AuditResults.Success, new { Previous = current, Current = newName, Updated = updated }));
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return Results.Ok(new { category = newName, updated });
    }

    private static async Task<IResult> CompleteInstructionAsync(
        Guid instructionId,
        HttpContext httpContext,
        LodgeManagementDbContext db,
        IInstitutionalAccessService access,
        CancellationToken cancellationToken)
    {
        var instruction = await db.LodgeInstructionSessions.SingleOrDefaultAsync(x => x.Id == instructionId, cancellationToken);
        if (instruction is null) return Results.NotFound();
        var numericGrade = LodgeManagementCodes.Grade.ToNumeric(instruction.Grade);
        if (numericGrade is null || !access.CanManageLodgeInstruction(httpContext.User, instruction.OrganizationId, numericGrade.Value)) return Results.Forbid();
        if (instruction.Status == LodgeManagementCodes.InstructionStatus.Cancelled)
            return Results.Conflict(new { message = "Una instrucción cancelada no puede marcarse como realizada." });
        if (instruction.Status == LodgeManagementCodes.InstructionStatus.Held)
            return Results.Conflict(new { message = "La instrucción ya fue marcada como realizada." });

        instruction.Status = LodgeManagementCodes.InstructionStatus.Held;
        db.AuditEvents.Add(AuditEventFactory.Create(
            httpContext, "lodge.instruction.completed", nameof(LodgeInstructionSession), instruction.Id.ToString(),
            instruction.OrganizationId, AuditResults.Success,
            new { instruction.InstructionDate, instruction.Grade, instruction.ResponsibleOffice, instruction.Status }));
        await db.SaveChangesAsync(cancellationToken);
        return Results.Ok(ToInstructionDto(instruction));
    }

    private static async Task<IResult> GetInstructionsAsync(
        Guid organizationId,
        DateOnly? from,
        DateOnly? to,
        string? grade,
        HttpContext httpContext,
        LodgeManagementDbContext db,
        IInstitutionalAccessService access,
        CancellationToken cancellationToken)
    {
        if (from is not null && to is not null && to < from)
            return Results.BadRequest(new { message = "La fecha final no puede ser anterior a la fecha inicial." });

        var normalizedGrade = string.IsNullOrWhiteSpace(grade) ? null : grade.Trim().ToLowerInvariant();
        if (normalizedGrade is not null &&
            (!LodgeManagementCodes.Grade.IsValid(normalizedGrade) || normalizedGrade == LodgeManagementCodes.Grade.All))
        {
            return Results.BadRequest(new { message = "El grado de filtro no es válido." });
        }

        // El historial de instrucción lo ve quien consulta la Gestión Logial del Taller (Venerable, Orador, Vigilantes, Ex Venerable, Gran Orador).
        var canManageAll = access.CanManageOrganization(httpContext.User, organizationId) || access.CanReadLodgeOperations(httpContext.User, organizationId);
        var allowedGrades = new[]
            {
                (Degree: 1, Grade: LodgeManagementCodes.Grade.Apprentice),
                (Degree: 2, Grade: LodgeManagementCodes.Grade.Fellowcraft),
                (Degree: 3, Grade: LodgeManagementCodes.Grade.Master)
            }
            .Where(x => access.CanManageLodgeInstruction(httpContext.User, organizationId, x.Degree))
            .Select(x => x.Grade)
            .ToArray();
        if (!canManageAll && allowedGrades.Length == 0) return Results.Forbid();
        if (!canManageAll && normalizedGrade is not null && !allowedGrades.Contains(normalizedGrade)) return Results.Forbid();

        var query = db.LodgeInstructionSessions
            .AsNoTracking()
            .Where(x => x.OrganizationId == organizationId);

        if (!canManageAll) query = query.Where(x => allowedGrades.Contains(x.Grade));

        if (from is not null) query = query.Where(x => x.InstructionDate >= from.Value);
        if (to is not null) query = query.Where(x => x.InstructionDate <= to.Value);
        if (normalizedGrade is not null) query = query.Where(x => x.Grade == normalizedGrade);

        var items = await query
            .OrderByDescending(x => x.InstructionDate)
            .ThenByDescending(x => x.CreatedAtUtc)
            .Take(250)
            .Select(x => new LodgeInstructionDto(
                x.Id,
                x.OrganizationId,
                x.InstructionDate,
                x.Grade,
                x.Topic,
                x.Category,
                x.ResponsibleOffice,
                x.InstructorMemberId,
                x.Status))
            .ToListAsync(cancellationToken);

        httpContext.Response.Headers.CacheControl = "private, no-store";
        return Results.Ok(new LodgeInstructionsResponse(items.Count, items, LodgeInstructionCategories.List(await UsedCategoriesAsync(db, organizationId, cancellationToken))));
    }

    private static async Task<IResult> RecordInstructionAttendanceAsync(
        Guid instructionId,
        LodgeInstructionAttendanceBatchRequest request,
        HttpContext httpContext,
        PmgmDbContext institutionalDb,
        LodgeManagementDbContext db,
        IInstitutionalAccessService access,
        CancellationToken cancellationToken)
    {
        if (request.Items is null || request.Items.Count == 0)
            return Results.BadRequest(new { message = "Debe informar al menos un hermano para registrar asistencia." });
        if (request.Items.Count > 500)
            return Results.BadRequest(new { message = "No se pueden registrar más de 500 asistencias en una sola operación." });

        var instruction = await db.LodgeInstructionSessions
            .AsNoTracking()
            .SingleOrDefaultAsync(x => x.Id == instructionId, cancellationToken);
        if (instruction is null) return Results.NotFound();
        var numericGrade = LodgeManagementCodes.Grade.ToNumeric(instruction.Grade);
        if (numericGrade is null || !access.CanManageLodgeInstruction(httpContext.User, instruction.OrganizationId, numericGrade.Value)) return Results.Forbid();
        if (instruction.Status == LodgeManagementCodes.InstructionStatus.Cancelled)
            return Results.Conflict(new { message = "No se puede registrar asistencia en una instrucción cancelada." });
        if (instruction.Status != LodgeManagementCodes.InstructionStatus.Held)
            return Results.Conflict(new { message = "La asistencia sólo puede registrarse después de marcar la instrucción como realizada." });

        if (request.Items.Any(x => !LodgeManagementCodes.InstructionAttendanceStatus.IsValid(x.Status)))
            return Results.BadRequest(new { message = "Existe un estado de asistencia no válido." });

        var duplicateMember = request.Items
            .GroupBy(x => x.MemberId)
            .FirstOrDefault(x => x.Count() > 1);
        if (duplicateMember is not null)
            return Results.BadRequest(new { message = "Un hermano no puede repetirse dentro del mismo registro de asistencia." });

        var memberIds = request.Items.Select(x => x.MemberId).ToArray();
        var activeMemberIds = await institutionalDb.Memberships
            .AsNoTracking()
            .Where(x => memberIds.Contains(x.MemberId) &&
                        x.OrganizationId == instruction.OrganizationId &&
                        x.EndDate == null &&
                        x.Status == MembershipCodes.MembershipStatus.Active)
            .Select(x => x.MemberId)
            .Distinct()
            .ToListAsync(cancellationToken);

        if (activeMemberIds.Count != memberIds.Length)
            return Results.BadRequest(new { message = "Todos los hermanos informados deben tener pertenencia activa al Taller." });

        var degreeEvents = await institutionalDb.DegreeEvents
            .AsNoTracking()
            .Where(x => memberIds.Contains(x.MemberId) && x.EffectiveDate <= instruction.InstructionDate)
            .OrderByDescending(x => x.EffectiveDate)
            .ThenByDescending(x => x.RecordedAtUtc)
            .Select(x => new { x.MemberId, x.Degree, x.EffectiveDate, x.RecordedAtUtc })
            .ToListAsync(cancellationToken);

        var effectiveDegrees = degreeEvents
            .GroupBy(x => x.MemberId)
            .ToDictionary(
                group => group.Key,
                group => group
                    .Select(x => InstitutionalDegree.TryParse(x.Degree, out var parsed) ? parsed : (int?)null)
                    .FirstOrDefault(x => x is not null));

        var anyEventMemberIds = await institutionalDb.DegreeEvents.AsNoTracking()
            .Where(x => memberIds.Contains(x.MemberId)).Select(x => x.MemberId).Distinct().ToListAsync(cancellationToken);
        foreach (var loaded in await PMGM.Api.Modules.Membership.LoadedDegreeFallback.LoadAsync(
                     institutionalDb, memberIds.Except(anyEventMemberIds), cancellationToken))
            effectiveDegrees[loaded.Key] = InstitutionalDegree.TryParse(loaded.Value, out var loadedParsed) ? loadedParsed : (int?)null;

        var expectedDegree = LodgeManagementCodes.Grade.ToNumeric(instruction.Grade);
        if (expectedDegree is null)
            return Results.Conflict(new { message = "La instrucción no tiene un grado institucional válido." });

        foreach (var memberId in memberIds)
        {
            if (!effectiveDegrees.TryGetValue(memberId, out var memberDegree) || memberDegree is null)
                return Results.BadRequest(new { message = "No fue posible determinar el grado institucional vigente de uno de los hermanos." });

            var matches = expectedDegree.Value == 3
                ? memberDegree.Value >= 3
                : memberDegree.Value == expectedDegree.Value;
            if (!matches)
                return Results.BadRequest(new { message = "Uno de los hermanos no corresponde al grado de la instrucción." });
        }

        var recordedBy = GetSubject(httpContext.User);
        foreach (var item in request.Items)
        {
            db.LodgeInstructionAttendanceRecords.Add(new LodgeInstructionAttendanceRecord
            {
                InstructionSessionId = instruction.Id,
                MemberId = item.MemberId,
                Status = item.Status,
                RecordedBySubject = recordedBy
            });
        }

        db.AuditEvents.Add(AuditEventFactory.Create(
            httpContext,
            "lodge.instruction.attendance_recorded",
            nameof(LodgeInstructionAttendanceRecord),
            instruction.Id.ToString(),
            instruction.OrganizationId,
            AuditResults.Success,
            new
            {
                InstructionSessionId = instruction.Id,
                Count = request.Items.Count,
                Present = request.Items.Count(x => x.Status == LodgeManagementCodes.InstructionAttendanceStatus.Present),
                Excused = request.Items.Count(x => x.Status == LodgeManagementCodes.InstructionAttendanceStatus.Excused),
                Absent = request.Items.Count(x => x.Status == LodgeManagementCodes.InstructionAttendanceStatus.Absent)
            }));
        await db.SaveChangesAsync(cancellationToken);

        httpContext.Response.Headers.CacheControl = "private, no-store";
        return Results.Ok(new
        {
            instructionId = instruction.Id,
            recorded = request.Items.Count
        });
    }

    private static async Task<IResult> GetMemberInstructionHistoryAsync(
        Guid memberId,
        HttpContext httpContext,
        PmgmDbContext institutionalDb,
        LodgeManagementDbContext db,
        IInstitutionalAccessService access,
        IInstitutionalMemberContextResolver memberContextResolver,
        CancellationToken cancellationToken)
    {
        var actor = await memberContextResolver.ResolveAsync(httpContext.User, cancellationToken);
        var self = actor?.MemberId == memberId;

        if (!self)
        {
            var organizationIds = await institutionalDb.Memberships
                .AsNoTracking()
                .Where(x => x.MemberId == memberId)
                .Select(x => x.OrganizationId)
                .Distinct()
                .ToListAsync(cancellationToken);

            if (!organizationIds.Any(x => access.CanManageOrganization(httpContext.User, x)))
                return Results.Forbid();
        }

        var memberExists = await institutionalDb.Members
            .AsNoTracking()
            .AnyAsync(x => x.Id == memberId, cancellationToken);
        if (!memberExists) return Results.NotFound();

        var attendanceEvents = await db.LodgeInstructionAttendanceRecords
            .AsNoTracking()
            .Where(x => x.MemberId == memberId)
            .OrderByDescending(x => x.RecordedAtUtc)
            .Take(2000)
            .Select(x => new
            {
                x.InstructionSessionId,
                x.Status,
                x.RecordedAtUtc
            })
            .ToListAsync(cancellationToken);

        var currentAttendance = attendanceEvents
            .GroupBy(x => x.InstructionSessionId)
            .Select(group => group.OrderByDescending(x => x.RecordedAtUtc).First())
            .ToDictionary(x => x.InstructionSessionId);

        if (currentAttendance.Count == 0)
        {
            httpContext.Response.Headers.CacheControl = "private, no-store";
            return Results.Ok(new MemberInstructionHistoryResponse(memberId, 0, Array.Empty<MemberInstructionHistoryItemDto>()));
        }

        var instructionIds = currentAttendance.Keys.ToArray();
        var sessions = await db.LodgeInstructionSessions
            .AsNoTracking()
            .Where(x => instructionIds.Contains(x.Id))
            .OrderByDescending(x => x.InstructionDate)
            .ThenByDescending(x => x.CreatedAtUtc)
            .ToListAsync(cancellationToken);

        var items = sessions
            .Select(session =>
            {
                var attendance = currentAttendance[session.Id];
                return new MemberInstructionHistoryItemDto(
                    session.Id,
                    session.InstructionDate,
                    session.Grade,
                    session.Topic,
                    session.Category,
                    attendance.Status == LodgeManagementCodes.InstructionAttendanceStatus.Present,
                    attendance.Status);
            })
            .ToArray();

        httpContext.Response.Headers.CacheControl = "private, no-store";
        return Results.Ok(new MemberInstructionHistoryResponse(memberId, items.Length, items));
    }

    private static LodgeInstructionDto ToInstructionDto(LodgeInstructionSession value)
        => new(
            value.Id,
            value.OrganizationId,
            value.InstructionDate,
            value.Grade,
            value.Topic,
            value.Category,
            value.ResponsibleOffice,
            value.InstructorMemberId,
            value.Status);

    private static Task<List<string?>> UsedCategoriesAsync(LodgeManagementDbContext db, Guid organizationId, CancellationToken cancellationToken)
        => db.LodgeInstructionSessions.AsNoTracking()
            .Where(x => x.OrganizationId == organizationId && x.Category != null)
            .Select(x => x.Category).Distinct().ToListAsync(cancellationToken);

    private static string? NormalizeRequired(string? value, int maxLength)
    {
        var normalized = value?.Trim();
        return string.IsNullOrWhiteSpace(normalized) || normalized.Length > maxLength ? null : normalized;
    }

    private static string GetSubject(ClaimsPrincipal user)
        => user.FindFirstValue("sub")
           ?? user.FindFirstValue(ClaimTypes.NameIdentifier)
           ?? user.Identity?.Name
           ?? "authenticated-user";
}

public sealed record CreateLodgeInstructionRequest(
    DateOnly InstructionDate,
    string? Grade,
    string? Topic,
    string? Category,
    Guid? InstructorMemberId);

public sealed record RenameInstructionCategoryRequest(string? Name, string? NewName);

public sealed record LodgeInstructionAttendanceItemRequest(Guid MemberId, string Status);

public sealed record LodgeInstructionAttendanceBatchRequest(
    IReadOnlyCollection<LodgeInstructionAttendanceItemRequest> Items);

public sealed record LodgeInstructionDto(
    Guid Id,
    Guid OrganizationId,
    DateOnly InstructionDate,
    string Grade,
    string Topic,
    string? Category,
    string ResponsibleOffice,
    Guid? InstructorMemberId,
    string Status);

public sealed record LodgeInstructionsResponse(int Total, IReadOnlyCollection<LodgeInstructionDto> Items, IReadOnlyCollection<string> Categories);

public sealed record OrderInstructionReportItemDto(
    Guid InstructionId, Guid OrganizationId, string OrganizationName, string? OrganizationNumber,
    DateOnly InstructionDate, string Grade, string Topic, string? Category, string ResponsibleOffice, int Present, int Excused, int Absent);

public sealed record OrderInstructionWorkshopSummaryDto(
    Guid OrganizationId, string OrganizationName, string? OrganizationNumber, string Grade,
    int SessionCount, int Present, int Excused, int Absent);

public sealed record OrderInstructionReportResponse(
    int Total, IReadOnlyCollection<OrderInstructionWorkshopOptionDto> Workshops,
    IReadOnlyCollection<OrderInstructionWorkshopSummaryDto> Summary,
    IReadOnlyCollection<OrderInstructionReportItemDto> Items);

public sealed record OrderInstructionWorkshopOptionDto(Guid OrganizationId, string OrganizationName, string? OrganizationNumber);

public sealed record MemberInstructionHistoryItemDto(
    Guid InstructionId,
    DateOnly InstructionDate,
    string Grade,
    string Topic,
    string? Category,
    bool Attended,
    string Status);

public sealed record MemberInstructionHistoryResponse(
    Guid MemberId,
    int Total,
    IReadOnlyCollection<MemberInstructionHistoryItemDto> Items);
