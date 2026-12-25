namespace Agents.Domain.Dossiers;

/// <summary>
/// Situação de uma revisão do dossiê do cliente.
/// </summary>
public enum DossierStatus
{
    /// <summary>
    /// Revisão vigente. A de maior número neste status é a que os agentes leem.
    /// </summary>
    Current = 1,

    /// <summary>
    /// Revisão substituída. O conteúdo permanece como histórico.
    /// </summary>
    Superseded = 2,
}
