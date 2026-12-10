using PMGM.Api.Modules.Bootstrap;
using Xunit;

namespace PMGM.Api.Tests;

public sealed class InitialLoadPreflightPolicyTests
{
    private static Dictionary<string, IReadOnlyList<IReadOnlyDictionary<string, string>>> Example()
    {
        static IReadOnlyDictionary<string, string> Row(string file, params string[] fields)
        {
            var schema = InitialLoadTemplateEndpoints.Sheets.Single(s => s.Name == file);
            return schema.Columns.Zip(fields).ToDictionary(x => x.First, x => x.Second,
                StringComparer.Ordinal);
        }

        return new(StringComparer.Ordinal)
        {
            ["Talleres.csv"] =
            [
                Row("Talleres.csv", "taller23", "23", "Taller de prueba", "STGO",
                    "Santiago", "Chile")
            ],
            ["Hermanos.csv"] =
            [
                Row("Hermanos.csv", "hermano1", "rut", "12.345.678-5", "Ejemplo",
                    "Sintético", "qa@example.invalid", "taller23", "3", "active", "regular")
            ],
            ["CargosVigentes.csv"] =
            [
                Row("CargosVigentes.csv", "hermano1", "taller23", "worshipful_master",
                    "2026-01-01", "2026")
            ]
        };
    }

    private static void Set(
        Dictionary<string, IReadOnlyList<IReadOnlyDictionary<string, string>>> sheets,
        string file, string column, string value)
        => ((Dictionary<string, string>)sheets[file][0])[column] = value;

    [Fact]
    public void Fully_synthetic_canonical_rows_pass_only_static_preflight_never_apply()
    {
        var result = InitialLoadPreflightPolicy.Inspect(Example());
        Assert.True(result.Valid, string.Join(", ", result.Findings.Select(x => x.Code)));
        Assert.False(result.CanApply);
        Assert.Equal(0, result.WritesPerformed);
        Assert.Empty(result.Findings);
    }

    [Fact]
    public void Active_dynamic_adjunct_code_is_accepted_when_catalog_is_supplied()
    {
        var sheets = Example();
        Set(sheets, "CargosVigentes.csv", "officeCode", "treasurer_adjunct_custom");
        var result = InitialLoadPreflightPolicy.Inspect(
            sheets, new HashSet<string>(StringComparer.Ordinal) { "treasurer_adjunct_custom" });
        Assert.True(result.Valid, string.Join(", ", result.Findings.Select(x => x.Code)));
    }

    [Fact]
    public void Inactive_dynamic_code_is_rejected_when_catalog_is_supplied()
    {
        var sheets = Example();
        Set(sheets, "CargosVigentes.csv", "officeCode", "treasurer_adjunct_custom");
        var result = InitialLoadPreflightPolicy.Inspect(
            sheets, new HashSet<string>(StringComparer.Ordinal));
        Assert.False(result.Valid);
        Assert.Contains(result.Findings, x => x.Code == "UNKNOWN_OFFICE");
    }

    [Theory]
    [InlineData("rut", "12.345.678-0", "INVALID_RUT_CHECK_DIGIT")]
    [InlineData("rut", "12-345", "INVALID_RUT_FORMAT")]
    [InlineData("rut", "1234 5678-5", "INVALID_RUT_FORMAT")]
    [InlineData("passport", "x", "INVALID_PASSPORT_FORMAT")]
    [InlineData("license", "123456", "INVALID_IDENTITY_TYPE")]
    public void Identity_errors_are_redacted_and_never_authorize_apply(
        string type, string value, string code)
    {
        var sheets = Example();
        Set(sheets, "Hermanos.csv", "identityType", type);
        Set(sheets, "Hermanos.csv", "identityNumber", value);
        var result = InitialLoadPreflightPolicy.Inspect(sheets);
        Assert.False(result.Valid);
        Assert.False(result.CanApply);
        Assert.Equal(0, result.WritesPerformed);
        Assert.Contains(result.Findings, x => x.Sheet == "Hermanos.csv" &&
            x.Row == 2 && x.Code == code);
        Assert.DoesNotContain(value, System.Text.Json.JsonSerializer.Serialize(result));
        Assert.DoesNotContain("Ejemplo", System.Text.Json.JsonSerializer.Serialize(result));
        Assert.DoesNotContain("qa@example.invalid", System.Text.Json.JsonSerializer.Serialize(result));
    }

