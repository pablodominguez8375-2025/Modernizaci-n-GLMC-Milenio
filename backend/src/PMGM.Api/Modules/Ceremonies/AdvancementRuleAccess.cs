using System.Security.Claims;
using PMGM.Api.Modules.Authorization;

namespace PMGM.Api.Modules.Ceremonies;

/// <summary>
/// Quién puede ver el panel y cargar las reglas de ascenso (mínimos, antigüedad y dispensa): el Máster de la plataforma,
/// verificado por el servidor, y la administración de Gran Logia con ámbito de toda la Orden. Nadie más.
/// </summary>
public static class AdvancementRuleAccess
{
    public static bool CanManage(IInstitutionalAccessService access, ClaimsPrincipal user)
        => access.IsPlatformSuperAdmin(user) ||
           (access.HasOrderScope(user) && access.HasRole(user, InstitutionalRoles.GranLogiaAdmin));
}
