using PMGM.Api.Modules.Authorization;

namespace PMGM.Api.Modules.Bootstrap;

public static class BootstrapCodes
{
    public static class ApplicationStatus
    {
        public const string Applied = "applied";
    }

    public static class SecurityScope
    {
        public const string Platform = "platform";
        public const string Order = "order";
        public const string Organization = "organization";
    }

    public static class SecurityCategory
    {
        public const string System = "system";
        public const string Administrative = "administrative";
        public const string Support = "support";
    }

    public static class OfficeCategory
    {
        public const string Administrative = "administrative";
        public const string Ritual = "ritual";
    }

    public const string GrandLodgeType = "grand_lodge";
    public const string WorkshopType = "workshop";

    public static readonly IReadOnlyList<SecurityProfileSeed> SecurityProfiles = new[]
    {
        new SecurityProfileSeed(
            InstitutionalRoles.PlatformSuperAdmin,
            "Superadmin de plataforma",
            SecurityScope.Platform,
            SecurityCategory.System,
            "Control total de la plataforma. Rol reservado para administración técnica superior."),
        new SecurityProfileSeed(
            InstitutionalRoles.GranLogiaAdmin,
            "Administrador de Gran Logia",
            SecurityScope.Order,
            SecurityCategory.Administrative,
            "Administra la estructura institucional y las funciones de la Orden dentro de los módulos habilitados."),
        new SecurityProfileSeed(
            InstitutionalRoles.TallerAdmin,
            "Administrador de Taller",
            SecurityScope.Organization,
            SecurityCategory.Administrative,
            "Administra usuarios, configuración y operación de su Taller sin extender permisos a otros Talleres."),
        new SecurityProfileSeed(
            "platform_support_template",
            "Plantilla de soporte de plataforma",
            SecurityScope.Platform,
            SecurityCategory.Support,
            "Base reservada para perfiles secundarios configurables por el Superadmin. No concede permisos por sí sola.")
    };

    public static readonly IReadOnlyList<OfficeSeed> WorkshopOffices = new[]
    {
        new OfficeSeed("worshipful_master", "Venerable Maestro", OfficeCategory.Administrative, true, 10),
        new OfficeSeed("immediate_past_master", "Inmediato Ex Venerable Maestro", OfficeCategory.Administrative, true, 20),
        new OfficeSeed("first_warden", "Primer Vigilante", OfficeCategory.Administrative, true, 30),
        new OfficeSeed("second_warden", "Segundo Vigilante", OfficeCategory.Administrative, true, 40),
        new OfficeSeed("orator", "Orador", OfficeCategory.Administrative, true, 50),
        new OfficeSeed("secretary", "Secretario/a", OfficeCategory.Administrative, true, 60),
        new OfficeSeed("hospitalaria", "Hospitalaria", OfficeCategory.Administrative, true, 70),
        new OfficeSeed("treasurer", "Tesorero/a", OfficeCategory.Administrative, true, 80),
        new OfficeSeed("first_deacon", "Primer Diácono", OfficeCategory.Ritual, false, 110),
        new OfficeSeed("second_deacon", "Segundo Diácono", OfficeCategory.Ritual, false, 120),
        new OfficeSeed("master_of_ceremonies", "Maestro de Ceremonias", OfficeCategory.Ritual, false, 130),
        new OfficeSeed("inner_guard", "Guarda Templo Interno", OfficeCategory.Ritual, false, 140),
        new OfficeSeed("outer_guard", "Guarda Templo Externo", OfficeCategory.Ritual, false, 150, new[] { "Retejador" }),
        new OfficeSeed("master_of_harmony", "Maestro de Armonía", OfficeCategory.Ritual, false, 160)
        ,new OfficeSeed("treasurer_deputy", "Tesorero Adjunto", OfficeCategory.Administrative, false, 85, null, true)
        ,new OfficeSeed("secretary_deputy", "Secretario Adjunto", OfficeCategory.Administrative, false, 86, null, true)
        ,new OfficeSeed("hospitalaria_deputy", "Hospitalario Adjunto", OfficeCategory.Administrative, false, 87, null, true)
    };

