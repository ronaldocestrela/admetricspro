namespace Agents.Application.Proposals;

/// <summary>
/// Documento aceito pelo gate. Guarda só o JSON canônico, sem prompt nem resposta crua extra.
/// </summary>
/// <param name="PayloadJson">JSON objeto já validado pelo gate.</param>
public sealed record ProposalDocument(string PayloadJson);
