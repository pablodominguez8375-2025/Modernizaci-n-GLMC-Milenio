using System.Security.Claims;
using PMGM.Api.Modules.Authorization;
using PMGM.Api.Modules.Membership;
using Xunit;

namespace PMGM.Api.Tests;

public sealed class MemberRutRevealPolicyTests
{
    private static readonly Guid Own = Guid.NewGuid();
    private static readonly Guid Other = Guid.NewGuid();

    private static ClaimsPrincipal Lodge(string role) => new(new ClaimsIdentity(
        [new Claim(InstitutionalClaims.Role, role), new Claim(InstitutionalClaims.Organization, Own.ToString())], "test"));

    [Theory]
    [InlineData(InstitutionalRoles.TallerVenerable, true)]
    [InlineData(InstitutionalRoles.TallerSecretaria, true)]
    [InlineData(InstitutionalRoles.TallerTesoreria, true)]
    [InlineData(InstitutionalRoles.TallerHospitalaria, true)]
    [InlineData(InstitutionalRoles.TallerOrador, false)]
    [InlineData(InstitutionalRoles.TallerPrimerVigilante, false)]
    public void Tesoreria_secretaria_venerable_y_hospitalaria_ven_el_rut_de_su_propio_taller(string role, bool expected)
    {
        var access = new InstitutionalAccessService();
        Assert.Equal(expected, MemberProfilePrivacy.CanRevealRut(access, Lodge(role), [Own]));
    }

    [Fact]
    public void El_venerable_no_ve_el_rut_de_hermanos_de_otro_taller()
    {
        var access = new InstitutionalAccessService();
        Assert.False(MemberProfilePrivacy.CanRevealRut(access, Lodge(InstitutionalRoles.TallerVenerable), [Other]));
        Assert.False(MemberProfilePrivacy.CanRevealRut(access, Lodge(InstitutionalRoles.TallerVenerable), []));
    }

    [Theory]
    [InlineData(InstitutionalRoles.GranSecretaria, true)]
    [InlineData(InstitutionalRoles.GranMaestria, true)]
    [InlineData(InstitutionalRoles.RegimenInterior, true)]
    [InlineData(InstitutionalRoles.GranTesoreria, true)]
    [InlineData(InstitutionalRoles.GranHospitalaria, true)]
    [InlineData(InstitutionalRoles.GranOrador, false)]
    public void Los_cargos_de_la_orden_indicados_ven_el_rut_de_cualquier_hermano(string role, bool expected)
    {
        var access = new InstitutionalAccessService();
        var user = new ClaimsPrincipal(new ClaimsIdentity([new Claim(InstitutionalClaims.Role, role), new Claim(InstitutionalClaims.Scope, "order")], "test"));
        Assert.Equal(expected, MemberProfilePrivacy.CanRevealRut(access, user, [Other]));
    }
}
