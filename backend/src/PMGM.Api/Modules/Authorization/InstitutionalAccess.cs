using System.Security.Claims;

namespace PMGM.Api.Modules.Authorization;

public static class InstitutionalClaims
{
    public const string Role = "pmgm_role";
    public const string Organization = "pmgm_org";
    public const string Scope = "pmgm_scope";
    /// <summary>Tipo de cuenta que gestiona la plataforma: «superuser» o «member» (atributo pmgm_account_kind).</summary>
    public const string AccountKind = "pmgm_account_kind";
}

public static class InstitutionalRoles
{
    public const string PlatformSuperAdmin = "platform_superadmin";
    public const string GranLogiaAdmin = "grand_lodge_admin";
    public const string GranMaestria = "grand_master";
    /// <summary>Gran Orador: consulta (sin escritura) de lo mismo que el Orador del Taller, con ámbito de toda la Orden.</summary>
    public const string GranOrador = "grand_orator";
    public const string RegimenInterior = "internal_affairs";
    public const string GranSecretaria = "grand_secretariat";
    public const string GranTesoreria = "grand_treasury";
    public const string GranHospitalaria = "grand_hospitalaria";
    public const string GranPrimerVigilante = "grand_first_warden";
    public const string GranSegundoVigilante = "grand_second_warden";
    public const string InmediatoExGranMaestro = "immediate_past_grand_master";
    public const string JefaturaDepartamentoDocencia = "instruction_department_head";
    public const string GrandArchivist = "grand_archivist";
    public const string Librarian = "librarian";
    // Comunicaciones: publica la revista institucional y el Boletín mensual.
    // No administra el resto de la Biblioteca ni Gestión Documental.
    public const string Communications = "communications";
    // Administración de Museo: publica y administra el Museo de la Orden (noticias, personajes históricos, fotos y documentos).
    // No concede Biblioteca, Gestión Documental ni Gran Archivo.
    public const string MuseumAdmin = "museum_admin";
    public const string PrivacyOfficer = "privacy_officer";
    public const string DocumentManager = "document_manager";
    public const string TallerAdmin = "lodge_admin";
    public const string TallerSecretaria = "lodge_secretariat";
    public const string TallerTesoreria = "lodge_treasury";
    public const string TallerHospitalaria = "lodge_hospitalaria";
    public const string TallerVenerable = "lodge_venerable";
    public const string TallerOrador = "lodge_orator";
    /// <summary>Maestro de Ceremonias del Taller: lleva el Inventario del Taller (solo ese menú).</summary>
    public const string TallerMaestroCeremonias = "lodge_master_of_ceremonies";
    public const string TallerPrimerVigilante = "lodge_first_warden";
    public const string TallerSegundoVigilante = "lodge_second_warden";

    // Se conserva el claim histórico lodge_past_master para compatibilidad con configuraciones existentes,
    // pero funcionalmente corresponde al cargo reglamentario Inmediato Ex-Venerable Maestro.
    public const string TallerInmediatoExVenerable = "lodge_past_master";
    /// <summary>Delegado Regional: consulta en solo lectura los Talleres de las ciudades que se le asignan. No tiene alcance de toda la Orden.</summary>
    public const string DelegadoRegional = "regional_delegate";
}

