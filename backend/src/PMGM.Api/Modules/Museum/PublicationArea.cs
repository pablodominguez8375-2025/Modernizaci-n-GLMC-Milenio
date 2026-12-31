using System.Security.Claims;
using PMGM.Api.Data;
using PMGM.Api.Modules.Authorization;
using PMGM.Api.Modules.DocumentManagement;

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

    /// <summary>Categoría con que Comunicaciones delega las Novedades a sus colaboradores.</summary>
    public const string OrderNewsCategory = "order_news";

    /// <summary>
    /// Qué puede hacer la persona en el área. Quien la administra puede todo. En Novedades, Comunicaciones puede nombrar colaboradores que
    /// preparan borradores según lo delegado (crear, editar, subir fotos, eliminar), sin publicar ni pasar del grado que tienen.
    /// </summary>
    public async Task<PublicationRights> RightsAsync(
        HttpContext http, IInstitutionalAccessService access, IInstitutionalMemberContextResolver resolver, PmgmDbContext db, CancellationToken ct)
    {
        if (CanManage(access, http.User)) return new PublicationRights(true, 3, ["view", "create", "write", "edit", "delete"]);
        var degree = (await resolver.ResolveAsync(http.User, ct))?.EffectiveDegree;
        if (this != OrderNews) return new PublicationRights(false, degree, []);
        // Sin ficha de Hermano no hay grado: la lista llega vacía en lugar de revelar que existen novedades. El Museo conserva su rechazo.
        if (!LibraryMagazineMetadataAuthorization.HasInstitutionalIdentity(http.User, access)) return new PublicationRights(false, degree ?? 0, []);
        var catalog = await DynamicAccessEndpoints.LoadAsync(db, ct);
        var subject = DynamicTreasuryAccess.Subject(http.User);
        var actions = new[] { "view", "create", "write", "edit", "delete" }
            .Where(action => DynamicAccessEndpoints.IsCategoryGranted(catalog, subject, "library", action, OrderNewsCategory, null, DynamicAccessEndpoints.Today()))
            .ToArray();
        return new PublicationRights(false, degree ?? 0, actions);
    }
}

/// <param name="Manage">Administra el área: además publica, retira y ve todo.</param>
/// <param name="Degree">Grado con que lee; nulo si no puede leer el área.</param>
/// <param name="Actions">Acciones de preparación: view, create, write (fotos), edit, delete.</param>
public sealed record PublicationRights(bool Manage, int? Degree, string[] Actions)
{
    public bool Can(string action) => Manage || Actions.Contains(action);
    /// <summary>Ve borradores: quien administra o un colaborador, éste solo hasta su grado.</summary>
    public bool SeesDraft(MuseumEntry entry) => Manage || (Can("view") && entry.MinimumDegree <= Degree);
    /// <summary>Un colaborador solo cambia lo que aún no está publicado; lo publicado lo corrige quien administra.</summary>
    public bool CanChange(MuseumEntry entry, string action)
        => Manage || (Can(action) && entry.Status != MuseumCodes.Status.Published && entry.MinimumDegree <= Degree);
    public object Dto => new { manage = Manage, actions = Actions };
}
