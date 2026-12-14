using PMGM.Api.Modules.Core.Entities;

namespace PMGM.Api.Modules.LodgeInventory.Entities;

/// <summary>
/// Bien del Inventario del Taller (collarines, tejador, saco de proposiciones, rituales, etc.).
/// Cubre las tablas T34 (adquisiciones/donaciones), T35 (bajas) y T36 (inventario actualizado) del formulario de Memoria.
/// Un bien existente al iniciar el registro se carga como «initial» sin fecha: la historia puede ser desconocida y no se inventa.
/// </summary>
public sealed class LodgeInventoryItem
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public Guid OrganizationId { get; set; }
    public Organization Organization { get; set; } = null!;
    public required string Name { get; set; }
    public string? Description { get; set; }
    public required string Category { get; set; }
    public int Quantity { get; set; } = 1;
    /// <summary>Estado de conservación: good, regular, deteriorated.</summary>
    public required string Condition { get; set; }
    /// <summary>Origen: purchase, donation, initial (existente al iniciar el registro).</summary>
    public required string AcquisitionKind { get; set; }
    public DateOnly? AcquiredOn { get; set; }
    public string? EvidenceReference { get; set; }
    /// <summary>active o disposed (baja).</summary>
    public required string Status { get; set; }
    public DateOnly? DisposedOn { get; set; }
    /// <summary>Motivo de la baja: deterioration, donation, loss.</summary>
    public string? DisposalKind { get; set; }
    public string? DisposalNote { get; set; }
    public required string CreatedBySubject { get; set; }
    public DateTimeOffset CreatedAtUtc { get; init; } = DateTimeOffset.UtcNow;
    public string? UpdatedBySubject { get; set; }
    public DateTimeOffset? UpdatedAtUtc { get; set; }
}