public interface IInstitutionalAccessService
{
    bool HasOrderScope(ClaimsPrincipal user);
    bool IsPlatformSuperAdmin(ClaimsPrincipal user);
    /// <summary>Superusuario de soporte: ve lo mismo que el Máster, pero no puede tocar al Máster ni a otro superusuario.</summary>
    bool IsPlatformSuperUser(ClaimsPrincipal user);
    /// <summary>Máster o Superusuario: operadores de plataforma.</summary>
    bool IsPlatformOperator(ClaimsPrincipal user);
    bool HasRole(ClaimsPrincipal user, params string[] roles);
    bool CanReadOrganization(ClaimsPrincipal user, Guid organizationId);
    bool CanManageOrganization(ClaimsPrincipal user, Guid organizationId);
    /// <summary>Ficha privada del insinuado y su foto: quien administra el Taller o la Gran Secretaría, más el Máster (Sponsor, 31-12-2026).</summary>
    bool CanEditCandidateProfile(ClaimsPrincipal user, Guid organizationId);
    bool CanManageWorkshopProfile(ClaimsPrincipal user, Guid organizationId);
    bool CanEditAnyWorkshopProfile(ClaimsPrincipal user);
    bool CanManageLodgeOperations(ClaimsPrincipal user);
    /// <summary>Abre «Gestión Logial» (demo aprobada): administración y Secretaría, más los cargos de Taller que presiden y consultan las Tenidas.</summary>
    bool CanViewLodgeManagement(ClaimsPrincipal user);
    /// <summary>Consulta de Tenidas, asistencia y actas del Taller; la escritura sigue siendo de administración y Secretaría.</summary>
    bool CanReadLodgeOperations(ClaimsPrincipal user, Guid organizationId);
    /// <summary>Consulta de los insinuados del propio Taller: administración y Secretaría, más los cargos de oficialidad del Taller (Venerable, Orador, Vigilantes e Inmediato Ex Venerable), solo lectura. No incluye la foto, que es solo de gestión.</summary>
    bool CanReadLodgeCandidates(ClaimsPrincipal user, Guid organizationId);
    bool CanManageLodgeSecretariat(ClaimsPrincipal user, Guid organizationId);
    bool CanEditLodgeOffices(ClaimsPrincipal user, Guid organizationId);
    bool CanEditOrderOffices(ClaimsPrincipal user);
    /// <summary>Consulta (solo lectura) de «Cargos de la Orden».</summary>
    bool CanReadOrderOffices(ClaimsPrincipal user);
    bool CanReadLodgeSecretariat(ClaimsPrincipal user, Guid organizationId);
    bool CanReadLodgeSecretariatOperations(ClaimsPrincipal user, Guid organizationId);
    bool CanReviewHistoricalMemberIntake(ClaimsPrincipal user);
    bool CanReviewSecretariatSubmissions(ClaimsPrincipal user);
    bool CanManageLodgeTreasury(ClaimsPrincipal user, Guid organizationId);
    bool CanReadLodgeTreasury(ClaimsPrincipal user, Guid organizationId);
    bool CanPrepareTreasuryStatement(ClaimsPrincipal user, Guid organizationId);
    bool CanManageLodgeHospitalaria(ClaimsPrincipal user, Guid organizationId);
    bool CanReadLodgeHospitalaria(ClaimsPrincipal user, Guid organizationId);
    bool CanManageLodgeInventory(ClaimsPrincipal user, Guid organizationId);
    bool CanReadLodgeInventory(ClaimsPrincipal user, Guid organizationId);
    bool CanApproveLodgeExpenses(ClaimsPrincipal user, Guid organizationId);
    bool CanSignLodgeDocuments(ClaimsPrincipal user, Guid organizationId);
    bool CanManageLodgeInstruction(ClaimsPrincipal user, Guid organizationId, int degree);
    bool CanReadOrderLodgeInstructions(ClaimsPrincipal user, int? degree);
    bool CanParticipateInLodgeCouncil(ClaimsPrincipal user, Guid organizationId);
    bool CanReadLodgeCouncilSummary(ClaimsPrincipal user, Guid organizationId);
    bool CanManageLodgeCouncilSummaryAccess(ClaimsPrincipal user, Guid organizationId);
    /// <summary>Solo el Venerable Maestro del Taller confirma el acuerdo para solicitar una ceremonia de ascenso.</summary>
    bool CanConfirmLodgeCeremonyAgreement(ClaimsPrincipal user, Guid organizationId);
    bool CanApproveTransfers(ClaimsPrincipal user);
    bool CanRunRegimenInteriorReports(ClaimsPrincipal user);
    bool CanManageGrandSecretariat(ClaimsPrincipal user);
    bool CanManageTreasuryRegularity(ClaimsPrincipal user);
    bool CanManageHospitalariaRegularity(ClaimsPrincipal user);
    bool CanManageGrandArchive(ClaimsPrincipal user);
    bool CanReadInstitutionalRegularity(ClaimsPrincipal user);
    bool CanEvaluateCeremonies(ClaimsPrincipal user);
    bool CanReviewCeremoniesAsGrandTreasury(ClaimsPrincipal user);
    bool CanReviewCeremonies(ClaimsPrincipal user, Guid organizationId);
    bool CanValidateCeremonyInternalAffairs(ClaimsPrincipal user);
    bool CanProvideGrandMasterApproval(ClaimsPrincipal user);
    bool CanAuthorizeCeremonies(ClaimsPrincipal user);
    bool CanManageCandidatePublications(ClaimsPrincipal user, Guid organizationId);
    bool CanManageDocuments(ClaimsPrincipal user, Guid? organizationId);
    bool CanManageLibrary(ClaimsPrincipal user, Guid? organizationId);
    bool CanManageCommunications(ClaimsPrincipal user);
    bool CanManageMuseum(ClaimsPrincipal user);
    bool CanReadOrganizationLibrary(ClaimsPrincipal user, Guid organizationId);
    bool CanManagePrivacy(ClaimsPrincipal user);
    bool CanConfigureSystem(ClaimsPrincipal user);
}