    [Theory]
    [InlineData("not_a_status")]
    [InlineData("active_pending")]
    [InlineData("ACTIVE")]
    public void Unknown_institutional_status_is_redacted_and_never_applyable(string input)
    {
        var sheets = Example();
        Set(sheets, "Hermanos.csv", "institutionalStatus", input);
        var result = InitialLoadPreflightPolicy.Inspect(sheets);
        Assert.False(result.Valid);
        Assert.False(result.CanApply);
        Assert.Equal(0, result.WritesPerformed);
        Assert.Contains(result.Findings, x => x.Sheet == "Hermanos.csv" &&
            x.Row == 2 && x.Field == "institutionalStatus" &&
            x.Code == "INVALID_STATUS");
        Assert.DoesNotContain(input, System.Text.Json.JsonSerializer.Serialize(result));
    }

    [Theory]
    [InlineData("active")]
    [InlineData("inactive")]
    [InlineData("past_active")]
    [InlineData("voluntary_withdrawal")]
    [InlineData("forced_withdrawal")]
    [InlineData("reinstated")]
    [InlineData("deceased")]
    [InlineData("workshop_transfer")]
    public void Canonical_institutional_statuses_pass_static_preflight_only(string input)
    {
        var sheets = Example();
        Set(sheets, "Hermanos.csv", "institutionalStatus", input);
        var result = InitialLoadPreflightPolicy.Inspect(sheets);
        Assert.True(result.Valid, string.Join(",", result.Findings.Select(x => x.Code)));
        Assert.False(result.CanApply);
        Assert.Equal(0, result.WritesPerformed);
    }

    [Fact]
    public void Missing_status_has_only_required_finding()
    {
        var sheets = Example();
        Set(sheets, "Hermanos.csv", "institutionalStatus", "");
        var result = InitialLoadPreflightPolicy.Inspect(sheets);
        Assert.False(result.Valid);
        Assert.Contains(result.Findings, x => x.Code == "REQUIRED" &&
            x.Field == "institutionalStatus");
        Assert.DoesNotContain(result.Findings, x => x.Code == "INVALID_STATUS");
    }

    [Fact]
    public void Rejects_missing_reference_cross_workshop_and_unknown_office()
    {
        var sheets = Example();
        Set(sheets, "CargosVigentes.csv", "personRef", "other");
        Set(sheets, "CargosVigentes.csv", "workshopCode", "taller99");
        Set(sheets, "CargosVigentes.csv", "officeCode", "nonexistent_role");
        Set(sheets, "CargosVigentes.csv", "startDate", "2026-02-30");
        var result = InitialLoadPreflightPolicy.Inspect(sheets);
        Assert.False(result.Valid);
        Assert.Contains(result.Findings, x => x.Code == "UNKNOWN_PERSON");
        Assert.Contains(result.Findings, x => x.Code == "UNKNOWN_WORKSHOP");
        Assert.Contains(result.Findings, x => x.Code == "UNKNOWN_OFFICE");
        Assert.Contains(result.Findings, x => x.Code == "INVALID_DATE");
        Assert.DoesNotContain("taller99", System.Text.Json.JsonSerializer.Serialize(result));
    }

    [Fact]
    public void Rejects_person_with_office_in_other_existing_workshop()
    {
        var sheets = Example();
        var workshops = sheets["Talleres.csv"].ToList();
        workshops.Add(InitialLoadTemplateEndpoints.Sheets[0].Columns
            .Zip(new[] { "taller99", "99", "Otro taller sintético", "STGO", "Santiago", "Chile" })
            .ToDictionary(x => x.First, x => x.Second));
        sheets["Talleres.csv"] = workshops;
        Set(sheets, "CargosVigentes.csv", "workshopCode", "taller99");
        var result = InitialLoadPreflightPolicy.Inspect(sheets);
        Assert.Contains(result.Findings, x => x.Code == "PERSON_WORKSHOP_MISMATCH");
    }

    [Fact]
    public void Duplicate_person_reference_and_identity_are_both_blocked()
    {
        var sheets = Example();
        sheets["Hermanos.csv"] =
        [
            sheets["Hermanos.csv"][0],
            new Dictionary<string, string>(sheets["Hermanos.csv"][0])
        ];
        var result = InitialLoadPreflightPolicy.Inspect(sheets);
        Assert.Contains(result.Findings, x => x.Code == "DUPLICATE" && x.Field == "personRef");
        Assert.Contains(result.Findings, x => x.Code == "DUPLICATE" && x.Field == "identityNumber");
        Assert.All(result.Findings, x => Assert.Equal("Hermanos.csv", x.Sheet));
    }

