using Headroom.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using OpenIddict.EntityFrameworkCore.Models;

namespace Headroom.Tests.Data;

// Upgrades a database from the oldest supported version to the newest. See docs/migrations.md.
public sealed class MigrationUpgradeTests
{
    // The last migration of the oldest supported release.
    // Only InitialCreate exists, so this test upgrades InitialCreate to itself. It gains meaning with the second migration.
    // Update it when a release drops support.
    private const string OldestSupportedMigration = "20261107005240_InitialCreate";

    [Fact]
    public async Task OldestSupportedVersionUpgradesToTheNewest()
    {
        var connectionString = await TestSql.NewDatabaseAsync();
        var options = new DbContextOptionsBuilder<HeadroomDbContext>().UseNpgsql(connectionString).Options;
        try
        {
            await Upgrade(options);
        }
        finally
        {
            await TestSql.DropDatabaseAsync(connectionString);
        }
    }

    // OpenIddict 8 turns JSON text lists into text[]. A Connected app and its Connection must keep their values.
    [Fact]
    public async Task OpenIddictListsSurviveTheUpgradeToVersion8()
    {
        var connectionString = await TestSql.NewDatabaseAsync();
        var options = new DbContextOptionsBuilder<HeadroomDbContext>().UseNpgsql(connectionString).Options;
        var ct = TestContext.Current.CancellationToken;
        try
        {
            await using var db = new HeadroomDbContext(options, TimeProvider.System);
            var migrator = db.GetService<IMigrator>();
            await migrator.MigrateAsync("20261116152908_EntraIdLogin", ct);
            await db.Database.ExecuteSqlRawAsync("""
                INSERT INTO "OpenIddictApplications" ("Id", "RedirectUris", "Permissions")
                VALUES ('app', '["https://claude.ai/api/mcp/auth_callback","https://a.example/cb?x=1,2"]', '[]');
                INSERT INTO "OpenIddictAuthorizations" ("Id", "ApplicationId", "Scopes") VALUES ('auth', 'app', '["offline_access","headroom:change"]');
                INSERT INTO "OpenIddictTokens" ("Id", "ApplicationId", "AuthorizationId") VALUES ('token', 'app', 'auth');
                """, ct);

            await migrator.MigrateAsync(cancellationToken: ct);

            async Task<string[]?> Read(string sql) => (await db.Database.SqlQueryRaw<string?>(sql).ToListAsync(ct)).Single()?.Split('|');
            Assert.Equal(["https://claude.ai/api/mcp/auth_callback", "https://a.example/cb?x=1,2"],
                (await Read("""SELECT array_to_string("RedirectUris", '|') AS "Value" FROM "OpenIddictApplications" """))!);
            Assert.Equal(["offline_access", "headroom:change"],
                (await Read("""SELECT array_to_string("Scopes", '|') AS "Value" FROM "OpenIddictAuthorizations" """))!);
            Assert.Null(await Read("""SELECT array_to_string("Requirements", '|') AS "Value" FROM "OpenIddictApplications" """));

            // The OpenIddict 8 model reads the converted rows.
            var token = await db.Set<OpenIddictEntityFrameworkCoreToken>().Include(t => t.Application).Include(t => t.Authorization).SingleAsync(ct);
            Assert.Contains("https://claude.ai/api/mcp/auth_callback", token.Application!.RedirectUris!);
            Assert.Empty(token.Application.Permissions!);
            Assert.Contains("headroom:change", token.Authorization!.Scopes!);
        }
        finally
        {
            await TestSql.DropDatabaseAsync(connectionString);
        }
    }

    // The old login left LoginCodes, Passkeys and the Smtp* columns. The upgrade drops them, and Down re-creates them empty.
    [Fact]
    public async Task UpgradeDropsTheOldLoginSchema()
    {
        var connectionString = await TestSql.NewDatabaseAsync();
        var options = new DbContextOptionsBuilder<HeadroomDbContext>().UseNpgsql(connectionString).Options;
        var ct = TestContext.Current.CancellationToken;
        try
        {
            await using var db = new HeadroomDbContext(options, TimeProvider.System);
            var migrator = db.GetService<IMigrator>();
            async Task<List<string>> OldLoginSchema() => await db.Database.SqlQueryRaw<string>("""
                SELECT table_name || '.' || column_name AS "Value" FROM information_schema.columns
                WHERE table_name IN ('LoginCodes', 'Passkeys') OR (table_name = 'InstanceSettings' AND column_name LIKE 'Smtp%')
                """).ToListAsync(ct);

            await migrator.MigrateAsync("20261129182058_OpenIddict8", ct);
            await db.Database.ExecuteSqlRawAsync("""UPDATE "InstanceSettings" SET "SmtpPassword" = 'secret';""", ct);
            Assert.Contains("InstanceSettings.SmtpPassword", await OldLoginSchema());

            await migrator.MigrateAsync(cancellationToken: ct);
            Assert.Empty(await OldLoginSchema());

            await migrator.MigrateAsync("20261129182058_OpenIddict8", ct);
            Assert.Contains("LoginCodes.CodeHash", await OldLoginSchema());
            Assert.Contains("Passkeys.PublicKey", await OldLoginSchema());
            Assert.Contains("InstanceSettings.SmtpPort", await OldLoginSchema());
        }
        finally
        {
            await TestSql.DropDatabaseAsync(connectionString);
        }
    }

    // 0.9.0 still maps these columns, so they stay for a rollback. The default lets an insert leave out ErasedCount.
    [Fact]
    public async Task UpgradeKeepsTheUnmappedColumnsForARollback()
    {
        var connectionString = await TestSql.NewDatabaseAsync();
        var options = new DbContextOptionsBuilder<HeadroomDbContext>().UseNpgsql(connectionString).Options;
        var ct = TestContext.Current.CancellationToken;
        try
        {
            await using var db = new HeadroomDbContext(options, TimeProvider.System);
            await db.GetService<IMigrator>().MigrateAsync(cancellationToken: ct);

            var columns = await db.Database.SqlQueryRaw<string>("""
                SELECT concat_ws(' ', table_name || '.' || column_name, is_nullable, column_default) AS "Value" FROM information_schema.columns
                WHERE column_name IN ('ErasedCount', 'ErasedNumber', 'TelemetryClientAddress', 'TelemetryEndUserId')
                """).ToListAsync(ct);
            Assert.Equal(
                ["InstanceSettings.ErasedCount NO 0", "InstanceSettings.TelemetryClientAddress YES", "InstanceSettings.TelemetryEndUserId YES", "People.ErasedNumber YES"],
                columns.Order(StringComparer.Ordinal));
        }
        finally
        {
            await TestSql.DropDatabaseAsync(connectionString);
        }
    }

    private static async Task Upgrade(DbContextOptions<HeadroomDbContext> options)
    {
        await using var db = new HeadroomDbContext(options, TimeProvider.System);
        // Fails if the constant names no migration.
        Assert.Contains(OldestSupportedMigration, db.Database.GetMigrations());
        var migrator = db.GetService<IMigrator>();

        await migrator.MigrateAsync(OldestSupportedMigration, TestContext.Current.CancellationToken);
        Assert.Equal(OldestSupportedMigration, (await db.Database.GetAppliedMigrationsAsync(cancellationToken: TestContext.Current.CancellationToken)).Last());

        await migrator.MigrateAsync(cancellationToken: TestContext.Current.CancellationToken);

        Assert.Empty(await db.Database.GetPendingMigrationsAsync(cancellationToken: TestContext.Current.CancellationToken));
    }
}
