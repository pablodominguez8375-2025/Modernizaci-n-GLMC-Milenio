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
    public void El_cargo_confiere_su_rol_de_Taller(string office, string role)
        => Assert.Equal(role, OfficeRoleConferral.RoleByOffice[office]);

    [Theory]
    [InlineData("treasurer")]
    [InlineData("hospitalaria")]
    [InlineData("secretary_deputy")]
    [InlineData("first_deacon")]
    public void Tesoreria_Hospitalaria_adjuntos_y_rituales_no_confieren_roles_solos(string office)
        => Assert.False(OfficeRoleConferral.RoleByOffice.ContainsKey(office));

    [Fact]
    public void Solo_el_cargo_vigente_confiere()
    {
        var today = new DateOnly(2026, 12, 13);
        Assert.True(OfficeRoleConferral.IsCurrent(null, null, today));
        Assert.True(OfficeRoleConferral.IsCurrent(new DateOnly(2026, 1, 1), new DateOnly(2026, 12, 31), today));
        Assert.False(OfficeRoleConferral.IsCurrent(new DateOnly(2024, 1, 1), new DateOnly(2025, 12, 31), today));
        Assert.False(OfficeRoleConferral.IsCurrent(new DateOnly(2027, 1, 1), null, today));
    }
}
