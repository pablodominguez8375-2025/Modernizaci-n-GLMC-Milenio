namespace PMGM.Api.Modules.Core.Entities;

public sealed class Person
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public required string FirstNames { get; set; }
    public required string LastNames { get; set; }
    public string? Rut { get; set; }
    public string? Email { get; set; }
    public string? Phone { get; set; }
    public string? Address { get; set; }
    /// <summary>Fecha de nacimiento; la edita solo el propio Hermano desde «Mi ficha».</summary>
    public DateOnly? BirthDate { get; set; }
    public string? Profession { get; set; }
    public DateTimeOffset CreatedAtUtc { get; init; } = DateTimeOffset.UtcNow;
}
