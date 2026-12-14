using System.Net;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text.Encodings.Web;
using System.Text.Json;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using PMGM.Api.Data;
using PMGM.Api.Modules.Authorization;
using PMGM.Api.Modules.UserAccounts;
using Xunit;

namespace PMGM.Api.Tests.Integration;

/// <summary>#574 — «Ver como»: solo lectura, sesión propia y vigente, rutas permitidas, identidad del objetivo, auditoría del operador.</summary>
[Collection(PostgresIntegrationCollection.Name)]
public sealed class SupportViewAsPostgreSqlTests
{
    private static readonly string Hermano = Guid.NewGuid().ToString();
    private static readonly string Admin = Guid.NewGuid().ToString();
    private static readonly string Superusuario = Guid.NewGuid().ToString();

    [Fact]
    public async Task Start_requires_master_reason_and_non_privileged_target()
    {
        var cs = Environment.GetEnvironmentVariable("PMGM_TEST_POSTGRES");
        if (string.IsNullOrWhiteSpace(cs)) return;
        var ct = TestContext.Current.CancellationToken;
        using var factory = await CreateAsync(cs);
        using var client = factory.CreateClient();

        client.DefaultRequestHeaders.Add("X-View-Role", InstitutionalRoles.GranLogiaAdmin);
        Assert.Equal(HttpStatusCode.Forbidden, (await Start(client, Hermano, "Revisar pantalla del Hermano", ct)).StatusCode);

        client.DefaultRequestHeaders.Remove("X-View-Role");
        client.DefaultRequestHeaders.Add("X-View-Role", InstitutionalRoles.PlatformSuperAdmin);
        Assert.Equal(HttpStatusCode.BadRequest, (await Start(client, Hermano, "corto", ct)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await Start(client, "no-es-guid", "Revisar pantalla del Hermano", ct)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await Start(client, "master-op", "Verme a mí mismo, prueba", ct)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await Start(client, Guid.NewGuid().ToString(), "Cuenta que no existe", ct)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await Start(client, Admin, "Ver como un administrador", ct)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await Start(client, Superusuario, "Ver como un superusuario", ct)).StatusCode);

        var ok = await Start(client, Hermano, "Revisar pantalla del Hermano", ct);
        Assert.Equal(HttpStatusCode.OK, ok.StatusCode);
        var json = await ok.Content.ReadFromJsonAsync<JsonElement>(ct);
        Assert.True(json.GetProperty("readOnly").GetBoolean());
        Assert.Equal("Hermano Ficticio", json.GetProperty("targetName").GetString());
        var expires = json.GetProperty("expiresAtUtc").GetDateTimeOffset();
        Assert.InRange((expires - DateTimeOffset.UtcNow).TotalMinutes, 28, 30.1);
    }

