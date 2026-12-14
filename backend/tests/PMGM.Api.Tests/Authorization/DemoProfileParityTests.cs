using System.Runtime.CompilerServices;
using System.Security.Claims;
using System.Text.Json;
using PMGM.Api.Modules.Authorization;
using Xunit;

namespace PMGM.Api.Tests.Authorization;

/// <summary>
/// Paridad Demo ↔ QA (decisión del Sponsor, 13-dic-2026): lo aprobado en la demo de GitHub Pages es lo que cada perfil
/// debe tener en el servidor real. `frontend/src/demoProfileCapabilities.json` lo comparte el test del frontend con la demo.
/// </summary>
public sealed class DemoProfileParityTests
{
    /// <summary>
    /// Diferencias conocidas que NO son de menús de Taller y esperan decisión del Sponsor (ceremonias, traslados y
    /// perfil de Taller). Cada una se cierra quitándola de esta lista cuando se decida; una diferencia nueva falla el test.
    /// Resumen del Consejo se calcula con la base de datos al iniciar sesión, por eso no se compara aquí.
    /// </summary>
    private static readonly Dictionary<string, string[]> KnownDeviations = new()
    {
        ["lodgeSecretary"] = ["canReviewCeremonies"],
        ["regimen"] = ["canApproveTransfers", "canEvaluateCeremonies", "canManageAnyWorkshopProfile"],
        ["treasury"] = ["canReviewCeremonies"],
        ["hospitalaria"] = ["canReviewCeremonies"],
        ["secretariat"] = ["canAuthorizeCeremonies", "canEvaluateCeremonies"],
        ["grandMaster"] = ["canAuthorizeCeremonies", "canEvaluateCeremonies"],
        ["grandArchivist"] = ["canReadLibrary"],
    };

    private static readonly string[] DatabaseComputed = ["canReadLodgeCouncilSummary", "canManageLodgeCouncilSummaryAccess"];

    [Fact]
    public void Every_demo_profile_gets_the_same_capabilities_from_the_server()
    {
        var path = Path.GetFullPath(Path.Combine(Path.GetDirectoryName(SourceFile())!, "..", "..", "..", "..", "frontend", "src", "demoProfileCapabilities.json"));
        using var document = JsonDocument.Parse(File.ReadAllText(path));
        var access = new InstitutionalAccessService();
        var organization = Guid.NewGuid();
        var failures = new List<string>();

        foreach (var entry in document.RootElement.EnumerateObject())
        {
            var support = SupportViewProfiles.Find(entry.Value.GetProperty("supportProfile").GetString())!;
            var claims = new List<Claim> { new("sub", "profile:" + support.Key), new(ClaimTypes.Name, support.Label) };
            claims.AddRange(support.Roles.Select(role => new Claim(InstitutionalClaims.Role, role)));
            claims.Add(support.OrderScope ? new Claim(InstitutionalClaims.Scope, "order") : new Claim(InstitutionalClaims.Organization, organization.ToString()));
            var profile = SessionProfileBuilder.Build(new ClaimsPrincipal(new ClaimsIdentity(claims, "test")), access);
            var actual = JsonSerializer.SerializeToElement(profile.Capabilities, new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.CamelCase });
            var known = KnownDeviations.GetValueOrDefault(entry.Name) ?? [];

            foreach (var capability in entry.Value.GetProperty("capabilities").EnumerateObject())
            {
                if (DatabaseComputed.Contains(capability.Name)) continue;
                var expected = capability.Value.GetBoolean();
                var real = actual.TryGetProperty(capability.Name, out var value) && value.ValueKind == JsonValueKind.True;
                if (expected != real && !known.Contains(capability.Name))
                    failures.Add($"{entry.Name} ({support.Label}): {capability.Name} demo={expected} servidor={real}");
            }
        }

        Assert.True(failures.Count == 0, "La demo aprobada y el servidor difieren:\n" + string.Join("\n", failures));
    }

    private static string SourceFile([CallerFilePath] string path = "") => path;
}
