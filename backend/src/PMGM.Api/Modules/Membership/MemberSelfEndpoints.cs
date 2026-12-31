using Microsoft.EntityFrameworkCore;
using PMGM.Api.Data;
using PMGM.Api.Modules.Audit;
using PMGM.Api.Modules.Authorization;
using PMGM.Api.Modules.LodgeManagement;
using PMGM.Api.Modules.Treasury.Entities;

namespace PMGM.Api.Modules.Membership;

public static class MemberSelfEndpoints
{
    public static IEndpointRouteBuilder MapMemberSelfEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var group = endpoints.MapGroup("/api/member-self")
            .WithTags("Member Self Service")
            .RequireAuthorization();

        endpoints.MapMemberOwnHistoryEndpoints();
        group.MapGet("/profile", GetSelfProfileAsync);
        group.MapPut("/contact", UpdateSelfContactAsync);
        group.MapGet("/rut/accesos", GetRutAccessAsync);
        group.MapMemberDataExportEndpoints();
        return endpoints;
    }

    /// <summary>
    /// Explica por qué no se pudo resolver la ficha (sin exponer datos personales): sin vínculo, vínculo con otro emisor de identidad,
    /// o Hermano vinculado pero sin grado registrado (el contexto institucional exige un grado vigente).
    /// </summary>
    private static async Task<string> UnlinkedReasonAsync(System.Security.Claims.ClaimsPrincipal user, PmgmDbContext db, CancellationToken ct)
    {
        const string generic = "La identidad autenticada no está vinculada a un Hermano institucional activo.";
        var subject = user.FindFirst("sub")?.Value ?? user.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value;
        if (string.IsNullOrWhiteSpace(subject)) return generic;
        try
        {
            var memberId = await db.Database.SqlQuery<Guid>(
                $"SELECT \"MemberId\" AS \"Value\" FROM core.member_identity_links WHERE \"Subject\" = {subject} AND \"RevokedAtUtc\" IS NULL LIMIT 1").FirstOrDefaultAsync(ct);
            if (memberId == Guid.Empty) return generic + " (motivo: la cuenta no tiene ficha de Hermano asociada)";
            var hasDegree = await db.Database.SqlQuery<int>(
                $"SELECT 1 AS \"Value\" FROM core.degree_events WHERE \"MemberId\" = {memberId} LIMIT 1").AnyAsync(ct);
            return hasDegree
                ? generic + " (motivo: el vínculo existe con otro emisor de identidad; avise a soporte)"
                : "Su cuenta está vinculada, pero su ficha todavía no tiene un grado registrado. Pida a Régimen Interior que lo registre.";
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            return generic;
        }
    }

    /// <summary>
    /// Transparencia (Sponsor, 29-12-2026): el propio Hermano ve quién abrió su RUT completo con «Ver completo», cuándo y por qué motivo.
    /// Sale de la auditoría que se guarda antes de mostrar el RUT; nunca incluye el RUT.
    /// </summary>
    private static async Task<IResult> GetRutAccessAsync(
        HttpContext httpContext,
        PmgmDbContext db,
        IInstitutionalMemberContextResolver resolver,
        CancellationToken cancellationToken)
    {
        httpContext.Response.Headers.CacheControl = "no-store, private";
        var context = await resolver.ResolveAsync(httpContext.User, cancellationToken);
        if (context is null) return Results.NotFound(new { message = await UnlinkedReasonAsync(httpContext.User, db, cancellationToken) });
        var memberId = context.MemberId.ToString();
        var rows = await db.AuditEvents.AsNoTracking()
            .Where(x => x.Action == "member.rut.revealed" && x.EntityId == memberId)
            .OrderByDescending(x => x.OccurredAtUtc).Take(200)
            .Select(x => new { x.OccurredAtUtc, x.ActorDisplayName, x.MetadataJson })
            .ToListAsync(cancellationToken);
        var items = rows.Select(x => new { occurredAtUtc = x.OccurredAtUtc, actor = x.ActorDisplayName ?? "Usuario de la plataforma", reason = ReasonOf(x.MetadataJson) });
        return Results.Ok(new { items });
    }

    private static string? ReasonOf(string? metadataJson)
    {
        if (string.IsNullOrWhiteSpace(metadataJson)) return null;
        try
        {
            using var document = System.Text.Json.JsonDocument.Parse(metadataJson);
            return document.RootElement.TryGetProperty("reason", out var reason) ? reason.GetString()
                : document.RootElement.TryGetProperty("Reason", out var upper) ? upper.GetString() : null;
        }
        catch (System.Text.Json.JsonException) { return null; }
    }

    private static async Task<IResult> GetSelfProfileAsync(
        HttpContext httpContext,
        PmgmDbContext db,
        LodgeManagementDbContext lodgeDb,
        IInstitutionalMemberContextResolver resolver,
        CancellationToken cancellationToken)
    {
        var context = await resolver.ResolveAsync(httpContext.User, cancellationToken);
        if (context is null)
        {
            return Results.NotFound(new { message = await UnlinkedReasonAsync(httpContext.User, db, cancellationToken) });
        }

        var member = await db.Members
            .AsNoTracking()
            .Where(x => x.Id == context.MemberId)
            .Select(x => new
            {
                x.Id,
                x.PersonId,
                x.CurrentDegree,
                x.InstitutionalNumber,
                x.Person.Rut,
                x.Person.FirstNames,
                x.Person.LastNames,
                x.Person.Email,
                x.Person.Phone,
                x.Person.Address,
                x.Person.BirthDate,
                x.Person.Profession
            })
            .SingleOrDefaultAsync(cancellationToken);

        if (member is null)
        {
            return Results.NotFound();
        }

        var currentMembership = await db.Memberships
            .AsNoTracking()
            .Where(x => x.MemberId == context.MemberId &&
                        x.Status == MembershipCodes.MembershipStatus.Active &&
                        x.EndDate == null)
            .OrderByDescending(x => x.StartDate)
            .ThenByDescending(x => x.CreatedAtUtc)
            .Select(x => new
            {
                x.OrganizationId,
                Organization = x.Organization.Name,
                OrganizationNumber = x.Organization.Number,
                OrganizationType = x.Organization.Type,
                x.MembershipType,
                x.StartDate,
                x.Status
            })
            .FirstOrDefaultAsync(cancellationToken);

        var degreeEvents = await db.DegreeEvents
            .AsNoTracking()
            .Where(x => x.MemberId == context.MemberId)
            .OrderBy(x => x.EffectiveDate)
            .ThenBy(x => x.RecordedAtUtc)
            .Select(x => new
            {
                x.Degree,
                x.EventType,
                x.EffectiveDate,
                x.OrganizationId,
                Organization = x.Organization.Name
            })
            .ToListAsync(cancellationToken);

        var latestStatus = await db.InstitutionalStatusEvents
            .AsNoTracking()
            .Where(x => x.MemberId == context.MemberId)
            .OrderByDescending(x => x.EffectiveDate)
            .ThenByDescending(x => x.RecordedAtUtc)
            .Select(x => new { x.EventType, x.EffectiveDate })
            .FirstOrDefaultAsync(cancellationToken);

        var initiation = degreeEvents.FirstOrDefault(x => x.EventType == MembershipCodes.DegreeEvent.Initiation)?.EffectiveDate;
        var wageIncrease = degreeEvents.FirstOrDefault(x => x.EventType == MembershipCodes.DegreeEvent.WageIncrease)?.EffectiveDate;
        var exaltation = degreeEvents.FirstOrDefault(x => x.EventType == MembershipCodes.DegreeEvent.Exaltation)?.EffectiveDate;
        var latestDegreeEvent = degreeEvents.LastOrDefault();
        // La carga inicial deja el grado en la ficha sin eventos: sin eventos, se muestra el grado cargado.
        object? latestDegree = latestDegreeEvent is not null ? latestDegreeEvent
            : member.CurrentDegree is null ? null : new { Degree = member.CurrentDegree };

        var financial = await db.FinancialRegularitySnapshots
            .AsNoTracking()
            .Where(x => x.MemberId == context.MemberId)
            .OrderByDescending(x => x.AsOfDate)
            .ThenByDescending(x => x.RecordedAtUtc)
            .Select(x => new { x.Status, x.AsOfDate, x.Scope })
            .FirstOrDefaultAsync(cancellationToken);

        object? hospitalaria = null;
        if (currentMembership is not null)
        {
            hospitalaria = await db.HospitalariaRegularitySnapshots
                .AsNoTracking()
                .Where(x => x.OrganizationId == currentMembership.OrganizationId)
                .OrderByDescending(x => x.AsOfDate)
                .ThenByDescending(x => x.RecordedAtUtc)
                .Select(x => new { x.Status, x.AsOfDate })
                .FirstOrDefaultAsync(cancellationToken);
        }

        var treasuryCharges = await db.LodgeMemberCharges
            .AsNoTracking()
            .Include(x => x.Organization)
            .Include(x => x.Payments)
            .Include(x => x.Allocations).ThenInclude(x => x.Receipt)
            .Where(x => x.MemberId == context.MemberId)
            .OrderByDescending(x => x.PeriodYear)
            .ThenByDescending(x => x.PeriodMonth)
            .ToListAsync(cancellationToken);
        var treasuryAsOf = DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(DateTimeOffset.UtcNow,
            TimeZoneInfo.FindSystemTimeZoneById("America/Santiago")).DateTime);
        var currentTreasuryPeriod = treasuryAsOf.Year * 100 + treasuryAsOf.Month;
        var treasuryCurrencies = treasuryCharges.GroupBy(x => x.Currency).Select(group => new
        {
            currency = group.Key,
            totalCharged = group.Sum(x => x.MemberAmount),
            totalPaid = group.Sum(TreasuryPaid),
            balance = group.Sum(x => x.MemberAmount - TreasuryPaid(x)),
            overdueBalance = group.Where(x => x.PeriodYear * 100 + x.PeriodMonth < currentTreasuryPeriod)
                .Sum(x => Math.Max(0m, x.MemberAmount - TreasuryPaid(x))),
            currentPeriodBalance = group.Where(x => x.PeriodYear * 100 + x.PeriodMonth == currentTreasuryPeriod)
                .Sum(x => Math.Max(0m, x.MemberAmount - TreasuryPaid(x))),
            futurePeriodBalance = group.Where(x => x.PeriodYear * 100 + x.PeriodMonth > currentTreasuryPeriod)
                .Sum(x => Math.Max(0m, x.MemberAmount - TreasuryPaid(x))),
            futurePaidAmount = group.Where(x => x.PeriodYear * 100 + x.PeriodMonth > currentTreasuryPeriod)
                .Sum(x => TreasuryPaid(x))
        }).ToList();
        var singleCurrency = treasuryCurrencies.Count == 1 ? treasuryCurrencies[0] : null;
        var memberReceipts = await db.LodgeMemberReceipts.AsNoTracking().Include(x => x.Adjustments).Include(x => x.Allocations)
            .Where(x => x.MemberId == context.MemberId).OrderByDescending(x => x.PaymentDate).ThenByDescending(x => x.RecordedAtUtc)
            .ToListAsync(cancellationToken);
        var unappliedCredits = memberReceipts.Select(x => new { x.Currency, x.Id, x.ReceiptNumber, x.PaymentDate,
            amount = x.Amount + x.Adjustments.Sum(a => a.CashAmount) - x.Allocations.Sum(a => a.Amount), x.Reference })
            .Where(x => x.amount > 0).ToList();

        var treasuryAccount = new
        {
            currency = singleCurrency?.currency,
            currencies = treasuryCurrencies,
            totalCharged = singleCurrency?.totalCharged,
            totalPaid = singleCurrency?.totalPaid,
            balance = singleCurrency?.balance,
            overdueBalance = singleCurrency?.overdueBalance,
            currentPeriodBalance = singleCurrency?.currentPeriodBalance,
            futurePeriodBalance = singleCurrency?.futurePeriodBalance,
            futurePaidAmount = singleCurrency?.futurePaidAmount,
            unappliedCredits = unappliedCredits,
            items = treasuryCharges.Select(x => new
            {
                chargeId = x.Id,
                x.OrganizationId,
                organization = x.Organization.Name,
                x.Currency,
                x.PeriodYear,
                x.PeriodMonth,
                chargedAmount = x.MemberAmount,
                paidAmount = TreasuryPaid(x),
                balance = x.MemberAmount - TreasuryPaid(x),
                periodStatus = x.MemberAmount <= TreasuryPaid(x)
                    ? x.PeriodYear * 100 + x.PeriodMonth > currentTreasuryPeriod ? "advance_paid" : "paid"
                    : x.PeriodYear * 100 + x.PeriodMonth < currentTreasuryPeriod ? "overdue"
                    : x.PeriodYear * 100 + x.PeriodMonth > currentTreasuryPeriod
                        ? x.Payments.Any() || x.Allocations.Any() ? "advance_partial" : "future_due"
                        : x.Payments.Any() || x.Allocations.Any() ? "partial" : "due",
                x.Status,
                payments = x.Payments.Select(payment => new { id = payment.Id, currency = payment.Currency, payment.ReceiptNumber,
                        amount = payment.Amount, payment.PaymentMethod, payment.PaymentDate, payment.Reference })
                    .Concat(x.Allocations.Select(a => new { id = a.ReceiptId, currency = a.Receipt.Currency,
                        a.Receipt.ReceiptNumber, amount = a.Amount, a.Receipt.PaymentMethod, a.Receipt.PaymentDate, a.Receipt.Reference }))
                    .OrderByDescending(payment => payment.PaymentDate).ToList()
            })
        };

        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var attendanceFrom = today.AddMonths(-12);
        var attendanceRows = await lodgeDb.LodgeAttendanceRecords
            .AsNoTracking()
            .Where(x => x.MemberId == context.MemberId &&
                        x.Meeting.MeetingDate >= attendanceFrom &&
                        x.Meeting.MeetingDate <= today &&
                        x.Meeting.Status != LodgeManagementCodes.MeetingStatus.Cancelled)
            .Select(x => new
            {
                x.MeetingId,
                x.Status,
                x.RecordedAtUtc,
                x.Meeting.MeetingDate,
                x.Meeting.MeetingType,
                x.Meeting.Grade,
                x.Meeting.Title
            })
            .ToListAsync(cancellationToken);

        var attendanceHistory = attendanceRows
            .GroupBy(x => x.MeetingId)
            .Select(group => group.OrderByDescending(x => x.RecordedAtUtc).First())
            .OrderByDescending(x => x.MeetingDate)
            .ThenByDescending(x => x.RecordedAtUtc)
            .ToList();

        var presentCount = attendanceHistory.Count(x => x.Status == LodgeManagementCodes.AttendanceStatus.Present);
        var absentCount = attendanceHistory.Count(x => x.Status == LodgeManagementCodes.AttendanceStatus.Absent);
        var excusedCount = attendanceHistory.Count(x => x.Status == LodgeManagementCodes.AttendanceStatus.Excused);
        var attendanceTotal = attendanceHistory.Count;
        var attendancePercentage = attendanceTotal == 0
            ? (int?)null
            : (int)Math.Round((double)presentCount * 100d / attendanceTotal, MidpointRounding.AwayFromZero);

        var instructionRows = await lodgeDb.LodgeInstructionAttendanceRecords
            .AsNoTracking()
            .Where(x => x.MemberId == context.MemberId &&
                        x.InstructionSession.Status == LodgeManagementCodes.InstructionStatus.Held)
            .Select(x => new
            {
                x.InstructionSessionId,
                x.Status,
                x.RecordedAtUtc,
                x.InstructionSession.InstructionDate,
                x.InstructionSession.Grade,
                x.InstructionSession.Topic,
                x.InstructionSession.Category,
                x.InstructionSession.ResponsibleOffice
            })
            .ToListAsync(cancellationToken);

        var instructionHistory = instructionRows
            .GroupBy(x => x.InstructionSessionId)
            .Select(group => group.OrderByDescending(x => x.RecordedAtUtc).First())
            .OrderByDescending(x => x.InstructionDate)
            .ThenByDescending(x => x.RecordedAtUtc)
            .ToList();

        var upcomingMeetings = Array.Empty<object>();
        if (currentMembership is not null)
        {
            var meetingRows = await lodgeDb.LodgeMeetings
                .AsNoTracking()
                .Where(x => x.OrganizationId == currentMembership.OrganizationId &&
                            x.MeetingDate >= today &&
                            x.Status != LodgeManagementCodes.MeetingStatus.Cancelled &&
                            (x.Status == LodgeManagementCodes.MeetingStatus.Scheduled ||
                             x.Status == LodgeManagementCodes.MeetingStatus.Open))
                .OrderBy(x => x.MeetingDate)
                .ThenBy(x => x.CreatedAtUtc)
                .Select(x => new
                {
                    x.Id,
                    x.MeetingDate,
                    x.MeetingType,
                    x.Grade,
                    x.Title,
                    x.Status
                })
                .Take(24)
                .ToListAsync(cancellationToken);

            upcomingMeetings = meetingRows
                .Where(x => IsMeetingVisibleToDegree(x.Grade, context.EffectiveDegree))
                .Take(8)
                .Select(x => (object)new
                {
                    x.Id,
                    x.MeetingDate,
                    x.MeetingType,
                    x.Grade,
                    x.Title,
                    x.Status
                })
                .ToArray();
        }

        httpContext.Response.Headers.CacheControl = "private, no-store";
        return Results.Ok(new
        {
            member = new
            {
                member.Id,
                member.InstitutionalNumber,
                member.FirstNames,
                member.LastNames,
                member.Rut
            },
            contact = new
            {
                member.Email,
                member.Phone,
                member.Address,
                member.BirthDate,
                member.Profession
            },
            current = new
            {
                membership = currentMembership,
                degree = latestDegree,
                effectiveDegree = context.EffectiveDegree,
                // Los Hermanos de la Carga inicial no tienen evento de estado (el archivo trae el estado
                // pero el importador no crea el evento): con una membresía vigente se muestra «Activo»
                // sin fecha, para no inventar una. Si hay evento, manda el evento.
                institutionalStatus = latestStatus is not null
                    ? (object)latestStatus
                    : currentMembership is null
                        ? null
                        : new { EventType = MembershipCodes.InstitutionalStatus.Active, EffectiveDate = (DateOnly?)null }
            },
            milestones = new
            {
                initiation,
                wageIncrease,
                exaltation
            },
            regularity = new
            {
                financial,
                hospitalaria
            },
            treasuryAccount,
            activity = new
            {
                attendance = new
                {
                    fromDate = attendanceFrom,
                    throughDate = today,
                    total = attendanceTotal,
                    present = presentCount,
                    absent = absentCount,
                    excused = excusedCount,
                    percentage = attendancePercentage,
                    history = attendanceHistory.Take(12).Select(x => new
                    {
                        x.MeetingId,
                        x.MeetingDate,
                        x.MeetingType,
                        x.Grade,
                        x.Title,
                        attendanceStatus = x.Status
                    })
                },
                instruction = new
                {
                    total = instructionHistory.Count,
                    history = instructionHistory.Take(20).Select(x => new
                    {
                        x.InstructionSessionId,
                        x.InstructionDate,
                        x.Grade,
                        x.Topic,
                        x.Category,
                        attendanceStatus = x.Status,
                        x.ResponsibleOffice
                    })
                },
                upcomingMeetings
            }
        });
    }

    private static async Task<IResult> UpdateSelfContactAsync(
        UpdateSelfContactRequest request,
        HttpContext httpContext,
        PmgmDbContext db,
        IInstitutionalMemberContextResolver resolver,
        IAuditService audit,
        CancellationToken cancellationToken)
    {
        var context = await resolver.ResolveAsync(httpContext.User, cancellationToken);
        if (context is null)
        {
            return Results.NotFound(new { message = "La identidad autenticada no está vinculada a un Hermano institucional activo." });
        }

        var member = await db.Members
            .Include(x => x.Person)
            .SingleOrDefaultAsync(x => x.Id == context.MemberId, cancellationToken);
        if (member is null)
        {
            return Results.NotFound();
        }

        var email = Normalize(request.Email);
        var phone = Normalize(request.Phone);
        var address = Normalize(request.Address);

        if (email is { Length: > 320 } || (email is not null && !LooksLikeEmail(email)))
        {
            return Results.BadRequest(new { message = "El correo electrónico no tiene un formato válido." });
        }
        if (phone is { Length: > 80 })
        {
            return Results.BadRequest(new { message = "El teléfono supera el máximo permitido." });
        }
        if (address is { Length: > 500 })
        {
            return Results.BadRequest(new { message = "El domicilio supera el máximo permitido." });
        }

        DateOnly? birthDate = null;
        var birthText = Normalize(request.BirthDate);
        if (birthText is not null)
        {
            if (!DateOnly.TryParseExact(birthText, "yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture,
                    System.Globalization.DateTimeStyles.None, out var parsedBirth))
            {
                return Results.BadRequest(new { message = "La fecha de nacimiento no tiene un formato válido." });
            }
            if (parsedBirth > DateOnly.FromDateTime(DateTime.UtcNow) || parsedBirth.Year < 1900)
            {
                return Results.BadRequest(new { message = "La fecha de nacimiento no es posible." });
            }
            birthDate = parsedBirth;
        }
        var profession = Normalize(request.Profession);
        if (profession is { Length: > 160 })
        {
            return Results.BadRequest(new { message = "La profesión supera el máximo permitido." });
        }

        var changedFields = new List<string>(5);
        if (!string.Equals(member.Person.Email, email, StringComparison.Ordinal))
        {
            member.Person.Email = email;
            changedFields.Add("email");
        }
        if (!string.Equals(member.Person.Phone, phone, StringComparison.Ordinal))
        {
            member.Person.Phone = phone;
            changedFields.Add("phone");
        }
        if (!string.Equals(member.Person.Address, address, StringComparison.Ordinal))
        {
            member.Person.Address = address;
            changedFields.Add("address");
        }

        if (member.Person.BirthDate != birthDate)
        {
            member.Person.BirthDate = birthDate;
            changedFields.Add("birthDate");
        }
        if (!string.Equals(member.Person.Profession, profession, StringComparison.Ordinal))
        {
            member.Person.Profession = profession;
            changedFields.Add("profession");
        }

        if (changedFields.Count == 0)
        {
            httpContext.Response.Headers.CacheControl = "private, no-store";
            return Results.Ok(new { status = "unchanged", changedFields });
        }

        audit.Add(
            httpContext,
            action: "member.self.contact.updated",
            entityType: "member",
            entityId: member.Id.ToString(),
            organizationId: null,
            result: AuditResults.Success,
            metadata: new { ChangedFields = changedFields });

        await db.SaveChangesAsync(cancellationToken);
        httpContext.Response.Headers.CacheControl = "private, no-store";
        return Results.Ok(new { status = "updated", changedFields });
    }

    private static string? Normalize(string? value)
    {
        var normalized = value?.Trim();
        return string.IsNullOrWhiteSpace(normalized) ? null : normalized;
    }

    private static decimal TreasuryPaid(LodgeMemberCharge charge) =>
        charge.Payments.Sum(payment => payment.Amount) + charge.Allocations.Sum(allocation => allocation.Amount);

    private static bool LooksLikeEmail(string value)
    {
        var at = value.IndexOf('@');
        return at > 0 && at < value.Length - 1 && value.IndexOf('.', at) > at + 1;
    }

    private static bool IsMeetingVisibleToDegree(string grade, int effectiveDegree)
    {
        if (grade == LodgeManagementCodes.Grade.All) return true;

        var requiredDegree = LodgeManagementCodes.Grade.ToNumeric(grade)
            ?? (int.TryParse(grade, out var numericGrade) ? numericGrade : int.MaxValue);
        return requiredDegree <= effectiveDegree;
    }
}

public sealed record UpdateSelfContactRequest(string? Email, string? Phone, string? Address, string? BirthDate = null, string? Profession = null);
