using Microsoft.EntityFrameworkCore;
using PMGM.Api.Data;

namespace PMGM.Api.Modules.Membership;

/// <summary>
/// La carga inicial guarda el grado de cada Hermano en <c>Member.CurrentDegree</c> y no crea eventos de grado
/// (el archivo no trae fechas). Las vistas que calculan el grado vigente desde <c>DegreeEvents</c> usan este
/// respaldo solo para los Hermanos que no tienen ningún evento de grado; con historial manda siempre el evento.
/// </summary>
public static class LoadedDegreeFallback
{
    public static async Task<Dictionary<Guid, string>> LoadAsync(
        PmgmDbContext db, IEnumerable<Guid> memberIds, CancellationToken cancellationToken)
    {
        var ids = memberIds.Distinct().ToArray();
        if (ids.Length == 0) return new Dictionary<Guid, string>();
        var rows = await db.Members.AsNoTracking()
            .Where(x => ids.Contains(x.Id) && x.CurrentDegree != null)
            .Select(x => new { x.Id, Degree = x.CurrentDegree! })
            .ToListAsync(cancellationToken);
        return rows.ToDictionary(x => x.Id, x => x.Degree);
    }
}
