using System.Security.Claims;
using PMGM.Api.Data;
using PMGM.Api.Modules.Authorization;

namespace PMGM.Api.Modules.Museum;

/// <summary>
/// Área de publicación que atiende una solicitud. El Museo y las Novedades de Comunicaciones comparten editor, fotografías y avisos,
/// pero cada una solo ve y administra sus propios contenidos: el tipo del contenido define a qué área pertenece y un contenido
/// de otra área se comporta como inexistente. El área sale de la ruta registrada, nunca de un dato que envíe el navegador.
/// </summary>
public sealed class PublicationArea
{
    public const string MuseumRoute = "/api/museo";
    public const string OrderNewsRoute = "/api/comunicaciones/novedades";

    public static readonly PublicationArea Museum = new(
        MuseumCodes.Kind.All, "museo", (access, user) => access.CanManageMuseum(user));
    public static readonly PublicationArea OrderNews = new(
        [MuseumCodes.Kind.OrderNews], "comunicaciones.novedades", (access, user) => access.CanManageCommunications(user));

    private readonly Func<IInstitutionalAccessService, ClaimsPrincipal, bool> canManage;

    private PublicationArea(string[] kinds, string auditPrefix, Func<IInstitutionalAccessService, ClaimsPrincipal, bool> canManage)
    {
        Kinds = kinds;
        AuditPrefix = auditPrefix;
        this.canManage = canManage;
    }

    public string[] Kinds { get; }
    public string AuditPrefix { get; }

    public static PublicationArea Of(HttpContext http)
        => (http.GetEndpoint() as RouteEndpoint)?.RoutePattern.RawText?.StartsWith(OrderNewsRoute, StringComparison.OrdinalIgnoreCase) == true ? OrderNews : Museum;

    public bool CanManage(IInstitutionalAccessService access, ClaimsPrincipal user) => canManage(access, user);

    public IQueryable<MuseumEntry> Entries(PmgmDbContext db) => db.MuseumEntries.Where(x => Kinds.Contains(x.Kind));
}
