using System.Text.Json;
using PMGM.Api.Modules.Bootstrap;
using Xunit;

namespace PMGM.Api.Tests;

public sealed class InitialLoadCsvPreviewPolicyTests
{
    private static Dictionary<string, string> Synthetic()
    {
        var files = InitialLoadTemplateEndpoints.Sheets.ToDictionary(
            sheet => sheet.Name, sheet => string.Join(",", sheet.Columns) + "\r\n",
            StringComparer.Ordinal);
        files["Talleres.csv"] +=
            "taller23,23,\"Taller \"\"Sintético\"\"\",STGO,Santiago,Chile\r\n";
        files["Hermanos.csv"] +=
            "persona1,rut,12.345.678-5,\"Nombre, Sintético\",Prueba,qa@example.invalid,taller23,3,active,regular\n";
        files["CargosVigentes.csv"] +=
            "persona1,taller23,worshipful_master,2026-01-01,2026";
        return files;
    }

    [Fact]
    public void Valid_synthetic_csv_passes_static_rules_but_never_can_apply()
    {
        var result = InitialLoadCsvPreviewPolicy.Inspect(Synthetic());
        Assert.True(result.Valid, string.Join("; ", result.Findings.Select(x => x.Code)));
        Assert.False(result.CanApply);
        Assert.Equal(0, result.WritesPerformed);
        Assert.Empty(result.Findings);
        Assert.All(result.DataRowCounts.Values, count => Assert.Equal(1, count));
        Assert.Equal(3, result.DataRowCounts.Count);
    }

    [Fact]
    public void A_single_file_can_be_reviewed_on_its_own_without_cross_file_findings()
    {
        // Solo Hermanos: su Taller y los cargos no se pueden cruzar, pero el resto se revisa.
        var only = new Dictionary<string, string> { ["Hermanos.csv"] = Synthetic()["Hermanos.csv"] };
        var result = InitialLoadCsvPreviewPolicy.Inspect(only, partial: true);

        Assert.True(result.Valid);
        Assert.Empty(result.Findings);
        Assert.False(result.CanApply);
        Assert.Equal(0, result.WritesPerformed);
        Assert.Single(result.DataRowCounts);
    }

    [Fact]
    public void A_partial_review_still_reports_errors_inside_the_provided_file()
    {
        var files = Synthetic();
        var only = new Dictionary<string, string>
        {
            ["Hermanos.csv"] = files["Hermanos.csv"].Replace("12.345.678-5", "12.345.678-0", StringComparison.Ordinal)
        };
        var result = InitialLoadCsvPreviewPolicy.Inspect(only, partial: true);

        Assert.False(result.Valid);
        Assert.Contains(result.Findings, x => x.Sheet == "Hermanos.csv" && x.Code == "INVALID_RUT_CHECK_DIGIT");
        Assert.DoesNotContain(result.Findings, x => x.Code is "UNKNOWN_WORKSHOP" or "UNKNOWN_PERSON");
    }

    [Fact]
    public void Two_files_are_cross_checked_and_unknown_or_empty_sets_are_rejected()
    {
        var files = Synthetic();
        var two = new Dictionary<string, string>
        {
            ["Talleres.csv"] = files["Talleres.csv"], ["Hermanos.csv"] = files["Hermanos.csv"]
        };
        Assert.True(InitialLoadCsvPreviewPolicy.Inspect(two, partial: true).Valid);

        // Con Talleres presente, un Taller inexistente en Hermanos sí se detecta.
        two["Talleres.csv"] = "workshopCode,number,name,orienteCode,city,country\nOTRO,1,Otro,,Santiago,Chile\n";
        Assert.Contains(InitialLoadCsvPreviewPolicy.Inspect(two, partial: true).Findings,
            x => x.Code is "UNKNOWN_WORKSHOP" or "HEADER_MISMATCH" or "INVALID_CSV_STRUCTURE");

        Assert.False(InitialLoadCsvPreviewPolicy.Inspect(new Dictionary<string, string>(), partial: true).Valid);
        Assert.False(InitialLoadCsvPreviewPolicy.Inspect(
            new Dictionary<string, string> { ["Otro.csv"] = "x" }, partial: true).Valid);
        // Sin el modo parcial, siguen exigiéndose los tres.
        Assert.False(InitialLoadCsvPreviewPolicy.Inspect(two).Valid);
    }

    [Fact]
    public void Identity_error_reports_only_canonical_metadata()
    {
        var files = Synthetic();
        files["Hermanos.csv"] = files["Hermanos.csv"].Replace("12.345.678-5",
            "12.345.678-0", StringComparison.Ordinal);
        var result = InitialLoadCsvPreviewPolicy.Inspect(files);

        Assert.False(result.Valid);
        Assert.Contains(result.Findings, x => x.Sheet == "Hermanos.csv" &&
            x.Field == "identityNumber" && x.Row == 2 && x.Code == "INVALID_RUT_CHECK_DIGIT");
        Assert.False(result.CanApply);
        Assert.Equal(0, result.WritesPerformed);
        AssertNoPersonalValues(result);
    }

