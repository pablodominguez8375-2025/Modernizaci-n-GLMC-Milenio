using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using PMGM.Api.Data;
using PMGM.Api.Modules.Audit;
using PMGM.Api.Modules.Authorization;

namespace PMGM.Api.Modules.Museum;

/// <summary>
/// Museo de la Orden y, con el mismo motor, Novedades de Comunicaciones (<see cref="PublicationArea"/>). Lectura: todo Hermano activo ve lo publicado para su grado (o inferior). Administración: solo el perfil
/// «Administración de Museo» (y Gran Logia Admin). Los Hermanos no comentan: es solo lectura.
/// </summary>
public static class MuseumEndpoints
{
    public static IEndpointRouteBuilder MapMuseumEndpoints(this IEndpointRouteBuilder endpoints)
    {
        MapArea(endpoints.MapGroup(PublicationArea.MuseumRoute).WithTags("Museo").RequireAuthorization());
        MapArea(endpoints.MapGroup(PublicationArea.OrderNewsRoute).WithTags("Novedades de Comunicaciones").RequireAuthorization());
        endpoints.MapMuseumFileEndpoints();
        return endpoints;
    }

    private static void MapArea(RouteGroupBuilder group)
    {
        group.MapGet("", ListAsync);
        group.MapGet("/gestion", ListForManagementAsync);
        group.MapGet("/{id:guid}", GetAsync);
        group.MapPost("", CreateAsync);
        group.MapPut("/{id:guid}", UpdateAsync);
        group.MapPost("/{id:guid}/publicar", PublishAsync);
        group.MapPost("/{id:guid}/despublicar", UnpublishAsync);
        group.MapDelete("/{id:guid}", DeleteAsync);
    }

    private static Task<PublicationRights> RightsAsync(
        HttpContext http, IInstitutionalAccessService access, IInstitutionalMemberContextResolver resolver, PmgmDbContext db, CancellationToken ct)
        => PublicationArea.Of(http).RightsAsync(http, access, resolver, db, ct);

    private static object Card(MuseumEntry x) => new
    {
        x.Id, x.Kind, x.Title, x.Summary, x.Category, x.BirthYear, x.DeathYear, x.EventYear, x.EventYearEnd, x.EventNote,
        x.MeetingStartsAtUtc, x.MeetingEndsAtUtc, x.MeetingPlace,
        x.MinimumDegree, x.ImagePlacement, x.Status, x.PublishedAtUtc
    };

    private static object Detail(MuseumEntry x) => new
    {
        x.Id, x.Kind, x.Title, x.Summary, x.Body, x.Sources, x.Category, x.BirthYear, x.DeathYear, x.EventYear, x.EventYearEnd, x.EventNote,
        x.MeetingStartsAtUtc, x.MeetingEndsAtUtc, x.MeetingPlace,
        x.MinimumDegree, x.ImagePlacement, x.Status, x.PublishedAtUtc, x.NotifiedAtUtc, x.UpdatedAtUtc
    };

    private static async Task<IResult> ListAsync(
        string? kind, HttpContext http, PmgmDbContext db, IInstitutionalAccessService access,
        IInstitutionalMemberContextResolver resolver, CancellationToken ct)
    {
        var rights = await RightsAsync(http, access, resolver, db, ct);
        if (rights.Degree is not { } degree) return Results.Forbid();
        http.Response.Headers.CacheControl = "private, no-store";
        var query = PublicationArea.Of(http).Entries(db).AsNoTracking()
            .Where(x => x.Status == MuseumCodes.Status.Published && x.MinimumDegree <= degree);
        if (kind is not null)
        {
            if (!PublicationArea.Of(http).Kinds.Contains(kind)) return Results.BadRequest(new { message = "Tipo de contenido desconocido." });
            query = query.Where(x => x.Kind == kind);
        }

        var rows = await query.OrderByDescending(x => x.PublishedAtUtc).Take(500).ToListAsync(ct);
        return Results.Ok(new { items = rows.Select(Card), rights = rights.Dto });
    }

