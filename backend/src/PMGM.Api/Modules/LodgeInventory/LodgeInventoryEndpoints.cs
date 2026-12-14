using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using PMGM.Api.Data;
using PMGM.Api.Modules.Audit;
using PMGM.Api.Modules.Authorization;
using PMGM.Api.Modules.LodgeInventory.Entities;

namespace PMGM.Api.Modules.LodgeInventory;

/// <summary>
/// Inventario del Taller: lo lleva el Maestro de Ceremonias (alta, edición de estado, baja); lo consultan Venerable,
/// Tesorería, Orador y Gran Orador. No es la Memoria Anual: es el registro vivo que luego la alimentará (T34–T36).
/// </summary>
public static class LodgeInventoryEndpoints
{
    public static IEndpointRouteBuilder MapLodgeInventoryEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var group = endpoints.MapGroup("/api/inventario/talleres/{organizationId:guid}/bienes")
            .WithTags("Inventario del Taller")
            .RequireAuthorization();
        group.MapGet("", ListItemsAsync);
        group.MapPost("", CreateItemAsync);
        group.MapPut("/{itemId:guid}", UpdateItemAsync);
        group.MapPost("/{itemId:guid}/baja", RegisterDisposalAsync);
        return endpoints;
    }

    private static async Task<IResult> ListItemsAsync(Guid organizationId, string? estado, HttpContext http, PmgmDbContext db,
        IInstitutionalAccessService access, CancellationToken ct)
    {
        if (!access.CanReadLodgeInventory(http.User, organizationId)) return Results.Forbid();
        http.Response.Headers.CacheControl = "private, no-store";
        var query = db.LodgeInventoryItems.AsNoTracking().Where(x => x.OrganizationId == organizationId);
        query = estado switch
        {
            "baja" => query.Where(x => x.Status == LodgeInventoryCodes.Disposed),
            "todos" => query,
            _ => query.Where(x => x.Status == LodgeInventoryCodes.Active)
        };
        var items = await query.OrderBy(x => x.Category).ThenBy(x => x.Name).ThenBy(x => x.CreatedAtUtc).Take(2000).ToListAsync(ct);
        var counts = await db.LodgeInventoryItems.AsNoTracking().Where(x => x.OrganizationId == organizationId)
            .GroupBy(x => x.Status).Select(g => new { g.Key, Count = g.Count(), Units = g.Sum(x => x.Quantity) }).ToListAsync(ct);
        return Results.Ok(new
        {
            canManage = access.CanManageLodgeInventory(http.User, organizationId),
            activeItems = counts.FirstOrDefault(x => x.Key == LodgeInventoryCodes.Active)?.Count ?? 0,
            activeUnits = counts.FirstOrDefault(x => x.Key == LodgeInventoryCodes.Active)?.Units ?? 0,
            disposedItems = counts.FirstOrDefault(x => x.Key == LodgeInventoryCodes.Disposed)?.Count ?? 0,
            items = items.Select(ToDto)
        });
    }

    private static async Task<IResult> CreateItemAsync(Guid organizationId, InventoryItemRequest request, HttpContext http, PmgmDbContext db,
        IInstitutionalAccessService access, IAuditService audit, CancellationToken ct)
    {
        if (!access.CanManageLodgeInventory(http.User, organizationId)) return Results.Forbid();
        if (!await db.Organizations.AnyAsync(x => x.Id == organizationId && x.Type == "workshop", ct))
            return Results.NotFound(new { message = "El Taller no existe." });
        var error = Validate(request, creating: true);
        if (error is not null) return Bad(error);
        var item = new LodgeInventoryItem
        {
            OrganizationId = organizationId, Name = request.Name!.Trim(), Description = Clean(request.Description),
            Category = request.Category!, Quantity = request.Quantity ?? 1, Condition = request.Condition!,
            AcquisitionKind = request.AcquisitionKind!, AcquiredOn = request.AcquisitionKind == LodgeInventoryCodes.Initial ? null : request.AcquiredOn,
            EvidenceReference = Clean(request.EvidenceReference), Status = LodgeInventoryCodes.Active, CreatedBySubject = Subject(http.User)
        };
        db.LodgeInventoryItems.Add(item);
        audit.Add(http, "inventory.item.created", nameof(LodgeInventoryItem), item.Id.ToString(), organizationId, AuditResults.Success,
            new { item.Category, item.Quantity, item.AcquisitionKind, item.AcquiredOn });
        await db.SaveChangesAsync(ct);
        return Results.Created($"/api/inventario/talleres/{organizationId}/bienes/{item.Id}", ToDto(item));
    }

    private static async Task<IResult> UpdateItemAsync(Guid organizationId, Guid itemId, InventoryItemRequest request, HttpContext http,
        PmgmDbContext db, IInstitutionalAccessService access, IAuditService audit, CancellationToken ct)
    {
        if (!access.CanManageLodgeInventory(http.User, organizationId)) return Results.Forbid();
        var item = await db.LodgeInventoryItems.SingleOrDefaultAsync(x => x.Id == itemId && x.OrganizationId == organizationId, ct);
        if (item is null) return Results.NotFound(new { message = "El bien no existe en este Taller." });
        if (item.Status != LodgeInventoryCodes.Active) return Results.Conflict(new { message = "Un bien dado de baja no se puede modificar." });
        var error = Validate(request, creating: false);
        if (error is not null) return Bad(error);
        item.Name = request.Name!.Trim(); item.Description = Clean(request.Description); item.Category = request.Category!;
        item.Quantity = request.Quantity ?? item.Quantity; item.Condition = request.Condition!;
        item.EvidenceReference = Clean(request.EvidenceReference);
        item.UpdatedBySubject = Subject(http.User); item.UpdatedAtUtc = DateTimeOffset.UtcNow;
        audit.Add(http, "inventory.item.updated", nameof(LodgeInventoryItem), item.Id.ToString(), organizationId, AuditResults.Success,
            new { item.Category, item.Quantity, item.Condition });
        await db.SaveChangesAsync(ct);
        return Results.Ok(ToDto(item));
    }

    private static async Task<IResult> RegisterDisposalAsync(Guid organizationId, Guid itemId, InventoryDisposalRequest request, HttpContext http,
        PmgmDbContext db, IInstitutionalAccessService access, IAuditService audit, CancellationToken ct)
    {
        if (!access.CanManageLodgeInventory(http.User, organizationId)) return Results.Forbid();
        var item = await db.LodgeInventoryItems.SingleOrDefaultAsync(x => x.Id == itemId && x.OrganizationId == organizationId, ct);
        if (item is null) return Results.NotFound(new { message = "El bien no existe en este Taller." });
        if (item.Status != LodgeInventoryCodes.Active) return Results.Conflict(new { message = "El bien ya fue dado de baja." });
        if (!LodgeInventoryCodes.DisposalKinds.Contains(request.DisposalKind ?? string.Empty))
            return Bad("El motivo de la baja debe ser deterioro, donación a otro Taller o extravío.");
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        if (request.DisposedOn is not { } date || date > today.AddDays(1) || date < new DateOnly(1900, 1, 1))
            return Bad("Indique una fecha de baja válida (no futura).");
        if (item.AcquiredOn is { } acquired && date < acquired) return Bad("La baja no puede ser anterior a la adquisición.");
        var note = Clean(request.DisposalNote);
        if (note is { Length: > 500 }) return Bad("La nota de la baja admite hasta 500 caracteres.");
        if (request.DisposalKind == "donation" && note is null) return Bad("Indique a qué Taller se donó el bien.");
        item.Status = LodgeInventoryCodes.Disposed; item.DisposedOn = date; item.DisposalKind = request.DisposalKind; item.DisposalNote = note;
        item.UpdatedBySubject = Subject(http.User); item.UpdatedAtUtc = DateTimeOffset.UtcNow;
        audit.Add(http, "inventory.item.disposed", nameof(LodgeInventoryItem), item.Id.ToString(), organizationId, AuditResults.Success,
            new { item.DisposalKind, item.DisposedOn });
        await db.SaveChangesAsync(ct);
        return Results.Ok(ToDto(item));
    }

    private static string? Validate(InventoryItemRequest r, bool creating)
    {
        var name = r.Name?.Trim() ?? string.Empty;
        if (name.Length is < 2 or > 200) return "El nombre del bien es obligatorio (hasta 200 caracteres).";
        if (!LodgeInventoryCodes.Categories.Contains(r.Category ?? string.Empty)) return "Elija una categoría de la lista.";
        if (!LodgeInventoryCodes.Conditions.Contains(r.Condition ?? string.Empty)) return "Elija el estado del bien (bueno, regular o deteriorado).";
        if (r.Quantity is < 1 or > 100000) return "La cantidad debe ser un número entero mayor que cero.";
        if (Clean(r.Description) is { Length: > 1000 }) return "La descripción admite hasta 1000 caracteres.";
        if (Clean(r.EvidenceReference) is { Length: > 500 }) return "La referencia admite hasta 500 caracteres.";
        if (!creating) return null;
        if (!LodgeInventoryCodes.AcquisitionKinds.Contains(r.AcquisitionKind ?? string.Empty)) return "Indique el origen: compra, donación o bien existente.";
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        if (r.AcquisitionKind != LodgeInventoryCodes.Initial)
        {
            if (r.AcquiredOn is not { } date || date > today.AddDays(1) || date < new DateOnly(1900, 1, 1)) return "Indique una fecha de adquisición válida (no futura).";
        }
        return null;
    }

    private static string? Clean(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
    private static IResult Bad(string message) => Results.BadRequest(new { message });
    private static string Subject(ClaimsPrincipal user) => user.FindFirstValue("sub") ?? user.FindFirstValue(ClaimTypes.NameIdentifier) ?? "unknown";

    private static object ToDto(LodgeInventoryItem x) => new
    {
        x.Id, x.OrganizationId, x.Name, x.Description, x.Category, x.Quantity, x.Condition, x.AcquisitionKind, x.AcquiredOn,
        x.EvidenceReference, x.Status, x.DisposedOn, x.DisposalKind, x.DisposalNote, x.CreatedAtUtc, x.UpdatedAtUtc
    };
}

public sealed record InventoryItemRequest(string? Name, string? Description, string? Category, int? Quantity, string? Condition,
    string? AcquisitionKind, DateOnly? AcquiredOn, string? EvidenceReference);
public sealed record InventoryDisposalRequest(string? DisposalKind, DateOnly? DisposedOn, string? DisposalNote);