public sealed class InstitutionalAccessService : IInstitutionalAccessService
{
    public bool HasOrderScope(ClaimsPrincipal user)
        => user.Claims.Any(x =>
            x.Type == InstitutionalClaims.Scope &&
            string.Equals(x.Value, "order", StringComparison.OrdinalIgnoreCase));

    // A misconfigured Master without pmgm_scope=order is still a technical
    // account: it must fail closed rather than fall back to its other claims.
    private static bool HasPlatformMasterClaim(ClaimsPrincipal user)
        => user.Claims.Any(x =>
            x.Type == InstitutionalClaims.Role &&
            string.Equals(x.Value, InstitutionalRoles.PlatformSuperAdmin, StringComparison.OrdinalIgnoreCase));

    public bool IsPlatformSuperAdmin(ClaimsPrincipal user)
        => HasOrderScope(user) && HasPlatformMasterClaim(user);

    public bool IsPlatformSuperUser(ClaimsPrincipal user)
        => HasOrderScope(user) && !HasPlatformMasterClaim(user) && user.Claims.Any(x =>
            x.Type == InstitutionalClaims.AccountKind &&
            string.Equals(x.Value, "superuser", StringComparison.OrdinalIgnoreCase));

    public bool IsPlatformOperator(ClaimsPrincipal user)
        => IsPlatformSuperAdmin(user) || IsPlatformSuperUser(user);

    public bool HasRole(ClaimsPrincipal user, params string[] roles)
    {
        var roleSet = roles.ToHashSet(StringComparer.OrdinalIgnoreCase);

        // The technical Master is not a Grand Lodge or Workshop officer.
        // Even if identity accidentally carries institutional role claims, it
        // must never inherit signatures, approval or domain-write authority.
        // Only callers that explicitly request the platform role can match it.
        if (HasPlatformMasterClaim(user))
            return IsPlatformSuperAdmin(user) &&
                   roleSet.Contains(InstitutionalRoles.PlatformSuperAdmin);

        return user.Claims.Any(x =>
            x.Type == InstitutionalClaims.Role && roleSet.Contains(x.Value));
    }

    public bool CanReadOrganization(ClaimsPrincipal user, Guid organizationId)
    {
        if (HasOrderScope(user) && HasRole(
                user,
                InstitutionalRoles.GranLogiaAdmin,
                InstitutionalRoles.GranMaestria,
                InstitutionalRoles.RegimenInterior,
                InstitutionalRoles.GranSecretaria,
                InstitutionalRoles.GranTesoreria,
                InstitutionalRoles.GranHospitalaria,
                InstitutionalRoles.GrandArchivist,
                InstitutionalRoles.PrivacyOfficer))
        {
            return true;
        }

        return HasOrganizationClaim(user, organizationId);
    }

    public bool CanManageOrganization(ClaimsPrincipal user, Guid organizationId)
    {
        if (HasOrderScope(user) && HasRole(user, InstitutionalRoles.GranLogiaAdmin))
        {
            return true;
        }

        return HasOrganizationClaim(user, organizationId) &&
               HasRole(user, InstitutionalRoles.TallerAdmin, InstitutionalRoles.TallerSecretaria);
    }

    /// <summary>
    /// Ficha privada del insinuado y su foto (Sponsor, 31-12-2026): antes de la salida a producción el Máster debe poder editarlas para cumplir los plazos de los insinuados.
    /// Solo cubre la ficha y la foto: no vota, no balotea ni autoriza ceremonias. Las escrituras quedan auditadas con el usuario.
    /// </summary>
    public bool CanEditCandidateProfile(ClaimsPrincipal user, Guid organizationId)
        => IsPlatformSuperAdmin(user) || CanManageOrganization(user, organizationId);