    /// <summary>Listado de administración con filtros (tipo, estado, grado), búsqueda por título/resumen y paginación en el servidor.</summary>
    private static async Task<IResult> ListForManagementAsync(
        string? tipo, string? estado, int? grado, string? q, int? pagina, int? tamano,
        HttpContext http, PmgmDbContext db, IInstitutionalAccessService access, IInstitutionalMemberContextResolver resolver, CancellationToken ct)
    {
        var rights = await RightsAsync(http, access, resolver, db, ct);
        if (!rights.Can("view")) return Results.Forbid();
        http.Response.Headers.CacheControl = "private, no-store";
        var query = PublicationArea.Of(http).Entries(db).AsNoTracking().AsQueryable();
        if (!rights.Manage) query = query.Where(x => x.MinimumDegree <= rights.Degree);
        if (!string.IsNullOrWhiteSpace(tipo)) query = query.Where(x => x.Kind == tipo);
        if (!string.IsNullOrWhiteSpace(estado)) query = query.Where(x => x.Status == estado);
        if (grado is >= 1 and <= 3) query = query.Where(x => x.MinimumDegree == grado);
        var text = q?.Trim();
        if (!string.IsNullOrEmpty(text))
        {
            var pattern = $"%{text.Replace("\\", "\\\\").Replace("%", "\\%").Replace("_", "\\_")}%";
            query = query.Where(x => EF.Functions.ILike(x.Title, pattern) || (x.Summary != null && EF.Functions.ILike(x.Summary, pattern)));
        }
        var size = Math.Clamp(tamano ?? 10, 1, 50);
        var total = await query.CountAsync(ct);
        var pages = Math.Max(1, (int)Math.Ceiling(total / (double)size));
        var page = Math.Clamp(pagina ?? 1, 1, pages);
        var rows = await query.OrderByDescending(x => x.UpdatedAtUtc).Skip((page - 1) * size).Take(size).ToListAsync(ct);
        return Results.Ok(new { items = rows.Select(Detail), total, page, pageSize = size, rights = rights.Dto });
    }

    private static async Task<IResult> GetAsync(
        Guid id, HttpContext http, PmgmDbContext db, IInstitutionalAccessService access,
        IInstitutionalMemberContextResolver resolver, CancellationToken ct)
    {
        var rights = await RightsAsync(http, access, resolver, db, ct);
        if (rights.Degree is not { } degree) return Results.Forbid();
        http.Response.Headers.CacheControl = "private, no-store";
        var entry = await PublicationArea.Of(http).Entries(db).AsNoTracking().SingleOrDefaultAsync(x => x.Id == id, ct);
        // Un borrador, un contenido retirado o de un grado superior se ve como inexistente para quien no administra.
        if (entry is null || (!rights.SeesDraft(entry) && (entry.Status != MuseumCodes.Status.Published || entry.MinimumDegree > degree)))
            return Results.NotFound(new { message = "El contenido no existe." });
        return Results.Ok(Detail(entry));
    }

