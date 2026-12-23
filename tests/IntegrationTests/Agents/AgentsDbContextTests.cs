using Agents.Domain.Runs;
using Agents.Infrastructure.Persistence;
using BuildingBlocks.Domain.Integrations;
using BuildingBlocks.Domain.Tenants;
using FluentAssertions;
using IntegrationTests.Infrastructure;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace IntegrationTests.Agents;

/// <summary>
/// Testes de integração do <see cref="AgentsDbContext"/>: schema, histórico e isolamento.
/// </summary>
[Collection(SqlServerCollection.Name)]
public sealed class AgentsDbContextTests(SqlServerFixture fixture)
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
    /// Valida schema agents, histórico isolado, round-trip de execução e isolamento entre tenants.
    /// </summary>
    [Fact]
    public async Task Migrations_Should_UseAgentsHistory_RoundTripRun_AndIsolateTenants()
    {
        var tenantA = Guid.NewGuid();
        var tenantB = Guid.NewGuid();
        var connectionA = await CreateEmptyDatabaseAsync("Tenant_AgentsA");
        var connectionB = await CreateEmptyDatabaseAsync("Tenant_AgentsB");

        var migrator = new AgentsSchemaMigrator(new FakeTenantConnectionResolver(new Dictionary<Guid, string>
        {
            [tenantA] = connectionA,
            [tenantB] = connectionB,
        }));

        (await migrator.ApplyAsync(connectionA, CancellationToken.None)).IsSuccess.Should().BeTrue();
        (await migrator.ApplyAsync(connectionB, CancellationToken.None)).IsSuccess.Should().BeTrue();

        var agentsMigrations = await ReadMigrationIdsAsync(connectionA, "agents");
        agentsMigrations.Should().Contain(id => id.EndsWith("Initial_AgentsSchema", StringComparison.Ordinal));
        var agentsMigrationId = agentsMigrations.Single(id => id.EndsWith("Initial_AgentsSchema", StringComparison.Ordinal));

        (await ReadMigrationIdsAsync(connectionA, "dbo")).Should().NotContain(agentsMigrationId);
        (await ReadMigrationIdsAsync(connectionA, "social")).Should().NotContain(agentsMigrationId);

        var tables = await ReadTableNamesAsync(connectionA, "agents");
        tables.Should().Contain(["AgentRuns", "AgentProposals", "ApprovalDecisions", "ClientDossiers", "AgentHandoffs", "AgentUsageMonths", "AgentUsageReservations"]);
        tables.Should().NotContain("IntegrationOutboxMessages");
        (await ReadTableNamesAsync(connectionA, "messaging"))
            .Should().NotContain("IntegrationOutboxMessages");
        (await ReadTableNamesAsync(connectionA, "dbo"))
            .Should().NotContain(["AgentRuns", "AgentProposals", "ApprovalDecisions", "ClientDossiers", "AgentHandoffs", "AgentUsageMonths", "AgentUsageReservations"]);

        var columns = await ReadColumnNamesAsync(connectionA, "agents");
        columns.Should().NotBeEmpty();
        foreach (var column in columns)
        {
            foreach (var fragment in ForbiddenColumnFragments)
            {
                column.Contains(fragment, StringComparison.OrdinalIgnoreCase)
                    .Should().BeFalse($"a coluna {column} não pode carregar segredo ({fragment}).");
            }
        }

        var workspaceId = Guid.NewGuid();
        var correlationId = Guid.NewGuid();
        var queued = AgentRun.Queue(workspaceId, AgentKind.Seo, "idem-key-1", correlationId);
        queued.IsSuccess.Should().BeTrue();
        var run = queued.Value;

        await using (var write = new AgentsDbContext(AgentsDbContext.CreateOptions(connectionA)))
        {
            write.AgentRuns.Add(run);
            await write.SaveChangesAsync();
        }

        await using (var read = new AgentsDbContext(AgentsDbContext.CreateOptions(connectionA)))
        {
            var loaded = await read.AgentRuns.AsNoTracking().SingleAsync(item => item.Id == run.Id);
            loaded.WorkspaceId.Should().Be(workspaceId);
            loaded.Kind.Should().Be(AgentKind.Seo);
            loaded.IdempotencyKey.Should().Be("idem-key-1");
            loaded.CorrelationId.Should().Be(correlationId);
            loaded.Status.Should().Be(AgentRunStatus.Queued);
            loaded.Attempt.Should().Be(1);
            loaded.FailureCode.Should().BeNull();
            loaded.FailureDescription.Should().BeNull();
            loaded.QueuedAtUtc.Kind.Should().Be(DateTimeKind.Utc);
            loaded.QueuedAtUtc.Should().Be(run.QueuedAtUtc);
        }

        var resolver = new FakeTenantConnectionResolver(new Dictionary<Guid, string>
        {
            [tenantA] = connectionA,
            [tenantB] = connectionB,
        });
        var factory = new AgentsDbContextFactory(resolver);

        resolver.SetCurrentTenant(tenantA);
        await using var contextA = (await factory.CreateDbContextAsync(CancellationToken.None)).Value;
        (await contextA.AgentRuns.CountAsync()).Should().Be(1);

        resolver.SetCurrentTenant(tenantB);
        await using var contextB = (await factory.CreateDbContextAsync(CancellationToken.None)).Value;
        (await contextB.AgentRuns.CountAsync()).Should().Be(0);

        await using var modelContext = new AgentsDbContext(AgentsDbContext.CreateOptions(connectionA));
        var entityTypeNames = modelContext.Model.GetEntityTypes().Select(type => type.ClrType.Name).ToList();
        entityTypeNames.Should().NotContain(nameof(Workspace));
        entityTypeNames.Should().NotContain(nameof(OAuthTokenVault));
        entityTypeNames.Should().NotContain(nameof(TenantBranding));
    }

    private async Task<string> CreateEmptyDatabaseAsync(string prefix)
    {
        var databaseName = $"{prefix}_{Guid.NewGuid():N}";
        var connectionString = AgentsTestDatabase.WithDatabase(fixture.ConnectionString, databaseName);
        await AgentsTestDatabase.EnsureDatabaseCreatedAsync(connectionString);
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
}