    [Fact]
    public async Task View_as_is_read_only_allowlisted_and_shows_the_target_identity()
    {
        var cs = Environment.GetEnvironmentVariable("PMGM_TEST_POSTGRES");
        if (string.IsNullOrWhiteSpace(cs)) return;
        var ct = TestContext.Current.CancellationToken;
        using var factory = await CreateAsync(cs);
        using var client = factory.CreateClient();
        client.DefaultRequestHeaders.Add("X-View-Role", InstitutionalRoles.PlatformSuperAdmin);

        var first = (await (await Start(client, Hermano, "Primera revisión de pantalla", ct)).Content.ReadFromJsonAsync<JsonElement>(ct)).GetProperty("sessionId").GetString()!;
        var second = (await (await Start(client, Hermano, "Segunda revisión de pantalla", ct)).Content.ReadFromJsonAsync<JsonElement>(ct)).GetProperty("sessionId").GetString()!;
        Assert.NotEqual(first, second);

        // La primera sesión quedó cerrada al abrir la segunda.
        Assert.Equal(HttpStatusCode.Forbidden, (await Get(client, "/api/session/me", first, ct)).StatusCode);

        // Lectura permitida: la respuesta corresponde al Hermano, no al Máster.
        var me = await Get(client, "/api/session/me", second, ct);
        Assert.Equal(HttpStatusCode.OK, me.StatusCode);
        Assert.Equal("active", me.Headers.GetValues("X-Support-View-As").Single());
        var text = await me.Content.ReadAsStringAsync(ct);
        Assert.Contains("Hermano Ficticio", text);
        Assert.DoesNotContain("platform_superadmin", text);

        // Escritura: bloqueada.
        var write = await Send(client, HttpMethod.Post, "/api/session/me", second, ct);
        Assert.Equal(HttpStatusCode.Forbidden, write.StatusCode);
        Assert.Contains("SUPPORT_VIEW_READ_ONLY", await write.Content.ReadAsStringAsync(ct));

        // Ruta fuera de la lista cerrada: bloqueada, aunque el Máster sí podría verla.
        var denied = await Get(client, "/api/system/user-accounts", second, ct);
        Assert.Equal(HttpStatusCode.Forbidden, denied.StatusCode);
        Assert.Contains("SUPPORT_VIEW_RESOURCE_DENIED", await denied.Content.ReadAsStringAsync(ct));

        // Pantallas del Hermano, incluidos los montos de Tesorería: permitidas (RUT/contacto enmascarados). Escritura: bloqueada.
        var directory = await Get(client, "/api/members", second, ct);
        Assert.DoesNotContain("SUPPORT_VIEW_RESOURCE_DENIED", await directory.Content.ReadAsStringAsync(ct));
        var treasury = await Get(client, "/api/gestion-logial/tesoreria/resumen", second, ct);
        Assert.DoesNotContain("SUPPORT_VIEW_RESOURCE_DENIED", await treasury.Content.ReadAsStringAsync(ct));
        var treasuryWrite = await Send(client, HttpMethod.Post, "/api/gestion-logial/tesoreria/egresos", second, ct);
        Assert.Contains("SUPPORT_VIEW_READ_ONLY", await treasuryWrite.Content.ReadAsStringAsync(ct));

        // Sesión de otro operador: bloqueada.
        using var other = factory.CreateClient();
        other.DefaultRequestHeaders.Add("X-View-Role", InstitutionalRoles.PlatformSuperAdmin);
        other.DefaultRequestHeaders.Add("X-View-Sub", "master-otro");
        Assert.Equal(HttpStatusCode.Forbidden, (await Get(other, "/api/session/me", second, ct)).StatusCode);

        // Terminar: la sesión deja de servir.
        Assert.Equal(HttpStatusCode.OK, (await client.PostAsync($"/api/system/support/view-as/{second}/end", null, ct)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await Get(client, "/api/session/me", second, ct)).StatusCode);

        // Expirada: bloqueada.
        var third = (await (await Start(client, Hermano, "Tercera revisión de pantalla", ct)).Content.ReadFromJsonAsync<JsonElement>(ct)).GetProperty("sessionId").GetGuid();
        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<PmgmDbContext>();
            var s = await db.SupportViewSessions.FirstAsync(x => x.Id == third, ct);
            s.ExpiresAtUtc = DateTimeOffset.UtcNow.AddMinutes(-1);
            await db.SaveChangesAsync(ct);
        }
        Assert.Equal(HttpStatusCode.Forbidden, (await Get(client, "/api/session/me", third.ToString(), ct)).StatusCode);