    /// <summary>Ficha y logo del Taller (Sponsor, 30-12-2026): Gran Secretaría, Secretaría del Taller y Venerable Maestro del propio Taller.</summary>
    public bool CanManageWorkshopProfile(ClaimsPrincipal user, Guid organizationId)
        => (HasOrderScope(user) && HasExplicitRole(user, InstitutionalRoles.GranSecretaria)) ||
           (HasOrganizationClaim(user, organizationId) && HasExplicitRole(user, InstitutionalRoles.TallerSecretaria, InstitutionalRoles.TallerVenerable));

    public bool CanEditAnyWorkshopProfile(ClaimsPrincipal user)
        => (HasOrderScope(user) && HasExplicitRole(user, InstitutionalRoles.GranSecretaria, InstitutionalRoles.RegimenInterior)) ||
           (HasExplicitRole(user, InstitutionalRoles.TallerSecretaria, InstitutionalRoles.TallerVenerable) && user.Claims.Any(x =>
               x.Type == InstitutionalClaims.Organization && Guid.TryParse(x.Value, out _)));

    private bool HasExplicitRole(ClaimsPrincipal user, params string[] roles)
    {
        if (HasPlatformMasterClaim(user)) return false;

        var roleSet = roles.ToHashSet(StringComparer.OrdinalIgnoreCase);
        return user.Claims.Any(x => x.Type == InstitutionalClaims.Role && roleSet.Contains(x.Value));
    }

    public bool CanManageLodgeOperations(ClaimsPrincipal user)
        => (HasOrderScope(user) && HasRole(user, InstitutionalRoles.GranLogiaAdmin)) ||
           (HasRole(user, InstitutionalRoles.TallerAdmin, InstitutionalRoles.TallerSecretaria) &&
            user.Claims.Any(x => x.Type == InstitutionalClaims.Organization && Guid.TryParse(x.Value, out _)));

    private static readonly string[] LodgeOfficerRoles =
    [
        InstitutionalRoles.TallerVenerable, InstitutionalRoles.TallerOrador, InstitutionalRoles.TallerPrimerVigilante,
        InstitutionalRoles.TallerSegundoVigilante, InstitutionalRoles.TallerInmediatoExVenerable
    ];

    public bool CanViewLodgeManagement(ClaimsPrincipal user)
        => CanManageLodgeOperations(user) ||
           (HasOrderScope(user) && HasRole(user, InstitutionalRoles.GranOrador)) ||
           (HasRole(user, LodgeOfficerRoles) &&
            user.Claims.Any(x => x.Type == InstitutionalClaims.Organization && Guid.TryParse(x.Value, out _)));

    public bool CanReadLodgeOperations(ClaimsPrincipal user, Guid organizationId)
        => CanManageOrganization(user, organizationId) ||
           (HasOrderScope(user) && HasRole(user, InstitutionalRoles.GranOrador)) ||
           (HasOrganizationClaim(user, organizationId) && HasRole(user, LodgeOfficerRoles));

    public bool CanReadLodgeCandidates(ClaimsPrincipal user, Guid organizationId)
        => CanManageOrganization(user, organizationId) ||
           (HasOrganizationClaim(user, organizationId) && HasRole(user, LodgeOfficerRoles));

    public bool CanManageLodgeSecretariat(ClaimsPrincipal user, Guid organizationId)
        => (HasOrderScope(user) && HasRole(user, InstitutionalRoles.GranLogiaAdmin)) ||
           (HasOrganizationClaim(user, organizationId) && HasRole(user, InstitutionalRoles.TallerSecretaria));

    /// <summary>Cargos del Taller: la Secretaría y el Venerable del Taller los registran y los editan, por la entrega de cargos (Sponsor, 16-dic-2026).</summary>
    public bool CanEditLodgeOffices(ClaimsPrincipal user, Guid organizationId)
        => CanManageLodgeSecretariat(user, organizationId) ||
           (HasOrganizationClaim(user, organizationId) && HasRole(user, InstitutionalRoles.TallerVenerable));