    private static async Task<IResult> CreateAsync(
        MuseumEntryRequest request, HttpContext http, PmgmDbContext db, IInstitutionalAccessService access, IInstitutionalMemberContextResolver resolver, CancellationToken ct)
    {
        var rights = await RightsAsync(http, access, resolver, db, ct);
        if (!rights.Can("create")) return Results.Forbid();
        var area = PublicationArea.Of(http);
        // En Novedades el tipo es siempre el mismo; en el Museo no se puede crear una novedad de Comunicaciones.
        if (area == PublicationArea.OrderNews) request = request with { Kind = MuseumCodes.Kind.OrderNews };
        else if (request.Kind == MuseumCodes.Kind.OrderNews) request = request with { Kind = null };
        var error = MuseumRules.Validate(request);
        if (error is not null) return Results.BadRequest(new { message = error });
        // La Historia del Museo es una sola página: si ya existe, se edita en lugar de crear otra.
        if (request.Kind == MuseumCodes.Kind.MuseumHistory && await db.MuseumEntries.AnyAsync(x => x.Kind == MuseumCodes.Kind.MuseumHistory, ct))
            return Results.BadRequest(new { message = MuseumRules.HistoryExists });
        if (!rights.Manage && (request.MinimumDegree ?? 1) > rights.Degree) return Results.BadRequest(new { message = "Puede preparar novedades hasta su propio grado." });
        var subject = http.User.FindFirstValue("sub");
        var entry = new MuseumEntry { Kind = request.Kind!, Title = request.Title!.Trim(), CreatedBySubject = subject, UpdatedBySubject = subject };
        MuseumRules.Apply(entry, request);
        db.MuseumEntries.Add(entry);
        db.AuditEvents.Add(AuditEventFactory.Create(http, $"{PublicationArea.Of(http).AuditPrefix}.contenido.creado", nameof(MuseumEntry), entry.Id.ToString(), null, AuditResults.Success,
            new { entry.Kind, entry.MinimumDegree }));
        try { await db.SaveChangesAsync(ct); }
        catch (DbUpdateException ex) when (ex.InnerException is Npgsql.PostgresException { SqlState: Npgsql.PostgresErrorCodes.UniqueViolation })
        {
            return Results.BadRequest(new { message = MuseumRules.HistoryExists });
        }
        return Results.Ok(Detail(entry));
    }

    private static async Task<IResult> UpdateAsync(
        Guid id, MuseumEntryRequest request, HttpContext http, PmgmDbContext db, IInstitutionalAccessService access, IInstitutionalMemberContextResolver resolver, CancellationToken ct)
    {
        var rights = await RightsAsync(http, access, resolver, db, ct);
        if (!rights.Can("edit")) return Results.Forbid();
        var entry = await PublicationArea.Of(http).Entries(db).SingleOrDefaultAsync(x => x.Id == id, ct);
        if (entry is null) return Results.NotFound(new { message = "El contenido no existe." });
        if (!rights.SeesDraft(entry)) return Results.NotFound(new { message = "El contenido no existe." });
        if (!rights.CanChange(entry, "edit")) return Results.Forbid();
        if (request.Kind is not null && request.Kind != entry.Kind) return Results.BadRequest(new { message = "No se puede cambiar el tipo de un contenido ya creado." });
        var error = MuseumRules.Validate(request with { Kind = entry.Kind });
        if (error is not null) return Results.BadRequest(new { message = error });
        if (!rights.Manage && (request.MinimumDegree ?? 1) > rights.Degree) return Results.BadRequest(new { message = "Puede preparar novedades hasta su propio grado." });
        var before = new { entry.MinimumDegree, entry.Status };
        MuseumRules.Apply(entry, request with { Kind = entry.Kind });
        entry.UpdatedBySubject = http.User.FindFirstValue("sub");
        db.AuditEvents.Add(AuditEventFactory.Create(http, $"{PublicationArea.Of(http).AuditPrefix}.contenido.editado", nameof(MuseumEntry), id.ToString(), null, AuditResults.Success,
            new { before, after = new { entry.MinimumDegree, entry.Status } }));
        await db.SaveChangesAsync(ct);
        return Results.Ok(Detail(entry));
    }

