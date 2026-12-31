using PMGM.Api.Modules.ModuleBanners;
using Xunit;

namespace PMGM.Api.Tests.Encabezados;

public sealed class ModuleBannerRulesTests
{
    [Theory]
    [InlineData("biblioteca-virtual")]
    [InlineData("biblioteca-fisica")]
    [InlineData("museo")]
    [InlineData("documentos-oficiales")]
    [InlineData("comunicaciones")]
    public void Los_cinco_modulos_tienen_encabezado_editable(string key) => Assert.Contains(key, ModuleBannerKeys.All);

    [Fact]
    public void Solo_esos_cinco_modulos_existen() => Assert.Equal(5, ModuleBannerKeys.All.Length);

    [Fact]
    public void El_parrafo_vacio_es_valido_y_vuelve_al_texto_original() => Assert.Null(ModuleBannerEndpoints.ValidateParagraph("  "));

    [Fact]
    public void El_parrafo_admite_el_largo_maximo_y_no_mas()
    {
        Assert.Null(ModuleBannerEndpoints.ValidateParagraph(new string('a', ModuleBannerKeys.MaxParagraph)));
        Assert.NotNull(ModuleBannerEndpoints.ValidateParagraph(new string('a', ModuleBannerKeys.MaxParagraph + 1)));
    }

    [Fact]
    public void El_parrafo_rechaza_caracteres_de_control_pero_admite_saltos_de_linea()
    {
        Assert.Null(ModuleBannerEndpoints.ValidateParagraph("Primera línea\nSegunda línea"));
        Assert.NotNull(ModuleBannerEndpoints.ValidateParagraph("Texto\u0007con control"));
    }

    [Theory]
    [InlineData("image/png", true)]
    [InlineData("image/jpeg", true)]
    [InlineData("image/svg+xml", false)]
    [InlineData("image/gif", false)]
    [InlineData("application/pdf", false)]
    [InlineData(null, false)]
    public void Solo_se_aceptan_png_y_jpg(string? contentType, bool expected) => Assert.Equal(expected, SafeImageUpload.IsImage(contentType));

    [Theory]
    [InlineData(null, false)]
    [InlineData("ab", false)]
    [InlineData("Portada azul del libro", true)]
    public void El_texto_alternativo_es_obligatorio_y_corto(string? alt, bool valid) => Assert.Equal(valid, SafeImageUpload.ValidateAlt(alt) is null);

    [Fact]
    public void El_texto_alternativo_no_pasa_de_su_maximo()
    {
        Assert.Null(SafeImageUpload.ValidateAlt(new string('a', SafeImageUpload.MaxAltLength)));
        Assert.NotNull(SafeImageUpload.ValidateAlt(new string('a', SafeImageUpload.MaxAltLength + 1)));
    }

    [Fact]
    public void La_portada_pesa_menos_que_el_encabezado() => Assert.True(SafeImageUpload.MaxCoverBytes < SafeImageUpload.MaxBannerBytes);
}
