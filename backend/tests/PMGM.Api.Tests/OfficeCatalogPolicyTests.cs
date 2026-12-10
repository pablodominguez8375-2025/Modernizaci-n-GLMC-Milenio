using PMGM.Api.Modules.Bootstrap;
using Xunit;

namespace PMGM.Api.Tests;

public sealed class OfficeCatalogPolicyTests
{
    private static Dictionary<string, IReadOnlyList<IReadOnlyDictionary<string, string>>> Sheets(string officeCode)
    {
        static IReadOnlyDictionary<string, string> Row(string file, params string[] fields)
        {
            var schema = InitialLoadTemplateEndpoints.Sheets.Single(s => s.Name == file);
            return schema.Columns.Zip(fields).ToDictionary(x => x.First, x => x.Second, StringComparer.Ordinal);
        }

        return new(StringComparer.Ordinal)
        {
            ["Talleres.csv"] = [Row("Talleres.csv", "taller23", "23", "Taller de prueba", "STGO", "Santiago", "Chile")],
            ["Hermanos.csv"] = [Row("Hermanos.csv", "hermano1", "rut", "12.345.678-5", "Ejemplo", "Sintético",
                "qa@example.invalid", "taller23", "3", "active", "regular")],
            ["CargosVigentes.csv"] = [Row("CargosVigentes.csv", "hermano1", "taller23", officeCode, "2026-01-01", "2026")]
        };
    }

    [Theory]
    [InlineData("orador_adjunto", "orador_adjunto")]
    [InlineData("  Tesorero-Adjunto ", "tesorero-adjunto")]
    [InlineData("a1", "a1")]
    public void Valid_codes_are_normalized(string input, string expected)
        => Assert.Equal(expected, OfficeCatalogPolicy.NormalizeCode(input));

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("a")]
    [InlineData("_abc")]
    [InlineData("tiene espacio")]
    [InlineData("ñandu")]
    [InlineData("codigo_de_mas_de_treinta_y_dos_caracteres_x")]
    public void Invalid_codes_are_rejected(string? input)
        => Assert.Null(OfficeCatalogPolicy.NormalizeCode(input));

    [Fact]
    public void Field_validation_returns_stable_codes()
    {
        Assert.Equal("INVALID_NAME", OfficeCatalogPolicy.ValidateFields(new OfficeCatalogRequest(Name: "  "), creating: true));
        Assert.Equal("INVALID_NAME", OfficeCatalogPolicy.ValidateFields(new OfficeCatalogRequest(Name: new string('x', 241)), creating: false));
        Assert.Equal("INVALID_DESCRIPTION", OfficeCatalogPolicy.ValidateFields(new OfficeCatalogRequest(Name: "ok", Description: new string('d', 1201)), creating: true));
        Assert.Equal("INVALID_CATEGORY", OfficeCatalogPolicy.ValidateFields(new OfficeCatalogRequest(Name: "ok", Category: "otra"), creating: true));
        Assert.Equal("INVALID_SORT_ORDER", OfficeCatalogPolicy.ValidateFields(new OfficeCatalogRequest(Name: "ok", SortOrder: -1), creating: true));
        Assert.Equal("INVALID_SORT_ORDER", OfficeCatalogPolicy.ValidateFields(new OfficeCatalogRequest(Name: "ok", SortOrder: 10000), creating: true));
        Assert.Null(OfficeCatalogPolicy.ValidateFields(new OfficeCatalogRequest(Name: "Orador Adjunto", Category: "ritual", Description: "x", SortOrder: 95), creating: true));
        // En una edición parcial, solo se valida lo que viene.
        Assert.Null(OfficeCatalogPolicy.ValidateFields(new OfficeCatalogRequest(IsActive: false), creating: false));
    }

    [Fact]
    public void Base_offices_are_protected_but_adjuncts_are_not()
    {
        Assert.True(OfficeCatalogPolicy.IsProtectedBase("worshipful_master"));
        Assert.True(OfficeCatalogPolicy.IsProtectedBase("treasurer"));
        Assert.False(OfficeCatalogPolicy.IsProtectedBase("treasurer_deputy"));
        Assert.False(OfficeCatalogPolicy.IsProtectedBase("master_of_ceremonies"));
        Assert.False(OfficeCatalogPolicy.IsProtectedBase("inventado"));
    }

    [Fact]
    public void Seeded_codes_fit_the_planilla_limit_and_the_catalog_code_rules()
    {
        foreach (var seed in BootstrapCodes.WorkshopOffices)
            Assert.Equal(seed.Code, OfficeCatalogPolicy.NormalizeCode(seed.Code));
    }

    [Fact]
    public void Preflight_without_a_catalog_keeps_using_the_seeded_codes()
    {
        Assert.True(InitialLoadPreflightPolicy.Inspect(Sheets("worshipful_master")).Valid);
        Assert.True(InitialLoadPreflightPolicy.Inspect(Sheets("treasurer_deputy")).Valid);
        Assert.False(InitialLoadPreflightPolicy.Inspect(Sheets("orador_adjunto")).Valid);
    }

    [Fact]
    public void Preflight_accepts_a_code_created_in_the_catalog_and_rejects_a_deactivated_one()
    {
        var active = new HashSet<string>(StringComparer.Ordinal) { "worshipful_master", "orador_adjunto" };

        Assert.True(InitialLoadPreflightPolicy.Inspect(Sheets("orador_adjunto"), active).Valid);

        // «treasurer» fue desactivado en la base de datos: ya no es válido, aunque esté en la lista sembrada.
        var result = InitialLoadPreflightPolicy.Inspect(Sheets("treasurer"), active);
        Assert.False(result.Valid);
        Assert.Contains(result.Findings, x => x.Sheet == "CargosVigentes.csv" && x.Field == "officeCode");
    }
}
