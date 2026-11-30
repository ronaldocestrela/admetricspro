using FluentAssertions;
using IntegrationTests.Infrastructure;
using Master.Domain.FeatureFlags;
using Master.Infrastructure.Persistence;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace IntegrationTests;

/// <summary>
/// Garante que a migração do catálogo semeia <see cref="MasterCatalogFeatureFlagKeys.SocialPlanningAgent"/>.
/// </summary>
[Collection(SqlServerCollection.Name)]
public sealed class MasterSocialPlanningAgentFeatureFlagMigrationTests
{
    private readonly SqlServerFixture _fixture;

    /// <summary>
    /// Inicializa uma nova instância de <see cref="MasterSocialPlanningAgentFeatureFlagMigrationTests"/>.
    /// </summary>
    /// <param name="fixture">Fixture SQL Server.</param>
    public MasterSocialPlanningAgentFeatureFlagMigrationTests(SqlServerFixture fixture)
    {
        _fixture = fixture;
    }

    /// <summary>
    /// Após MigrateAsync, a chave social.planning.agent existe em FeatureFlags.
    /// </summary>
    [Fact]
    public async Task MigrateAsync_Should_Seed_SocialPlanningAgentFeatureFlag()
    {
        var masterDbName = $"Master_Flag_{Guid.NewGuid():N}";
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
        command.CommandText = "SELECT COUNT(1) FROM FeatureFlags WHERE [Key] = @key";
        command.Parameters.AddWithValue("@key", MasterCatalogFeatureFlagKeys.SocialPlanningAgent);

        var count = Convert.ToInt32(await command.ExecuteScalarAsync());
        count.Should().Be(1);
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