using Microsoft.EntityFrameworkCore;
using Npgsql;
using PMGM.Api.Data;
using PMGM.Api.Modules.Audit;
using PMGM.Api.Modules.Authorization;
using PMGM.Api.Modules.DocumentManagement;
using PMGM.Api.Modules.Membership;

namespace PMGM.Api.Modules.PhysicalLibrary;

/// <summary>
/// Biblioteca física (#1323, segunda parte): pedidos, préstamos, devoluciones, renovaciones y parámetros.
/// El Hermano solo ve y mueve lo suyo; la Mesa de préstamos es solo del perfil Bibliotecario.
/// </summary>
public static class PhysicalLoanEndpoints
{
    private static readonly string[] Open = [PhysicalLoanStatus.Requested, PhysicalLoanStatus.Ready, PhysicalLoanStatus.Active];
    public static readonly string[] HoldsCopy = [PhysicalLoanStatus.Ready, PhysicalLoanStatus.Active];
    private static readonly string[] StatusEvents =
    [
        MembershipCodes.InstitutionalStatus.Active, MembershipCodes.InstitutionalStatus.Reinstated, MembershipCodes.InstitutionalStatus.Inactive,
        MembershipCodes.InstitutionalStatus.VoluntaryWithdrawal, MembershipCodes.InstitutionalStatus.ForcedWithdrawal, MembershipCodes.InstitutionalStatus.Deceased
    ];

    public static void MapPhysicalLoanEndpoints(this RouteGroupBuilder group)
    {
        group.MapGet("/mis-libros", ListMineAsync);
        group.MapPost("/pedidos", CreateRequestAsync);
        group.MapPost("/mis-libros/{id:guid}/anular", CancelMineAsync);
        group.MapPost("/mis-libros/{id:guid}/renovar", RenewMineAsync);
        group.MapGet("/mesa", DeskAsync);
        group.MapGet("/hermanos", SearchMembersAsync);
        group.MapPost("/pedidos/{id:guid}/apartar", HoldAsync);
        group.MapPost("/pedidos/{id:guid}/entregar", DeliverAsync);
        group.MapPost("/pedidos/{id:guid}/anular", CancelRequestAsync);
        group.MapPost("/prestamos", LendAsync);
        group.MapPost("/prestamos/{id:guid}/devolver", ReturnAsync);
        group.MapPost("/prestamos/{id:guid}/renovar", RenewAsync);
        group.MapGet("/parametros", GetSettingsAsync);
        group.MapPut("/parametros", UpdateSettingsAsync);
    }

