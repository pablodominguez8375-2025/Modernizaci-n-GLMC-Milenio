using System.Text.RegularExpressions;
using Xunit;

namespace PMGM.Api.Tests;

/// <summary>
/// El script de verificación posterior a la migración de cargos debe revisar exactamente
/// los mismos códigos antiguos que convierte la migración, y seguir siendo de solo lectura.
/// </summary>
public sealed class OfficeCodeMigrationVerificationScriptTests
{
    private static string RepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "scripts", "qa", "verify-office-code-migration.sql")))
            dir = dir.Parent;
        return dir?.FullName ?? throw new InvalidOperationException("No se encontró la raíz del repositorio.");
    }

    [Fact]
    public void El_script_revisa_exactamente_los_codigos_antiguos_de_la_migracion()
    {
        var root = RepoRoot();
        var migration = File.ReadAllText(Path.Combine(root, "backend", "src", "PMGM.Api", "Migrations", "20261214100000_MigrateOfficeCodesToSpanish.cs"));
        var map = migration.Split("VALUES", 2)[1].Split(';', 2)[0];
        var migrated = Regex.Matches(map, @"\('([a-z_]+)','([a-z_]+)'\)").Select(m => m.Groups[1].Value).ToList();

        var script = File.ReadAllText(Path.Combine(root, "scripts", "qa", "verify-office-code-migration.sql"));
        var list = script.Split("old_codes text[] := ARRAY[", 2)[1].Split("];", 2)[0];
        var verified = Regex.Matches(list, @"'([a-z_]+)'").Select(m => m.Groups[1].Value).ToList();

        Assert.NotEmpty(migrated);
        Assert.Equal(migrated.Order(StringComparer.Ordinal), verified.Order(StringComparer.Ordinal));
    }

    [Fact]
    public void El_script_es_de_solo_lectura_y_revisa_tesoreria_y_definiciones()
    {
        var script = File.ReadAllText(Path.Combine(RepoRoot(), "scripts", "qa", "verify-office-code-migration.sql"));
        Assert.Contains("ON_ERROR_STOP", script);
        Assert.Contains("BEGIN READ ONLY", script);
        Assert.Contains("OfficeCodeAtCutoff", script);
        Assert.Contains("core.office_definitions", script);
        Assert.DoesNotMatch(@"(?im)^\s*(UPDATE|DELETE|INSERT INTO core|ALTER|DROP|TRUNCATE)\b", script);
    }
}
