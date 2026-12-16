using PMGM.Api.Modules.Authorization;
using Xunit;

namespace PMGM.Api.Tests.Authorization;

public sealed class OfficeRoleConferralTests
{
    [Theory]
    [InlineData("worshipful_master", InstitutionalRoles.TallerVenerable)]
    [InlineData("venerable_master", InstitutionalRoles.TallerVenerable)]
    [InlineData("immediate_past_master", InstitutionalRoles.TallerInmediatoExVenerable)]
    [InlineData("first_warden", InstitutionalRoles.TallerPrimerVigilante)]
    [InlineData("second_warden", InstitutionalRoles.TallerSegundoVigilante)]
    [InlineData("orator", InstitutionalRoles.TallerOrador)]
    [InlineData("secretary", InstitutionalRoles.TallerSecretaria)]
    [InlineData("master_of_ceremonies", InstitutionalRoles.TallerMaestroCeremonias)]
    public void El_cargo_confiere_su_rol_de_Taller(string office, string role)
        => Assert.Equal(role, OfficeRoleConferral.RoleFor(office, "workshop"));

    [Theory]
    [InlineData("worshipful_master", "venerable_maestro")]
    [InlineData("venerable_master", "venerable_maestro")]
    [InlineData("immediate_past_master", "inmediato_ex_venerable_maestro")]
    [InlineData("first_warden", "primer_vigilante")]
    [InlineData("second_warden", "segundo_vigilante")]
    [InlineData("orator", "orador")]
    [InlineData("secretary", "secretario")]
    [InlineData("master_of_ceremonies", "maestro_de_ceremonias")]
    public void Alias_ingles_y_codigo_espanol_confieren_el_mismo_rol_en_Taller(string english, string spanish)
        => Assert.Equal(
            OfficeRoleConferral.RoleFor(spanish, "workshop"),
            OfficeRoleConferral.RoleFor(english, "workshop"));

    [Theory]
    [InlineData("treasurer", "tesorero", InstitutionalRoles.TallerTesoreria)]
    [InlineData("hospitalaria", "hospitalario", InstitutionalRoles.TallerHospitalaria)]
    public void Tesoreria_y_Hospitalaria_de_Taller_confieren_su_rol_al_registrarse_como_cargo(string english, string spanish, string role)
    {
        Assert.Equal(role, OfficeRoleConferral.RoleFor(spanish, "workshop"));
        Assert.Equal(role, OfficeRoleConferral.RoleFor(english, "workshop"));
        Assert.Null(OfficeRoleConferral.RoleFor(spanish, "grand_lodge"));
    }

    [Theory]
    [InlineData("secretary_deputy")]
    [InlineData("treasurer_deputy")]
    [InlineData("hospitalaria_deputy")]
    [InlineData("first_deacon")]
    [InlineData("master_of_ceremonies_deputy")]
    public void Adjuntos_y_rituales_de_Taller_no_confieren_roles_solos(string office)
        => Assert.Null(OfficeRoleConferral.RoleFor(office, "workshop"));

    [Fact]
    public void Solo_el_cargo_vigente_confiere()
    {
        var today = new DateOnly(2026, 12, 13);
        Assert.True(OfficeRoleConferral.IsCurrent(null, null, today));
        Assert.True(OfficeRoleConferral.IsCurrent(new DateOnly(2026, 1, 1), new DateOnly(2026, 12, 31), today));
        Assert.False(OfficeRoleConferral.IsCurrent(new DateOnly(2024, 1, 1), new DateOnly(2025, 12, 31), today));
        Assert.False(OfficeRoleConferral.IsCurrent(new DateOnly(2027, 1, 1), null, today));
    }

    [Theory]
    [InlineData("grand_master", InstitutionalRoles.GranMaestria)]
    [InlineData("grand_secretary", InstitutionalRoles.GranSecretaria)]
    [InlineData("internal_affairs", InstitutionalRoles.RegimenInterior)]
    [InlineData("grand_first_warden", InstitutionalRoles.GranPrimerVigilante)]
    [InlineData("grand_second_warden", InstitutionalRoles.GranSegundoVigilante)]
    [InlineData("grand_orator", InstitutionalRoles.GranOrador)]
    [InlineData("bibliotecario", InstitutionalRoles.Librarian)]
    [InlineData("comunicaciones", InstitutionalRoles.Communications)]
    [InlineData("grand_treasurer", InstitutionalRoles.GranTesoreria)]
    [InlineData("grand_hospitalaria", InstitutionalRoles.GranHospitalaria)]
    [InlineData("immediate_past_grand_master", InstitutionalRoles.InmediatoExGranMaestro)]
    [InlineData("grand_archivist", InstitutionalRoles.GrandArchivist)]
    [InlineData("instruction_department_head", InstitutionalRoles.JefaturaDepartamentoDocencia)]
    public void Un_cargo_de_la_Orden_confiere_su_rol_solo_en_la_Gran_Logia(string office, string role)
    {
        Assert.Equal(role, OfficeRoleConferral.RoleFor(office, "grand_lodge"));
        Assert.Null(OfficeRoleConferral.RoleFor(office, "workshop")); // registrado en un Taller: no concede nada
    }

    [Theory]
    [InlineData("grand_master", "gran_maestro")]
    [InlineData("immediate_past_grand_master", "inmediato_ex_gran_maestro")]
    [InlineData("grand_first_warden", "gran_primer_vigilante")]
    [InlineData("grand_second_warden", "gran_segundo_vigilante")]
    [InlineData("grand_orator", "gran_orador")]
    [InlineData("grand_secretary", "gran_secretario")]
    [InlineData("grand_archivist", "gran_archivero")]
    [InlineData("internal_affairs", "regimen_interior")]
    [InlineData("instruction_department_head", "jefatura_departamento_docencia")]
    public void Alias_ingles_y_codigo_espanol_confieren_el_mismo_rol_en_la_Orden(string english, string spanish)
        => Assert.Equal(
            OfficeRoleConferral.RoleFor(spanish, "grand_lodge"),
            OfficeRoleConferral.RoleFor(english, "grand_lodge"));

    [Theory]
    [InlineData("grand_secretary_deputy")]
    [InlineData("grand_treasurer_deputy")]
    [InlineData("grand_master_of_ceremonies")]
    [InlineData("regional_delegate")]
    public void Tesoreria_Hospitalaria_adjuntos_rituales_y_delegados_de_la_Orden_no_confieren_solos(string office)
        => Assert.Null(OfficeRoleConferral.RoleFor(office, "grand_lodge"));

    [Theory]
    [InlineData("worshipful_master", "grand_lodge")]
    [InlineData("secretary", "grand_lodge")]
    [InlineData("worshipful_master", "support")]
    public void Un_cargo_de_Taller_no_confiere_fuera_de_un_Taller(string office, string organizationType)
        => Assert.Null(OfficeRoleConferral.RoleFor(office, organizationType));

    [Fact]
    public void Todo_cargo_de_la_Orden_sembrado_esta_en_el_catalogo_de_la_Gran_Logia()
    {
        Assert.Equal(29, PMGM.Api.Modules.Bootstrap.BootstrapCodes.OrderOffices.Count);
        Assert.All(PMGM.Api.Modules.Bootstrap.BootstrapCodes.OrderOffices, x => Assert.Equal("grand_lodge", x.OrganizationType));
        Assert.All(OfficeRoleConferral.OrderRoleByOffice.Keys, code =>
            Assert.Contains(PMGM.Api.Modules.Bootstrap.BootstrapCodes.OrderOffices, x => x.Code == code));
    }
}
