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
        Assert.Equal(RegionalDelegateRules.TooManyCities, RegionalDelegateRules.Clean(Enumerable.Range(1, 61).Select(i => $"Ciudad {i}")).Error);
        Assert.Equal(RegionalDelegateRules.CityTooLong, RegionalDelegateRules.Clean([new string('a', 81)]).Error);
    }

    [Theory]
    [InlineData("  Ñuble   y Bío Bío ", "Ñuble y Bío Bío")]
    [InlineData("Perú", "Perú")]
    public void El_nombre_de_la_Delegacion_se_limpia(string raw, string expected)
    {
        var (name, error) = RegionalDelegateRules.CleanName(raw);
        Assert.Null(error);
        Assert.Equal(expected, name);
    }

    [Theory]
    [InlineData("ab")]
    [InlineData("   ")]
    [InlineData(null)]
    public void El_nombre_de_la_Delegacion_exige_al_menos_tres_caracteres(string? raw)
        => Assert.Equal(RegionalDelegateRules.NameInvalid, RegionalDelegateRules.CleanName(raw).Error);

    [Fact]
    public void Las_seis_Delegaciones_actuales_tienen_nombres_distintos_al_normalizarlos()
    {
        Assert.Equal(6, RegionalDelegateRules.InitialDelegations.Length);
        Assert.Equal(6, RegionalDelegateRules.InitialDelegations.Select(RegionalDelegateRules.Key).Distinct().Count());
        Assert.Equal("nuble y bio bio", RegionalDelegateRules.Key("Ñuble y Bío Bío"));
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