        // Auditoría: siempre el operador, nunca datos del objetivo.
        await using var scope2 = factory.Services.CreateAsyncScope();
        var audits = await scope2.ServiceProvider.GetRequiredService<PmgmDbContext>().AuditEvents
            .Where(a => a.Action.StartsWith("support.view_as")).ToListAsync(ct);
        Assert.Contains(audits, a => a.Action == "support.view_as.read");
        Assert.Contains(audits, a => a.Action == "support.view_as.denied");
        Assert.Contains(audits, a => a.Action == "support.view_as.ended");
        Assert.All(audits, a => Assert.Equal("master-op", a.ActorSubject));
        Assert.All(audits, a => Assert.DoesNotContain("example.invalid", a.MetadataJson ?? ""));
    }

    [Fact]
    public async Task Master_and_superuser_get_only_the_technical_support_context_without_an_institutional_assignment()
    {
        var cs = Environment.GetEnvironmentVariable("PMGM_TEST_POSTGRES");
        if (string.IsNullOrWhiteSpace(cs)) return;
        var ct = TestContext.Current.CancellationToken;
        using var factory = await CreateAsync(cs);
        using var master = factory.CreateClient();

        master.DefaultRequestHeaders.Add("X-View-Role", InstitutionalRoles.PlatformSuperAdmin);
        using var masterResponse = await master.GetAsync("/api/session/support-workshop", ct);
        Assert.Equal(HttpStatusCode.OK, masterResponse.StatusCode);
        var masterJson = await masterResponse.Content.ReadFromJsonAsync<JsonElement>(ct);
        Assert.Equal("00", masterJson.GetProperty("number").GetString());
        Assert.Equal("support", masterJson.GetProperty("type").GetString());
        Assert.True(masterJson.GetProperty("technicalOnly").GetBoolean());
        Assert.False(masterJson.GetProperty("institutionalMembership").GetBoolean());
        var supportId = masterJson.GetProperty("organizationId").GetGuid();

        // Nunca convertir una asignación de soporte en claims institucionales.
        using var profileResponse = await master.GetAsync("/api/session/me", ct);
        Assert.Equal(HttpStatusCode.OK, profileResponse.StatusCode);
        var masterProfile = await profileResponse.Content.ReadFromJsonAsync<JsonElement>(ct);
        Assert.Equal("order", masterProfile.GetProperty("accessScope").GetString());

        using var superuser = factory.CreateClient();
        superuser.DefaultRequestHeaders.Add("X-View-Account-Kind", "superuser");
        using var superuserResponse = await superuser.GetAsync("/api/session/support-workshop", ct);
        Assert.Equal(HttpStatusCode.OK, superuserResponse.StatusCode);
        var superuserJson = await superuserResponse.Content.ReadFromJsonAsync<JsonElement>(ct);
        Assert.Equal(supportId, superuserJson.GetProperty("organizationId").GetGuid());

        using var ordinary = factory.CreateClient();
        Assert.Equal(HttpStatusCode.Forbidden,
            (await ordinary.GetAsync("/api/session/support-workshop", ct)).StatusCode);
    }

    [Fact]
    public async Task Support_workshop_00_is_permanent_technical_seed_without_institutional_activity()
    {
        var cs = Environment.GetEnvironmentVariable("PMGM_TEST_POSTGRES");
        if (string.IsNullOrWhiteSpace(cs)) return;
        var ct = TestContext.Current.CancellationToken;
        using var factory = await CreateAsync(cs);
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PmgmDbContext>();

        var support = await db.Organizations.AsNoTracking()
            .Where(o => o.Type.ToLower() == "support").ToListAsync(ct);
        var workshop = Assert.Single(support);
        Assert.Equal("00", workshop.Number);
        Assert.Equal("support", workshop.Type);
        Assert.Null(workshop.ParentOrganizationId);
        Assert.Empty(await db.Memberships.AsNoTracking()
            .Where(m => m.OrganizationId == workshop.Id).ToListAsync(ct));
        Assert.Empty(await db.TreasuryMonthlyStatements.AsNoTracking()
            .Where(m => m.OrganizationId == workshop.Id).ToListAsync(ct));
        Assert.Empty(await db.LodgeHospitalariaMovements.AsNoTracking()
            .Where(m => m.OrganizationId == workshop.Id).ToListAsync(ct));

        // Repetir migrate no debe reemplazar el UUID ni crear un segundo 00.
        await db.Database.MigrateAsync(ct);
        var second = await db.Organizations.AsNoTracking()
            .Where(o => o.Type.ToLower() == "support").ToListAsync(ct);
        Assert.Equal(workshop.Id, Assert.Single(second).Id);
    }

    [Fact]
    public async Task Profile_view_is_read_only_synthetic_and_never_exposes_the_master_or_a_real_person()
    {
        var cs = Environment.GetEnvironmentVariable("PMGM_TEST_POSTGRES");
        if (string.IsNullOrWhiteSpace(cs)) return;
        var ct = TestContext.Current.CancellationToken;
        using var factory = await CreateAsync(cs);
        using var client = factory.CreateClient();

        client.DefaultRequestHeaders.Add("X-View-Role", InstitutionalRoles.GranLogiaAdmin);
        Assert.Equal(HttpStatusCode.Forbidden, (await StartProfile(client, "tesorero", ct)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync("/api/system/support/view-as/profiles", ct)).StatusCode);

        client.DefaultRequestHeaders.Remove("X-View-Role");
        client.DefaultRequestHeaders.Add("X-View-Role", InstitutionalRoles.PlatformSuperAdmin);
        var list = await client.GetFromJsonAsync<JsonElement>("/api/system/support/view-as/profiles", ct);
        Assert.Contains(list.GetProperty("items").EnumerateArray(), x => x.GetProperty("key").GetString() == "tesorero");
        Assert.Equal(HttpStatusCode.BadRequest, (await StartProfile(client, "platform_superadmin", ct)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsJsonAsync("/api/system/support/view-as", new { profileKey = "tesorero", targetSubject = Hermano }, ct)).StatusCode);

        var ok = await StartProfile(client, "tesorero", ct);
        Assert.Equal(HttpStatusCode.OK, ok.StatusCode);
        var json = await ok.Content.ReadFromJsonAsync<JsonElement>(ct);
        Assert.True(json.GetProperty("readOnly").GetBoolean());
        Assert.Equal("Tesorero · Taller 00", json.GetProperty("targetName").GetString());
        var sid = json.GetProperty("sessionId").GetString()!;

        var me = await Get(client, "/api/session/me", sid, ct);
        Assert.Equal(HttpStatusCode.OK, me.StatusCode);
        var text = await me.Content.ReadAsStringAsync(ct);
        Assert.DoesNotContain("platform_superadmin", text);
        Assert.DoesNotContain("Hermano Ficticio", text);
        Assert.Equal(HttpStatusCode.Forbidden, (await Send(client, HttpMethod.Post, "/api/session/me", sid, ct)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await Send(client, HttpMethod.Delete, "/api/members/" + Guid.NewGuid(), sid, ct)).StatusCode);

        // Gran Logia: alcance de toda la Orden, solo lectura (el Máster ve todo, sin descargas).
        var gl = await (await StartProfile(client, "gran-secretario", ct)).Content.ReadFromJsonAsync<JsonElement>(ct);
        var gsid = gl.GetProperty("sessionId").GetString()!;
        Assert.Equal("Gran Secretario", gl.GetProperty("targetName").GetString());
        Assert.Equal(HttpStatusCode.OK, (await Get(client, "/api/session/me", gsid, ct)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await Get(client, "/api/system/user-accounts", gsid, ct)).StatusCode);

        await using var scope = factory.Services.CreateAsyncScope();
        var audits = await scope.ServiceProvider.GetRequiredService<PmgmDbContext>().AuditEvents.Where(a => a.Action.StartsWith("support.view_as")).ToListAsync(ct);
        Assert.Contains(audits, a => a.Action == "support.view_as.started" && (a.MetadataJson ?? "").Contains("tesorero"));
        Assert.All(audits, a => Assert.Equal("master-op", a.ActorSubject));
    }

    [Fact]
    public async Task Operator_catalog_query_matches_real_migrated_PostgreSql_schema()
    {
        var cs = Environment.GetEnvironmentVariable("PMGM_TEST_POSTGRES");
        if (string.IsNullOrWhiteSpace(cs)) return;
        var ct = TestContext.Current.CancellationToken;
        using var factory = new PmgmWebApplicationFactory(cs);
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PmgmDbContext>();
        await db.Database.MigrateAsync(ct);
        await db.Database.OpenConnectionAsync(ct);
        await using var command = db.Database.GetDbConnection().CreateCommand();
        command.CommandText = """
            BEGIN READ ONLY;
            SELECT count(*) FILTER (WHERE lower("Type")='support') || '|' ||
                   count(*) FILTER (WHERE lower("Type")='support' AND "Number"='00') || '|' ||
                   count(*) FILTER (WHERE lower("Type")='support' AND "Number"='00'
                     AND "Id"='b12c0000-0000-4000-8000-000000000000'::uuid) || '|' ||
                   count(*) FILTER (WHERE "Number"='00' AND lower("Type")<>'support')
            FROM core.organizations;
            SELECT count(*) FROM pg_index i
            JOIN pg_class c ON c.oid=i.indexrelid
            WHERE i.indrelid='core.organizations'::regclass
              AND c.relname='UX_organizations_single_support'
              AND i.indisunique AND i.indisvalid AND i.indisready
              AND i.indnatts=1 AND i.indnkeyatts=1
              AND regexp_replace(pg_get_expr(i.indexprs,i.indrelid), '\s', '', 'g')='lower(("Type")::text)'
              AND regexp_replace(pg_get_expr(i.indpred,i.indrelid), '\s', '', 'g')='(lower(("Type")::text)=''support''::text)';
            SELECT count(*) FROM pg_constraint
            WHERE conrelid='core.organizations'::regclass
              AND conname='CK_organizations_support_number_00' AND contype='c' AND convalidated
              AND regexp_replace(pg_get_constraintdef(oid), '\s', '', 'g')=
                'CHECK((((lower(("Type")::text)=''support''::text)AND(("Number")::text=''00''::text))OR((lower(("Type")::text)<>''support''::text)AND(("Number")::textISDISTINCTFROM''00''::text))))';
            COMMIT;
            """;
        await using var reader = await command.ExecuteReaderAsync(ct);
        Assert.True(await reader.ReadAsync(ct));
        Assert.Equal("1|1|1|0", reader.GetString(0));
        Assert.True(await reader.NextResultAsync(ct));
        Assert.True(await reader.ReadAsync(ct));
        Assert.Equal(1L, reader.GetInt64(0));
        Assert.True(await reader.NextResultAsync(ct));
        Assert.True(await reader.ReadAsync(ct));
        Assert.Equal(1L, reader.GetInt64(0));
    }

    [Fact]
    public async Task Reviewed_migrator_applies_only_support00_to_an_isolated_database_and_rejects_replay()
    {
        var cs = Environment.GetEnvironmentVariable("PMGM_TEST_POSTGRES");
        if (string.IsNullOrWhiteSpace(cs)) return;
        var ct = TestContext.Current.CancellationToken;
        var name = "qa525_support00_" + Guid.NewGuid().ToString("N");
        var adminBuilder = new Npgsql.NpgsqlConnectionStringBuilder(cs) { Database = "postgres", Pooling = false };
        await using var admin = new Npgsql.NpgsqlConnection(adminBuilder.ConnectionString);
        await admin.OpenAsync(ct);
        await using (var create = new Npgsql.NpgsqlCommand($"CREATE DATABASE \"{name}\"", admin))
            await create.ExecuteNonQueryAsync(ct);
        try
        {
            var testBuilder = new Npgsql.NpgsqlConnectionStringBuilder(cs) { Database = name, Pooling = false };
            var options = new DbContextOptionsBuilder<PmgmDbContext>().UseNpgsql(testBuilder.ConnectionString).Options;
            await using var db = new PmgmDbContext(options);
            await db.GetService<Microsoft.EntityFrameworkCore.Migrations.IMigrator>()
                .MigrateAsync(PMGM.Qa.Support00MigrationRunner.Previous, ct);
            var applied = (await db.Database.GetAppliedMigrationsAsync(ct)).ToList();
            // The host's99 IDs include other DbContexts sharing the history.
            // This isolated engine test supplies synthetic history entries for
            // those contexts; it creates no institutional data or other schema.
            for (var i = applied.Count; i < 99; i++)
            {
                var id = $"19000101_OtherContextSynthetic{i:D3}";
                const string version = "10.0.11";
                await db.Database.ExecuteSqlInterpolatedAsync(
                    $"INSERT INTO public.\"__EFMigrationsHistory\" (\"MigrationId\", \"ProductVersion\") VALUES ({id}, {version})", ct);
                applied.Add(id);
            }
            await PMGM.Qa.Support00MigrationRunner.MigrateExactlyAsync(db, applied.ToArray(), ct);
            var after = (await db.Database.GetAppliedMigrationsAsync(ct)).ToArray();
            Assert.Equal(100, after.Length);
            Assert.Contains(PMGM.Qa.Support00MigrationRunner.Target, after);
            // Migrations created after the Support00 cut stay pending (never applied here): project legacy columns only.
            var support = Assert.Single(await db.Organizations.AsNoTracking()
                .Where(o => o.Type == "support").Select(o => new { o.Id, o.Number }).ToListAsync(ct));
            Assert.Equal(Guid.Parse("b12c0000-0000-4000-8000-000000000000"), support.Id);
            Assert.Equal("00", support.Number);
            await Assert.ThrowsAsync<InvalidOperationException>(() =>
                PMGM.Qa.Support00MigrationRunner.MigrateExactlyAsync(db, applied.ToArray(), ct));
            Assert.Equal(100, (await db.Database.GetAppliedMigrationsAsync(ct)).Count());
        }
        finally
        {
            await using var drop = new Npgsql.NpgsqlCommand($"DROP DATABASE \"{name}\" WITH (FORCE)", admin);
            await drop.ExecuteNonQueryAsync(CancellationToken.None);
        }
    }

    [Fact]
    public void Reviewed_migrator_rejects_unknown_pending_migrations_or_different_history()
    {
        var expected = Enumerable.Range(0, 98).Select(i => $"synthetic{i}")
            .Append(PMGM.Qa.Support00MigrationRunner.Previous).ToArray();
        PMGM.Qa.Support00MigrationRunner.ValidateBefore(expected, expected,
            [PMGM.Qa.Support00MigrationRunner.Target]);
        Assert.Throws<InvalidOperationException>(() => PMGM.Qa.Support00MigrationRunner.ValidateBefore(
            expected, expected, [PMGM.Qa.Support00MigrationRunner.Target, "unknown"]));
        // Migrations created after the cut may stay pending (they are never applied by MigrateAsync(Target))...
        PMGM.Qa.Support00MigrationRunner.ValidateBefore(expected, expected,
            [PMGM.Qa.Support00MigrationRunner.Target, "20261118150000_AddWorkshopRegistryState"]);
        // ...but only well-formed IDs that sort after Target; Target must be first and never repeated.
        foreach (var bad in new[] { "20261030223000_SeedSupportWorkshop00", "20261001000000_EarlierThanTarget", "unknown", "2026111815_Short",
                     "20261118150000_AddWorkshopRegistryState\n" })
            Assert.Throws<InvalidOperationException>(() => PMGM.Qa.Support00MigrationRunner.ValidateBefore(
                expected, expected, [PMGM.Qa.Support00MigrationRunner.Target, bad]));
        Assert.Throws<InvalidOperationException>(() => PMGM.Qa.Support00MigrationRunner.ValidateBefore(
            expected, expected, ["20261118150000_AddWorkshopRegistryState", PMGM.Qa.Support00MigrationRunner.Target]));
        // Unique, strictly ascending and part of the assembly's known migrations.
        const string later = "20261118150000_AddWorkshopRegistryState";
        Assert.Throws<InvalidOperationException>(() => PMGM.Qa.Support00MigrationRunner.ValidateBefore(
            expected, expected, [PMGM.Qa.Support00MigrationRunner.Target, later, later]));
        Assert.Throws<InvalidOperationException>(() => PMGM.Qa.Support00MigrationRunner.ValidateBefore(
            expected, expected, [PMGM.Qa.Support00MigrationRunner.Target, "20261120000000_B", "20261119000000_A"]));
        Assert.Throws<InvalidOperationException>(() => PMGM.Qa.Support00MigrationRunner.ValidateBefore(
            expected, expected, [PMGM.Qa.Support00MigrationRunner.Target, "20261118160000_WellFormedButUnknown"], [later]));
        PMGM.Qa.Support00MigrationRunner.ValidateBefore(expected, expected, [PMGM.Qa.Support00MigrationRunner.Target, later], [later]);
        Assert.Throws<InvalidOperationException>(() => PMGM.Qa.Support00MigrationRunner.ValidateBefore(
            expected, expected.Skip(1).Append("different").ToArray(), [PMGM.Qa.Support00MigrationRunner.Target]));
        Assert.Throws<InvalidOperationException>(() => PMGM.Qa.Support00MigrationRunner.ValidateBefore(
            expected, expected.Append(PMGM.Qa.Support00MigrationRunner.Target).ToArray(), []));
    }

    [Fact]
    public async Task Reviewed_migrator_applies_exactly_the_four_workshop_migrations_and_rejects_replay()
    {
        var cs = Environment.GetEnvironmentVariable("PMGM_TEST_POSTGRES");
        if (string.IsNullOrWhiteSpace(cs)) return;
        var ct = TestContext.Current.CancellationToken;
        var name = "qa525_workshops104_" + Guid.NewGuid().ToString("N");
        var adminBuilder = new Npgsql.NpgsqlConnectionStringBuilder(cs) { Database = "postgres", Pooling = false };
        await using var admin = new Npgsql.NpgsqlConnection(adminBuilder.ConnectionString);
        await admin.OpenAsync(ct);
        await using (var create = new Npgsql.NpgsqlCommand($"CREATE DATABASE \"{name}\"", admin))
            await create.ExecuteNonQueryAsync(ct);
        try
        {
            var testBuilder = new Npgsql.NpgsqlConnectionStringBuilder(cs) { Database = name, Pooling = false };
            var options = new DbContextOptionsBuilder<PmgmDbContext>().UseNpgsql(testBuilder.ConnectionString).Options;
            await using var db = new PmgmDbContext(options);
            await db.GetService<Microsoft.EntityFrameworkCore.Migrations.IMigrator>().MigrateAsync(PMGM.Qa.Workshops104MigrationRunner.Previous, ct);
            var applied = (await db.Database.GetAppliedMigrationsAsync(ct)).ToList();
            // The host's 100 IDs include other DbContexts sharing the history; synthetic entries stand in for them.
            for (var i = applied.Count; i < 100; i++)
            {
                var id = $"19000101_OtherContextSynthetic{i:D3}";
                await db.Database.ExecuteSqlInterpolatedAsync(
                    $"INSERT INTO public.\"__EFMigrationsHistory\" (\"MigrationId\", \"ProductVersion\") VALUES ({id}, {"10.0.11"})", ct);
                applied.Add(id);
            }
            // Migrations created after the 104 cut may be pending after the four reviewed ones; they are never applied here.
            var pendingBefore = (await db.Database.GetPendingMigrationsAsync(ct)).ToArray();
            Assert.Equal(PMGM.Qa.Workshops104MigrationRunner.Required, pendingBefore.Take(PMGM.Qa.Workshops104MigrationRunner.Required.Length).ToArray());
            var laterPending = pendingBefore.Skip(PMGM.Qa.Workshops104MigrationRunner.Required.Length).ToArray();
            await PMGM.Qa.Workshops104MigrationRunner.MigrateExactlyAsync(db, applied.ToArray(), ct, tolerateLater: true);
            var after = (await db.Database.GetAppliedMigrationsAsync(ct)).ToArray();
            Assert.Equal(104, after.Length);
            Assert.All(PMGM.Qa.Workshops104MigrationRunner.Required, id => Assert.Contains(id, after));
            Assert.Equal(laterPending, (await db.Database.GetPendingMigrationsAsync(ct)).ToArray());

            await using var verify = new Npgsql.NpgsqlConnection(testBuilder.ConnectionString);
            await verify.OpenAsync(ct);
            async Task<long> Scalar(string sql)
            {
                await using var c = new Npgsql.NpgsqlCommand(sql, verify);
                return Convert.ToInt64(await c.ExecuteScalarAsync(ct));
            }
            Assert.Equal(1, await Scalar("select count(*) from pg_class where oid = to_regclass('core.workshop_status_transitions')"));
            Assert.Equal(3, await Scalar("select count(*) from pg_trigger where tgrelid = to_regclass('core.workshop_status_transitions') and not tgisinternal and tgenabled = 'O'"));
            Assert.Equal(1, await Scalar("select count(*) from pg_trigger where tgrelid = to_regclass('core.organizations') and tgname = 'a00_workshop_retired_guard' and tgtype = 31 and tgenabled = 'O'"));
            Assert.Equal(4, await Scalar("select count(*) from pg_attribute where attrelid = to_regclass('core.organizations') and attname in ('Status','RetiredAtUtc','RetiredReason','Origin') and not attisdropped"));

            // Replay must fail closed and change nothing.
            await Assert.ThrowsAsync<InvalidOperationException>(() =>
                PMGM.Qa.Workshops104MigrationRunner.MigrateExactlyAsync(db, applied.ToArray(), ct, tolerateLater: true));
            Assert.Equal(104, (await db.Database.GetAppliedMigrationsAsync(ct)).Count());
        }
        finally
        {
            await using var drop = new Npgsql.NpgsqlCommand($"DROP DATABASE \"{name}\" WITH (FORCE)", admin);
            await drop.ExecuteNonQueryAsync(CancellationToken.None);
        }
    }

    [Fact]
    public void Reviewed_migrator_requires_exact_history_and_exact_pending_migrations()
    {
        var required = PMGM.Qa.Workshops104MigrationRunner.Required;
        var expected = Enumerable.Range(0, 99).Select(i => $"synthetic{i}")
            .Append(PMGM.Qa.Workshops104MigrationRunner.Previous).ToArray();
        PMGM.Qa.Workshops104MigrationRunner.ValidateBefore(expected, expected, required, required);
        void Rejects(string[] exp, string[] app, string[] pend, IReadOnlyCollection<string>? known = null) =>
            Assert.Throws<InvalidOperationException>(() => PMGM.Qa.Workshops104MigrationRunner.ValidateBefore(exp, app, pend, known));
        Rejects(expected.Skip(1).ToArray(), expected.Skip(1).ToArray(), required);          // 99 entries
        Rejects(expected, expected.Skip(1).Append("different").ToArray(), required);         // history differs
        Rejects(expected, expected, required.Skip(1).ToArray());                             // a migration missing
        Rejects(expected, expected, required.Reverse().ToArray());                           // out of order
        Rejects(expected, expected, required.Append("20261201000000_ExtraLater").ToArray()); // extra pending
        Rejects(expected, expected, required.Append(required[0]).ToArray());                 // repeated
        Rejects(expected, expected, [.. required.Take(3), "20261119010100_AddWorkshopStatusTransitionsAppendOnly\n"]);
        Rejects(expected, expected, required, ["unrelated"]);                                // not in the assembly
        Rejects(expected.Take(99).Append(required[0]).ToArray(),
                expected.Take(99).Append(required[0]).ToArray(), required);                  // already applied
        Rejects(expected.Take(99).Append("other").ToArray(),
                expected.Take(99).Append("other").ToArray(), required);                      // Previous absent
    }

    [Theory]
    [InlineData("pmgm_app")]
    [InlineData("pmgm_runtime")]
    [InlineData("postgres")]
    [InlineData("")]
    public async Task Workshops104_migrator_refuses_any_ddl_user_other_than_pmgm_migrator(string user)
    {
        var cs = $"Host=postgres;Port=5432;Database=pmgm;Username={user};Password=x";
        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            PMGM.Qa.Workshops104MigrationRunner.RunAsync(cs, [], TestContext.Current.CancellationToken));
        Assert.Equal("WORKSHOPS104_DDL_CONNECTION_REQUIRED", ex.Message);
    }

    private static Task<HttpResponseMessage> StartProfile(HttpClient c, string key, CancellationToken ct)
        => c.PostAsJsonAsync("/api/system/support/view-as", new { profileKey = key }, ct);
    private static Task<HttpResponseMessage> Start(HttpClient c, string target, string reason, CancellationToken ct)
        => c.PostAsJsonAsync("/api/system/support/view-as", new { targetSubject = target, reason }, ct);
    private static Task<HttpResponseMessage> Get(HttpClient c, string url, string session, CancellationToken ct) => Send(c, HttpMethod.Get, url, session, ct);
    private static Task<HttpResponseMessage> Send(HttpClient c, HttpMethod method, string url, string session, CancellationToken ct)
    {
        var request = new HttpRequestMessage(method, url);
        request.Headers.Add("X-Support-View-As", session);
        return c.SendAsync(request, ct);
    }

    private static async Task<Microsoft.AspNetCore.Mvc.Testing.WebApplicationFactory<Program>> CreateAsync(string cs)
    {
        var factory = new PmgmWebApplicationFactory(cs).WithWebHostBuilder(b => b.ConfigureTestServices(services =>
        {
            services.AddSingleton<IAccountIdentityProvider>(new Identity());
            services.AddAuthentication(o =>
            {
                o.DefaultAuthenticateScheme = Auth.Name; o.DefaultChallengeScheme = Auth.Name; o.DefaultForbidScheme = Auth.Name;
            }).AddScheme<AuthenticationSchemeOptions, Auth>(Auth.Name, _ => { });
        }));
        await using var scope = factory.Services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<PmgmDbContext>().Database.MigrateAsync(TestContext.Current.CancellationToken);
        return factory;
    }

    private sealed class Identity : IAccountIdentityProvider
    {
        public bool Configured => true; public string Issuer => "https://identity.example.invalid/test";
        public Task<PreparedIdentity> PrepareDisabledAsync(AccountIdentity account, string password, CancellationToken ct) => throw new NotSupportedException();
        public Task EnableAsync(string subject, CancellationToken ct) => throw new NotSupportedException();
        public Task RemoveAsync(string subject, CancellationToken ct) => throw new NotSupportedException();
        public Task<IReadOnlyList<AccountUser>> ListAsync(CancellationToken ct) => Task.FromResult<IReadOnlyList<AccountUser>>([]);
        public Task<AccountUser?> FindManagedAsync(string subject, CancellationToken ct) => Task.FromResult<AccountUser?>(null);
        public Task<AccountClaims?> GetClaimsAsync(string subject, CancellationToken ct) => Task.FromResult<AccountClaims?>(subject switch
        {
            _ when subject == Hermano => new AccountClaims(Hermano, "Hermano Ficticio", "member", true, [InstitutionalRoles.TallerTesoreria], null, []),
            _ when subject == Admin => new AccountClaims(Admin, "Admin Ficticio", "member", true, [InstitutionalRoles.GranLogiaAdmin], "order", []),
            _ when subject == Superusuario => new AccountClaims(Superusuario, "Soporte Ficticio", "superuser", true, [], "order", []),
            _ => null
        });
        public Task SendPasswordRecoveryEmailAsync(string subject, CancellationToken ct) => throw new NotSupportedException();
        public Task SetTemporaryPasswordAsync(string subject, string password, CancellationToken ct) => throw new NotSupportedException();
    }

    private sealed class Auth(IOptionsMonitor<AuthenticationSchemeOptions> options, ILoggerFactory logger, UrlEncoder encoder)
        : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
    {
        public const string Name = "SupportViewAsSynthetic";
        protected override Task<AuthenticateResult> HandleAuthenticateAsync()
        {
            var sub = Request.Headers["X-View-Sub"].FirstOrDefault() ?? "master-op";
            var principal = new ClaimsPrincipal(new ClaimsIdentity(
            [
                new Claim("sub", sub), new Claim("name", "Master Ficticio"), new Claim(InstitutionalClaims.Scope, "order"),
                new Claim(InstitutionalClaims.AccountKind, Request.Headers["X-View-Account-Kind"].FirstOrDefault() ?? "member"),
                new Claim(InstitutionalClaims.Role, Request.Headers["X-View-Role"].ToString())
            ], Name));
            return Task.FromResult(AuthenticateResult.Success(new AuthenticationTicket(principal, Name)));
        }
    }
}

