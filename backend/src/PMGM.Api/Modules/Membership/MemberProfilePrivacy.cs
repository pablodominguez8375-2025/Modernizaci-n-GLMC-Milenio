using System.Security.Claims;
using System.Text.RegularExpressions;
using PMGM.Api.Modules.Authorization;
using PMGM.Api.Modules.Core;

namespace PMGM.Api.Modules.Membership;

public static class MemberProfilePrivacy
{
    /// <summary>
    /// Identificación mínima para fichas de terceros: no divulga cuerpo completo.
    /// Registros antiguos con DV erróneo no se proyectan a vistas ajenas.
    /// La consulta privada del propio titular usa un contrato distinto.
    /// </summary>
    public static string? MaskRutForThirdParty(string? raw)
    {
        if (!ChileanRut.TryNormalize(raw, out var normalized, out _)) return null;
        var separator = normalized.LastIndexOf('-');
        if (separator < 0) return null;
        var body = normalized[..separator];
        var visibleDigits = body[..Math.Min(4, body.Length)];
        var visiblePrefix = Regex.Replace(visibleDigits, @"\B(?=([0-9]{3})+(?![0-9]))", ".");
        var hiddenCount = body.Length - visibleDigits.Length;
        return visiblePrefix + "." + new string('*', hiddenCount) + normalized[separator..];
    }

    /// <summary>
    /// Gran Secretaría (alcance Orden) ve únicamente el correo del Hermano en su ficha, para comunicarse con él;
    /// el teléfono y la dirección siguen reservados a quienes pueden leer el contacto completo.
    /// </summary>
    public static bool CanReadEmailOnly(IInstitutionalAccessService access, ClaimsPrincipal user)
        => access.HasOrderScope(user) && access.HasRole(user, InstitutionalRoles.GranSecretaria);

    public static bool CanReadContact(
        IInstitutionalAccessService access,
        ClaimsPrincipal user,
        IEnumerable<Guid> organizationIds)
    {
        if (access.HasOrderScope(user) &&
            access.HasRole(
                user,
                InstitutionalRoles.GranLogiaAdmin,
                InstitutionalRoles.RegimenInterior,
                InstitutionalRoles.PrivacyOfficer))
        {
            return true;
        }

        return organizationIds.Any(organizationId => access.CanManageOrganization(user, organizationId));
    }

    /// <summary>
    /// «Ver completo» del RUT (Sponsor, 29-12-2026): quien ya puede leer el contacto del hermano, más el Venerable y la Secretaría
    /// de su propio Taller. Siempre con motivo de catálogo y auditoría.
    /// </summary>
    public static bool CanRevealRut(
        IInstitutionalAccessService access,
        ClaimsPrincipal user,
        IEnumerable<Guid> organizationIds)
    {
        var ids = organizationIds.ToList();
        return CanReadContact(access, user, ids) || ids.Any(organizationId => access.CanEditLodgeOffices(user, organizationId));
    }
}