    /// <summary>
    /// Consulta de «Cargos de la Orden» (Sponsor, 29-12-2026): Gran Secretaría, Gran Maestría, Régimen Interior, Gran Tesorería y Gran Hospitalaria;
    /// en el Taller, Tesorería, Secretaría, Venerable y Hospitalaria. Registrar y editar sigue siendo de <see cref="CanEditOrderOffices"/>.
    /// </summary>
    public bool CanReadOrderOffices(ClaimsPrincipal user)
        => CanEditOrderOffices(user) ||
           (HasOrderScope(user) && HasRole(user, InstitutionalRoles.GranTesoreria, InstitutionalRoles.GranHospitalaria)) ||
           (HasRole(user, InstitutionalRoles.TallerTesoreria, InstitutionalRoles.TallerSecretaria, InstitutionalRoles.TallerVenerable, InstitutionalRoles.TallerHospitalaria) &&
            user.Claims.Any(x => x.Type == InstitutionalClaims.Organization && Guid.TryParse(x.Value, out _)));

    /// <summary>Registro de cargos de la Orden: solo Máster, Régimen Interior, Gran Secretaría y Gran Maestría.</summary>
    public bool CanEditOrderOffices(ClaimsPrincipal user)
        => HasOrderScope(user) && (IsPlatformSuperAdmin(user) || HasExplicitRole(user,
            InstitutionalRoles.RegimenInterior,
            InstitutionalRoles.GranSecretaria,
            InstitutionalRoles.GranMaestria));

    public bool CanReadLodgeSecretariat(ClaimsPrincipal user, Guid organizationId)
        => (HasOrderScope(user) && HasRole(user, InstitutionalRoles.GranLogiaAdmin, InstitutionalRoles.RegimenInterior, InstitutionalRoles.GranOrador)) ||
           (HasOrganizationClaim(user, organizationId) &&
            HasRole(user, InstitutionalRoles.TallerSecretaria, InstitutionalRoles.TallerVenerable, InstitutionalRoles.TallerOrador));

    public bool CanReadLodgeSecretariatOperations(ClaimsPrincipal user, Guid organizationId)
        => (HasOrderScope(user) && HasRole(user, InstitutionalRoles.GranLogiaAdmin)) ||
           (HasOrganizationClaim(user, organizationId) &&
            HasRole(user, InstitutionalRoles.TallerSecretaria, InstitutionalRoles.TallerVenerable, InstitutionalRoles.TallerOrador));

    public bool CanReviewHistoricalMemberIntake(ClaimsPrincipal user)
        => HasOrderScope(user) &&
           HasRole(user, InstitutionalRoles.GranLogiaAdmin, InstitutionalRoles.RegimenInterior);

    public bool CanReviewSecretariatSubmissions(ClaimsPrincipal user)
        => HasOrderScope(user) &&
           HasRole(user, InstitutionalRoles.GranLogiaAdmin, InstitutionalRoles.GranSecretaria);

    public bool CanManageLodgeTreasury(ClaimsPrincipal user, Guid organizationId)
        => (HasOrderScope(user) && HasRole(user, InstitutionalRoles.GranLogiaAdmin)) ||
           (HasOrganizationClaim(user, organizationId) && HasRole(user, InstitutionalRoles.TallerAdmin, InstitutionalRoles.TallerTesoreria));

    /// <summary>
    /// Lectura (solo vista) de Tesorería del Taller para auditar: quien la gestiona, el Venerable (que además aprueba los gastos)
    /// y el Orador (que prepara la memoria). Sponsor, 16-dic-2026.
    /// </summary>
    public bool CanReadLodgeTreasury(ClaimsPrincipal user, Guid organizationId)
        => CanManageLodgeTreasury(user, organizationId) ||
           (HasOrganizationClaim(user, organizationId) && HasRole(user, InstitutionalRoles.TallerVenerable, InstitutionalRoles.TallerOrador));

    public bool CanPrepareTreasuryStatement(ClaimsPrincipal user, Guid organizationId)
        => (HasOrderScope(user) && HasRole(user, InstitutionalRoles.GranLogiaAdmin)) ||
           (HasOrganizationClaim(user, organizationId) &&
            HasRole(user, InstitutionalRoles.TallerAdmin, InstitutionalRoles.TallerTesoreria));