    private static bool CanManage(HttpContext http, IInstitutionalAccessService access) => LibraryMagazineMetadataAuthorization.IsLibrarianProfile(http.User, access);
    private static string? Subject(HttpContext http) => http.User.FindFirst("sub")?.Value;
    private static IResult Conflict(string message) => Results.Conflict(new { message });
    private static IResult Bad(string message) => Results.BadRequest(new { message });
    private static IResult Missing() => Results.NotFound(new { message = "El pedido o préstamo no existe." });
    private static bool IsDuplicate(DbUpdateException ex) => ex.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation };
    private static async Task<PhysicalLoanSettings> SettingsAsync(PmgmDbContext db, CancellationToken ct) => await db.PhysicalLoanSettings.AsNoTracking().SingleOrDefaultAsync(ct) ?? new PhysicalLoanSettings();
    private static object SettingsDto(PhysicalLoanSettings s) => new { s.LoanDays, s.RenewalDays, s.MaxRenewals, s.MaxLoans, s.NoticeDaysBefore, s.HoldDays, s.BlockWhenOverdue, s.EmailNotices };

    /// <summary>Serializa las operaciones de un mismo Hermano: el máximo de libros no se supera con dos solicitudes simultáneas.</summary>
    private static Task LockMemberAsync(PmgmDbContext db, Guid memberId, CancellationToken ct)
        => db.Database.ExecuteSqlAsync($"SELECT pg_advisory_xact_lock(hashtextextended({"physical-loan:" + memberId}, 0))", ct);
    /// <summary>Bloquea el ejemplar: un préstamo y una baja simultáneos no pueden ganar los dos.</summary>
    internal static Task LockCopyAsync(PmgmDbContext db, Guid copyId, CancellationToken ct)
        => db.Database.ExecuteSqlAsync($"SELECT 1 FROM core.physical_book_copies WHERE \"Id\" = {copyId} FOR UPDATE", ct);

    private static void Audit(PmgmDbContext db, HttpContext http, string action, Guid id, object? data = null)
        => db.AuditEvents.Add(AuditEventFactory.Create(http, "biblioteca_fisica." + action, nameof(PhysicalBookLoan), id.ToString(), null, AuditResults.Success, data ?? new { }));

    private static async Task<bool> IsActiveMemberAsync(PmgmDbContext db, Guid memberId, CancellationToken ct)
    {
        if (!await db.Memberships.AnyAsync(m => m.MemberId == memberId && m.Status == MembershipCodes.MembershipStatus.Active && m.EndDate == null, ct)) return false;
        var today = DynamicAccessEndpoints.Today();
        var last = await db.InstitutionalStatusEvents.AsNoTracking().Where(x => x.MemberId == memberId && x.EffectiveDate <= today && StatusEvents.Contains(x.EventType))
            .OrderByDescending(x => x.EffectiveDate).ThenByDescending(x => x.RecordedAtUtc).Select(x => x.EventType).FirstOrDefaultAsync(ct);
        return last is null or MembershipCodes.InstitutionalStatus.Active or MembershipCodes.InstitutionalStatus.Reinstated;
    }

    private static async Task<int> DegreeAsync(PmgmDbContext db, Guid memberId, CancellationToken ct)
    {
        var today = DynamicAccessEndpoints.Today();
        var events = await db.DegreeEvents.AsNoTracking().Where(x => x.MemberId == memberId && x.EffectiveDate <= today)
            .OrderByDescending(x => x.EffectiveDate).ThenByDescending(x => x.RecordedAtUtc).Select(x => x.Degree).ToListAsync(ct);
        foreach (var text in events) if (InstitutionalDegree.TryParse(Convert.ToString(text), out var degree)) return degree;
        var current = await db.Members.AsNoTracking().Where(x => x.Id == memberId).Select(x => x.CurrentDegree).SingleOrDefaultAsync(ct);
        return InstitutionalDegree.TryParse(current, out var fallback) ? fallback : 0;
    }

    /// <summary>Reglas comunes para pedir o llevar un libro. <paramref name="countRequests"/>: al pedir, los pedidos abiertos también ocupan cupo.</summary>
    private static async Task<string?> EligibilityAsync(PmgmDbContext db, Guid memberId, PhysicalLoanSettings s, bool countRequests, Guid? except, CancellationToken ct)
    {
        if (!await IsActiveMemberAsync(db, memberId, ct)) return "Solo un Hermano activo puede pedir o llevar libros.";
        var today = DynamicAccessEndpoints.Today();
        if (s.BlockWhenOverdue && await db.PhysicalBookLoans.AnyAsync(x => x.MemberId == memberId && x.Status == PhysicalLoanStatus.Active && x.DueOn < today, ct))
            return "Hay un libro atrasado: debe devolverse antes de pedir o llevar otro.";
        var statuses = countRequests ? Open : HoldsCopy;
        var count = await db.PhysicalBookLoans.CountAsync(x => x.MemberId == memberId && x.Id != except && statuses.Contains(x.Status), ct);
        return count >= s.MaxLoans ? $"Se alcanzó el máximo de {s.MaxLoans} {(s.MaxLoans == 1 ? "libro" : "libros")} por Hermano." : null;
    }

    private static object MineDto(PhysicalBookLoan x, PhysicalLoanSettings s, bool waits, DateOnly today)
    {
        var problem = x.Status == PhysicalLoanStatus.Active ? PhysicalLoanRules.RenewalProblem(x, s, waits, true, today) : null;
        return new
        {
            x.Id, x.Status, x.Book.Title, x.Book.Author, place = x.Place.Name, label = x.Copy is null ? null : PhysicalLibraryCodes.Label(x.Copy.Number), x.PickupBy, x.LoanedOn, x.DueOn, x.ReturnedOn,
            overdue = x.Status == PhysicalLoanStatus.Active && x.DueOn < today, canRenew = x.Status == PhysicalLoanStatus.Active && problem is null, renewalNote = problem
        };
    }

    private static async Task<IResult> ListMineAsync(HttpContext http, PmgmDbContext db, IInstitutionalMemberContextResolver resolver, CancellationToken ct)
    {
        http.Response.Headers.CacheControl = "private, no-store";
        var settings = await SettingsAsync(db, ct);
        var member = await resolver.ResolveAsync(http.User, ct);
        if (member is null) return Results.Ok(new { settings = SettingsDto(settings), items = Array.Empty<object>() });
        var rows = await db.PhysicalBookLoans.AsNoTracking().Include(x => x.Book).Include(x => x.Place).Include(x => x.Copy)
            .Where(x => x.MemberId == member.MemberId && x.Status != PhysicalLoanStatus.Cancelled).OrderByDescending(x => x.CreatedAtUtc).Take(200).ToListAsync(ct);
        var waiting = await WaitingBooksAsync(db, rows.Select(x => x.BookId), ct);
        var today = DynamicAccessEndpoints.Today();
        return Results.Ok(new { settings = SettingsDto(settings), items = rows.Select(x => MineDto(x, settings, waiting.Contains(x.BookId), today)) });
    }

    private static async Task<HashSet<Guid>> WaitingBooksAsync(PmgmDbContext db, IEnumerable<Guid> books, CancellationToken ct)
    {
        var ids = books.Distinct().ToArray();
        return (await db.PhysicalBookLoans.AsNoTracking().Where(x => ids.Contains(x.BookId) && x.Status == PhysicalLoanStatus.Requested).Select(x => x.BookId).Distinct().ToListAsync(ct)).ToHashSet();
    }

    private static async Task<IResult> CreateRequestAsync(BookRequestRequest request, HttpContext http, PmgmDbContext db, IInstitutionalMemberContextResolver resolver, CancellationToken ct)
    {
        var member = await resolver.ResolveAsync(http.User, ct);
        if (member is null) return Conflict("Su cuenta no está vinculada a una ficha de Hermano. Consulte a la Secretaría de su Taller.");
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        await LockMemberAsync(db, member.MemberId, ct);
        // Un libro de grado superior responde como inexistente: no se revela.
        if (!await db.PhysicalBookCopies.AnyAsync(x => x.BookId == request.BookId && x.PlaceId == request.PlaceId && x.Status == PhysicalLibraryCodes.Active && x.Book.MinimumDegree <= member.EffectiveDegree, ct))
            return Results.NotFound(new { message = "El libro no está en esa biblioteca." });
        if (await db.PhysicalBookLoans.AnyAsync(x => x.MemberId == member.MemberId && x.BookId == request.BookId && Open.Contains(x.Status), ct)) return Conflict("Ya tiene este libro pedido o en su poder.");
        if (await EligibilityAsync(db, member.MemberId, await SettingsAsync(db, ct), true, null, ct) is { } problem) return Conflict(problem);
        var loan = new PhysicalBookLoan { MemberId = member.MemberId, BookId = request.BookId, PlaceId = request.PlaceId, Status = PhysicalLoanStatus.Requested, UpdatedBySubject = Subject(http) };
        db.PhysicalBookLoans.Add(loan);
        Audit(db, http, "pedido.creado", loan.Id, new { request.BookId, request.PlaceId });
        try { await db.SaveChangesAsync(ct); await tx.CommitAsync(ct); }
        catch (DbUpdateException ex) when (IsDuplicate(ex)) { return Conflict("Ya tiene este libro pedido o en su poder."); }
        return Results.Ok(new { id = loan.Id });
    }

    private static async Task<IResult> CancelMineAsync(Guid id, HttpContext http, PmgmDbContext db, IInstitutionalMemberContextResolver resolver, CancellationToken ct)
    {
        var member = await resolver.ResolveAsync(http.User, ct);
        return member is null ? Missing() : await CancelAsync(id, member.MemberId, http, db, null, ct);
    }

    private static async Task<IResult> CancelRequestAsync(Guid id, HttpContext http, PmgmDbContext db, IInstitutionalAccessService access, PhysicalLoanNotifier notifier, CancellationToken ct)
        => CanManage(http, access) ? await CancelAsync(id, null, http, db, notifier, ct) : Results.Forbid();

    private static async Task<IResult> CancelAsync(Guid id, Guid? memberId, HttpContext http, PmgmDbContext db, PhysicalLoanNotifier? notifier, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var loan = await FindAsync(db, id, ct);
        if (loan is null || (memberId is not null && loan.MemberId != memberId)) return Missing();
        if (loan.Status is not (PhysicalLoanStatus.Requested or PhysicalLoanStatus.Ready)) return Conflict("El pedido ya no se puede anular.");
        loan.Status = PhysicalLoanStatus.Cancelled; loan.CancelledBy = memberId is null ? "librarian" : "member"; Touch(loan, http);
        Audit(db, http, "pedido.anulado", id, new { loan.CancelledBy });
        await db.SaveChangesAsync(ct); await tx.CommitAsync(ct);
        if (notifier is not null) await notifier.SendAsync(loan.MemberId, id, "anulado", "pedido anulado", $"Q:.H:., la biblioteca anuló el pedido de «{loan.Book.Title}». Para más información, consulte al Bibliotecario.", ct);
        return Results.Ok(new { id });
    }

    /// <summary>Carga el préstamo con su fila bloqueada dentro de la transacción: dos acciones simultáneas se atienden de a una.</summary>
    private static async Task<PhysicalBookLoan?> FindAsync(PmgmDbContext db, Guid id, CancellationToken ct)
    {
        await db.Database.ExecuteSqlAsync($"SELECT 1 FROM core.physical_book_loans WHERE \"Id\" = {id} FOR UPDATE", ct);
        return await db.PhysicalBookLoans.Include(x => x.Book).Include(x => x.Place).Include(x => x.Copy).SingleOrDefaultAsync(x => x.Id == id, ct);
    }
    private static void Touch(PhysicalBookLoan loan, HttpContext http) { loan.UpdatedAtUtc = DateTimeOffset.UtcNow; loan.UpdatedBySubject = Subject(http); }

    private static async Task<IResult> RenewMineAsync(Guid id, HttpContext http, PmgmDbContext db, IInstitutionalMemberContextResolver resolver, CancellationToken ct)
    {
        var member = await resolver.ResolveAsync(http.User, ct);
        return member is null ? Missing() : await RenewCoreAsync(id, member.MemberId, http, db, ct);
    }
    private static async Task<IResult> RenewAsync(Guid id, HttpContext http, PmgmDbContext db, IInstitutionalAccessService access, CancellationToken ct)
        => CanManage(http, access) ? await RenewCoreAsync(id, null, http, db, ct) : Results.Forbid();

    private static async Task<IResult> RenewCoreAsync(Guid id, Guid? memberId, HttpContext http, PmgmDbContext db, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var loan = await FindAsync(db, id, ct);
        if (loan is null || (memberId is not null && loan.MemberId != memberId)) return Missing();
        if (!await IsActiveMemberAsync(db, loan.MemberId, ct)) return Conflict("Solo un Hermano activo puede renovar.");
        var settings = await SettingsAsync(db, ct); var today = DynamicAccessEndpoints.Today();
        var waits = await db.PhysicalBookLoans.AnyAsync(x => x.BookId == loan.BookId && x.Status == PhysicalLoanStatus.Requested, ct);
        if (PhysicalLoanRules.RenewalProblem(loan, settings, waits, memberId is not null, today) is { } problem) return Conflict(problem);
        loan.DueOn = PhysicalLoanRules.RenewedDue(loan.DueOn!.Value, today, settings); loan.Renewals++; Touch(loan, http);
        Audit(db, http, "prestamo.renovado", id, new { loan.DueOn, loan.Renewals });
        await db.SaveChangesAsync(ct); await tx.CommitAsync(ct);
        return Results.Ok(new { id, loan.DueOn });
    }

    private static async Task<IResult> DeskAsync(Guid? ubicacion, HttpContext http, PmgmDbContext db, IInstitutionalAccessService access, CancellationToken ct)
    {
        if (!CanManage(http, access)) return Results.Forbid();
        http.Response.Headers.CacheControl = "private, no-store";
        var today = DynamicAccessEndpoints.Today(); var settings = await SettingsAsync(db, ct);
        var rows = await db.PhysicalBookLoans.AsNoTracking().Where(x => Open.Contains(x.Status) && (ubicacion == null || x.PlaceId == ubicacion))
            .OrderBy(x => x.DueOn).ThenBy(x => x.CreatedAtUtc).Take(2000)
            .Select(x => new
            {
                x.Id, x.Status, x.Book.Title, x.Book.MinimumDegree, x.BookId, x.PlaceId, Place = x.Place.Name, Number = x.Copy == null ? (int?)null : x.Copy.Number,
                Member = db.Members.Where(m => m.Id == x.MemberId).Select(m => m.Person.FirstNames + " " + m.Person.LastNames).FirstOrDefault(),
                MemberActive = db.Memberships.Any(m => m.MemberId == x.MemberId && m.Status == MembershipCodes.MembershipStatus.Active && m.EndDate == null),
                x.CreatedAtUtc, x.PickupBy, x.LoanedOn, x.DueOn, x.Renewals,
                Waits = db.PhysicalBookLoans.Any(w => w.BookId == x.BookId && w.Status == PhysicalLoanStatus.Requested),
                Free = db.PhysicalBookCopies.Any(c => c.BookId == x.BookId && c.PlaceId == x.PlaceId && c.Status == PhysicalLibraryCodes.Active && !db.PhysicalBookLoans.Any(l => l.CopyId == c.Id && HoldsCopy.Contains(l.Status)))
            }).ToListAsync(ct);
        // Orden de llegada de los pedidos de un mismo título en una misma biblioteca: las filas ya vienen por fecha de pedido.
        var queues = rows.Where(x => x.Status == PhysicalLoanStatus.Requested).GroupBy(x => (x.BookId, x.PlaceId))
            .SelectMany(g => g.Select((x, i) => (x.Id, Position: i + 1, Size: g.Count()))).ToDictionary(x => x.Id);
        return Results.Ok(new
        {
            settings = SettingsDto(settings),
            items = rows.Select(x => new
            {
                queuePosition = queues.TryGetValue(x.Id, out var q) ? q.Position : (int?)null, queueSize = queues.TryGetValue(x.Id, out var s) ? s.Size : (int?)null,
                x.Id, x.Status, x.Title, x.MinimumDegree, x.PlaceId, x.Place, label = x.Number is { } n ? PhysicalLibraryCodes.Label(n) : null, x.Member, x.MemberActive,
                requestedOn = x.CreatedAtUtc, x.PickupBy, x.LoanedOn, x.DueOn, x.Renewals, overdueDays = x.Status == PhysicalLoanStatus.Active && x.DueOn < today ? today.DayNumber - x.DueOn!.Value.DayNumber : 0,
                canRenew = x.Status == PhysicalLoanStatus.Active && x.MemberActive && !x.Waits && x.Renewals < settings.MaxRenewals, copyAvailable = x.Free
            })
        });
    }

    /// <summary>Busca Hermanos activos por nombre. Solo entrega nombre y Taller: sin RUT, contacto ni grado.</summary>
    private static async Task<IResult> SearchMembersAsync(string? q, HttpContext http, PmgmDbContext db, IInstitutionalAccessService access, CancellationToken ct)
    {
        if (!CanManage(http, access)) return Results.Forbid();
        http.Response.Headers.CacheControl = "private, no-store";
        if (PhysicalLibraryRules.Clean(q) is not { Length: >= 2 } term) return Results.Ok(new { items = Array.Empty<object>() });
        var pattern = $"%{term.Replace("\\", "\\\\").Replace("%", "\\%").Replace("_", "\\_")}%";
        var items = await db.Memberships.AsNoTracking().Where(m => m.Status == MembershipCodes.MembershipStatus.Active && m.EndDate == null
                && EF.Functions.ILike(m.Member.Person.FirstNames + " " + m.Member.Person.LastNames, pattern, "\\"))
            .OrderBy(m => m.Member.Person.LastNames).ThenBy(m => m.Member.Person.FirstNames).Take(20)
            .Select(m => new { id = m.MemberId, name = m.Member.Person.FirstNames + " " + m.Member.Person.LastNames, workshop = m.Organization.Name }).ToListAsync(ct);
        return Results.Ok(new { items = items.DistinctBy(x => x.id) });
    }

    private static IQueryable<PhysicalBookCopy> FreeCopies(PmgmDbContext db) => db.PhysicalBookCopies
        .Where(c => c.Status == PhysicalLibraryCodes.Active && !db.PhysicalBookLoans.Any(l => l.CopyId == c.Id && HoldsCopy.Contains(l.Status)));

    private static async Task<IResult> HoldAsync(Guid id, HoldRequest? request, HttpContext http, PmgmDbContext db, IInstitutionalAccessService access, PhysicalLoanNotifier notifier, CancellationToken ct)
    {
        if (!CanManage(http, access)) return Results.Forbid();
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var loan = await FindAsync(db, id, ct);
        if (loan is null) return Missing();
        if (loan.Status != PhysicalLoanStatus.Requested) return Conflict("El pedido ya fue atendido.");
        var free = FreeCopies(db).Where(c => c.BookId == loan.BookId && c.PlaceId == loan.PlaceId);
        if (!string.IsNullOrWhiteSpace(request?.Label))
        {
            if (PhysicalLoanRules.ParseLabel(request.Label) is not { } number) return Bad("El número del libro no es válido. Ejemplo: LIB-000014.");
            free = free.Where(c => c.Number == number);
        }
        var copyId = await free.OrderBy(c => c.Number).Select(c => (Guid?)c.Id).FirstOrDefaultAsync(ct);
        if (copyId is null) return Conflict("No hay un ejemplar disponible de ese libro en esa biblioteca.");
        await LockCopyAsync(db, copyId.Value, ct);
        if (!await FreeCopies(db).AnyAsync(c => c.Id == copyId, ct)) return Conflict("El ejemplar acaba de ser ocupado. Inténtelo de nuevo.");
        var settings = await SettingsAsync(db, ct);
        loan.CopyId = copyId; loan.Status = PhysicalLoanStatus.Ready; loan.PickupBy = DynamicAccessEndpoints.Today().AddDays(settings.HoldDays); Touch(loan, http);
        Audit(db, http, "pedido.apartado", id, new { copyId, loan.PickupBy });
        try { await db.SaveChangesAsync(ct); await tx.CommitAsync(ct); }
        catch (DbUpdateException ex) when (IsDuplicate(ex)) { return Conflict("El ejemplar acaba de ser ocupado. Inténtelo de nuevo."); }
        await notifier.SendAsync(loan.MemberId, id, "listo", "libro listo para retirar", $"Q:.H:., el libro «{loan.Book.Title}» lo espera en la biblioteca de {loan.Place.Name} hasta el {PhysicalLoanNotices.Day(loan.PickupBy.Value)}.", ct);
        return Results.Ok(new { id, loan.PickupBy });
    }

    private static async Task<IResult> DeliverAsync(Guid id, HttpContext http, PmgmDbContext db, IInstitutionalAccessService access, PhysicalLoanNotifier notifier, CancellationToken ct)
    {
        if (!CanManage(http, access)) return Results.Forbid();
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var memberId = await db.PhysicalBookLoans.AsNoTracking().Where(x => x.Id == id).Select(x => (Guid?)x.MemberId).SingleOrDefaultAsync(ct);
        if (memberId is null) return Missing();
        await LockMemberAsync(db, memberId.Value, ct);
        var loan = (await FindAsync(db, id, ct))!;
        if (loan.Status != PhysicalLoanStatus.Ready) return Conflict("El libro no está apartado para este Hermano.");
        var settings = await SettingsAsync(db, ct);
        if (loan.Book.MinimumDegree > await DegreeAsync(db, loan.MemberId, ct)) return Conflict("El grado de ese Hermano no le permite llevar este libro.");
        if (await EligibilityAsync(db, loan.MemberId, settings, false, id, ct) is { } problem) return Conflict(problem);
        Activate(loan, settings, http);
        Audit(db, http, "prestamo.entregado", id, new { loan.CopyId, loan.DueOn });
        await db.SaveChangesAsync(ct); await tx.CommitAsync(ct);
        await NotifyLoanAsync(notifier, loan, ct);
        return Results.Ok(new { id, loan.DueOn });
    }

    private static void Activate(PhysicalBookLoan loan, PhysicalLoanSettings settings, HttpContext http)
    {
        var today = DynamicAccessEndpoints.Today();
        loan.Status = PhysicalLoanStatus.Active; loan.LoanedOn = today; loan.DueOn = today.AddDays(settings.LoanDays); loan.PickupBy = null; Touch(loan, http);
    }
    private static Task NotifyLoanAsync(PhysicalLoanNotifier notifier, PhysicalBookLoan loan, CancellationToken ct)
        => notifier.SendAsync(loan.MemberId, loan.Id, "prestado", "préstamo registrado", $"Q:.H:., se registró el préstamo de «{loan.Book.Title}». Debe devolverse hasta el {PhysicalLoanNotices.Day(loan.DueOn!.Value)} en la biblioteca de {loan.Place.Name}.", ct);

    private static async Task<IResult> LendAsync(LendRequest request, HttpContext http, PmgmDbContext db, IInstitutionalAccessService access, PhysicalLoanNotifier notifier, CancellationToken ct)
    {
        if (!CanManage(http, access)) return Results.Forbid();
        if (PhysicalLoanRules.ParseLabel(request.Label) is not { } number) return Bad("Escriba o lea el número del libro. Ejemplo: LIB-000014.");
        if (!await db.Members.AnyAsync(x => x.Id == request.MemberId, ct)) return Bad("Elija al Hermano que lleva el libro.");
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        await LockMemberAsync(db, request.MemberId, ct);
        var copyId = await db.PhysicalBookCopies.Where(x => x.Number == number).Select(x => (Guid?)x.Id).SingleOrDefaultAsync(ct);
        if (copyId is null) return Results.NotFound(new { message = $"No existe el libro {PhysicalLibraryCodes.Label(number)}." });
        await LockCopyAsync(db, copyId.Value, ct);
        var copy = await db.PhysicalBookCopies.Include(x => x.Book).Include(x => x.Place).SingleAsync(x => x.Id == copyId, ct);
        if (copy.Status != PhysicalLibraryCodes.Active) return Conflict("Ese libro fue dado de baja.");
        var holder = await db.PhysicalBookLoans.AsNoTracking().Where(x => x.CopyId == copyId && HoldsCopy.Contains(x.Status)).Select(x => new { x.Id, x.MemberId, x.Status }).SingleOrDefaultAsync(ct);
        if (holder is not null && !(holder.Status == PhysicalLoanStatus.Ready && holder.MemberId == request.MemberId))
            return Conflict(holder.Status == PhysicalLoanStatus.Active ? "Ese libro ya está prestado." : "Ese libro está apartado para otro Hermano.");
        if (copy.Book.MinimumDegree > await DegreeAsync(db, request.MemberId, ct)) return Conflict("El grado de ese Hermano no le permite llevar este libro.");
        // Si ya lo había pedido, el mismo pedido pasa a préstamo.
        var openId = await db.PhysicalBookLoans.Where(x => x.MemberId == request.MemberId && x.BookId == copy.BookId && Open.Contains(x.Status)).Select(x => (Guid?)x.Id).SingleOrDefaultAsync(ct);
        var loan = openId is { } existing ? await FindAsync(db, existing, ct) : null;
        if (loan?.Status == PhysicalLoanStatus.Active) return Conflict("Ese Hermano ya tiene un ejemplar de este libro.");
        var settings = await SettingsAsync(db, ct);
        if (await EligibilityAsync(db, request.MemberId, settings, false, loan?.Id, ct) is { } problem) return Conflict(problem);
        if (loan is null) db.PhysicalBookLoans.Add(loan = new PhysicalBookLoan { MemberId = request.MemberId, BookId = copy.BookId, Book = copy.Book, Status = PhysicalLoanStatus.Active });
        loan.CopyId = copy.Id; loan.PlaceId = copy.PlaceId; loan.Place = copy.Place; Activate(loan, settings, http);
        Audit(db, http, "prestamo.entregado", loan.Id, new { loan.CopyId, loan.DueOn });
        try { await db.SaveChangesAsync(ct); await tx.CommitAsync(ct); }
        catch (DbUpdateException ex) when (IsDuplicate(ex)) { return Conflict("Ese libro acaba de ser ocupado. Inténtelo de nuevo."); }
        await NotifyLoanAsync(notifier, loan, ct);
        return Results.Ok(new { id = loan.Id, loan.DueOn, copy.Book.Title });
    }

    /// <summary>Siempre se recibe un libro, aunque el Hermano ya no esté activo.</summary>
    private static async Task<IResult> ReturnAsync(Guid id, ReturnRequest request, HttpContext http, PmgmDbContext db, IInstitutionalAccessService access, CancellationToken ct)
    {
        if (!CanManage(http, access)) return Results.Forbid();
        if (PhysicalLibraryRules.ValidateCopy(null, request.Condition) is { } error) return Bad(error);
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var loan = await FindAsync(db, id, ct);
        if (loan is null) return Missing();
        if (loan.Status != PhysicalLoanStatus.Active) return Conflict("Ese préstamo ya fue devuelto.");
        loan.Status = PhysicalLoanStatus.Returned; loan.ReturnedOn = DynamicAccessEndpoints.Today(); Touch(loan, http);
        loan.Copy!.Condition = request.Condition!; loan.Copy.UpdatedAtUtc = DateTimeOffset.UtcNow; loan.Copy.UpdatedBySubject = Subject(http);
        Audit(db, http, "prestamo.devuelto", id, new { loan.CopyId, request.Condition });
        await db.SaveChangesAsync(ct); await tx.CommitAsync(ct);
        var waiting = await db.PhysicalBookLoans.AsNoTracking().CountAsync(x => x.BookId == loan.BookId && x.PlaceId == loan.Copy.PlaceId && x.Status == PhysicalLoanStatus.Requested, ct);
        return Results.Ok(new { id, waiting });
    }

    private static async Task<IResult> GetSettingsAsync(HttpContext http, PmgmDbContext db, IInstitutionalAccessService access, CancellationToken ct)
        => CanManage(http, access) ? Results.Ok(SettingsDto(await SettingsAsync(db, ct))) : Results.Forbid();

    /// <summary>Rige para préstamos y renovaciones nuevos: no cambia las fechas ya comprometidas.</summary>
    private static async Task<IResult> UpdateSettingsAsync(LoanSettingsRequest request, HttpContext http, PmgmDbContext db, IInstitutionalAccessService access, CancellationToken ct)
    {
        if (!CanManage(http, access)) return Results.Forbid();
        if (PhysicalLoanRules.Validate(request) is { } error) return Bad(error);
        var settings = await db.PhysicalLoanSettings.SingleOrDefaultAsync(ct);
        var before = SettingsDto(settings ?? new PhysicalLoanSettings());
        if (settings is null) db.PhysicalLoanSettings.Add(settings = new PhysicalLoanSettings());
        settings.LoanDays = request.LoanDays; settings.RenewalDays = request.RenewalDays; settings.MaxRenewals = request.MaxRenewals; settings.MaxLoans = request.MaxLoans;
        settings.NoticeDaysBefore = request.NoticeDaysBefore; settings.HoldDays = request.HoldDays; settings.BlockWhenOverdue = request.BlockWhenOverdue; settings.EmailNotices = request.EmailNotices;
        settings.UpdatedAtUtc = DateTimeOffset.UtcNow; settings.UpdatedBySubject = Subject(http);
        db.AuditEvents.Add(AuditEventFactory.Create(http, "biblioteca_fisica.parametros.editados", nameof(PhysicalLoanSettings), "1", null, AuditResults.Success, new { before, after = SettingsDto(settings) }));
        try { await db.SaveChangesAsync(ct); }
        catch (DbUpdateException ex) when (IsDuplicate(ex)) { return Conflict("Otra persona acaba de guardar los parámetros. Revíselos de nuevo."); }
        return Results.Ok(SettingsDto(settings));
    }

    /// <summary>Reportes «prestamos» (vigentes, atrasados primero) y «ultimos» (por fecha de préstamo).</summary>
    internal static async Task<List<object>> ReportRowsAsync(string tipo, IQueryable<PhysicalBookLoan> query, PmgmDbContext db, int max, CancellationToken ct)
    {
        var today = DynamicAccessEndpoints.Today();
        query = tipo == "prestamos" ? query.OrderBy(x => x.DueOn).ThenBy(x => x.Id) : query.OrderByDescending(x => x.LoanedOn).ThenByDescending(x => x.CreatedAtUtc);
        var rows = await query.Take(max).Select(x => new
        {
            x.Id, x.Copy!.Number, x.Book.Title, x.Book.Author, x.Book.MinimumDegree, Place = x.Place.Name, x.LoanedOn, x.DueOn, x.ReturnedOn, x.Renewals, x.Status,
            Member = db.Members.Where(m => m.Id == x.MemberId).Select(m => m.Person.FirstNames + " " + m.Person.LastNames).FirstOrDefault()
        }).ToListAsync(ct);
        return rows.Select(x => (object)new
        {
            x.Id, label = PhysicalLibraryCodes.Label(x.Number), x.Title, x.Author, x.MinimumDegree, x.Place, x.Member, x.LoanedOn, x.DueOn, x.ReturnedOn, x.Renewals,
            overdueDays = x.Status == PhysicalLoanStatus.Active && x.DueOn < today ? today.DayNumber - x.DueOn!.Value.DayNumber : 0
        }).ToList();
    }
}
