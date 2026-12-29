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
        new OfficeSeed("venerable_maestro", "Venerable Maestro", OfficeCategory.Administrative, true, 10),
        new OfficeSeed("inmediato_ex_venerable_maestro", "Inmediato Ex Venerable Maestro", OfficeCategory.Administrative, true, 20),
        new OfficeSeed("primer_vigilante", "Primer Vigilante", OfficeCategory.Administrative, true, 30),
        new OfficeSeed("segundo_vigilante", "Segundo Vigilante", OfficeCategory.Administrative, true, 40),
        new OfficeSeed("orador", "Orador", OfficeCategory.Administrative, true, 50),
        new OfficeSeed("secretario", "Secretario/a", OfficeCategory.Administrative, true, 60),
        new OfficeSeed("hospitalario", "Hospitalario/a", OfficeCategory.Administrative, true, 70),
        new OfficeSeed("tesorero", "Tesorero/a", OfficeCategory.Administrative, true, 80),
        new OfficeSeed("primer_diacono", "Primer Diácono", OfficeCategory.Ritual, false, 110),
        new OfficeSeed("segundo_diacono", "Segundo Diácono", OfficeCategory.Ritual, false, 120),
        new OfficeSeed("maestro_de_ceremonias", "Maestro de Ceremonias", OfficeCategory.Ritual, false, 130),
        new OfficeSeed("guarda_templo_interno", "Guarda Templo Interno", OfficeCategory.Ritual, false, 140),
        new OfficeSeed("guarda_templo_externo", "Guarda Templo Externo", OfficeCategory.Ritual, false, 150, new[] { "Retejador" }),
        new OfficeSeed("maestro_de_armonia", "Maestro de Armonía", OfficeCategory.Ritual, false, 160)
        ,new OfficeSeed("tesorero_adjunto", "Tesorero Adjunto", OfficeCategory.Administrative, false, 85, null, true)
        ,new OfficeSeed("secretario_adjunto", "Secretario Adjunto", OfficeCategory.Administrative, false, 86, null, true)
        ,new OfficeSeed("hospitalario_adjunto", "Hospitalario Adjunto", OfficeCategory.Administrative, false, 87, null, true)
    };

    /// <summary>
    /// Cargos de la Orden (Gran Logia) tomados de la Constitución y Reglamento General (edición oficial 2018): Gran Oficialidad (Art. 67 de la Constitución, con sus adjuntos), Jefes de Departamento (Reglamento Art. 22.1) y Delegados (Constitución Arts. 69–71). Pedido del Sponsor el 2026-12-13. No los usan las planillas de Taller ni el
    /// historial de Taller (esos flujos filtran por tipo de organización); solo confieren acceso si el cargo está
    /// registrado en la organización tipo Gran Logia (ver OfficeRoleConferral).
    /// </summary>
    public static readonly IReadOnlyList<OfficeSeed> OrderOffices = new[]
    {
        new OfficeSeed("gran_maestro", "Gran Maestro", OfficeCategory.Administrative, true, 1010, null, false, GrandLodgeType),
        new OfficeSeed("inmediato_ex_gran_maestro", "Inmediato Ex Gran Maestro", OfficeCategory.Administrative, true, 1020, null, false, GrandLodgeType),
        new OfficeSeed("gran_primer_vigilante", "Gran Primer Vigilante", OfficeCategory.Administrative, true, 1030, null, false, GrandLodgeType),
        new OfficeSeed("gran_segundo_vigilante", "Gran Segundo Vigilante", OfficeCategory.Administrative, true, 1040, null, false, GrandLodgeType),
        new OfficeSeed("gran_orador", "Gran Orador/a", OfficeCategory.Administrative, true, 1050, null, false, GrandLodgeType),
        new OfficeSeed("gran_secretario", "Gran Secretario/a", OfficeCategory.Administrative, true, 1060, null, false, GrandLodgeType),
        new OfficeSeed("gran_secretario_adjunto", "Gran Secretario/a Adjunto/a", OfficeCategory.Administrative, false, 1065, null, true, GrandLodgeType),
        new OfficeSeed("gran_tesorero", "Gran Tesorero/a", OfficeCategory.Administrative, true, 1070, null, false, GrandLodgeType),
        new OfficeSeed("gran_tesorero_adjunto", "Gran Tesorero/a Adjunto/a", OfficeCategory.Administrative, false, 1075, null, true, GrandLodgeType),
        new OfficeSeed("gran_hospitalario", "Gran Hospitalario/a", OfficeCategory.Administrative, true, 1080, null, false, GrandLodgeType),
        new OfficeSeed("gran_hospitalario_adjunto", "Gran Hospitalario/a Adjunto/a", OfficeCategory.Administrative, false, 1085, null, true, GrandLodgeType),
        new OfficeSeed("gran_archivero", "Gran Archivero/a", OfficeCategory.Administrative, false, 1090, null, false, GrandLodgeType),
        new OfficeSeed("bibliotecario", "Bibliotecario/a", OfficeCategory.Administrative, false, 1100, null, false, GrandLodgeType),
        new OfficeSeed("comunicaciones", "Comunicaciones", OfficeCategory.Administrative, false, 1110, null, false, GrandLodgeType),
        new OfficeSeed("administracion_museo", "Administración de Museo", OfficeCategory.Administrative, false, 1115, null, false, GrandLodgeType),
        new OfficeSeed("gran_maestro_de_ceremonias", "Gran Maestro de Ceremonias", OfficeCategory.Ritual, false, 1130, null, false, GrandLodgeType),
        new OfficeSeed("gran_maestro_de_ceremonias_adjunto", "Gran Maestro de Ceremonias Adjunto", OfficeCategory.Ritual, false, 1135, null, true, GrandLodgeType),
        new OfficeSeed("gran_primer_diacono", "Gran Primer Diácono", OfficeCategory.Ritual, false, 1140, null, false, GrandLodgeType),
        new OfficeSeed("gran_segundo_diacono", "Gran Segundo Diácono", OfficeCategory.Ritual, false, 1150, null, false, GrandLodgeType),
        new OfficeSeed("gran_guarda_templo_interno", "Gran Guarda Templo Interno", OfficeCategory.Ritual, false, 1160, null, false, GrandLodgeType),
        new OfficeSeed("gran_guarda_templo_externo", "Gran Guarda Templo Externo", OfficeCategory.Ritual, false, 1170, null, false, GrandLodgeType),
        new OfficeSeed("gran_maestro_de_armonia", "Gran Maestro de la Armonía", OfficeCategory.Ritual, false, 1180, null, false, GrandLodgeType),
        new OfficeSeed("regimen_interior", "Régimen Interior", OfficeCategory.Administrative, true, 1210, null, false, GrandLodgeType),
        new OfficeSeed("jefatura_departamento_docencia", "Jefe/a del Departamento de Docencia Masónica", OfficeCategory.Administrative, false, 1220, null, false, GrandLodgeType),
        new OfficeSeed("jefatura_departamento_accion", "Jefe/a del Departamento de Acción Masónica", OfficeCategory.Administrative, false, 1230, null, false, GrandLodgeType),
        new OfficeSeed("jefatura_departamento_publicaciones", "Jefe/a del Departamento de Publicaciones", OfficeCategory.Administrative, false, 1240, null, false, GrandLodgeType),
        new OfficeSeed("gran_canciller", "Gran Canciller (Relaciones Exteriores)", OfficeCategory.Administrative, false, 1250, null, false, GrandLodgeType),
        new OfficeSeed("jefatura_departamento_relaciones_publicas", "Jefe/a del Departamento de Relaciones Públicas", OfficeCategory.Administrative, false, 1260, null, false, GrandLodgeType),
        new OfficeSeed("jefatura_departamento_juridico", "Jefe/a del Departamento Jurídico", OfficeCategory.Administrative, false, 1270, null, false, GrandLodgeType),
        new OfficeSeed("delegado_regional", "Delegado/a Regional o Especial del Gran Maestro", OfficeCategory.Administrative, false, 1280, null, false, GrandLodgeType)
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