    [Fact]
    public void Duplicate_office_mandate_is_blocked_without_exposing_values()
    {
        var sheets = Example();
        sheets["CargosVigentes.csv"] =
        [
            sheets["CargosVigentes.csv"][0],
            new Dictionary<string, string>(sheets["CargosVigentes.csv"][0])
        ];
        var result = InitialLoadPreflightPolicy.Inspect(sheets);
        Assert.False(result.Valid);
        Assert.False(result.CanApply);
        Assert.Equal(0, result.WritesPerformed);
        Assert.Contains(result.Findings, x => x.Sheet == "CargosVigentes.csv" &&
            x.Row == 3 && x.Field == "officeCode" && x.Code == "DUPLICATE");
        Assert.DoesNotContain("hermano1", System.Text.Json.JsonSerializer.Serialize(result));
        Assert.DoesNotContain("taller23", System.Text.Json.JsonSerializer.Serialize(result));
    }

    [Fact]
    public void Different_office_start_dates_are_distinct_mandates()
    {
        var sheets = Example();
        var second = new Dictionary<string, string>(sheets["CargosVigentes.csv"][0])
        {
            ["startDate"] = "2027-01-01"
        };
        sheets["CargosVigentes.csv"] = [sheets["CargosVigentes.csv"][0], second];
        var result = InitialLoadPreflightPolicy.Inspect(sheets);
        Assert.True(result.Valid, string.Join(", ", result.Findings.Select(x => x.Code)));
        Assert.False(result.CanApply);
    }

    [Fact]
    public void Rejects_unknown_columns_and_unknown_files_without_echoing_names()
    {
        var sheets = Example();
        ((Dictionary<string, string>)sheets["Hermanos.csv"][0])["secretPassword"] = "sensitive";
        var result = InitialLoadPreflightPolicy.Inspect(sheets);
        Assert.Contains(result.Findings, x => x.Code == "INVALID_COLUMNS");
        Assert.DoesNotContain("secretPassword", System.Text.Json.JsonSerializer.Serialize(result));
        Assert.DoesNotContain("sensitive", System.Text.Json.JsonSerializer.Serialize(result));

        sheets["Untrusted Personal Files.csv"] = [];
        result = InitialLoadPreflightPolicy.Inspect(sheets);
        Assert.Contains(result.Findings, x => x.Code == "INVALID_SHEETS" && x.Sheet == "schema");
        Assert.DoesNotContain("Untrusted", System.Text.Json.JsonSerializer.Serialize(result));
    }

    [Fact]
    public void Denies_excess_rows_before_processing_any_person()
    {
        var sheets = Example();
        sheets["Hermanos.csv"] = Enumerable.Repeat(sheets["Hermanos.csv"][0],
            InitialLoadPreflightPolicy.MaxRowsPerSheet + 1).ToArray();
        var result = InitialLoadPreflightPolicy.Inspect(sheets);
        Assert.False(result.Valid);
        Assert.Single(result.Findings);
        Assert.Equal("INVALID_ROW_COUNT", result.Findings[0].Code);
        Assert.False(result.CanApply);
    }

    [Theory]
    [InlineData("")]
    [InlineData("honorary")]
    public void Membership_type_must_be_explicit_regular(string value)
    {
        var sheets = Example();
        Set(sheets, "Hermanos.csv", "membershipType", value);
        var result = InitialLoadPreflightPolicy.Inspect(sheets);
        Assert.False(result.Valid);
        Assert.Contains(result.Findings, x => x.Field == "membershipType");
    }

    [Fact]
    public void Period_must_be_explicit_and_is_never_inferred_from_start_date()
    {
        var sheets = Example();
        Set(sheets, "CargosVigentes.csv", "period", "");
        var result = InitialLoadPreflightPolicy.Inspect(sheets);
        Assert.False(result.Valid);
        Assert.Contains(result.Findings, x => x.Field == "period" && x.Code == "REQUIRED");

        Set(sheets, "CargosVigentes.csv", "period", new string('x', 81));
        Assert.Contains(InitialLoadPreflightPolicy.Inspect(sheets).Findings,
            x => x.Field == "period" && x.Code == "PERIOD_NOT_EXPLICIT");
    }

    [Fact]
    public void Old_contract_without_the_new_columns_is_rejected()
    {
        var sheets = Example();
        ((Dictionary<string, string>)sheets["Hermanos.csv"][0]).Remove("membershipType");
        ((Dictionary<string, string>)sheets["CargosVigentes.csv"][0]).Remove("period");
        Assert.False(InitialLoadPreflightPolicy.Inspect(sheets).Valid);
    }
}
