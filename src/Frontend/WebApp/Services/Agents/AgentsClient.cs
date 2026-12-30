using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Agents.Application.Dossiers.DTOs;
using Agents.Application.Handoffs.DTOs;
using Agents.Application.Proposals.DTOs;
using Agents.Application.Runs.DTOs;
using Agents.Domain;
using Agents.Domain.Dossiers;
using Agents.Domain.Runs;
using BuildingBlocks.Domain.Primitives;
using WebApp.State;

namespace WebApp.Services.Agents;

/// <summary>
/// Implementação de <see cref="IAgentsClient"/> sobre <c>/api/v1/agents</c>.
/// Falha de negócio volta no envelope <c>Result</c>. Este tipo não abre banco nem despacha ICommandBus.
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
    private static readonly JsonSerializerOptions JsonOptions = CreateJsonOptions();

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

    /// <inheritdoc />
    public Task<Result<IReadOnlyList<AgentRunDto>>> ListAgentRunsAsync(
        Guid workspaceId,
        CancellationToken cancellationToken = default) =>
        GetForWorkspaceAsync<IReadOnlyList<AgentRunDto>>(
            workspaceId,
            $"/api/v1/agents/runs?workspaceId={workspaceId}",
            "Erro de comunicação ao listar as execuções",
            cancellationToken);

    /// <inheritdoc />
    public Task<Result<AgentRunDto>> GetAgentRunAsync(
        Guid runId,
        Guid workspaceId,
        CancellationToken cancellationToken = default)
    {
        if (runId == Guid.Empty)
        {
            return Task.FromResult(Result<AgentRunDto>.Failure(AgentsErrors.RunNotFound));
        }

        return GetForWorkspaceAsync<AgentRunDto>(
            workspaceId,
            $"/api/v1/agents/runs/{runId}?workspaceId={workspaceId}",
            "Erro de comunicação ao obter a execução",
            cancellationToken);
    }

    /// <inheritdoc />
    public Task<Result<IReadOnlyList<PendingAgentProposalDto>>> ListPendingProposalsAsync(
        Guid workspaceId,
        CancellationToken cancellationToken = default) =>
        GetForWorkspaceAsync<IReadOnlyList<PendingAgentProposalDto>>(
            workspaceId,
            $"/api/v1/agents/proposals?workspaceId={workspaceId}",
            "Erro de comunicação ao listar as propostas pendentes",
            cancellationToken);

    /// <inheritdoc />
    public Task<Result<CurrentApprovedProposalDto>> GetCurrentApprovedProposalAsync(
        Guid workspaceId,
        AgentKind agentKind,
        CancellationToken cancellationToken = default) =>
        GetForWorkspaceAsync<CurrentApprovedProposalDto>(
            workspaceId,
            $"/api/v1/agents/proposals/current?workspaceId={workspaceId}&agentKind={agentKind}",
            "Erro de comunicação ao obter a proposta vigente",
            cancellationToken);

    /// <inheritdoc />
    public Task<Result<AgentHandoffsDto>> GetHandoffsAsync(
        Guid workspaceId,
        CancellationToken cancellationToken = default) =>
        GetForWorkspaceAsync<AgentHandoffsDto>(
            workspaceId,
            $"/api/v1/agents/handoffs?workspaceId={workspaceId}",
            "Erro de comunicação ao obter os handoffs",
            cancellationToken);

    /// <inheritdoc />
    public async Task<Result<EnqueueAgentRunDto>> EnqueueAgentRunAsync(
        Guid workspaceId,
        AgentKind agentKind,
        string inputHash,
        Guid? correlationId = null,
        CancellationToken cancellationToken = default)
    {
        if (workspaceId == Guid.Empty)
        {
            return Result<EnqueueAgentRunDto>.Failure(AgentsErrors.WorkspaceRequired);
        }

        try
        {
            using var message = new HttpRequestMessage(HttpMethod.Post, "/api/v1/agents/runs")
            {
                Content = JsonContent.Create(
                    new
                    {
                        workspaceId,
                        agentKind = agentKind.ToString(),
                        inputHash,
                        correlationId,
                    },
                    options: JsonOptions),
            };
            AppendTenantHeader(message);

            using var response = await _httpClient.SendAsync(message, cancellationToken);
            var result = await response.Content.ReadFromJsonAsync<Result<EnqueueAgentRunDto>>(JsonOptions, cancellationToken);

            return result ?? Result<EnqueueAgentRunDto>.Failure(
                Error.Failure(InvalidResponseCode, "Resposta inválida ao enfileirar a execução."));
        }
        catch (Exception ex)
        {
            return Result<EnqueueAgentRunDto>.Failure(
                Error.Failure(NetworkErrorCode, $"Erro de comunicação ao enfileirar a execução: {ex.Message}"));
        }
    }

    /// <inheritdoc />
    public Task<Result<AgentProposalDecisionDto>> ApproveProposalAsync(
        Guid proposalId,
        Guid workspaceId,
        string? comment,
        CancellationToken cancellationToken = default) =>
        DecideProposalAsync(proposalId, workspaceId, "approve", comment, cancellationToken);

    /// <inheritdoc />
    public Task<Result<AgentProposalDecisionDto>> RejectProposalAsync(
        Guid proposalId,
        Guid workspaceId,
        string? comment,
        CancellationToken cancellationToken = default) =>
        DecideProposalAsync(proposalId, workspaceId, "reject", comment, cancellationToken);

    private async Task<Result<T>> GetForWorkspaceAsync<T>(
        Guid workspaceId,
        string path,
        string networkFailurePrefix,
        CancellationToken cancellationToken)
    {
        if (workspaceId == Guid.Empty)
        {
            return Result<T>.Failure(AgentsErrors.WorkspaceRequired);
        }

        try
        {
            using var message = new HttpRequestMessage(HttpMethod.Get, path);
            AppendTenantHeader(message);

            using var response = await _httpClient.SendAsync(message, cancellationToken);
            var result = await response.Content.ReadFromJsonAsync<Result<T>>(JsonOptions, cancellationToken);

            return result ?? Result<T>.Failure(
                Error.Failure(InvalidResponseCode, "Resposta inválida ao consultar o módulo Agents."));
        }
        catch (Exception ex)
        {
            return Result<T>.Failure(
                Error.Failure(NetworkErrorCode, $"{networkFailurePrefix}: {ex.Message}"));
        }
    }

    private async Task<Result<AgentProposalDecisionDto>> DecideProposalAsync(
        Guid proposalId,
        Guid workspaceId,
        string action,
        string? comment,
        CancellationToken cancellationToken)
    {
        if (workspaceId == Guid.Empty)
        {
            return Result<AgentProposalDecisionDto>.Failure(AgentsErrors.WorkspaceRequired);
        }

        try
        {
            using var message = new HttpRequestMessage(
                HttpMethod.Post,
                $"/api/v1/agents/proposals/{proposalId}:{action}?workspaceId={workspaceId}")
            {
                Content = JsonContent.Create(new { comment }, options: JsonOptions),
            };
            AppendTenantHeader(message);

            using var response = await _httpClient.SendAsync(message, cancellationToken);
            var result = await response.Content.ReadFromJsonAsync<Result<AgentProposalDecisionDto>>(JsonOptions, cancellationToken);

            return result ?? Result<AgentProposalDecisionDto>.Failure(
                Error.Failure(InvalidResponseCode, "Resposta inválida ao decidir a proposta."));
        }
        catch (Exception ex)
        {
            return Result<AgentProposalDecisionDto>.Failure(
                Error.Failure(NetworkErrorCode, $"Erro de comunicação ao decidir a proposta: {ex.Message}"));
        }
    }

    private static JsonSerializerOptions CreateJsonOptions()
    {
        var options = new JsonSerializerOptions(JsonSerializerDefaults.Web);
        options.Converters.Add(new JsonStringEnumConverter());
        return options;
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
