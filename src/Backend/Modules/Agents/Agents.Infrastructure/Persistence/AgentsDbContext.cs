using Agents.Domain.Proposals;
using Agents.Domain.Runs;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace Agents.Infrastructure.Persistence;

/// <summary>
/// Contexto EF Core exclusivo do bounded context Agents no banco dedicado do tenant.
/// </summary>
public sealed class AgentsDbContext : DbContext
{
    /// <summary>
    /// Inicializa uma nova instância de <see cref="AgentsDbContext"/>.
    /// </summary>
    /// <param name="options">Opções configuradas com connection string e histórico de migrações do schema agents.</param>
    public AgentsDbContext(DbContextOptions<AgentsDbContext> options)
        : base(options)
    {
    }

    /// <summary>
    /// Obtém o conjunto de execuções de agente.
    /// </summary>
    public DbSet<AgentRun> AgentRuns => Set<AgentRun>();

    /// <summary>
    /// Obtém o conjunto de propostas de agente.
    /// </summary>
    public DbSet<AgentProposal> AgentProposals => Set<AgentProposal>();

    /// <summary>
    /// Obtém o conjunto de decisões humanas sobre propostas.
    /// </summary>
    public DbSet<ApprovalDecision> ApprovalDecisions => Set<ApprovalDecision>();

    /// <summary>
    /// Cria opções SQL Server com schema padrão <c>agents</c> e histórico de migrações isolado.
    /// </summary>
    /// <param name="connectionString">Connection string do banco do tenant.</param>
    /// <returns>Opções prontas para instanciar o contexto.</returns>
    public static DbContextOptions<AgentsDbContext> CreateOptions(string connectionString)
    {
        return new DbContextOptionsBuilder<AgentsDbContext>()
            .UseSqlServer(connectionString, sql =>
            {
                sql.MigrationsHistoryTable("__EFMigrationsHistory", "agents");
                sql.MigrationsAssembly(typeof(AgentsDbContext).Assembly.FullName);
            })
            .ConfigureWarnings(w => w.Ignore(RelationalEventId.PendingModelChangesWarning))
            .Options;
    }

    /// <inheritdoc />
    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
    {
        configurationBuilder.Properties<DateTime>()
            .HaveConversion<UtcDateTimeValueConverter>();
        configurationBuilder.Properties<DateTime?>()
            .HaveConversion<NullableUtcDateTimeValueConverter>();
    }

    /// <inheritdoc />
    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema("agents");
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(AgentsDbContext).Assembly);
    }
}
