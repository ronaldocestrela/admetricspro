namespace Agents.Application.Strategy;

/// <summary>
/// Opções do estrategista. Reutiliza o host <c>SiteAi</c> com modelo e teto próprios. A chave não entra no código.
/// </summary>
public sealed class StrategistAiOptions
{
    /// <summary>
    /// Nome da seção compartilhada com a síntese de site.
    /// </summary>
    public const string SectionName = "SiteAi";

    /// <summary>
    /// URL base da API compatível com chat completions.
    /// </summary>
    public string BaseUrl { get; set; } = string.Empty;

    /// <summary>
    /// Modelo do estrategista. Cai no modelo SiteAi quando vazio.
    /// </summary>
    public string Model { get; set; } = string.Empty;

    /// <summary>
    /// Chave de API. Vazia desliga a chamada HTTP.
    /// </summary>
    public string ApiKey { get; set; } = string.Empty;

    /// <summary>
    /// Temperatura baixa.
    /// </summary>
    public double Temperature { get; set; } = 0.2;

    /// <summary>
    /// Teto de tokens. O mínimo operacional é 4000.
    /// </summary>
    public int MaxTokens { get; set; } = 4000;

    /// <summary>
    /// Timeout HTTP em segundos.
    /// </summary>
    public int TimeoutSeconds { get; set; } = 60;
}
