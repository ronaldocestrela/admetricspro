using BuildingBlocks.Domain.Integrations;
using BuildingBlocks.Domain.Tenants;
using FluentAssertions;
using IntegrationTests.Infrastructure;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using SiteIntelligence.Domain.Reports;
using SiteIntelligence.Infrastructure.Persistence;

namespace IntegrationTests.SiteIntelligence;

/// <summary>
/// Testes de integração do <see cref="SiteIntelligenceDbContext"/>: schema, histórico e isolamento.
/// </summary>
[Collection(SqlServerCollection.Name)]
public sealed class SiteIntelligenceDbContextTests(SqlServerFixture fixture)
{
    private static readonly string[] ForbiddenColumnFragments =
    [
        "Token",
        "Secret",
        "Password",
        "ApiKey",
        "ConnectionString",
        "Prompt",
        "OAuth",
        "Credential"
    ];

    /// <summary>
    /// Valida schema siteintel, histórico isolado, round-trip de relatório com achados e isolamento entre tenants.
    /// </summary>
    [Fact]
    public async Task Migrations_Should_UseSiteIntelHistory_RoundTripReport_AndIsolateTenants()
    {
        var tenantA = Guid.NewGuid();
        var tenantB = Guid.NewGuid();
        var connectionA = await CreateEmptyDatabaseAsync("Tenant_SiteIntelA");
        var connectionB = await CreateEmptyDatabaseAsync("Tenant_SiteIntelB");

        var migrator = new SiteIntelligenceSchemaMigrator(new FakeTenantConnectionResolver(new Dictionary<Guid, string>
        {
            [tenantA] = connectionA,
            [tenantB] = connectionB,
        }));

        (await migrator.ApplyAsync(connectionA, CancellationToken.None)).IsSuccess.Should().BeTrue();
        (await migrator.ApplyAsync(connectionB, CancellationToken.None)).IsSuccess.Should().BeTrue();

        var siteIntelMigrations = await ReadMigrationIdsAsync(connectionA, "siteintel");
        siteIntelMigrations.Should().Contain(id => id.EndsWith("Initial_SiteIntelSchema", StringComparison.Ordinal));
        siteIntelMigrations.Should().Contain(id => id.EndsWith("AddSiteReportRunLink", StringComparison.Ordinal));
        var siteIntelMigrationId = siteIntelMigrations.Single(id => id.EndsWith("Initial_SiteIntelSchema", StringComparison.Ordinal));

        (await ReadMigrationIdsAsync(connectionA, "dbo")).Should().NotContain(siteIntelMigrationId);
        (await ReadMigrationIdsAsync(connectionA, "agents")).Should().NotContain(siteIntelMigrationId);
        (await ReadMigrationIdsAsync(connectionA, "social")).Should().NotContain(siteIntelMigrationId);

        var tables = await ReadTableNamesAsync(connectionA, "siteintel");
        tables.Should().Contain(["SiteReports", "SiteFindings", "SiteReportActions"]);
        siteIntelMigrations.Should().Contain(id => id.EndsWith("AddSiteReportSynthesis", StringComparison.Ordinal));
        siteIntelMigrations.Should().Contain(id => id.EndsWith("AddSiteReportPdfObjectKey", StringComparison.Ordinal));
        (await ReadTableNamesAsync(connectionA, "dbo"))
            .Should().NotContain(["SiteReports", "SiteFindings"]);
        (await ReadTableNamesAsync(connectionA, "agents"))
            .Should().NotContain(["SiteReports", "SiteFindings"]);

        var columns = await ReadColumnNamesAsync(connectionA, "siteintel");
        columns.Should().NotBeEmpty();
        foreach (var column in columns)
        {
            if (column.Equals("SynthesisLanguageTokens", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            foreach (var fragment in ForbiddenColumnFragments)
            {
                column.Contains(fragment, StringComparison.OrdinalIgnoreCase)
                    .Should().BeFalse($"a coluna {column} não pode carregar segredo ({fragment}).");
            }
        }

        (await ReadBinaryColumnCountAsync(connectionA, "siteintel")).Should().Be(0);
        columns.Should().Contain(["RunId", "Status", "PdfObjectKey"]);
        (await ReadIndexNamesAsync(connectionA, "siteintel", "SiteReports"))
            .Should().Contain("IX_SiteReports_RunId");

        var workspaceId = Guid.NewGuid();
        var finding = SiteFinding.Create(
            "Seo.TitleMissing",
            SiteFindingSeverity.High,
            "https://cliente.example/",
            "A home não declara a tag title.",
            "Incluir um title único com até 60 caracteres.").Value;
        var runId = Guid.NewGuid();
        var created = SiteReport.Create(workspaceId, SiteReportKind.Seo, runId, pagesCrawled: 2, crawlRan: true, findings: [finding]);
        created.IsSuccess.Should().BeTrue();
        var report = created.Value;

        await using (var write = new SiteIntelligenceDbContext(SiteIntelligenceDbContext.CreateOptions(connectionA)))
        {
            write.SiteReports.Add(report);
            await write.SaveChangesAsync();
        }

        await using (var read = new SiteIntelligenceDbContext(SiteIntelligenceDbContext.CreateOptions(connectionA)))
        {
            var loaded = await read.SiteReports
                .AsNoTracking()
                .Include(item => item.Findings)
                .SingleAsync(item => item.Id == report.Id);
            loaded.WorkspaceId.Should().Be(workspaceId);
            loaded.Kind.Should().Be(SiteReportKind.Seo);
            loaded.PagesCrawled.Should().Be(2);
            loaded.CrawlRan.Should().BeTrue();
            loaded.CreatedAtUtc.Kind.Should().Be(DateTimeKind.Utc);
            loaded.RunId.Should().Be(runId);
            loaded.Status.Should().Be(SiteReportStatus.Recorded);
            loaded.PdfObjectKey.Should().BeNull();
            loaded.Findings.Should().ContainSingle();
            loaded.Findings[0].Code.Should().Be("Seo.TitleMissing");
            loaded.Findings[0].Severity.Should().Be(SiteFindingSeverity.High);
            loaded.Findings[0].Url.Should().Be("https://cliente.example/");
        }

        var pdfKey = $"{tenantA:N}/{workspaceId:N}/{report.Id:N}.pdf";
        await using (var update = new SiteIntelligenceDbContext(SiteIntelligenceDbContext.CreateOptions(connectionA)))
        {
            var tracked = await update.SiteReports.SingleAsync(item => item.Id == report.Id);
            tracked.AssignPdfObjectKey(pdfKey).IsSuccess.Should().BeTrue();
            await update.SaveChangesAsync();
        }

        await using (var reread = new SiteIntelligenceDbContext(SiteIntelligenceDbContext.CreateOptions(connectionA)))
        {
            var loaded = await reread.SiteReports.AsNoTracking().SingleAsync(item => item.Id == report.Id);
            loaded.PdfObjectKey.Should().Be(pdfKey);
        }

        var resolver = new FakeTenantConnectionResolver(new Dictionary<Guid, string>
        {
            [tenantA] = connectionA,
            [tenantB] = connectionB,
        });
        var factory = new SiteIntelligenceDbContextFactory(resolver);

        resolver.SetCurrentTenant(tenantA);
        await using var contextA = (await factory.CreateDbContextAsync(CancellationToken.None)).Value;
        (await contextA.SiteReports.CountAsync()).Should().Be(1);

        resolver.SetCurrentTenant(tenantB);
        await using var contextB = (await factory.CreateDbContextAsync(CancellationToken.None)).Value;
        (await contextB.SiteReports.CountAsync()).Should().Be(0);

        await using var modelContext = new SiteIntelligenceDbContext(SiteIntelligenceDbContext.CreateOptions(connectionA));
        var entityTypeNames = modelContext.Model.GetEntityTypes().Select(type => type.ClrType.Name).ToList();
        entityTypeNames.Should().NotContain(nameof(Workspace));
        entityTypeNames.Should().NotContain(nameof(OAuthTokenVault));
        entityTypeNames.Should().NotContain(nameof(TenantBranding));
    }

    private async Task<string> CreateEmptyDatabaseAsync(string prefix)
    {
        var databaseName = $"{prefix}_{Guid.NewGuid():N}";
        var connectionString = SiteIntelligenceTestDatabase.WithDatabase(fixture.ConnectionString, databaseName);
        await SiteIntelligenceTestDatabase.EnsureDatabaseCreatedAsync(connectionString);
        return connectionString;
    }

    private static async Task<IReadOnlyList<string>> ReadMigrationIdsAsync(string connectionString, string schema)
    {
        if (!await HistoryTableExistsAsync(connectionString, schema))
        {
            return [];
        }

        var ids = new List<string>();
        await using var connection = new SqlConnection(connectionString);
        await connection.OpenAsync();
        await using var command = connection.CreateCommand();
        command.CommandText = $"SELECT [MigrationId] FROM [{schema}].[__EFMigrationsHistory]";
        await using var reader = await command.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            ids.Add(reader.GetString(0));
        }

        return ids;
    }

    private static async Task<bool> HistoryTableExistsAsync(string connectionString, string schema)
    {
        await using var connection = new SqlConnection(connectionString);
        await connection.OpenAsync();
        await using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT COUNT(1) FROM INFORMATION_SCHEMA.TABLES
            WHERE TABLE_SCHEMA = @schema AND TABLE_NAME = '__EFMigrationsHistory'
            """;
        command.Parameters.AddWithValue("@schema", schema);
        var count = Convert.ToInt32(await command.ExecuteScalarAsync(), null);
        return count == 1;
    }

    private static async Task<IReadOnlyList<string>> ReadTableNamesAsync(string connectionString, string schema)
    {
        var names = new List<string>();
        await using var connection = new SqlConnection(connectionString);
        await connection.OpenAsync();
        await using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT TABLE_NAME FROM INFORMATION_SCHEMA.TABLES
            WHERE TABLE_SCHEMA = @schema AND TABLE_TYPE = 'BASE TABLE'
            """;
        command.Parameters.AddWithValue("@schema", schema);
        await using var reader = await command.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            names.Add(reader.GetString(0));
        }

        return names;
    }

