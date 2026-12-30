using System.Data;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using PMGM.Api.Data;
using PMGM.Api.Modules.Audit;
using PMGM.Api.Modules.Authorization;
using PMGM.Api.Modules.DocumentManagement;

namespace PMGM.Api.Modules.PhysicalLibrary;

/// <summary>
/// Biblioteca física (#1323, primera parte): catálogo por ubicación y grado, alta, baja lógica, carga por planilla y reportes.
/// Lectura: igual que la Biblioteca Virtual, cada Hermano ve lo de su grado e inferiores (el Maestro ve todo). Administra solo
/// el perfil Bibliotecario. Donante, proveedor y respaldo nunca se entregan en el catálogo.
/// </summary>
public static class PhysicalLibraryEndpoints
{
    private const int PageSize = 24;
    private const int MaxReportRows = 5000;

    public static IEndpointRouteBuilder MapPhysicalLibraryEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var group = endpoints.MapGroup("/api/biblioteca-fisica").WithTags("Biblioteca física").RequireAuthorization();
        group.MapGet("", ListAsync);
        group.MapPost("/libros", CreateBookAsync);
        group.MapPut("/libros/{id:guid}", UpdateBookAsync);
        group.MapPhysicalBookCoverEndpoints();
        group.MapPut("/ejemplares/{id:guid}", UpdateCopyAsync);
        group.MapPost("/ejemplares/{id:guid}/baja", RegisterWithdrawalAsync);
        group.MapPost("/ubicaciones", CreatePlaceAsync);
        group.MapPut("/ubicaciones/{id:guid}", UpdatePlaceAsync);
        group.MapPost("/carga", ImportAsync);
        group.MapGet("/reportes/{tipo}", ReportAsync);
        group.MapPhysicalLoanEndpoints();
        return endpoints;
    }

    private static bool CanManage(HttpContext http, IInstitutionalAccessService access)
        => LibraryMagazineMetadataAuthorization.IsLibrarianProfile(http.User, access);
    private static string? Subject(HttpContext http) => http.User.FindFirst("sub")?.Value;
    private static IResult Bad(string message) => Results.BadRequest(new { message });
    private static string Like(string text) => $"%{text.Replace("\\", "\\\\").Replace("%", "\\%").Replace("_", "\\_")}%";
    private static bool IsDuplicate(DbUpdateException ex) => ex.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation };

    private static async Task<IResult> ListAsync(string? q, Guid? ubicacion, int? grado, string? clase, int? pagina, HttpContext http, PmgmDbContext db,
        IInstitutionalAccessService access, IInstitutionalMemberContextResolver resolver, CancellationToken ct)
    {
        http.Response.Headers.CacheControl = "private, no-store";
        var manage = CanManage(http, access);
        // Sin ficha de Hermano vinculada no hay grado: no ve ningún libro (no se revela que existan).
        var degree = manage ? 3 : (await resolver.ResolveAsync(http.User, ct))?.EffectiveDegree ?? 0;
        var active = db.PhysicalBookCopies.AsNoTracking().Where(x => x.Status == PhysicalLibraryCodes.Active && x.Book.MinimumDegree <= degree);
        if (ubicacion is { } place) active = active.Where(x => x.PlaceId == place);
        if (grado is >= 1 and <= 3) active = active.Where(x => x.Book.MinimumDegree == grado);
        if (clase is not null)
        {
            if (!DeweyClassification.IsClass(clase)) return Bad(DeweyClassification.InvalidClass);
            var prefix = clase[0].ToString();
            active = active.Where(x => x.Book.DeweyNumber != null && x.Book.DeweyNumber.StartsWith(prefix));
        }
        if (PhysicalLibraryRules.Clean(q) is { } text)
        {
            var pattern = Like(text);
            active = manage && text.StartsWith("LIB-", StringComparison.OrdinalIgnoreCase) && int.TryParse(text[4..], out var number)
                ? active.Where(x => x.Number == number)
                : active.Where(x => EF.Functions.ILike(x.Book.Title, pattern, "\\") || EF.Functions.ILike(x.Book.Author, pattern, "\\"));
        }

        var books = db.PhysicalBooks.AsNoTracking().Where(b => active.Any(c => c.BookId == b.Id));
        var total = await books.CountAsync(ct);
        var pages = Math.Max(1, (int)Math.Ceiling(total / (double)PageSize));
        var page = Math.Clamp(pagina ?? 1, 1, pages);
        var rows = await books.OrderBy(x => x.Title).ThenBy(x => x.Id).Skip((page - 1) * PageSize).Take(PageSize).ToListAsync(ct);
        var ids = rows.Select(x => x.Id).ToArray();
        // El detalle muestra todas las ubicaciones del libro, aunque se haya filtrado por una.
        var copies = await db.PhysicalBookCopies.AsNoTracking().Include(x => x.Place)
            .Where(x => ids.Contains(x.BookId) && x.Status == PhysicalLibraryCodes.Active).OrderBy(x => x.Number).ToListAsync(ct);
        var copyIds = copies.Select(x => x.Id).ToArray();
        // Disponibilidad sin identidad: el catálogo nunca dice quién tiene el libro.
        var taken = await db.PhysicalBookLoans.AsNoTracking().Where(x => x.CopyId != null && copyIds.Contains(x.CopyId.Value) && PhysicalLoanEndpoints.HoldsCopy.Contains(x.Status))
            .Select(x => new { CopyId = x.CopyId!.Value, x.Status, x.DueOn }).ToDictionaryAsync(x => x.CopyId, ct);
        var places = await db.PhysicalLibraryPlaces.AsNoTracking().Where(x => manage || x.Active).OrderBy(x => x.Name).ToListAsync(ct);
        return Results.Ok(new
        {
            canManage = manage, degree, total, page, pageSize = PageSize,
            places = places.Select(PlaceDto),
            deweyClasses = DeweyClassification.Classes.Select(c => new { code = c.Code, name = c.Name }),
            items = rows.Select(b => new
            {
                b.Id, b.Title, b.Author, b.Description, b.Isbn, b.DeweyNumber, deweyClass = DeweyClassification.ClassOf(b.DeweyNumber), b.Publisher, b.PublicationYear, b.MinimumDegree, hasCover = b.CoverObjectKey != null, coverVersion = b.CoverVersion, coverAlt = b.CoverAlt,
                copies = copies.Where(c => c.BookId == b.Id).Select(c => new
                { c.Id, label = PhysicalLibraryCodes.Label(c.Number), c.PlaceId, place = c.Place.Name, c.Shelf, c.Condition,
                    availability = !taken.TryGetValue(c.Id, out var t) ? "available" : t.Status == PhysicalLoanStatus.Active ? "loaned" : "held", dueOn = t?.Status == PhysicalLoanStatus.Active ? t.DueOn : null })
            })
        });
    }

    private static object PlaceDto(PhysicalLibraryPlace x) => new { x.Id, x.Name, x.Active };

    private static async Task<IResult> CreateBookAsync(NewBookRequest request, HttpContext http, PmgmDbContext db, IInstitutionalAccessService access, CancellationToken ct)
    {
        if (!CanManage(http, access)) return Results.Forbid();
        var quantity = request.Quantity ?? 1;
        var error = PhysicalLibraryRules.ValidateBook(request.Fields) ?? PhysicalLibraryRules.ValidateCopy(request.Shelf, request.Condition)
            ?? PhysicalLibraryRules.ValidateAcquisition(request.Origin, request.AcquiredOn, request.OriginReference, quantity, DynamicAccessEndpoints.Today());
        if (error is not null) return Bad(error);
        if (!await db.PhysicalLibraryPlaces.AnyAsync(x => x.Id == request.PlaceId && x.Active, ct)) return Bad("Elija la ubicación (biblioteca física).");
        var key = PhysicalLibraryRules.WorkKey(request.Title!, request.Author!);
        var book = await db.PhysicalBooks.SingleOrDefaultAsync(x => x.WorkKey == key, ct);
        if (book is not null && book.MinimumDegree != request.MinimumDegree)
            return Results.Conflict(new { message = "Ese libro ya está registrado con otro grado. Corrija el grado o edite el libro existente." });
        if (book is null) db.PhysicalBooks.Add(book = NewBook(request.Fields, key, Subject(http)));
        var copies = AddCopies(db, book, request.PlaceId!.Value, request.Shelf, request.Condition!, request.Origin!, request.AcquiredOn, request.OriginReference, quantity, Subject(http));
        db.AuditEvents.Add(AuditEventFactory.Create(http, "biblioteca_fisica.libro.ingresado", nameof(PhysicalBook), book.Id.ToString(), null, AuditResults.Success,
            new { book.MinimumDegree, request.PlaceId, request.Origin, quantity }));
        try { await db.SaveChangesAsync(ct); }
        catch (DbUpdateException ex) when (IsDuplicate(ex)) { return Results.Conflict(new { message = "Otra persona acaba de registrar ese libro. Inténtelo de nuevo." }); }
        return Results.Ok(new { id = book.Id, labels = copies.Select(x => PhysicalLibraryCodes.Label(x.Number)) });
    }

    private static PhysicalBook NewBook(BookFields r, string key, string? subject)
    {
        var book = new PhysicalBook { Title = "", Author = "", WorkKey = key };
        Apply(book, r, subject);
        return book;
    }

    private static void Apply(PhysicalBook book, BookFields r, string? subject)
    {
        book.Title = PhysicalLibraryRules.Clean(r.Title)!; book.Author = PhysicalLibraryRules.Clean(r.Author)!;
        book.WorkKey = PhysicalLibraryRules.WorkKey(book.Title, book.Author);
        book.MinimumDegree = r.MinimumDegree!.Value; book.Description = r.Description?.Trim() is { Length: > 0 } d ? d : null;
        book.Isbn = PhysicalLibraryRules.Clean(r.Isbn); book.DeweyNumber = DeweyClassification.Clean(r.DeweyNumber); book.Publisher = PhysicalLibraryRules.Clean(r.Publisher); book.PublicationYear = r.PublicationYear;
        book.UpdatedAtUtc = DateTimeOffset.UtcNow; book.UpdatedBySubject = subject;
    }

    private static List<PhysicalBookCopy> AddCopies(PmgmDbContext db, PhysicalBook book, Guid placeId, string? shelf, string condition, string origin,
        DateOnly? on, string? reference, int quantity, string? subject)
    {
        var copies = Enumerable.Range(0, quantity).Select(_ => new PhysicalBookCopy
        {
            BookId = book.Id, PlaceId = placeId, Shelf = PhysicalLibraryRules.Clean(shelf), Condition = condition, Origin = origin, AcquiredOn = on,
            OriginReference = PhysicalLibraryRules.Clean(reference), CreatedBySubject = subject, UpdatedBySubject = subject
        }).ToList();
        db.PhysicalBookCopies.AddRange(copies);
        return copies;
    }

    private static async Task<IResult> UpdateBookAsync(Guid id, BookFields request, HttpContext http, PmgmDbContext db, IInstitutionalAccessService access, CancellationToken ct)
    {
        if (!CanManage(http, access)) return Results.Forbid();
        var book = await db.PhysicalBooks.SingleOrDefaultAsync(x => x.Id == id, ct);
        if (book is null) return Results.NotFound(new { message = "El libro no existe." });
        if (PhysicalLibraryRules.ValidateBook(request) is { } error) return Bad(error);
        var before = book.MinimumDegree;
        Apply(book, request, Subject(http));
        db.AuditEvents.Add(AuditEventFactory.Create(http, "biblioteca_fisica.libro.editado", nameof(PhysicalBook), id.ToString(), null, AuditResults.Success,
            new { degreeBefore = before, degreeAfter = book.MinimumDegree }));
        try { await db.SaveChangesAsync(ct); }
        catch (DbUpdateException ex) when (IsDuplicate(ex)) { return Results.Conflict(new { message = "Ya existe otro libro con ese título y autor." }); }
        return Results.Ok(new { id });
    }

    private static async Task<IResult> UpdateCopyAsync(Guid id, UpdateCopyRequest request, HttpContext http, PmgmDbContext db, IInstitutionalAccessService access, CancellationToken ct)
    {
        if (!CanManage(http, access)) return Results.Forbid();
        var copy = await db.PhysicalBookCopies.SingleOrDefaultAsync(x => x.Id == id, ct);
        if (copy is null) return Results.NotFound(new { message = "El ejemplar no existe." });
        if (copy.Status != PhysicalLibraryCodes.Active) return Results.Conflict(new { message = "Un libro dado de baja no se puede modificar." });
        if (PhysicalLibraryRules.ValidateCopy(request.Shelf, request.Condition) is { } error) return Bad(error);
        if (request.PlaceId != copy.PlaceId && !await db.PhysicalLibraryPlaces.AnyAsync(x => x.Id == request.PlaceId && x.Active, ct)) return Bad("Elija la ubicación (biblioteca física).");
        var before = new { copy.PlaceId, copy.Shelf, copy.Condition };
        copy.PlaceId = request.PlaceId!.Value; copy.Shelf = PhysicalLibraryRules.Clean(request.Shelf); copy.Condition = request.Condition!;
        copy.UpdatedAtUtc = DateTimeOffset.UtcNow; copy.UpdatedBySubject = Subject(http);
        db.AuditEvents.Add(AuditEventFactory.Create(http, "biblioteca_fisica.ejemplar.editado", nameof(PhysicalBookCopy), id.ToString(), null, AuditResults.Success,
            new { before, after = new { copy.PlaceId, copy.Shelf, copy.Condition } }));
        await db.SaveChangesAsync(ct);
        return Results.Ok(new { id });
    }

    private static async Task<IResult> RegisterWithdrawalAsync(Guid id, WithdrawCopyRequest request, HttpContext http, PmgmDbContext db, IInstitutionalAccessService access, CancellationToken ct)
    {
        if (!CanManage(http, access)) return Results.Forbid();
        var copy = await db.PhysicalBookCopies.AsNoTracking().SingleOrDefaultAsync(x => x.Id == id, ct);
        if (copy is null) return Results.NotFound(new { message = "El ejemplar no existe." });
        if (PhysicalLibraryRules.ValidateWithdrawal(request, copy.AcquiredOn, DynamicAccessEndpoints.Today()) is { } error) return Bad(error);
        var note = PhysicalLibraryRules.Clean(request.Note); var subject = Subject(http); var now = DateTimeOffset.UtcNow;
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        await PhysicalLoanEndpoints.LockCopyAsync(db, id, ct);
        if (await db.PhysicalBookLoans.AnyAsync(x => x.CopyId == id && PhysicalLoanEndpoints.HoldsCopy.Contains(x.Status), ct))
            return Results.Conflict(new { message = "El libro está prestado o apartado: registre primero su devolución o anule el pedido." });
        // Condicional: dos bajas simultáneas del mismo ejemplar no se pisan.
        var changed = await db.PhysicalBookCopies.Where(x => x.Id == id && x.Status == PhysicalLibraryCodes.Active).ExecuteUpdateAsync(s => s
            .SetProperty(x => x.Status, PhysicalLibraryCodes.Withdrawn).SetProperty(x => x.WithdrawnOn, request.On).SetProperty(x => x.WithdrawalKind, request.Kind)
            .SetProperty(x => x.WithdrawalNote, note).SetProperty(x => x.UpdatedAtUtc, now).SetProperty(x => x.UpdatedBySubject, subject), ct);
        if (changed == 0) return Results.Conflict(new { message = "El libro ya fue dado de baja." });
        db.AuditEvents.Add(AuditEventFactory.Create(http, "biblioteca_fisica.ejemplar.baja", nameof(PhysicalBookCopy), id.ToString(), null, AuditResults.Success,
            new { request.Kind, request.On }));
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return Results.Ok(new { id });
    }

    private static async Task<IResult> CreatePlaceAsync(PlaceRequest request, HttpContext http, PmgmDbContext db, IInstitutionalAccessService access, CancellationToken ct)
    {
        if (!CanManage(http, access)) return Results.Forbid();
        if (PhysicalLibraryRules.Clean(request.Name) is not { Length: >= 2 and <= 80 } name) return Bad("Escriba el nombre de la ubicación (2 a 80 caracteres).");
        var place = new PhysicalLibraryPlace { Name = name, NameKey = PhysicalLibraryRules.Key(name), UpdatedBySubject = Subject(http) };
        db.PhysicalLibraryPlaces.Add(place);
        db.AuditEvents.Add(AuditEventFactory.Create(http, "biblioteca_fisica.ubicacion.creada", nameof(PhysicalLibraryPlace), place.Id.ToString(), null, AuditResults.Success, new { place.Name }));
        try { await db.SaveChangesAsync(ct); }
        catch (DbUpdateException ex) when (IsDuplicate(ex)) { return Results.Conflict(new { message = "Ya existe una ubicación con ese nombre." }); }
        return Results.Ok(PlaceDto(place));
    }

    private static async Task<IResult> UpdatePlaceAsync(Guid id, PlaceRequest request, HttpContext http, PmgmDbContext db, IInstitutionalAccessService access, CancellationToken ct)
    {
        if (!CanManage(http, access)) return Results.Forbid();
        var place = await db.PhysicalLibraryPlaces.SingleOrDefaultAsync(x => x.Id == id, ct);
        if (place is null) return Results.NotFound(new { message = "La ubicación no existe." });
        if (PhysicalLibraryRules.Clean(request.Name) is not { Length: >= 2 and <= 80 } name) return Bad("Escriba el nombre de la ubicación (2 a 80 caracteres).");
        if (request.Active == false && place.Active && await db.PhysicalBookCopies.AnyAsync(x => x.PlaceId == id && x.Status == PhysicalLibraryCodes.Active, ct))
            return Results.Conflict(new { message = "Tiene libros: trasládelos a otra ubicación antes de desactivarla." });
        place.Name = name; place.NameKey = PhysicalLibraryRules.Key(name); place.Active = request.Active ?? place.Active;
        place.UpdatedAtUtc = DateTimeOffset.UtcNow; place.UpdatedBySubject = Subject(http);
        db.AuditEvents.Add(AuditEventFactory.Create(http, "biblioteca_fisica.ubicacion.editada", nameof(PhysicalLibraryPlace), id.ToString(), null, AuditResults.Success, new { place.Name, place.Active }));
        try { await db.SaveChangesAsync(ct); }
        catch (DbUpdateException ex) when (IsDuplicate(ex)) { return Results.Conflict(new { message = "Ya existe una ubicación con ese nombre." }); }
        return Results.Ok(PlaceDto(place));
    }

    /// <summary>Revisa la planilla completa y solo la aplica si todas las filas están correctas (todo o nada).</summary>
    private static async Task<IResult> ImportAsync(ImportRequest request, HttpContext http, PmgmDbContext db, IInstitutionalAccessService access, CancellationToken ct)
    {
        if (!CanManage(http, access)) return Results.Forbid();
        var rows = request.Rows ?? [];
        if (rows.Length is < 1 or > PhysicalLibraryRules.MaxImportRows || rows.Any(x => x is null)) return Bad($"La planilla debe tener entre 1 y {PhysicalLibraryRules.MaxImportRows} filas.");
        var today = DynamicAccessEndpoints.Today();
        var places = await db.PhysicalLibraryPlaces.Where(x => x.Active).ToDictionaryAsync(x => x.NameKey, ct);
        var books = await db.PhysicalBooks.ToDictionaryAsync(x => x.WorkKey, ct);
        var errors = new List<object>(); var copies = 0; var created = 0;
        for (var i = 0; i < rows.Length; i++)
        {
            var row = rows[i];
            var fields = new BookFields(row.Title, row.Author, PhysicalLibraryRules.ParseDegree(row.Degree));
            var origin = PhysicalLibraryRules.ParseOrigin(row.Origin);
            var quantity = PhysicalLibraryRules.Clean(row.Quantity) is not { } n ? 1 : int.TryParse(n, out var parsed) ? parsed : 0;
            var dateOk = PhysicalLibraryRules.TryParseDate(row.AcquiredOn, out var on);
            var place = PhysicalLibraryRules.Clean(row.Place) is { } p ? places.GetValueOrDefault(PhysicalLibraryRules.Key(p)) : null;
            var error = PhysicalLibraryRules.ValidateBook(fields) ?? PhysicalLibraryRules.ValidateCopy(row.Shelf, "good")
                ?? (place is null ? "La ubicación no existe. Créela primero en «Ubicaciones»." : null)
                ?? (dateOk ? null : "La fecha debe escribirse como 25-12-2026.")
                ?? PhysicalLibraryRules.ValidateAcquisition(origin, on, null, quantity, today);
            PhysicalBook? book = null;
            if (error is null && books.TryGetValue(PhysicalLibraryRules.WorkKey(row.Title!, row.Author!), out book) && book.MinimumDegree != fields.MinimumDegree)
                error = "Ese libro ya figura con otro grado.";
            if (error is not null) { errors.Add(new { row = i + 1, title = PhysicalLibraryRules.Clean(row.Title), message = error }); continue; }
            if (book is null)
            {
                var key = PhysicalLibraryRules.WorkKey(row.Title!, row.Author!);
                books[key] = book = NewBook(fields, key, Subject(http)); created++;
                db.PhysicalBooks.Add(book);
            }
            AddCopies(db, book, place!.Id, row.Shelf, "good", origin!, on, null, quantity, Subject(http));
            copies += quantity;
        }

        var apply = request.Apply && errors.Count == 0;
        if (apply)
        {
            db.AuditEvents.Add(AuditEventFactory.Create(http, "biblioteca_fisica.carga.aplicada", nameof(PhysicalBook), "carga", null, AuditResults.Success, new { rows = rows.Length, created, copies }));
            try { await db.SaveChangesAsync(ct); }
            catch (DbUpdateException ex) when (IsDuplicate(ex)) { return Results.Conflict(new { message = "El catálogo cambió mientras se cargaba. Revise la planilla de nuevo; no se guardó nada." }); }
        }
        return Results.Ok(new { applied = apply, rows = rows.Length, newBooks = created, copies, errors });
    }

    private static async Task<IResult> ReportAsync(string tipo, Guid? ubicacion, DateOnly? desde, DateOnly? hasta, HttpContext http, PmgmDbContext db, IInstitutionalAccessService access, CancellationToken ct)
    {
        if (!CanManage(http, access)) return Results.Forbid();
        http.Response.Headers.CacheControl = "private, no-store";
        var all = db.PhysicalBookCopies.AsNoTracking().Where(x => ubicacion == null || x.PlaceId == ubicacion);
        var inventory = all.Where(x => x.Status == PhysicalLibraryCodes.Active);
        // Un libro nuevo que después se dio de baja sigue contando como ingreso del período.
        var added = all.Where(x => x.AcquiredOn != null && (desde == null || x.AcquiredOn >= desde) && (hasta == null || x.AcquiredOn <= hasta));
        var withdrawn = all.Where(x => x.Status == PhysicalLibraryCodes.Withdrawn && (desde == null || x.WithdrawnOn >= desde) && (hasta == null || x.WithdrawnOn <= hasta));
        var loans = db.PhysicalBookLoans.AsNoTracking().Where(x => ubicacion == null || x.PlaceId == ubicacion);
        var current = loans.Where(x => x.Status == PhysicalLoanStatus.Active);
        var recent = loans.Where(x => x.LoanedOn != null && x.Status != PhysicalLoanStatus.Cancelled && (desde == null || x.LoanedOn >= desde) && (hasta == null || x.LoanedOn <= hasta));
        async Task<object> CountsAsync() => new
        {
            inventario = await inventory.CountAsync(ct), prestamos = await current.CountAsync(ct), ultimos = await recent.CountAsync(ct), nuevos = await added.CountAsync(ct), bajas = await withdrawn.CountAsync(ct)
        };
        if (tipo is "prestamos" or "ultimos")
        {
            var lent = await PhysicalLoanEndpoints.ReportRowsAsync(tipo, tipo == "prestamos" ? current : recent, db, MaxReportRows, ct);
            return Results.Ok(new { counts = await CountsAsync(), truncated = lent.Count == MaxReportRows, items = lent });
        }
        var query = tipo switch
        {
            "inventario" => inventory.OrderBy(x => x.Number),
            "nuevos" => added.OrderByDescending(x => x.AcquiredOn).ThenByDescending(x => x.Number),
            "bajas" => withdrawn.OrderByDescending(x => x.WithdrawnOn).ThenByDescending(x => x.Number),
            _ => null
        };
        if (query is null) return Results.NotFound(new { message = "Ese reporte no existe." });
        var rows = await query.Take(MaxReportRows).Select(x => new
        {
            x.Id, x.Number, x.Book.Title, x.Book.Author, x.Book.MinimumDegree, Place = x.Place.Name, x.Shelf, x.Condition, x.Origin, x.AcquiredOn,
            x.OriginReference, x.Status, x.WithdrawnOn, x.WithdrawalKind, x.WithdrawalNote,
            Loan = db.PhysicalBookLoans.Where(l => l.CopyId == x.Id && PhysicalLoanEndpoints.HoldsCopy.Contains(l.Status)).Select(l => new { l.Status, l.DueOn }).FirstOrDefault()
        }).ToListAsync(ct);
        return Results.Ok(new
        {
            counts = await CountsAsync(),
            truncated = rows.Count == MaxReportRows,
            items = rows.Select(x => new
            {
                x.Id, label = PhysicalLibraryCodes.Label(x.Number), x.Title, x.Author, x.MinimumDegree, x.Place, x.Shelf, x.Condition, x.Origin,
                x.AcquiredOn, x.OriginReference, x.Status, x.WithdrawnOn, x.WithdrawalKind, x.WithdrawalNote,
                availability = x.Loan == null ? "available" : x.Loan.Status == PhysicalLoanStatus.Active ? "loaned" : "held", dueOn = x.Loan?.DueOn
            })
        });
    }
}