    [Fact]
    public void Broken_csv_cannot_reach_content_preflight()
    {
        var files = Synthetic();
        files["Hermanos.csv"] = "RUT,Email,Password\nprivate-secret";
        var result = InitialLoadCsvPreviewPolicy.Inspect(files);

        Assert.False(result.Valid);
        Assert.Contains(result.Findings, x => x.Code == "HEADER_MISMATCH");
        Assert.DoesNotContain("private-secret", JsonSerializer.Serialize(result));
        AssertNoPersonalValues(result);
    }

    [Fact]
    public void Unknown_workshop_and_invalid_office_are_rejected_without_values()
    {
        var files = Synthetic();
        files["CargosVigentes.csv"] = files["CargosVigentes.csv"]
            .Replace("taller23,worshipful_master", "taller99,invalid-office",
                StringComparison.Ordinal);
        var result = InitialLoadCsvPreviewPolicy.Inspect(files);

        Assert.False(result.Valid);
        Assert.Contains(result.Findings, x => x.Code == "UNKNOWN_WORKSHOP");
        Assert.Contains(result.Findings, x => x.Code == "PERSON_WORKSHOP_MISMATCH");
        Assert.Contains(result.Findings, x => x.Code == "UNKNOWN_OFFICE");
        Assert.DoesNotContain("taller99", JsonSerializer.Serialize(result));
    }

    [Fact]
    public void Duplicated_member_identity_cannot_pass_preflight()
    {
        var files = Synthetic();
        const string duplicate =
            "persona2,rut,12.345.678-5,Otra,Persona,other@example.invalid,taller23,2,active,regular\n";
        files["Hermanos.csv"] += duplicate;
        var result = InitialLoadCsvPreviewPolicy.Inspect(files);

        Assert.False(result.Valid);
        Assert.Contains(result.Findings, x => x.Field == "identityNumber" && x.Code == "DUPLICATE");
        Assert.Equal(2, result.DataRowCounts["Hermanos.csv"]);
        Assert.DoesNotContain("other@example.invalid", JsonSerializer.Serialize(result));
    }

    [Fact]
    public void Empty_template_headers_are_not_authorization_for_import()
    {
        var empty = InitialLoadTemplateEndpoints.Sheets.ToDictionary(
            sheet => sheet.Name, sheet => string.Join(",", sheet.Columns) + "\r\n",
            StringComparer.Ordinal);
        var result = InitialLoadCsvPreviewPolicy.Inspect(empty);
        Assert.True(result.Valid);
        Assert.False(result.CanApply);
        Assert.Equal(0, result.WritesPerformed);
        Assert.All(result.DataRowCounts.Values, n => Assert.Equal(0, n));
    }

    [Fact]
    public void Unknown_sheet_fails_closed_and_never_returns_its_name()
    {
        var files = Synthetic();
        files["Private RUT Documents.csv"] = "secret";
        var result = InitialLoadCsvPreviewPolicy.Inspect(files);
        Assert.False(result.Valid);
        Assert.False(result.CanApply);
        Assert.Contains(result.Findings, x => x.Code == "INVALID_SHEETS");
        Assert.DoesNotContain("Private RUT Documents", JsonSerializer.Serialize(result));
    }

    [Fact]
    public void Duplicate_office_mandate_in_csv_is_rejected_without_personal_values()
    {
        var files = Synthetic();
        files["CargosVigentes.csv"] +=
            "\n" + "persona1,taller23,worshipful_master,2026-01-01,2026";
        var result = InitialLoadCsvPreviewPolicy.Inspect(files);

        Assert.False(result.Valid);
        Assert.False(result.CanApply);
        Assert.Equal(0, result.WritesPerformed);
        Assert.Contains(result.Findings, x => x.Sheet == "CargosVigentes.csv" &&
            x.Row == 3 && x.Field == "officeCode" && x.Code == "DUPLICATE");
        AssertNoPersonalValues(result);
    }

    [Theory]
    [InlineData("taller23,23,Taller\"incorrecto,STGO,Santiago,Chile\\r\\n")]
    [InlineData("taller23,23,\"Taller\"incorrecto,STGO,Santiago,Chile\\r\\n")]
    public void Invalid_csv_quoting_is_rejected_by_shape_gate(string invalidRow)
    {
        var files = Synthetic();
        files["Talleres.csv"] = string.Join(",", InitialLoadTemplateEndpoints.Sheets[0].Columns)
            + "\r\n" + invalidRow.Replace("\\r", "\r").Replace("\\n", "\n");
        var result = InitialLoadCsvPreviewPolicy.Inspect(files);
        Assert.False(result.Valid);
        Assert.False(result.CanApply);
        Assert.Contains(result.Findings, x => x.Code == "INVALID_QUOTING");
        AssertNoPersonalValues(result);
    }

    private static void AssertNoPersonalValues(InitialLoadCsvPreviewPolicy.Result result)
    {
        var serialized = JsonSerializer.Serialize(result);
        Assert.DoesNotContain("12.345.678", serialized);
        Assert.DoesNotContain("Nombre", serialized);
        Assert.DoesNotContain("Prueba", serialized);
        Assert.DoesNotContain("qa@example.invalid", serialized);
        Assert.DoesNotContain("persona1", serialized);
        Assert.DoesNotContain("taller23", serialized);
    }
}