    private static async Task<IResult> PublishAsync(
        Guid id, PublishMuseumRequest? request, HttpContext http, PmgmDbContext db, IInstitutionalAccessService access,
        IMuseumAnnouncer announcer, CancellationToken ct)
    {
        if (!PublicationArea.Of(http).CanManage(access, http.User)) return Results.Forbid();
        var entry = await PublicationArea.Of(http).Entries(db).SingleOrDefaultAsync(x => x.Id == id, ct);
        if (entry is null) return Results.NotFound(new { message = "El contenido no existe." });
        if (entry.Status != MuseumCodes.Status.Published)
        {
            entry.Status = MuseumCodes.Status.Published;
            entry.PublishedAtUtc ??= DateTimeOffset.UtcNow;
            entry.UpdatedAtUtc = DateTimeOffset.UtcNow;
            entry.UpdatedBySubject = http.User.FindFirstValue("sub");
        }

        var notify = request?.Notify == true && entry.NotifiedAtUtc is null;
        db.AuditEvents.Add(AuditEventFactory.Create(http, $"{PublicationArea.Of(http).AuditPrefix}.contenido.publicado", nameof(MuseumEntry), id.ToString(), null, AuditResults.Success,
            new { entry.Kind, entry.MinimumDegree, notify }));
        await db.SaveChangesAsync(ct);

        MuseumAnnouncementResult? announced = null;
        if (notify)
        {
            announced = await announcer.AnnounceAsync(entry, ct);
            entry.NotifiedAtUtc = DateTimeOffset.UtcNow;
            await db.SaveChangesAsync(ct);
        }

        return Results.Ok(new { entry = Detail(entry), announced });
    }

    private static async Task<IResult> UnpublishAsync(
        Guid id, HttpContext http, PmgmDbContext db, IInstitutionalAccessService access, CancellationToken ct)
    {
        if (!PublicationArea.Of(http).CanManage(access, http.User)) return Results.Forbid();
        var entry = await PublicationArea.Of(http).Entries(db).SingleOrDefaultAsync(x => x.Id == id, ct);
        if (entry is null) return Results.NotFound(new { message = "El contenido no existe." });
        if (entry.Status == MuseumCodes.Status.Published)
        {
            entry.Status = MuseumCodes.Status.Unpublished;
            entry.UpdatedAtUtc = DateTimeOffset.UtcNow;
            entry.UpdatedBySubject = http.User.FindFirstValue("sub");
            db.AuditEvents.Add(AuditEventFactory.Create(http, $"{PublicationArea.Of(http).AuditPrefix}.contenido.despublicado", nameof(MuseumEntry), id.ToString(), null, AuditResults.Success,
                new { entry.Kind }));
            await db.SaveChangesAsync(ct);
        }

        return Results.Ok(Detail(entry));
    }

    private static async Task<IResult> DeleteAsync(
        Guid id, HttpContext http, PmgmDbContext db, IInstitutionalAccessService access, IInstitutionalMemberContextResolver resolver,
        PMGM.Api.Modules.DocumentManagement.IDocumentObjectStore objectStore, CancellationToken ct)
    {
        var rights = await RightsAsync(http, access, resolver, db, ct);
        if (!rights.Can("delete")) return Results.Forbid();
        var entry = await PublicationArea.Of(http).Entries(db).SingleOrDefaultAsync(x => x.Id == id, ct);
        if (entry is null) return Results.NotFound(new { message = "El contenido no existe." });
        if (!rights.SeesDraft(entry)) return Results.NotFound(new { message = "El contenido no existe." });
        if (!rights.CanChange(entry, "delete")) return Results.Forbid();
        if (entry.Status == MuseumCodes.Status.Published)
            return Results.Conflict(new { message = "Despublique el contenido antes de eliminarlo." });
        var keys = await db.MuseumFiles.Where(x => x.EntryId == id).Select(x => x.ObjectKey).ToListAsync(ct);
        db.MuseumEntries.Remove(entry);
        db.AuditEvents.Add(AuditEventFactory.Create(http, $"{PublicationArea.Of(http).AuditPrefix}.contenido.eliminado", nameof(MuseumEntry), id.ToString(), null, AuditResults.Success,
            new { entry.Kind }));
        await db.SaveChangesAsync(ct);
        foreach (var key in keys)
        {
            try { await objectStore.DeleteAsync(key, ct); }
            catch (Exception ex) when (ex is not OperationCanceledException) { /* el objeto huérfano no afecta al Museo */ }
        }

        return Results.Ok(new { deleted = true });
    }
}

public sealed record PublishMuseumRequest(bool Notify);
