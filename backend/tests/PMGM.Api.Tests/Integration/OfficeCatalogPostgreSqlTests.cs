using System.Net;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using PMGM.Api.Data;
using PMGM.Api.Modules.Authorization;
using PMGM.Api.Modules.Bootstrap;
using PMGM.Api.Modules.Bootstrap.Entities;
using Xunit;

namespace PMGM.Api.Tests.Integration;

[Collection(PostgresIntegrationCollection.Name)]
public sealed class OfficeCatalogPostgreSqlTests
{
    private static async Task MigrateAsync(LodgeManagementWebApplicationFactory factory, CancellationToken ct)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<PmgmDbContext>().Database.MigrateAsync(ct);
    }

    [Fact]
    public async Task Reader_returns_only_active_codes_and_persists_the_new_columns()
    {
        var connectionString = Environment.GetEnvironmentVariable("PMGM_TEST_POSTGRES");
        if (string.IsNullOrWhiteSpace(connectionString)) return;
        var ct = TestContext.Current.CancellationToken;

        await using (var coreDb = new PmgmDbContext(new DbContextOptionsBuilder<PmgmDbContext>().UseNpgsql(connectionString).Options))
            await coreDb.Database.MigrateAsync(ct);
        await using var db = new BootstrapDbContext(new DbContextOptionsBuilder<BootstrapDbContext>().UseNpgsql(connectionString).Options);
        await db.Database.MigrateAsync(ct);

        var suffix = Guid.NewGuid().ToString("N")[..8];
        var activeCode = $"adj_{suffix}";
        var inactiveCode = $"off_{suffix}";
        db.OfficeDefinitions.Add(new OfficeDefinition
        {
            Code = activeCode, Name = "Cargo adjunto de prueba", Category = BootstrapCodes.OfficeCategory.Administrative,
            OrganizationType = BootstrapCodes.WorkshopType, Description = "Descripción de prueba", IsAdjunct = true, IsActive = true, SortOrder = 900
        });
        db.OfficeDefinitions.Add(new OfficeDefinition
        {
            Code = inactiveCode, Name = "Cargo inactivo de prueba", Category = BootstrapCodes.OfficeCategory.Ritual,
            OrganizationType = BootstrapCodes.WorkshopType, IsActive = false, SortOrder = 901
        });
        await db.SaveChangesAsync(ct);

        var codes = await OfficeCatalogReader.ActiveCodesAsync(db, ct);
        Assert.NotNull(codes);
        Assert.Contains(activeCode, codes!);
        Assert.DoesNotContain(inactiveCode, codes);

        var stored = await db.OfficeDefinitions.AsNoTracking().SingleAsync(x => x.Code == activeCode, ct);
        Assert.True(stored.IsAdjunct);
        Assert.Equal("Descripción de prueba", stored.Description);
    }

    [Fact]
    public async Task Other_roles_cannot_write_the_catalog()
    {
        var connectionString = Environment.GetEnvironmentVariable("PMGM_TEST_POSTGRES");
        if (string.IsNullOrWhiteSpace(connectionString)) return;
        using var factory = new LodgeManagementWebApplicationFactory(connectionString);
        await MigrateAsync(factory, TestContext.Current.CancellationToken);
        using var client = factory.CreateClient();
        client.DefaultRequestHeaders.Add("X-Test-Role", InstitutionalRoles.TallerTesoreria);

        using var create = await client.PostAsJsonAsync("/api/platform/bootstrap/catalog/offices",
            new { code = "orador_adjunto", name = "Orador Adjunto" }, TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.Forbidden, create.StatusCode);

        using var patch = await client.PatchAsJsonAsync("/api/platform/bootstrap/catalog/offices/orator",
            new { isActive = false }, TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.Forbidden, patch.StatusCode);
    }

    [Theory]
    [InlineData("{}", "INVALID_CODE")]
    [InlineData("{\"code\":\"Mal Codigo\",\"name\":\"X\"}", "INVALID_CODE")]
    [InlineData("{\"code\":\"orador_adjunto\"}", "INVALID_NAME")]
    [InlineData("{\"code\":\"orador_adjunto\",\"name\":\"X\",\"category\":\"otra\"}", "INVALID_CATEGORY")]
    [InlineData("{\"code\":\"orador_adjunto\",\"name\":\"X\",\"isPrimary\":true}", "PRIMARY_NOT_EDITABLE")]
    public async Task Invalid_requests_are_rejected_with_stable_codes_before_touching_the_catalog(string json, string expected)
    {
        var connectionString = Environment.GetEnvironmentVariable("PMGM_TEST_POSTGRES");
        if (string.IsNullOrWhiteSpace(connectionString)) return;
        using var factory = new LodgeManagementWebApplicationFactory(connectionString);
        await MigrateAsync(factory, TestContext.Current.CancellationToken);
        using var client = factory.CreateClient();
        // Rol por defecto del arnés: administrador de Gran Logia con alcance de Orden.
        using var body = new StringContent(json, System.Text.Encoding.UTF8, "application/json");
        using var response = await client.PostAsync("/api/platform/bootstrap/catalog/offices", body, TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains(expected, await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
    }
}