    public bool CanManageLodgeHospitalaria(ClaimsPrincipal user, Guid organizationId)
        => (HasOrderScope(user) && HasRole(user, InstitutionalRoles.GranLogiaAdmin)) ||
           (HasOrganizationClaim(user, organizationId) && HasRole(user, InstitutionalRoles.TallerAdmin, InstitutionalRoles.TallerHospitalaria));

    public bool CanReadLodgeHospitalaria(ClaimsPrincipal user, Guid organizationId)
        => (HasOrderScope(user) && HasRole(user, InstitutionalRoles.GranLogiaAdmin)) ||
           (HasOrganizationClaim(user, organizationId) &&
            HasRole(user, InstitutionalRoles.TallerAdmin, InstitutionalRoles.TallerHospitalaria, InstitutionalRoles.TallerVenerable, InstitutionalRoles.TallerOrador));

    // Inventario del Taller: lo lleva el Maestro de Ceremonias; lo consultan el Venerable, Tesorería, el Orador
    // y el Gran Orador (ámbito Orden). Decisión del Sponsor 2026-12-14.
    public bool CanManageLodgeInventory(ClaimsPrincipal user, Guid organizationId)
        // Decisión del Sponsor (14-dic-2026): solo el Maestro de Ceremonias lleva el inventario; ningún permiso técnico lo reemplaza.
        => HasOrganizationClaim(user, organizationId) && HasRole(user, InstitutionalRoles.TallerMaestroCeremonias);

    public bool CanReadLodgeInventory(ClaimsPrincipal user, Guid organizationId)
        => CanManageLodgeInventory(user, organizationId) ||
           (HasOrderScope(user) && HasRole(user, InstitutionalRoles.GranOrador)) ||
           (HasOrganizationClaim(user, organizationId) &&
            HasRole(user, InstitutionalRoles.TallerVenerable, InstitutionalRoles.TallerTesoreria, InstitutionalRoles.TallerOrador));

    public bool CanApproveLodgeExpenses(ClaimsPrincipal user, Guid organizationId)
        => HasOrganizationClaim(user, organizationId) && HasRole(user, InstitutionalRoles.TallerVenerable);

    public bool CanSignLodgeDocuments(ClaimsPrincipal user, Guid organizationId)
        => HasOrganizationClaim(user, organizationId) && HasRole(user, InstitutionalRoles.TallerOrador, InstitutionalRoles.TallerVenerable);

    public bool CanManageLodgeInstruction(ClaimsPrincipal user, Guid organizationId, int degree)
    {
        if (!HasOrganizationClaim(user, organizationId)) return false;

        return degree switch
        {
            1 => HasRole(user, InstitutionalRoles.TallerSegundoVigilante),
            2 => HasRole(user, InstitutionalRoles.TallerPrimerVigilante),
            3 => HasRole(user, InstitutionalRoles.TallerInmediatoExVenerable),
            _ => false
        };
    }

    public bool CanReadOrderLodgeInstructions(ClaimsPrincipal user, int? degree)
    {
        if (!HasOrderScope(user)) return false;
        if (HasRole(user, InstitutionalRoles.GranLogiaAdmin)) return true;

        var departmentHead = HasRole(user, InstitutionalRoles.JefaturaDepartamentoDocencia);
        if (degree is null) return departmentHead;

        return degree switch
        {
            1 => departmentHead || HasRole(user, InstitutionalRoles.GranSegundoVigilante),
            2 => departmentHead || HasRole(user, InstitutionalRoles.GranPrimerVigilante),
            3 => departmentHead || HasRole(user, InstitutionalRoles.InmediatoExGranMaestro),
            _ => false
        };
    }

    public bool CanParticipateInLodgeCouncil(ClaimsPrincipal user, Guid organizationId)
        => HasOrganizationClaim(user, organizationId) && HasRole(
            user,
            InstitutionalRoles.TallerVenerable,
            InstitutionalRoles.TallerInmediatoExVenerable,
            InstitutionalRoles.TallerPrimerVigilante,
            InstitutionalRoles.TallerSegundoVigilante,
            InstitutionalRoles.TallerOrador,
            InstitutionalRoles.TallerSecretaria,
            InstitutionalRoles.TallerTesoreria,
            InstitutionalRoles.TallerHospitalaria);

