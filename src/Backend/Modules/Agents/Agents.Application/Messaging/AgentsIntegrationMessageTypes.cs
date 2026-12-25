namespace Agents.Application.Messaging;

/// <summary>
/// Tipos versionados de integração do bounded context Agents.
/// </summary>
public static class AgentsIntegrationMessageTypes
{
    /// <summary>
    /// Pedido para executar uma corrida já gravada. A routing key efetiva hoje é este mesmo texto.
    /// </summary>
    public const string RunRequested = "agents.run.requested.v1";
}
