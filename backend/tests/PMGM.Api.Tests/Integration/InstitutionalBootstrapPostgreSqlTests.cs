using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using PMGM.Api.Data;
using PMGM.Api.Modules.Authorization;
using PMGM.Api.Modules.Bootstrap;
using PMGM.Api.Modules.Bootstrap.Entities;
using Npgsql;
using Xunit;

namespace PMGM.Api.Tests.Integration;

[Collection(PostgresIntegrationCollection.Name)]
public sealed class InstitutionalBootstrapPostgreSqlTests
{
    [Fact]
    public async Task Bootstrap_creates_GLMC_Libertad23_catalogs_audit_and_is_idempotent()
    {
        var connectionString = Environment.GetEnvironmentVariable("PMGM_TEST_POSTGRES");
        if (string.IsNullOrWhiteSpace(connectionString)) return;

        var cancellationToken = TestContext.Current.CancellationToken;
        var coreOptions = new DbContextOptionsBuilder<PmgmDbContext>().UseNpgsql(connectionString).Options;
        var bootstrapOptions = new DbContextOptionsBuilder<BootstrapDbContext>().UseNpgsql(connectionString).Options;

        await using var coreDb = new PmgmDbContext(coreOptions);
        await coreDb.Database.MigrateAsync(cancellationToken);
        await using var bootstrapDb = new BootstrapDbContext(bootstrapOptions);
        await bootstrapDb.Database.MigrateAsync(cancellationToken);

        var applied = (await bootstrapDb.Database.GetAppliedMigrationsAsync(cancellationToken)).ToList();
        Assert.Contains("20260909220500_AddInstitutionalBootstrap", applied);

        var suffix = Guid.NewGuid().ToString("N")[..8];
        // La base de integración es compartida entre clases: otra prueba (p. ej. OrderOfficeHttpTests) puede haber creado ya la
        // institución matriz con otro nombre y el orden de ejecución no está garantizado. El bootstrap solo admite UNA matriz,
        // así que se reutiliza la existente (el paquete debe coincidir con ella) o se crea «Gran Logia Mixta de Chile».
        var existingGrandLodge = await bootstrapDb.Organizations.AsNoTracking()
            .Where(x => x.Type == "grand_lodge").Select(x => x.Name).SingleOrDefaultAsync(cancellationToken);
        var institutionName = existingGrandLodge ?? "Gran Logia Mixta de Chile";
        var package = new InstitutionalBootstrapRequest(
            $"glmch-pilot-{suffix}",
            1,
            new BootstrapInstitution(institutionName),
            new[] { new BootstrapWorkshop("Respetable Logia Libertad Nº 23", $"23-{suffix}") });

        // Legacy institutional setup is still allowed BEFORE initial-load
        // opening. ApplyAsync itself must acquire the singleton FOR UPDATE
        // lock in its PostgreSQL transaction before any organization write.
        var initialWindow = await bootstrapDb.InitialLoadWindows.AsNoTracking()
            .SingleAsync(x => x.Id == InitialLoadWindow.SingletonId, cancellationToken);
        Assert.True(InitialLoadLegacyBootstrapWriteGuard.AllowsApply(initialWindow));

        var service = new InstitutionalBootstrapService(bootstrapDb);
        var plan = await service.PlanAsync(package, cancellationToken);
        Assert.True(plan.Valid, string.Join("; ", plan.Errors));
        Assert.False(plan.AlreadyApplied);
        Assert.Equal(existingGrandLodge is null ? 1 : 0, plan.Changes.InstitutionsToCreate);
        Assert.Equal(1, plan.Changes.WorkshopsToCreate);
        Assert.InRange(plan.Changes.SecurityProfilesToCreate, 0, BootstrapCodes.SecurityProfiles.Count); // otras clases pueden haber sembrado ya los perfiles
        Assert.InRange(plan.Changes.OfficeDefinitionsToCreate, 0, BootstrapCodes.WorkshopOffices.Count);

        var httpContext = CreateSuperAdminContext($"bootstrap-test-{suffix}");
        var appliedResult = await service.ApplyAsync(httpContext, package, cancellationToken);
        Assert.True(appliedResult.Applied);
        Assert.False(appliedResult.AlreadyApplied);
        Assert.NotNull(appliedResult.Institution);
        Assert.Equal(institutionName, appliedResult.Institution!.Name);
        Assert.Single(appliedResult.Workshops);
        Assert.Equal("Respetable Logia Libertad Nº 23", appliedResult.Workshops[0].Name);
        Assert.Equal(appliedResult.Institution.Id, appliedResult.Workshops[0].ParentOrganizationId);
        Assert.Contains(appliedResult.Catalog.SecurityProfiles, x => x.Code == InstitutionalRoles.PlatformSuperAdmin);
        Assert.Contains(appliedResult.Catalog.SecurityProfiles, x => x.Code == InstitutionalRoles.GranLogiaAdmin);
        Assert.Contains(appliedResult.Catalog.SecurityProfiles, x => x.Code == InstitutionalRoles.TallerAdmin);
        Assert.Contains(appliedResult.Catalog.OfficeDefinitions, x => x.Code == "venerable_maestro" && x.IsPrimary);
        Assert.Contains(appliedResult.Catalog.OfficeDefinitions, x => x.Code == "guarda_templo_externo" && !x.IsPrimary);

        var repeated = await service.ApplyAsync(httpContext, package, cancellationToken);
        Assert.True(repeated.Applied);
        Assert.True(repeated.AlreadyApplied);
        Assert.Equal(appliedResult.PayloadSha256, repeated.PayloadSha256);

        var applicationCount = await bootstrapDb.BootstrapApplications.CountAsync(
            x => x.PackageKey == package.PackageKey && x.PackageVersion == 1,
            cancellationToken);
        Assert.Equal(1, applicationCount);

        var auditCount = await bootstrapDb.AuditEvents.CountAsync(
            x => x.Action == "institutional_bootstrap.apply" && x.EntityId == $"{package.PackageKey}:1",
            cancellationToken);
        Assert.Equal(1, auditCount);

        var changedPackage = package with
        {
            Workshops = new[] { new BootstrapWorkshop("Nombre incompatible", $"23-{suffix}") }
        };
        var conflict = await service.PlanAsync(changedPackage, cancellationToken);
        Assert.False(conflict.Valid);
        Assert.Contains(conflict.Errors, x => x.Contains("contenido diferente", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public async Task Bootstrap_reuses_seeded_support_workshop_00_instead_of_inserting_a_workshop()
    {
        var connectionString = Environment.GetEnvironmentVariable("PMGM_TEST_POSTGRES");
        if (string.IsNullOrWhiteSpace(connectionString)) return;

        var cancellationToken = TestContext.Current.CancellationToken;
        var coreOptions = new DbContextOptionsBuilder<PmgmDbContext>().UseNpgsql(connectionString).Options;
        var bootstrapOptions = new DbContextOptionsBuilder<BootstrapDbContext>().UseNpgsql(connectionString).Options;
        await using var coreDb = new PmgmDbContext(coreOptions);
        await coreDb.Database.MigrateAsync(cancellationToken);
        await using var bootstrapDb = new BootstrapDbContext(bootstrapOptions);
        await bootstrapDb.Database.MigrateAsync(cancellationToken);

        var window = await bootstrapDb.InitialLoadWindows.AsNoTracking()
            .SingleAsync(x => x.Id == InitialLoadWindow.SingletonId, cancellationToken);
        if (!InitialLoadLegacyBootstrapWriteGuard.AllowsApply(window)) return;

        var support = await bootstrapDb.Organizations.AsNoTracking()
            .SingleAsync(x => x.Type == "support" && x.Number == "00", cancellationToken);
        // La base de integración es compartida: esta prueba nunca crea la Gran Logia
        // (la prueba Libertad23 espera crearla). Sin Gran Logia solo valida el plan.
        var institutionName = await bootstrapDb.Organizations.AsNoTracking()
            .Where(x => x.Type == BootstrapCodes.GrandLodgeType)
            .Select(x => x.Name)
            .SingleOrDefaultAsync(cancellationToken);
        var institutionExists = institutionName is not null;
        institutionName ??= "Gran Logia Mixta de Chile";

        // Paquete por defecto de la Configuración inicial (#1158): el Taller 00 - Soporte.
        var suffix = Guid.NewGuid().ToString("N")[..8];
        var package = new InstitutionalBootstrapRequest(
            $"glmch-pilot-v2-{suffix}",
            1,
            new BootstrapInstitution(institutionName),
            new[] { new BootstrapWorkshop(support.Name, "00") });

        var service = new InstitutionalBootstrapService(bootstrapDb);
        var plan = await service.PlanAsync(package, cancellationToken);
        Assert.True(plan.Valid);
        Assert.Equal(0, plan.Changes.WorkshopsToCreate);
        Assert.Equal(1, plan.Changes.WorkshopsUnchanged);
        if (!institutionExists) return;

        var applied = await service.ApplyAsync(CreateSuperAdminContext($"bootstrap-t00-{suffix}"), package, cancellationToken);
        Assert.True(applied.Applied);
        var workshop = Assert.Single(applied.Workshops);
        Assert.Equal(support.Id, workshop.Id);
        Assert.Equal(1, await bootstrapDb.Organizations.CountAsync(x => x.Number == "00", cancellationToken));

        var repeated = await service.ApplyAsync(CreateSuperAdminContext($"bootstrap-t00-{suffix}"), package, cancellationToken);
        Assert.True(repeated.AlreadyApplied);
        Assert.Equal(support.Id, Assert.Single(repeated.Workshops).Id);

        var renamed = package with
        {
            PackageKey = $"glmch-pilot-v3-{suffix}",
            Workshops = new[] { new BootstrapWorkshop("Respetable Logia Cero", "00") }
        };
        var rejected = await service.PlanAsync(renamed, cancellationToken);
        Assert.False(rejected.Valid);
        Assert.Contains(rejected.Errors, x => x.Contains("reservado al Taller de soporte", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Initial_load_window_is_unopened_and_database_blocks_deletion_or_bypass()
    {
        var connectionString = Environment.GetEnvironmentVariable("PMGM_TEST_POSTGRES");
        if (string.IsNullOrWhiteSpace(connectionString)) return;

        var ct = TestContext.Current.CancellationToken;
        var coreOptions = new DbContextOptionsBuilder<PmgmDbContext>()
            .UseNpgsql(connectionString).Options;
        var bootstrapOptions = new DbContextOptionsBuilder<BootstrapDbContext>()
            .UseNpgsql(connectionString).Options;

        await using (var core = new PmgmDbContext(coreOptions))
            await core.Database.MigrateAsync(ct);
        await using var bootstrap = new BootstrapDbContext(bootstrapOptions);
        await bootstrap.Database.MigrateAsync(ct);

        var window = await bootstrap.InitialLoadWindows.AsNoTracking()
            .SingleAsync(x => x.Id == InitialLoadWindow.SingletonId, ct);
        Assert.Equal(InitialLoadWindow.NotOpened, window.Status);
        Assert.Equal(0, window.Version);
        Assert.Null(window.OpenedAtUtc);
        Assert.Null(window.LegalApprovalDigest);

        // Each denied mutation uses its own rollback so a PostgreSQL
        // transaction abort cannot contaminate another integration test.
        await using (var transaction = await bootstrap.Database.BeginTransactionAsync(ct))
        {
            // These database guards must not hang CI if another shard holds
            // a conflicting lock. A lock-timeout is a test failure, never
            // mistaken for an accepted transition.
            await bootstrap.Database.ExecuteSqlRawAsync("SET LOCAL lock_timeout = '5s'", ct);
            await bootstrap.Database.ExecuteSqlRawAsync("SET LOCAL statement_timeout = '15s'", ct);
            var ex = await Assert.ThrowsAsync<PostgresException>(() =>
                bootstrap.Database.ExecuteSqlRawAsync(
                    """UPDATE core.initial_load_windows SET "Status" = 'closed' WHERE "Id" = 1""", ct));
            Assert.Equal("55000", ex.SqlState);
            await transaction.RollbackAsync(ct);
        }

        await using (var transaction = await bootstrap.Database.BeginTransactionAsync(ct))
        {
            // These database guards must not hang CI if another shard holds
            // a conflicting lock. A lock-timeout is a test failure, never
            // mistaken for an accepted transition.
            await bootstrap.Database.ExecuteSqlRawAsync("SET LOCAL lock_timeout = '5s'", ct);
            await bootstrap.Database.ExecuteSqlRawAsync("SET LOCAL statement_timeout = '15s'", ct);
            var ex = await Assert.ThrowsAsync<PostgresException>(() =>
                bootstrap.Database.ExecuteSqlRawAsync(
                    """DELETE FROM core.initial_load_windows WHERE "Id" = 1""", ct));
            Assert.Equal("55000", ex.SqlState);
            await transaction.RollbackAsync(ct);
        }

        await using (var transaction = await bootstrap.Database.BeginTransactionAsync(ct))
        {
            // These database guards must not hang CI if another shard holds
            // a conflicting lock. A lock-timeout is a test failure, never
            // mistaken for an accepted transition.
            await bootstrap.Database.ExecuteSqlRawAsync("SET LOCAL lock_timeout = '5s'", ct);
            await bootstrap.Database.ExecuteSqlRawAsync("SET LOCAL statement_timeout = '15s'", ct);
            var ex = await Assert.ThrowsAsync<PostgresException>(() =>
                bootstrap.Database.ExecuteSqlRawAsync(
                    """TRUNCATE TABLE core.initial_load_windows""", ct));
            Assert.Equal("55000", ex.SqlState);
            await transaction.RollbackAsync(ct);
        }

        Assert.Equal(1, await bootstrap.InitialLoadWindows.CountAsync(ct));
    }

    private static DefaultHttpContext CreateSuperAdminContext(string subject)
    {
        var identity = new ClaimsIdentity(new[]
        {
            new Claim("sub", subject),
            new Claim(InstitutionalClaims.Scope, "order"),
            new Claim(InstitutionalClaims.Role, InstitutionalRoles.PlatformSuperAdmin)
        }, "test");

        return new DefaultHttpContext
        {
            User = new ClaimsPrincipal(identity),
            TraceIdentifier = $"trace-{subject}"
        };
    }
}
