using PMGM.Api.Modules.GrandSecretariat;
using Xunit;

namespace PMGM.Api.Tests.GrandSecretariat;

public sealed class SpaceCityPolicyTests
{
    [Theory]
    [InlineData("Santiago", "Santiago", true)]
    [InlineData(" santiago ", "SANTIAGO", true)]
    [InlineData("Concepción", "Concepcion", true)]
    [InlineData("Valparaíso", "Santiago", false)]
    [InlineData(null, "Santiago", true)]
    [InlineData("", "Valparaíso", true)]
    [InlineData("Santiago", null, false)]
    [InlineData("Santiago", "  ", false)]
    [InlineData("Viña  del   Mar", "viña del mar", true)]
    public void Taller_ve_solo_los_espacios_de_su_ciudad(string? spaceCity, string? lodgeCity, bool expected)
        => Assert.Equal(expected, SpaceCityPolicy.IsVisibleTo(spaceCity, lodgeCity));

    [Fact]
    public void Normalize_recorta_y_vacia()
    {
        Assert.Equal("Temuco", SpaceCityPolicy.Normalize("  Temuco "));
        Assert.Equal("Viña del Mar", SpaceCityPolicy.Normalize(" Viña   del  Mar "));
        Assert.Null(SpaceCityPolicy.Normalize("   "));
        Assert.Null(SpaceCityPolicy.Normalize(null));
    }
}
