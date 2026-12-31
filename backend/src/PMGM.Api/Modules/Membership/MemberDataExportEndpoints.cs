using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using PMGM.Api.Data;
using PMGM.Api.Modules.Audit;
using PMGM.Api.Modules.Authorization;
using PMGM.Api.Modules.LodgeManagement;

namespace PMGM.Api.Modules.Membership;

/// <summary>
/// Derecho de portabilidad (Ley 21.719): el propio Hermano descarga, en un archivo JSON estructurado y de uso común,
/// los datos personales que la Orden guarda sobre él. La identidad sale solo del vínculo del token (no hay selector de miembro).
/// El archivo no incluye datos de terceras personas (por ejemplo, el nombre del Hermano fallecido en una reposición).
/// </summary>
public static class MemberDataExportEndpoints
{
    public const string FormatVersion = "glmch-portabilidad-v1";
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web) { WriteIndented = true };

    public static IEndpointRouteBuilder MapMemberDataExportEndpoints(this RouteGroupBuilder group)
    {
        group.MapGet("/data-export", ExportAsync);
        return group;
    }

    public static string FileNameFor(DateOnly day) => $"mis-datos-GLMCH-{day:yyyy-MM-dd}.json";

    private static async Task<IResult> ExportAsync(HttpContext http, PmgmDbContext db, LodgeManagementDbContext lodgeDb,
        IInstitutionalMemberContextResolver resolver, IAuditService audit, CancellationToken ct)
    {
        http.Response.Headers.CacheControl = "private, no-store";
        var own = await resolver.ResolveAsync(http.User, ct);
        if (own is null) return Results.NotFound(new { message = "Su cuenta no está vinculada a una ficha de Hermano; no hay datos que descargar." });
        var memberId = own.MemberId;

        var holder = await db.Members.AsNoTracking().Where(x => x.Id == memberId)
            .Select(x => new { nombres = x.Person.FirstNames, apellidos = x.Person.LastNames, rut = x.Person.Rut, correo = x.Person.Email,
                telefono = x.Person.Phone, direccion = x.Person.Address, fechaNacimiento = x.Person.BirthDate, profesion = x.Person.Profession,
                numeroInstitucional = x.InstitutionalNumber, gradoActual = x.CurrentDegree }).SingleOrDefaultAsync(ct);
        if (holder is null) return Results.NotFound();

        var memberships = await db.Memberships.AsNoTracking().Where(x => x.MemberId == memberId).OrderBy(x => x.StartDate)
            .Select(x => new { taller = x.Organization.Name, numero = x.Organization.Number, tipo = x.MembershipType, desde = x.StartDate, hasta = x.EndDate, estado = x.Status }).ToListAsync(ct);
        var degrees = await db.DegreeEvents.AsNoTracking().Where(x => x.MemberId == memberId).OrderBy(x => x.EffectiveDate)
            .Select(x => new { grado = x.Degree, evento = x.EventType, fecha = x.EffectiveDate, taller = x.Organization.Name }).ToListAsync(ct);
        var status = await db.InstitutionalStatusEvents.AsNoTracking().Where(x => x.MemberId == memberId).OrderBy(x => x.EffectiveDate)
            .Select(x => new { evento = x.EventType, fecha = x.EffectiveDate }).ToListAsync(ct);
        var offices = await db.OfficeAssignments.AsNoTracking().Where(x => x.MemberId == memberId).OrderBy(x => x.StartDate)
            .Select(x => new { cargo = x.OfficeType, periodo = x.Period, taller = x.Organization.Name, desde = x.StartDate, hasta = x.EndDate }).ToListAsync(ct);

        var meetings = await lodgeDb.LodgeAttendanceRecords.AsNoTracking()
            .Where(x => x.MemberId == memberId && x.Meeting.Status != LodgeManagementCodes.MeetingStatus.Cancelled)
            .Select(x => new { x.MeetingId, fecha = x.Meeting.MeetingDate, tipo = x.Meeting.MeetingType, grado = x.Meeting.Grade, tema = x.Meeting.Title, estado = x.Status, x.RecordedAtUtc }).ToListAsync(ct);
        var tenidas = meetings.GroupBy(x => x.MeetingId).Select(g => g.OrderByDescending(x => x.RecordedAtUtc).First())
            .OrderBy(x => x.fecha).Select(x => new { x.fecha, x.tipo, x.grado, x.tema, x.estado }).ToList();
        var sessions = await lodgeDb.LodgeInstructionAttendanceRecords.AsNoTracking()
            .Where(x => x.MemberId == memberId && x.InstructionSession.Status == LodgeManagementCodes.InstructionStatus.Held)
            .Select(x => new { x.InstructionSessionId, fecha = x.InstructionSession.InstructionDate, grado = x.InstructionSession.Grade, tema = x.InstructionSession.Topic,
                categoria = x.InstructionSession.Category, estado = x.Status, x.RecordedAtUtc }).ToListAsync(ct);
        var instrucciones = sessions.GroupBy(x => x.InstructionSessionId).Select(g => g.OrderByDescending(x => x.RecordedAtUtc).First())
            .OrderBy(x => x.fecha).Select(x => new { x.fecha, x.grado, x.tema, x.categoria, x.estado }).ToList();

        var charges = await db.LodgeMemberCharges.AsNoTracking().Include(x => x.Organization).Include(x => x.Payments)
            .Include(x => x.Allocations).ThenInclude(x => x.Receipt).Where(x => x.MemberId == memberId)
            .OrderBy(x => x.PeriodYear).ThenBy(x => x.PeriodMonth).ToListAsync(ct);
        var cuotas = charges.Select(x => new
        {
            taller = x.Organization.Name, moneda = x.Currency, anio = x.PeriodYear, mes = x.PeriodMonth, monto = x.MemberAmount, estado = x.Status,
            pagos = x.Payments.Select(p => new { comprobante = p.ReceiptNumber, fecha = p.PaymentDate, monto = p.Amount, medio = p.PaymentMethod, referencia = p.Reference })
                .Concat(x.Allocations.Select(a => new { comprobante = a.Receipt.ReceiptNumber, fecha = a.Receipt.PaymentDate, monto = a.Amount, medio = a.Receipt.PaymentMethod, referencia = a.Receipt.Reference }))
                .OrderBy(p => p.fecha).ToList()
        }).ToList();

        var replenishments = await db.DeathReplenishmentObligations.AsNoTracking().Include(x => x.Payments).Include(x => x.Case).Include(x => x.Organization)
            .Where(x => x.MemberId == memberId).OrderBy(x => x.Case.DeathDate).ToListAsync(ct);
        var hospitalaria = replenishments.Select(x => new { taller = x.Organization.Name, fechaCaso = x.Case.DeathDate, monto = x.AmountDue, estado = x.Status,
            pagos = x.Payments.Select(p => new { comprobante = p.ReceiptNumber, fecha = p.PaymentDate, monto = p.Amount, referencia = p.Reference }).ToList() }).ToList();

        var today = DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeBySystemTimeZoneId(DateTimeOffset.UtcNow, "America/Santiago").DateTime);
        var document = new
        {
            formato = FormatVersion,
            generadoEl = DateTimeOffset.UtcNow,
            titular = holder,
            pertenenciaATalleres = memberships,
            historialDeGrados = degrees,
            estadoInstitucional = status,
            cargos = offices,
            asistencia = new { tenidasYCeremonias = tenidas, instrucciones },
            tesoreria = new { cuotas },
            hospitalaria,
            nota = "Archivo entregado por la Gran Logia Mixta de Chile en cumplimiento del derecho de portabilidad (Ley 21.719). Contiene solo datos personales del titular; no incluye datos de otras personas."
        };

        // Queda constancia de la descarga (sin los datos): quién, cuándo y desde dónde.
        audit.Add(http, "member.data.exported", "Member", memberId.ToString(), null, AuditResults.Success, new { format = FormatVersion });
        try { await db.SaveChangesAsync(ct); }
        catch (DbUpdateException) { db.ChangeTracker.Clear(); }

        return Results.File(JsonSerializer.SerializeToUtf8Bytes(document, Json), "application/json; charset=utf-8", FileNameFor(today));
    }
}
