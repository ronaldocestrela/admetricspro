using BuildingBlocks.Infrastructure.Configuration;
using WebApp.Components;
using WebApp.Extensions;
using WebApp.Services;
using WebApp.Services.Social;
using WebApp.State;

// Carrega variáveis do arquivo .env no ambiente de processo e no pipeline de configuração
DotEnvLoader.Load();

var builder = WebApplication.CreateBuilder(args);
builder.Logging.AddFilter("Microsoft.AspNetCore.Hosting.Diagnostics", LogLevel.Warning);
builder.Configuration.AddDotEnvFile();

// Registros de componentes interativos do Blazor Server
builder.Services.AddRazorComponents()
    .AddInteractiveServerComponents();

// Relógio usado pelo painel de corrida. O bUnit registra um substituto nos testes.
builder.Services.AddSingleton(TimeProvider.System);

// Provedores de estado de sessão e armazenamento seguro do circuito Blazor
builder.Services.AddScoped<Microsoft.AspNetCore.Components.Server.ProtectedBrowserStorage.ProtectedLocalStorage>();
builder.Services.AddScoped<IBrowserStorageService, ProtectedBrowserStorageService>();
builder.Services.AddScoped<ITenantStateProvider, TenantStateProvider>();
builder.Services.AddScoped<ITenantSessionStateProvider, TenantSessionStateProvider>();
builder.Services.AddScoped<IWorkspaceContextStateProvider, WorkspaceContextStateProvider>();
builder.Services.AddScoped<IWorkspaceCatalogNotifier, WorkspaceCatalogNotifier>();
builder.Services.AddScoped<IImpersonationStateProvider, ImpersonationStateProvider>();

// Registro dos clientes HTTP fortemente tipados consumindo exclusivamente a Web API
var apiBaseUrl = builder.Configuration["Api:BaseUrl"] ?? "https://localhost:7001";
var apiUri = new Uri(apiBaseUrl);

builder.Services.AddHttpClient<ITenantAuthClientService, TenantAuthClientService>(client => client.BaseAddress = apiUri)
    .ConfigureDevelopmentCertificateBypass(builder.Environment.IsDevelopment());
builder.Services.AddHttpClient<ITenantInvitationClientService, TenantInvitationClientService>(client => client.BaseAddress = apiUri)
    .ConfigureDevelopmentCertificateBypass(builder.Environment.IsDevelopment());
builder.Services.AddHttpClient<ITenantDirectoryService, TenantDirectoryService>(client => client.BaseAddress = apiUri)
    .ConfigureDevelopmentCertificateBypass(builder.Environment.IsDevelopment());
builder.Services.AddHttpClient<ITenantOnboardingClientService, TenantOnboardingClientService>(client => client.BaseAddress = apiUri)
    .ConfigureDevelopmentCertificateBypass(builder.Environment.IsDevelopment());
builder.Services.AddHttpClient<IPlanManagementService, PlanManagementService>(client => client.BaseAddress = apiUri)
    .ConfigureDevelopmentCertificateBypass(builder.Environment.IsDevelopment());
builder.Services.AddHttpClient<IApiHealthClientService, ApiHealthClientService>(client => client.BaseAddress = apiUri)
    .ConfigureDevelopmentCertificateBypass(builder.Environment.IsDevelopment());
builder.Services.AddHttpClient<IFeatureFlagClientService, FeatureFlagClientService>(client => client.BaseAddress = apiUri)
    .ConfigureDevelopmentCertificateBypass(builder.Environment.IsDevelopment());
builder.Services.AddHttpClient<IImpersonationClientService, ImpersonationClientService>(client => client.BaseAddress = apiUri)
    .ConfigureDevelopmentCertificateBypass(builder.Environment.IsDevelopment());
builder.Services.AddHttpClient<ITenantFtuxClientService, TenantFtuxClientService>(client => client.BaseAddress = apiUri)
    .ConfigureDevelopmentCertificateBypass(builder.Environment.IsDevelopment());
builder.Services.AddHttpClient<IWorkspaceClientService, WorkspaceClientService>(client => client.BaseAddress = apiUri)
    .ConfigureDevelopmentCertificateBypass(builder.Environment.IsDevelopment());
builder.Services.AddHttpClient<ITenantTeamClientService, TenantTeamClientService>(client => client.BaseAddress = apiUri)
    .ConfigureDevelopmentCertificateBypass(builder.Environment.IsDevelopment());
builder.Services.AddHttpClient<ISquadClientService, SquadClientService>(client => client.BaseAddress = apiUri)
    .ConfigureDevelopmentCertificateBypass(builder.Environment.IsDevelopment());
builder.Services.AddHttpClient<ITenantRbacClientService, TenantRbacClientService>(client => client.BaseAddress = apiUri)
    .ConfigureDevelopmentCertificateBypass(builder.Environment.IsDevelopment());
builder.Services.AddHttpClient<IBillingClientService, BillingClientService>(client => client.BaseAddress = apiUri)
    .ConfigureDevelopmentCertificateBypass(builder.Environment.IsDevelopment());
builder.Services.AddHttpClient<ITenantBrandingClientService, TenantBrandingClientService>(client => client.BaseAddress = apiUri)
    .ConfigureDevelopmentCertificateBypass(builder.Environment.IsDevelopment());
