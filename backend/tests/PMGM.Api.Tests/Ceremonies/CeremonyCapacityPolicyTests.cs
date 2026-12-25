using PMGM.Api.Modules.Ceremonies;
using Xunit;

namespace PMGM.Api.Tests.Ceremonies;

public sealed class CeremonyCapacityPolicyTests
{
    [Theory]
    [InlineData(0, false)]
    [InlineData(2, false)]
    [InlineData(3, true)]
    [InlineData(4, true)]
    public void El_tope_son_tres_graduantes_por_ceremonia(int active, bool full)
        => Assert.Equal(full, CeremonyCapacityPolicy.IsFull(active));

    [Theory]
    [InlineData(CeremonyCodes.Type.Initiation, true)]
    [InlineData(CeremonyCodes.Type.WageIncrease, true)]
    [InlineData(CeremonyCodes.Type.Exaltation, true)]
    [InlineData(CeremonyCodes.Type.Affiliation, false)]
    [InlineData(CeremonyCodes.Type.Incorporation, false)]
    public void Solo_aplica_a_iniciacion_aumento_y_exaltacion(string type, bool applies)
        => Assert.Equal(applies, CeremonyCapacityPolicy.Applies(type));

    [Fact]
    public void El_mensaje_cita_el_articulo_segun_el_tipo()
    {
        Assert.Contains("1.6", CeremonyCapacityPolicy.Message(CeremonyCodes.Type.Initiation));
        Assert.Contains("3.5", CeremonyCapacityPolicy.Message(CeremonyCodes.Type.Exaltation));
    }
}
