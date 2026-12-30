using System.Security.Claims;
using PMGM.Api.Modules.Authorization;
using Xunit;

namespace PMGM.Api.Tests.Authorization;

/// <summary>«Cargos de la Orden»: consulta ampliada (Sponsor, 29-12-2026); registrar y editar sigue siendo de cuatro perfiles.</summary>
public sealed class OrderOfficeReadAuthorizationTests
{
    private static readonly InstitutionalAccessService Access = new();

    private static ClaimsPrincipal Order(string role) => new(new ClaimsIdentity(
        [new Claim(InstitutionalClaims.Role, role), new Claim(InstitutionalClaims.Scope, "order")], "test"));

    private static ClaimsPrincipal Lodge(string role) => new(new ClaimsIdentity(
        [new Claim(InstitutionalClaims.Role, role), new Claim(InstitutionalClaims.Organization, Guid.NewGuid().ToString())], "test"));

    [Theory]
    [InlineData(InstitutionalRoles.GranSecretaria, true)]
    [InlineData(InstitutionalRoles.GranMaestria, true)]
    [InlineData(InstitutionalRoles.RegimenInterior, true)]
    [InlineData(InstitutionalRoles.GranTesoreria, false)]
    [InlineData(InstitutionalRoles.GranHospitalaria, false)]
    public void En_la_orden_solo_tres_perfiles_editan(string role, bool canEdit)
    {
        Assert.True(Access.CanReadOrderOffices(Order(role)));
        Assert.Equal(canEdit, Access.CanEditOrderOffices(Order(role)));
    }

    [Theory]
    [InlineData(InstitutionalRoles.TallerTesoreria, true)]
    [InlineData(InstitutionalRoles.TallerSecretaria, true)]
    [InlineData(InstitutionalRoles.TallerVenerable, true)]
    [InlineData(InstitutionalRoles.TallerHospitalaria, true)]
    [InlineData(InstitutionalRoles.TallerOrador, false)]
    [InlineData(InstitutionalRoles.TallerPrimerVigilante, false)]
    public void En_el_taller_consultan_tesoreria_secretaria_venerable_y_hospitalaria_sin_editar(string role, bool canRead)
    {
        Assert.Equal(canRead, Access.CanReadOrderOffices(Lodge(role)));
        Assert.False(Access.CanEditOrderOffices(Lodge(role)));
    }

    [Fact]
    public void Un_hermano_sin_cargo_no_consulta()
    {
        Assert.False(Access.CanReadOrderOffices(new ClaimsPrincipal(new ClaimsIdentity([new Claim(InstitutionalClaims.Organization, Guid.NewGuid().ToString())], "test"))));
        Assert.False(Access.CanReadOrderOffices(Order(InstitutionalRoles.GranOrador)));
    }
}