    /// <summary>
    /// Cargos de la Orden (Gran Logia) tomados de la Constitución y Reglamento General (edición oficial 2018): Gran Oficialidad (Art. 67 de la Constitución, con sus adjuntos), Jefes de Departamento (Reglamento Art. 22.1) y Delegados (Constitución Arts. 69–71). Pedido del Sponsor el 2026-12-13. No los usan las planillas de Taller ni el
    /// historial de Taller (esos flujos filtran por tipo de organización); solo confieren acceso si el cargo está
    /// registrado en la organización tipo Gran Logia (ver OfficeRoleConferral).
    /// </summary>
    public static readonly IReadOnlyList<OfficeSeed> OrderOffices = new[]
    {
        new OfficeSeed("grand_master", "Gran Maestro", OfficeCategory.Administrative, true, 1010, null, false, GrandLodgeType),
        new OfficeSeed("immediate_past_grand_master", "Inmediato Ex Gran Maestro", OfficeCategory.Administrative, true, 1020, null, false, GrandLodgeType),
        new OfficeSeed("grand_first_warden", "Gran Primer Vigilante", OfficeCategory.Administrative, true, 1030, null, false, GrandLodgeType),
        new OfficeSeed("grand_second_warden", "Gran Segundo Vigilante", OfficeCategory.Administrative, true, 1040, null, false, GrandLodgeType),
        new OfficeSeed("grand_orator", "Gran Orador/a", OfficeCategory.Administrative, true, 1050, null, false, GrandLodgeType),
        new OfficeSeed("grand_secretary", "Gran Secretario/a", OfficeCategory.Administrative, true, 1060, null, false, GrandLodgeType),
        new OfficeSeed("grand_secretary_deputy", "Gran Secretario/a Adjunto/a", OfficeCategory.Administrative, false, 1065, null, true, GrandLodgeType),
        new OfficeSeed("grand_treasurer", "Gran Tesorero/a", OfficeCategory.Administrative, true, 1070, null, false, GrandLodgeType),
        new OfficeSeed("grand_treasurer_deputy", "Gran Tesorero/a Adjunto/a", OfficeCategory.Administrative, false, 1075, null, true, GrandLodgeType),
        new OfficeSeed("grand_hospitalaria", "Gran Hospitalario/a", OfficeCategory.Administrative, true, 1080, null, false, GrandLodgeType),
        new OfficeSeed("grand_hospitalaria_deputy", "Gran Hospitalario/a Adjunto/a", OfficeCategory.Administrative, false, 1085, null, true, GrandLodgeType),
        new OfficeSeed("grand_archivist", "Gran Archivero/a", OfficeCategory.Administrative, false, 1090, null, false, GrandLodgeType),
        new OfficeSeed("grand_master_of_ceremonies", "Gran Maestro de Ceremonias", OfficeCategory.Ritual, false, 1130, null, false, GrandLodgeType),
        new OfficeSeed("grand_master_of_ceremonies_deputy", "Gran Maestro de Ceremonias Adjunto", OfficeCategory.Ritual, false, 1135, null, true, GrandLodgeType),
        new OfficeSeed("grand_first_deacon", "Gran Primer Diácono", OfficeCategory.Ritual, false, 1140, null, false, GrandLodgeType),
        new OfficeSeed("grand_second_deacon", "Gran Segundo Diácono", OfficeCategory.Ritual, false, 1150, null, false, GrandLodgeType),
        new OfficeSeed("grand_inner_guard", "Gran Guarda Templo Interno", OfficeCategory.Ritual, false, 1160, null, false, GrandLodgeType),
        new OfficeSeed("grand_outer_guard", "Gran Guarda Templo Externo", OfficeCategory.Ritual, false, 1170, null, false, GrandLodgeType),
        new OfficeSeed("grand_master_of_harmony", "Gran Maestro de la Armonía", OfficeCategory.Ritual, false, 1180, null, false, GrandLodgeType),
        new OfficeSeed("internal_affairs", "Régimen Interior", OfficeCategory.Administrative, true, 1210, null, false, GrandLodgeType),
        new OfficeSeed("instruction_department_head", "Jefe/a del Departamento de Docencia Masónica", OfficeCategory.Administrative, false, 1220, null, false, GrandLodgeType),
        new OfficeSeed("action_department_head", "Jefe/a del Departamento de Acción Masónica", OfficeCategory.Administrative, false, 1230, null, false, GrandLodgeType),
        new OfficeSeed("publications_department_head", "Jefe/a del Departamento de Publicaciones", OfficeCategory.Administrative, false, 1240, null, false, GrandLodgeType),
        new OfficeSeed("grand_chancellor", "Gran Canciller (Relaciones Exteriores)", OfficeCategory.Administrative, false, 1250, null, false, GrandLodgeType),
        new OfficeSeed("public_relations_department_head", "Jefe/a del Departamento de Relaciones Públicas", OfficeCategory.Administrative, false, 1260, null, false, GrandLodgeType),
        new OfficeSeed("legal_department_head", "Jefe/a del Departamento Jurídico", OfficeCategory.Administrative, false, 1270, null, false, GrandLodgeType),
        new OfficeSeed("regional_delegate", "Delegado/a Regional o Especial del Gran Maestro", OfficeCategory.Administrative, false, 1280, null, false, GrandLodgeType)
    };

    /// <summary>Todos los cargos sembrados: de Taller y de la Orden.</summary>
    public static IEnumerable<OfficeSeed> AllOffices => WorkshopOffices.Concat(OrderOffices);
}

public sealed record SecurityProfileSeed(
    string Code,
    string Name,
    string Scope,
    string Category,
    string Description);

public sealed record OfficeSeed(
    string Code,
    string Name,
    string Category,
    bool IsPrimary,
    int SortOrder,
    IReadOnlyList<string>? Aliases = null,
    bool IsAdjunct = false,
    string OrganizationType = "workshop");