    private static async Task<IReadOnlyList<string>> ReadColumnNamesAsync(string connectionString, string schema)
    {
        var names = new List<string>();
        await using var connection = new SqlConnection(connectionString);
        await connection.OpenAsync();
        await using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT COLUMN_NAME FROM INFORMATION_SCHEMA.COLUMNS
            WHERE TABLE_SCHEMA = @schema
            """;
        command.Parameters.AddWithValue("@schema", schema);
        await using var reader = await command.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            names.Add(reader.GetString(0));
        }

        return names;
    }

    private static async Task<IReadOnlyList<string>> ReadIndexNamesAsync(
        string connectionString,
        string schema,
        string table)
    {
        var names = new List<string>();
        await using var connection = new SqlConnection(connectionString);
        await connection.OpenAsync();
        await using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT i.name
            FROM sys.indexes i
            INNER JOIN sys.tables t ON t.object_id = i.object_id
            INNER JOIN sys.schemas s ON s.schema_id = t.schema_id
            WHERE s.name = @schema AND t.name = @table AND i.name IS NOT NULL
            """;
        command.Parameters.AddWithValue("@schema", schema);
        command.Parameters.AddWithValue("@table", table);
        await using var reader = await command.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            names.Add(reader.GetString(0));
        }

        return names;
    }

    private static async Task<int> ReadBinaryColumnCountAsync(string connectionString, string schema)
    {
        await using var connection = new SqlConnection(connectionString);
        await connection.OpenAsync();
        await using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT COUNT(1) FROM INFORMATION_SCHEMA.COLUMNS
            WHERE TABLE_SCHEMA = @schema
              AND DATA_TYPE IN ('varbinary', 'binary', 'image')
            """;
        command.Parameters.AddWithValue("@schema", schema);
        return Convert.ToInt32(await command.ExecuteScalarAsync(), null);
    }
}