    public bool CanReadLodgeCouncilSummary(ClaimsPrincipal user, Guid organizationId)
        => CanParticipateInLodgeCouncil(user, organizationId) ||
           (HasOrderScope(user) && HasRole(user, InstitutionalRoles.GranOrador));

    public bool CanConfirmLodgeCeremonyAgreement(ClaimsPrincipal user, Guid organizationId)
        => HasOrganizationClaim(user, organizationId) && HasRole(user, InstitutionalRoles.TallerVenerable);

    public bool CanManageLodgeCouncilSummaryAccess(ClaimsPrincipal user, Guid organizationId)
        => !HasPlatformMasterClaim(user) &&
           HasOrganizationClaim(user, organizationId) && user.Claims.Any(x =>
            x.Type == InstitutionalClaims.Role &&
            string.Equals(x.Value, InstitutionalRoles.TallerVenerable, StringComparison.OrdinalIgnoreCase));

    public bool CanApproveTransfers(ClaimsPrincipal user)
        => HasOrderScope(user) &&
           HasRole(user, InstitutionalRoles.GranLogiaAdmin, InstitutionalRoles.RegimenInterior);

    public bool CanRunRegimenInteriorReports(ClaimsPrincipal user)
        => HasOrderScope(user) &&
           HasRole(user, InstitutionalRoles.GranLogiaAdmin, InstitutionalRoles.RegimenInterior);

    public bool CanManageGrandSecretariat(ClaimsPrincipal user)
        => HasOrderScope(user) &&
           HasRole(user, InstitutionalRoles.GranLogiaAdmin, InstitutionalRoles.GranSecretaria);

    public bool CanManageTreasuryRegularity(ClaimsPrincipal user)
        => HasOrderScope(user) &&
           HasRole(user, InstitutionalRoles.GranLogiaAdmin, InstitutionalRoles.GranTesoreria);

    public bool CanManageHospitalariaRegularity(ClaimsPrincipal user)
        => HasOrderScope(user) &&
           HasRole(user, InstitutionalRoles.GranLogiaAdmin, InstitutionalRoles.GranHospitalaria);

    public bool CanManageGrandArchive(ClaimsPrincipal user)
        => HasOrderScope(user) &&
           HasRole(user, InstitutionalRoles.GranLogiaAdmin, InstitutionalRoles.GrandArchivist);

    public bool CanReadInstitutionalRegularity(ClaimsPrincipal user)
        => HasOrderScope(user) &&
           HasRole(
               user,
               InstitutionalRoles.GranLogiaAdmin,
               InstitutionalRoles.GranMaestria,
               InstitutionalRoles.RegimenInterior,
               InstitutionalRoles.GranSecretaria,
               InstitutionalRoles.GranTesoreria,
               InstitutionalRoles.GranHospitalaria);

    public bool CanEvaluateCeremonies(ClaimsPrincipal user)
        => HasOrderScope(user) &&
           HasRole(
               user,
               InstitutionalRoles.GranLogiaAdmin,
               InstitutionalRoles.GranMaestria,
               InstitutionalRoles.RegimenInterior,
               InstitutionalRoles.GranSecretaria);

    public bool CanReviewCeremonies(ClaimsPrincipal user, Guid organizationId)
    {
        if (CanEvaluateCeremonies(user) || CanReviewCeremoniesAsGrandTreasury(user))
        {
            return true;
        }

        return HasOrganizationClaim(user, organizationId) &&
               HasRole(user, InstitutionalRoles.TallerAdmin, InstitutionalRoles.TallerSecretaria);
    }

    public bool CanValidateCeremonyInternalAffairs(ClaimsPrincipal user)
        => HasOrderScope(user) &&
           HasRole(user, InstitutionalRoles.GranLogiaAdmin, InstitutionalRoles.RegimenInterior);

    public bool CanProvideGrandMasterApproval(ClaimsPrincipal user)
        => HasOrderScope(user) &&
           HasRole(user, InstitutionalRoles.GranLogiaAdmin, InstitutionalRoles.GranMaestria);

