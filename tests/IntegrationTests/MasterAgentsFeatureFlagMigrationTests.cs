using FluentAssertions;
using IntegrationTests.Infrastructure;
using Master.Domain.FeatureFlags;
using Master.Infrastructure.Persistence;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace IntegrationTests;

/// <summary>
/// Garante que a migração do catálogo semeia as flags e kill switches da plataforma de agentes.
/// </summary>
[Collection(SqlServerCollection.Name)]
public sealed class MasterAgentsFeatureFlagMigrationTests
{
    private readonly SqlServerFixture _fixture;

    /// <summary>
    /// Inicializa uma nova instância de <see cref="MasterAgentsFeatureFlagMigrationTests"/>.
    /// </summary>
    /// <param name="fixture">Fixture SQL Server.</param>
    public MasterAgentsFeatureFlagMigrationTests(SqlServerFixture fixture)
    {
        _fixture = fixture;
    }

    /// <summary>
    /// Após MigrateAsync, as chaves da subfase 6.2 existem desligadas.
    /// </summary>
    [Theory]
    [InlineData(MasterCatalogFeatureFlagKeys.AgentsStudio, false)]
    [InlineData(MasterCatalogFeatureFlagKeys.AgentsSeo, false)]
    [InlineData(MasterCatalogFeatureFlagKeys.AgentsPaidAutoApply, false)]
    [InlineData(MasterCatalogFeatureFlagKeys.AgentsDispatch, true)]
    [InlineData(MasterCatalogFeatureFlagKeys.AgentsPaidMutations, true)]
    public async Task MigrateAsync_Should_Seed_AgentsFeatureFlags(string key, bool isKillSwitch)
    {
        var masterDbName = $"Master_AgentsFlag_{Guid.NewGuid():N}";
        var masterConnString = WithDatabase(_fixture.ConnectionString, masterDbName);
        await EnsureDatabaseCreatedAsync(masterConnString);

        var options = new DbContextOptionsBuilder<MasterDbContext>()
            .UseSqlServer(masterConnString)
            .Options;

        await using var context = new MasterDbContext(options);
        await context.Database.MigrateAsync();

        await using var connection = new SqlConnection(masterConnString);
        await connection.OpenAsync();
        await using var command = connection.CreateCommand();
        command.CommandText = "SELECT IsEnabled, IsKillSwitch FROM FeatureFlags WHERE [Key] = @key";
        command.Parameters.AddWithValue("@key", key);

        await using var reader = await command.ExecuteReaderAsync();
        (await reader.ReadAsync()).Should().BeTrue();
        reader.GetBoolean(0).Should().BeFalse();
        reader.GetBoolean(1).Should().Be(isKillSwitch);
    }

    private static async Task EnsureDatabaseCreatedAsync(string connectionString)
    {
        var builder = new SqlConnectionStringBuilder(connectionString);
        var targetDb = builder.InitialCatalog;
        builder.InitialCatalog = "master";

        await using var connection = new SqlConnection(builder.ConnectionString);
        await connection.OpenAsync();
        await using var command = connection.CreateCommand();
        command.CommandText = $"IF DB_ID('{targetDb}') IS NULL CREATE DATABASE [{targetDb}]";
        await command.ExecuteNonQueryAsync();
    }

    private static string WithDatabase(string connectionString, string databaseName)
    {
        var builder = new SqlConnectionStringBuilder(connectionString)
        {
            InitialCatalog = databaseName,
        };
        return builder.ConnectionString;
    }
}