builder.Services.AddHttpClient<ITenantCnameClientService, TenantCnameClientService>(client => client.BaseAddress = apiUri)
    .ConfigureDevelopmentCertificateBypass(builder.Environment.IsDevelopment());
builder.Services.AddHttpClient<IOAuthIntegrationsClientService, OAuthIntegrationsClientService>(client => client.BaseAddress = apiUri)
    .RemoveAllLoggers()
    .ConfigureDevelopmentCertificateBypass(builder.Environment.IsDevelopment());
builder.Services.AddHttpClient<IMetaAdsClientService, MetaAdsClientService>(client => { client.BaseAddress = apiUri; client.Timeout = TimeSpan.FromMinutes(5); })
    .RemoveAllLoggers().ConfigureDevelopmentCertificateBypass(builder.Environment.IsDevelopment());
builder.Services.AddHttpClient<IAnalyticsDashboardClientService, AnalyticsDashboardClientService>(client => client.BaseAddress = apiUri)
    .ConfigureDevelopmentCertificateBypass(builder.Environment.IsDevelopment());
builder.Services.AddHttpClient<IBudgetPacingClientService, BudgetPacingClientService>(client => client.BaseAddress = apiUri)
    .ConfigureDevelopmentCertificateBypass(builder.Environment.IsDevelopment());
builder.Services.AddHttpClient<IBulkCampaignClientService, BulkCampaignClientService>(client => client.BaseAddress = apiUri)
    .ConfigureDevelopmentCertificateBypass(builder.Environment.IsDevelopment());
builder.Services.AddHttpClient<WebApp.Services.Creatives.ICreativeHubClientService, WebApp.Services.Creatives.CreativeHubClientService>(client => client.BaseAddress = apiUri)
    .ConfigureDevelopmentCertificateBypass(builder.Environment.IsDevelopment());
builder.Services.AddHttpClient<WebApp.Services.Copilot.ITrafficCopilotClientService, WebApp.Services.Copilot.TrafficCopilotClientService>(client => client.BaseAddress = apiUri)
    .ConfigureDevelopmentCertificateBypass(builder.Environment.IsDevelopment());
builder.Services.AddHttpClient<WebApp.Services.Reports.IReportClientService, WebApp.Services.Reports.ReportClientService>(client => client.BaseAddress = apiUri)
    .ConfigureDevelopmentCertificateBypass(builder.Environment.IsDevelopment());
builder.Services.AddHttpClient<WebApp.Services.Reports.IPublicReportClientService, WebApp.Services.Reports.PublicReportClientService>(client => client.BaseAddress = apiUri)
    .ConfigureDevelopmentCertificateBypass(builder.Environment.IsDevelopment());
builder.Services.AddHttpClient<WebApp.Services.Jobs.IUserInitiatedJobClient, WebApp.Services.Jobs.UserInitiatedJobClient>(client => client.BaseAddress = apiUri)
    .ConfigureDevelopmentCertificateBypass(builder.Environment.IsDevelopment());
builder.Services.AddHttpClient<WebApp.Services.Social.ISocialPublishingClient, WebApp.Services.Social.SocialPublishingClient>(client =>
{
    client.BaseAddress = apiUri;
    client.Timeout = TimeSpan.FromMinutes(3);
})
    .ConfigureDevelopmentCertificateBypass(builder.Environment.IsDevelopment());
builder.Services.AddHttpClient<WebApp.Services.Agents.IAgentsClient, WebApp.Services.Agents.AgentsClient>(client =>
{
    client.BaseAddress = apiUri;
})
    .ConfigureDevelopmentCertificateBypass(builder.Environment.IsDevelopment());
builder.Services.AddHttpClient<WebApp.Services.SiteIntelligence.ISiteReportsClient, WebApp.Services.SiteIntelligence.SiteReportsClient>(client =>
{
    client.BaseAddress = apiUri;
})
    .ConfigureDevelopmentCertificateBypass(builder.Environment.IsDevelopment());
builder.Services.AddHttpClient<WebApp.Services.Social.IPublicSocialApprovalClient, WebApp.Services.Social.PublicSocialApprovalClient>(client => client.BaseAddress = apiUri)
    .ConfigureDevelopmentCertificateBypass(builder.Environment.IsDevelopment());

builder.Services.AddMemoryCache();
builder.Services.AddSingleton<ISocialMediaPreviewCache, SocialMediaPreviewCache>();

var app = builder.Build();

// Configure the HTTP request pipeline.
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error", createScopeForErrors: true);
    app.UseHsts();
}
app.UseStatusCodePagesWithReExecute("/not-found", createScopeForStatusCodePages: true);
app.UseHttpsRedirection();

app.UseAntiforgery();

app.MapGet("/social/media-preview/{ticket}", (string ticket, ISocialMediaPreviewCache cache) =>
{
    if (!cache.TryGet(ticket, out var content, out var contentType) || content is null || contentType is null)
    {
        return Results.NotFound();
    }

    return Results.File(content, contentType);
});

app.MapStaticAssets();
app.MapRazorComponents<App>()
    .AddInteractiveServerRenderMode();

app.Run();
