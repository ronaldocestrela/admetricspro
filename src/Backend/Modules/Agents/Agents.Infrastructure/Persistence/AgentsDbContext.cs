using Agents.Domain.Dossiers;
using Agents.Domain.Handoffs;
using Agents.Domain.Paid;
using Agents.Domain.Proposals;
using Agents.Domain.Runs;
using Agents.Domain.Usage;
using BuildingBlocks.Domain.Messaging;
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
    /// Obtém o conjunto de revisões do dossiê do cliente.
    /// </summary>
    public DbSet<ClientDossier> ClientDossiers => Set<ClientDossier>();

    /// <summary>
    /// Obtém o conjunto de handoffs que autorizam o próximo agente.
    /// </summary>
    public DbSet<AgentHandoff> AgentHandoffs => Set<AgentHandoff>();

    /// <summary>
    /// Obtém as linhas mensais do ledger de uso dos agentes.
    /// </summary>
    public DbSet<AgentUsageMonth> AgentUsageMonths => Set<AgentUsageMonth>();

    /// <summary>
    /// Obtém as reservas de cota ligadas às corridas.
    /// </summary>
    public DbSet<AgentUsageReservation> AgentUsageReservations => Set<AgentUsageReservation>();

    /// <summary>
    /// Obtém as políticas de autonomia paga por workspace.
    /// </summary>
    public DbSet<PaidAutonomyPolicy> PaidAutonomyPolicies => Set<PaidAutonomyPolicy>();

    /// <summary>
    /// Obtém a outbox compartilhada do schema <c>messaging</c>, gravada na mesma transação da corrida.
    /// </summary>
    public DbSet<IntegrationOutboxMessage> IntegrationOutboxMessages => Set<IntegrationOutboxMessage>();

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
    public override Task<int> SaveChangesAsync(CancellationToken cancellationToken = default) =>
        SaveChangesAsync(acceptAllChangesOnSuccess: true, cancellationToken);

    /// <inheritdoc />
    public override async Task<int> SaveChangesAsync(
        bool acceptAllChangesOnSuccess,
        CancellationToken cancellationToken = default)
    {
        var pendingAdds = ChangeTracker.Entries<ClientDossier>()
            .Where(entry => entry.State == EntityState.Added)
            .Select(entry => entry.Entity)
            .ToList();
        var supersedesCurrent = ChangeTracker.Entries<ClientDossier>()
            .Any(entry => entry.State == EntityState.Modified && entry.Entity.Status == DossierStatus.Superseded);

        if (pendingAdds.Count == 0 || !supersedesCurrent)
        {
            return await base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
        }

        foreach (var dossier in pendingAdds)
        {
            Entry(dossier).State = EntityState.Detached;
        }

        var ownsTransaction = Database.CurrentTransaction is null;
        var transaction = ownsTransaction
            ? await Database.BeginTransactionAsync(cancellationToken)
            : Database.CurrentTransaction;
        try
        {
            var affected = await base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
            foreach (var dossier in pendingAdds)
            {
                Add(dossier);
            }

            affected += await base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
            if (ownsTransaction && transaction is not null)
            {
                await transaction.CommitAsync(cancellationToken);
            }

            return affected;
        }
        catch
        {
            if (ownsTransaction && transaction is not null)
            {
                await transaction.RollbackAsync(cancellationToken);
            }

            throw;
        }
        finally
        {
            if (ownsTransaction && transaction is not null)
            {
                await transaction.DisposeAsync();
            }
        }
    }

    /// <inheritdoc />
    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema("agents");
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(AgentsDbContext).Assembly);
    }
}
