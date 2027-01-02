using Microsoft.Data.SqlClient;

namespace IntegrationTests.Infrastructure;

/// <summary>
/// Criação de bancos efêmeros no container SQL Server dos testes de integração.
/// </summary>
internal static class SqlServerTestDatabase
{
    private const int CommandTimeoutSeconds = 120;
    private const int MaxAttempts = 3;

    /// <summary>
    /// Garante que o banco de dados existe no servidor SQL, com timeout ampliado e retry em falha transitória.
    /// </summary>
    /// <param name="connectionString">Connection string alvo, incluindo o catálogo a criar.</param>
    /// <returns>Tarefa de conclusão.</returns>
    public static async Task EnsureDatabaseCreatedAsync(string connectionString)
    {
        var databaseName = new SqlConnectionStringBuilder(connectionString).InitialCatalog;
        if (string.IsNullOrWhiteSpace(databaseName) ||
            databaseName.Equals("master", StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException("O catálogo do banco de teste é obrigatório e não pode ser master.");
        }

        SqlException? lastTransient = null;
        for (var attempt = 1; attempt <= MaxAttempts; attempt++)
        {
            try
            {
                await CreateDatabaseIfMissingAsync(connectionString, databaseName);
                return;
            }
            catch (SqlException exception) when (IsTransient(exception) && attempt < MaxAttempts)
            {
                lastTransient = exception;
                await Task.Delay(TimeSpan.FromSeconds(attempt * 2));
            }
        }

        if (lastTransient is not null)
        {
            throw lastTransient;
        }

        throw new InvalidOperationException("Falha ao criar o banco de teste.");
    }

    private static async Task CreateDatabaseIfMissingAsync(string connectionString, string databaseName)
    {
        await using var connection = new SqlConnection(new SqlConnectionStringBuilder(connectionString)
        {
            InitialCatalog = "master"
        }.ConnectionString);

        await connection.OpenAsync();
        await using var command = connection.CreateCommand();
        command.CommandTimeout = CommandTimeoutSeconds;
        command.CommandText = $"IF DB_ID(N'{databaseName.Replace("'", "''")}') IS NULL CREATE DATABASE [{databaseName.Replace("]", "]]")}]";
        await command.ExecuteNonQueryAsync();
    }

    private static bool IsTransient(SqlException exception) =>
        exception.Number is -2 or 1205 or 1222 or 4060 or 40197 or 40501 or 40613 or 49918 or 49919 or 49920
        || exception.Class >= 20;
}
