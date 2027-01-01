using Microsoft.Data.SqlClient;

namespace IntegrationTests.SiteIntelligence;

/// <summary>
/// Utilitários para bancos efêmeros nos testes de integração do módulo SiteIntelligence.
/// </summary>
internal static class SiteIntelligenceTestDatabase
{
    /// <summary>
    /// Monta uma connection string apontando para o catálogo informado.
    /// </summary>
    /// <param name="rootConnectionString">Connection string base do container SQL.</param>
    /// <param name="databaseName">Nome do banco de dados.</param>
    /// <returns>Connection string com catálogo alterado.</returns>
    public static string WithDatabase(string rootConnectionString, string databaseName)
    {
        var builder = new SqlConnectionStringBuilder(rootConnectionString)
        {
            InitialCatalog = databaseName
        };

        return builder.ConnectionString;
    }

    /// <summary>
    /// Garante que o banco de dados existe no servidor SQL.
    /// </summary>
    /// <param name="connectionString">Connection string alvo.</param>
    /// <returns>Tarefa de conclusão.</returns>
    public static Task EnsureDatabaseCreatedAsync(string connectionString) =>
        IntegrationTests.Infrastructure.SqlServerTestDatabase.EnsureDatabaseCreatedAsync(connectionString);
}
