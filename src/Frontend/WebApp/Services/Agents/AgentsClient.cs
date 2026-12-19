using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Agents.Application.Dossiers.DTOs;
using Agents.Domain;
using Agents.Domain.Dossiers;
using BuildingBlocks.Domain.Primitives;
using WebApp.State;

namespace WebApp.Services.Agents;

/// <summary>
/// Implementação de <see cref="IAgentsClient"/> sobre <c>/api/v1/agents</c>.
/// Falha de negócio volta no envelope <c>Result</c>. Este tipo não abre banco nem despacha MediatR.
/// </summary>
public sealed class AgentsClient : IAgentsClient
{
    /// <summary>
    /// Código de borda quando o corpo da resposta não é um envelope <c>Result</c>.
    /// Não faz parte do catálogo de domínio.
    /// </summary>
    public const string InvalidResponseCode = "Agents.InvalidResponse";

    /// <summary>
    /// Código de borda quando a chamada HTTP falha antes de um envelope.
    /// Não faz parte do catálogo de domínio.
    /// </summary>
    public const string NetworkErrorCode = "Agents.NetworkError";

    private readonly HttpClient _httpClient;
    private readonly ITenantStateProvider _tenantStateProvider;
    private readonly ITenantSessionStateProvider _session;
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    /// <summary>
    /// Inicializa o cliente com a sessão do circuito Blazor.
    /// </summary>
    /// <param name="httpClient">Cliente HTTP com o host da Web API.</param>
    /// <param name="tenantStateProvider">Tenant ativo, usado no header <c>X-Tenant-Id</c>.</param>
    /// <param name="session">Sessão autenticada, usada no header <c>Authorization</c>.</param>
    public AgentsClient(
        HttpClient httpClient,
        ITenantStateProvider tenantStateProvider,
        ITenantSessionStateProvider session)
    {
        _httpClient = httpClient ?? throw new ArgumentNullException(nameof(httpClient));
        _tenantStateProvider = tenantStateProvider ?? throw new ArgumentNullException(nameof(tenantStateProvider));
        _session = session ?? throw new ArgumentNullException(nameof(session));
    }

    /// <inheritdoc />
    public async Task<Result<ClientDossierDto>> GetClientDossierAsync(
        Guid workspaceId,
        CancellationToken cancellationToken = default)
    {
        if (workspaceId == Guid.Empty)
        {
            return Result<ClientDossierDto>.Failure(AgentsErrors.WorkspaceRequired);
        }

        try
        {
            using var message = new HttpRequestMessage(
                HttpMethod.Get,
                $"/api/v1/agents/dossiers/{workspaceId}");
            AppendTenantHeader(message);

            using var response = await _httpClient.SendAsync(message, cancellationToken);
            var result = await response.Content.ReadFromJsonAsync<Result<ClientDossierDto>>(JsonOptions, cancellationToken);

            return result ?? Result<ClientDossierDto>.Failure(
                Error.Failure(InvalidResponseCode, "Resposta inválida ao obter o dossiê."));
        }
        catch (Exception ex)
        {
            return Result<ClientDossierDto>.Failure(
                Error.Failure(NetworkErrorCode, $"Erro de comunicação ao obter o dossiê: {ex.Message}"));
        }
    }

    /// <inheritdoc />
    public async Task<Result<ClientDossierDto>> UpsertClientDossierAsync(
        Guid workspaceId,
        string? siteUrl,
        string? offer,
        string? icp,
        decimal monthlyMediaBudget,
        IReadOnlyList<AcquisitionChannel> channels,
        string? country,
        string? city,
        IReadOnlyList<string> forbiddenTerms,
        IReadOnlyList<string> competitors,
        IReadOnlyList<string> disallowedClaims,
        CancellationToken cancellationToken = default)
    {
        if (workspaceId == Guid.Empty)
        {
            return Result<ClientDossierDto>.Failure(AgentsErrors.WorkspaceRequired);
        }

        try
        {
            using var message = new HttpRequestMessage(HttpMethod.Put, $"/api/v1/agents/dossiers/{workspaceId}")
            {
                Content = JsonContent.Create(
                    new
                    {
                        siteUrl,
                        offer,
                        icp,
                        monthlyMediaBudget,
                        channels = (channels ?? Array.Empty<AcquisitionChannel>())
                            .Select(channel => channel.ToString())
                            .ToArray(),
                        market = new { country, city },
                        restrictions = new
                        {
                            forbiddenTerms = forbiddenTerms ?? Array.Empty<string>(),
                            competitors = competitors ?? Array.Empty<string>(),
                            disallowedClaims = disallowedClaims ?? Array.Empty<string>(),
                        },
                    },
                    options: JsonOptions),
            };
            AppendTenantHeader(message);

            using var response = await _httpClient.SendAsync(message, cancellationToken);
            var result = await response.Content.ReadFromJsonAsync<Result<ClientDossierDto>>(JsonOptions, cancellationToken);

            return result ?? Result<ClientDossierDto>.Failure(
                Error.Failure(InvalidResponseCode, "Resposta inválida ao salvar o dossiê."));
        }
        catch (Exception ex)
        {
            return Result<ClientDossierDto>.Failure(
                Error.Failure(NetworkErrorCode, $"Erro de comunicação ao salvar o dossiê: {ex.Message}"));
        }
    }

    private void AppendTenantHeader(HttpRequestMessage request)
    {
        if (!string.IsNullOrWhiteSpace(_session.CurrentSession?.AccessToken))
        {
            request.Headers.Authorization = new AuthenticationHeaderValue(
                "Bearer",
                _session.CurrentSession.AccessToken);
        }

        var tenantId = _tenantStateProvider.CurrentTenant?.TenantId;
        if (tenantId.HasValue && tenantId.Value != Guid.Empty)
        {
            request.Headers.TryAddWithoutValidation("X-Tenant-Id", tenantId.Value.ToString());
        }
    }
}
