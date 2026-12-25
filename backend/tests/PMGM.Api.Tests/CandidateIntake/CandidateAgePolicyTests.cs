using PMGM.Api.Modules.CandidateIntake;
using Xunit;

namespace PMGM.Api.Tests.CandidateIntake;

public sealed class CandidateAgePolicyTests
{
    [Theory]
    [InlineData("2008-12-26", "2026-12-25", 17)]
    [InlineData("2008-12-25", "2026-12-25", 18)]
    [InlineData("2000-02-29", "2027-02-27", 26)]
    [InlineData("2000-02-29", "2027-02-28", 27)]
    public void Calcula_la_edad_cumplida_a_la_fecha_de_la_ceremonia(string birth, string on, int age)
        => Assert.Equal(age, CandidateAgePolicy.AgeOn(DateOnly.Parse(birth), DateOnly.Parse(on)));

    [Fact]
    public void Exige_18_anios_cumplidos_a_la_fecha_de_la_ceremonia()
    {
        Assert.False(CandidateAgePolicy.IsAdultOn(new DateOnly(2008, 12, 26), new DateOnly(2026, 12, 25)));
        Assert.True(CandidateAgePolicy.IsAdultOn(new DateOnly(2008, 12, 25), new DateOnly(2026, 12, 25)));
    }

    [Fact]
    public void Sin_fecha_de_nacimiento_no_se_bloquea()
        => Assert.True(CandidateAgePolicy.IsAdultOn(null, new DateOnly(2026, 12, 25)));
}
