using PMGM.Api.Modules.PhysicalLibrary;
using Xunit;

namespace PMGM.Api.Tests.PhysicalLibrary;

public sealed class DeweyClassificationTests
{
    [Fact]
    public void Hay_diez_clases_de_000_a_900()
    {
        Assert.Equal(10, DeweyClassification.Classes.Count);
        Assert.Equal(["000", "100", "200", "300", "400", "500", "600", "700", "800", "900"], DeweyClassification.Classes.Select(x => x.Code));
    }

    [Theory]
    [InlineData("297", true)]
    [InlineData("297.4", true)]
    [InlineData("  297,4 ", true)]
    [InlineData("005.133", true)]
    [InlineData(null, true)]
    [InlineData("", true)]
    [InlineData("29", false)]
    [InlineData("2974", false)]
    [InlineData("297.", false)]
    [InlineData("abc", false)]
    [InlineData("297.4.1", false)]
    public void El_numero_se_valida_y_es_opcional(string? value, bool valid)
        => Assert.Equal(valid, DeweyClassification.Validate(value) is null);

    [Theory]
    [InlineData("297.4", "200")]
    [InlineData("005.133", "000")]
    [InlineData("944", "900")]
    [InlineData(null, null)]
    [InlineData("xx", null)]
    public void La_clase_se_deduce_del_primer_digito(string? number, string? expected)
        => Assert.Equal(expected, DeweyClassification.ClassOf(number));

    [Fact]
    public void Un_libro_con_numero_Dewey_invalido_se_rechaza_con_mensaje_en_espanol()
    {
        var bad = new BookFields("Símbolos y valores", "Varios autores", 1, DeweyNumber: "xyz");
        Assert.Equal(DeweyClassification.Invalid, PhysicalLibraryRules.ValidateBook(bad));
        Assert.Null(PhysicalLibraryRules.ValidateBook(bad with { DeweyNumber = "366.1" }));
    }
}
