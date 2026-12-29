using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using BuildingBlocks.Domain.Primitives;
using SiteIntelligence.Contracts.Reports;
using WebApp.State;

namespace WebApp.Services.SiteIntelligence;

/// <summary>
/// Implementação de <see cref="ISiteReportsClient"/> sobre <c>/api/v1/site-reports</c>.
/// Falha de negócio volta no envelope <c>Result</c>. Este tipo não abre banco nem despacha ICommandBus.
/// </summary>
public sealed class SiteReportsClient : ISiteReportsClient
{
    /// <summary>
    /// Código de borda quando o corpo da resposta não é um envelope <c>Result</c>.
    /// Não faz parte do catálogo de domínio.
    /// </summary>
    public const string InvalidResponseCode = "Site.InvalidResponse";

    /// <summary>
    /// Código de borda quando a chamada HTTP falha antes de um envelope.
    /// Não faz parte do catálogo de domínio.
    /// </summary>
    public const string NetworkErrorCode = "Site.NetworkError";

    private const string WorkspaceRequiredCode = "Site.WorkspaceRequired";
    private const string ReportNotFoundCode = "Site.ReportNotFound";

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
    public SiteReportsClient(
        HttpClient httpClient,
        ITenantStateProvider tenantStateProvider,
        ITenantSessionStateProvider session)
    {
        _httpClient = httpClient ?? throw new ArgumentNullException(nameof(httpClient));
        _tenantStateProvider = tenantStateProvider ?? throw new ArgumentNullException(nameof(tenantStateProvider));
        _session = session ?? throw new ArgumentNullException(nameof(session));
    }

    /// <inheritdoc />
    public Task<Result<IReadOnlyList<SiteReportDto>>> ListSiteReportsAsync(
        Guid workspaceId,
        string kind,
        CancellationToken cancellationToken = default) =>
        GetForWorkspaceAsync<IReadOnlyList<SiteReportDto>>(
            workspaceId,
            $"/api/v1/site-reports?workspaceId={workspaceId}&kind={Uri.EscapeDataString(kind ?? string.Empty)}",
            "Erro de comunicação ao listar os relatórios de site",
            cancellationToken);

    /// <inheritdoc />
    public Task<Result<SiteReportDto>> GetSiteReportAsync(
        Guid reportId,
        Guid workspaceId,
        CancellationToken cancellationToken = default)
    {
        if (reportId == Guid.Empty)
        {
            return Task.FromResult(Result<SiteReportDto>.Failure(
                Error.NotFound(ReportNotFoundCode, "O relatório do site não foi localizado.")));
        }

        return GetForWorkspaceAsync<SiteReportDto>(
            workspaceId,
            $"/api/v1/site-reports/{reportId}?workspaceId={workspaceId}",
            "Erro de comunicação ao obter o relatório de site",
            cancellationToken);
    }

    /// <inheritdoc />
    public Task<Result<SiteReportDiffDto>> GetSiteReportDiffAsync(
        Guid reportId,
        Guid againstReportId,
        Guid workspaceId,
        CancellationToken cancellationToken = default)
    {
        if (reportId == Guid.Empty)
        {
            return Task.FromResult(Result<SiteReportDiffDto>.Failure(
                Error.NotFound(ReportNotFoundCode, "O relatório do site não foi localizado.")));
        }

        if (againstReportId == Guid.Empty)
        {
            return Task.FromResult(Result<SiteReportDiffDto>.Failure(
                Error.Validation("Site.ReportInvalid", "O relatório do site está fora do contrato.")));
        }

        return GetForWorkspaceAsync<SiteReportDiffDto>(
            workspaceId,
            $"/api/v1/site-reports/{reportId}/diff?against={againstReportId}&workspaceId={workspaceId}",
            "Erro de comunicação ao comparar os relatórios de site",
            cancellationToken);
    }

    /// <inheritdoc />
    public async Task<Result<byte[]>> DownloadSiteReportPdfAsync(
        Guid reportId,
        Guid workspaceId,
        CancellationToken cancellationToken = default)
    {
        if (workspaceId == Guid.Empty)
        {
            return Result<byte[]>.Failure(
                Error.Validation(WorkspaceRequiredCode, "O identificador do workspace é obrigatório."));
        }

        if (reportId == Guid.Empty)
        {
            return Result<byte[]>.Failure(
                Error.NotFound(ReportNotFoundCode, "O relatório do site não foi localizado."));
        }

        try
        {
            using var message = new HttpRequestMessage(
                HttpMethod.Get,
                $"/api/v1/site-reports/{reportId}/pdf?workspaceId={workspaceId}");
            AppendTenantHeader(message);

            using var response = await _httpClient.SendAsync(message, cancellationToken);
            var mediaType = response.Content.Headers.ContentType?.MediaType;
            if (response.IsSuccessStatusCode
                && string.Equals(mediaType, "application/pdf", StringComparison.OrdinalIgnoreCase))
            {
                var bytes = await response.Content.ReadAsByteArrayAsync(cancellationToken);
                return Result<byte[]>.Success(bytes);
            }

            var failure = await response.Content.ReadFromJsonAsync<Result>(JsonOptions, cancellationToken);
            if (failure is { IsFailure: true })
            {
                return Result<byte[]>.Failure(failure.Error);
            }

            return Result<byte[]>.Failure(
                Error.Failure(InvalidResponseCode, "Resposta inválida ao baixar o PDF do relatório."));
        }
        catch (Exception ex)
        {
            return Result<byte[]>.Failure(
                Error.Failure(NetworkErrorCode, $"Erro de comunicação ao baixar o PDF do relatório: {ex.Message}"));
        }
    }

    private async Task<Result<T>> GetForWorkspaceAsync<T>(
        Guid workspaceId,
        string path,
        string networkFailurePrefix,
        CancellationToken cancellationToken)
    {
        if (workspaceId == Guid.Empty)
        {
            return Result<T>.Failure(
                Error.Validation(WorkspaceRequiredCode, "O identificador do workspace é obrigatório."));
        }

        try
        {
            using var message = new HttpRequestMessage(HttpMethod.Get, path);
            AppendTenantHeader(message);

            using var response = await _httpClient.SendAsync(message, cancellationToken);
            var result = await response.Content.ReadFromJsonAsync<Result<T>>(JsonOptions, cancellationToken);

            return result ?? Result<T>.Failure(
                Error.Failure(InvalidResponseCode, "Resposta inválida ao consultar o relatório de site."));
        }
        catch (Exception ex)
        {
            return Result<T>.Failure(
                Error.Failure(NetworkErrorCode, $"{networkFailurePrefix}: {ex.Message}"));
        }
    }

    private static JsonSerializerOptions CreateJsonOptions()
    {
        return new JsonSerializerOptions(JsonSerializerDefaults.Web);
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
