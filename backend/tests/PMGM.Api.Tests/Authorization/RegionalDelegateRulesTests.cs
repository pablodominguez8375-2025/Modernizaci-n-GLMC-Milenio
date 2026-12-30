using Xunit;
using PMGM.Api.Modules.Authorization;
using PMGM.Api.Modules.RegionalDelegates;

namespace PMGM.Api.Tests.Authorization;

public sealed class RegionalDelegateRulesTests
{
    [Theory]
    [InlineData("  Concepción ", "concepcion")]
    [InlineData("VALPARAÍSO", "valparaiso")]
    [InlineData("Puerto   Montt", "puerto montt")]
    [InlineData(null, "")]
    public void La_ciudad_se_compara_sin_tildes_ni_mayusculas(string? city, string expected)
        => Assert.Equal(expected, RegionalDelegateRules.Key(city));

    [Fact]
    public void Una_lista_de_ciudades_quita_vacias_y_repetidas()
    {
        var (cities, error) = RegionalDelegateRules.Clean(["Concepción", "concepcion", " ", "Temuco"]);
        Assert.Null(error);
        Assert.Equal(["Concepción", "Temuco"], cities.Select(x => x.City));
    }

    [Fact]
    public void Hay_un_maximo_de_ciudades_y_de_largo_por_nombre()
    {
        Assert.Equal(RegionalDelegateRules.TooManyCities, RegionalDelegateRules.Clean(Enumerable.Range(1, 41).Select(i => $"Ciudad {i}")).Error);
        Assert.Equal(RegionalDelegateRules.CityTooLong, RegionalDelegateRules.Clean([new string('a', 81)]).Error);
    }

    [Fact]
    public void El_cargo_de_Delegado_Regional_confiere_solo_su_rol_y_nunca_el_alcance_de_la_Orden()
    {
        Assert.True(OfficeRoleConferral.IsRegionalDelegate("delegado_regional", "grand_lodge"));
        Assert.True(OfficeRoleConferral.IsRegionalDelegate("regional_delegate", "grand_lodge"));
        Assert.False(OfficeRoleConferral.IsRegionalDelegate("delegado_regional", "workshop"));
        Assert.Null(OfficeRoleConferral.RoleFor("delegado_regional", "grand_lodge"));
        Assert.False(OfficeRoleConferral.IsOrderRole(InstitutionalRoles.DelegadoRegional));
    }
}