    /// <summary>Demo aprobada: Gran Tesorería y Gran Hospitalaria revisan las ceremonias (regularidad de los Hermanos).</summary>
    public bool CanReviewCeremoniesAsGrandTreasury(ClaimsPrincipal user)
        => HasOrderScope(user) &&
           HasRole(user, InstitutionalRoles.GranTesoreria, InstitutionalRoles.GranHospitalaria);

    public bool CanAuthorizeCeremonies(ClaimsPrincipal user)
        => HasOrderScope(user) &&
           HasRole(user, InstitutionalRoles.GranLogiaAdmin, InstitutionalRoles.GranSecretaria, InstitutionalRoles.GranMaestria);

    public bool CanManageCandidatePublications(ClaimsPrincipal user, Guid organizationId)
        => HasOrderScope(user) &&
           HasRole(user, InstitutionalRoles.GranLogiaAdmin, InstitutionalRoles.GranSecretaria);

    public bool CanManageDocuments(ClaimsPrincipal user, Guid? organizationId)
    {
        if (HasOrderScope(user) &&
            HasRole(user, InstitutionalRoles.GranLogiaAdmin, InstitutionalRoles.DocumentManager, InstitutionalRoles.GranSecretaria))
        {
            return true;
        }

        return organizationId is not null &&
               HasOrganizationClaim(user, organizationId.Value) &&
               HasRole(user, InstitutionalRoles.TallerAdmin, InstitutionalRoles.TallerSecretaria,
                   InstitutionalRoles.TallerHospitalaria, InstitutionalRoles.TallerVenerable, InstitutionalRoles.TallerOrador,
                   InstitutionalRoles.TallerPrimerVigilante, InstitutionalRoles.TallerSegundoVigilante, InstitutionalRoles.TallerInmediatoExVenerable);
    }

    /// <summary>
    /// Responsable institucional de la Biblioteca Virtual.
    /// No hereda permisos del Gestor Documental ni del Gran Archivo.
    /// La autorización de rutas y colaboradores debe invocar esta regla
    /// junto a los controles dinámicos de categoría, acción y vigencia.
    /// </summary>
    public bool CanManageLibrary(ClaimsPrincipal user, Guid? organizationId)
        => HasOrderScope(user) &&
           HasRole(user, InstitutionalRoles.GranLogiaAdmin, InstitutionalRoles.Librarian);

    /// <summary>
    /// Perfil institucional Comunicaciones (alcance Orden). Sólo publicaciones
    /// editoriales de Biblioteca: revista institucional y Boletín mensual.
    /// No concede Biblioteca general, Gestión Documental ni Gran Archivo.
    /// </summary>
    public bool CanManageCommunications(ClaimsPrincipal user)
        => HasOrderScope(user) &&
           HasRole(user, InstitutionalRoles.GranLogiaAdmin, InstitutionalRoles.Communications);

    /// <summary>
    /// Perfil institucional Administración de Museo (alcance Orden). Publica y administra el Museo.
    /// No concede Biblioteca general, Gestión Documental ni Gran Archivo.
    /// </summary>
    public bool CanManageMuseum(ClaimsPrincipal user)
        => HasOrderScope(user) &&
           HasRole(user, InstitutionalRoles.GranLogiaAdmin, InstitutionalRoles.MuseumAdmin);

    public bool CanReadOrganizationLibrary(ClaimsPrincipal user, Guid organizationId)
    {
        if (HasOrderScope(user) &&
            HasRole(user, InstitutionalRoles.GranLogiaAdmin, InstitutionalRoles.DocumentManager))
        {
            return true;
        }

        return HasOrganizationClaim(user, organizationId);
    }

    public bool CanManagePrivacy(ClaimsPrincipal user)
        => HasOrderScope(user) &&
           HasRole(user, InstitutionalRoles.GranLogiaAdmin, InstitutionalRoles.PrivacyOfficer);

    public bool CanConfigureSystem(ClaimsPrincipal user)
        => IsPlatformOperator(user) ||
           (HasOrderScope(user) && HasRole(user, InstitutionalRoles.GranLogiaAdmin));

    private bool HasOrganizationClaim(ClaimsPrincipal user, Guid organizationId)
        => !HasPlatformMasterClaim(user) && user.Claims.Any(x =>
            x.Type == InstitutionalClaims.Organization &&
            Guid.TryParse(x.Value, out var claimOrganizationId) &&
            claimOrganizationId == organizationId);
}
