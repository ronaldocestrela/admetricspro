namespace WebApi.Configuration;

/// <summary>
/// Opções do consumidor de corridas de agente.
/// </summary>
public sealed class AgentRunConsumerOptions
{
    /// <summary>
    /// Seção <c>Messaging:Consumers:AgentRun</c>.
    /// </summary>
    public const string SectionName = "Messaging:Consumers:AgentRun";

    /// <summary>
    /// Prefetch do endpoint (1 a 4).
    /// </summary>
    public ushort Prefetch { get; set; } = 1;

    /// <summary>
    /// Tentativas máximas antes de dead-letter na outbox do tenant.
    /// </summary>
    public int MaxAttempts { get; set; } = 5;

    /// <summary>
    /// Atraso padrão em segundos para reagendamento transitório.
    /// </summary>
    public int RetryAfterSeconds { get; set; } = 60;
}
