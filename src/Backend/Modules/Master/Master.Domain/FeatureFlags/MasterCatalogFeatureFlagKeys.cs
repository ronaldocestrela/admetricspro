namespace Master.Domain.FeatureFlags;

/// <summary>
/// Chaves canônicas de feature flags e kill switches semeadas no catálogo MasterDb.
/// </summary>
public static class MasterCatalogFeatureFlagKeys
{
    /// <summary>
    /// Kill switch global de automações cross-network.
    /// </summary>
    public const string AutomationGlobal = "killswitch.automation.global";

    /// <summary>
    /// Kill switch de automação Meta Ads.
    /// </summary>
    public const string AutomationMeta = "killswitch.automation.meta";

    /// <summary>
    /// Kill switch de automação Google Ads.
    /// </summary>
    public const string AutomationGoogle = "killswitch.automation.google";

    /// <summary>
    /// Kill switch de automação TikTok Ads.
    /// </summary>
    public const string AutomationTikTok = "killswitch.automation.tiktok";

    /// <summary>
    /// Kill switch de automação Bing Ads.
    /// </summary>
    public const string AutomationBing = "killswitch.automation.bing";

    /// <summary>
    /// Kill switch global de sincronização em background.
    /// </summary>
    public const string DataSyncGlobal = "killswitch.data-sync.global";

    /// <summary>
    /// Kill switch operacional do worker de disparo de publicação orgânica.
    /// </summary>
    public const string SocialPublishingDispatch = "killswitch.social-publishing.dispatch";

    /// <summary>
    /// Kill switch do dispatcher de outbox para RabbitMQ.
    /// </summary>
    public const string MessagingDispatch = "killswitch.messaging.dispatch";

    /// <summary>
    /// Feature flag do motor MER v2.
    /// </summary>
    public const string AnalyticsMerV2 = "feature.analytics.mer-v2";

    /// <summary>
    /// Feature flag do agente especialista de planejamento editorial orgânico.
    /// </summary>
    public const string SocialPlanningAgent = "social.planning.agent";

    /// <summary>
    /// Feature flag mestra do estúdio de agentes. Nasce desligada.
    /// </summary>
    public const string AgentsStudio = "agents.studio";

    /// <summary>
    /// Feature flag do analista de SEO. Nasce desligada.
    /// </summary>
    public const string AgentsSeo = "agents.seo";

    /// <summary>
    /// Feature flag do analista de GEO. Nasce desligada.
    /// </summary>
    public const string AgentsGeo = "agents.geo";

    /// <summary>
    /// Feature flag do estrategista digital. Nasce desligada.
    /// </summary>
    public const string AgentsStrategist = "agents.strategist";

    /// <summary>
    /// Feature flag da ideação social. Nasce desligada.
    /// </summary>
    public const string AgentsSocialIdeation = "agents.social.ideation";

    /// <summary>
    /// Feature flag da geração de imagem. Nasce desligada.
    /// </summary>
    public const string AgentsSocialImage = "agents.social.image";

    /// <summary>
    /// Feature flag da geração de vídeo. Nasce desligada.
    /// </summary>
    public const string AgentsSocialVideo = "agents.social.video";

    /// <summary>
    /// Feature flag do especialista Meta Ads. Nasce desligada.
    /// </summary>
    public const string AgentsPaidMeta = "agents.paid.meta";

    /// <summary>
    /// Feature flag do especialista Google Ads. Nasce desligada.
    /// </summary>
    public const string AgentsPaidGoogle = "agents.paid.google";

    /// <summary>
    /// Feature flag do especialista TikTok Ads. Nasce desligada.
    /// </summary>
    public const string AgentsPaidTikTok = "agents.paid.tiktok";

    /// <summary>
    /// Feature flag do especialista Microsoft Advertising. Nasce desligada.
    /// </summary>
    public const string AgentsPaidBing = "agents.paid.bing";

    /// <summary>
    /// Feature flag de auto-apply de mídia paga. Nasce desligada e não bloqueia o enqueue.
    /// </summary>
    public const string AgentsPaidAutoApply = "agents.paid.auto-apply";

    /// <summary>
    /// Kill switch do dispatch das corridas de agentes.
    /// </summary>
    public const string AgentsDispatch = "killswitch.agents.dispatch";

    /// <summary>
    /// Kill switch de escrita em mídia paga pelos agentes.
    /// </summary>
    public const string AgentsPaidMutations = "killswitch.agents.paid-mutations";

    /// <summary>
    /// Todas as chaves semeadas pelo catálogo (migrações e testes de conformidade).
    /// </summary>
    public static readonly IReadOnlyList<string> AllSeededKeys =
    [
        AutomationGlobal,
        AutomationMeta,
        AutomationGoogle,
        AutomationTikTok,
        AutomationBing,
        DataSyncGlobal,
        SocialPublishingDispatch,
        MessagingDispatch,
        AnalyticsMerV2,
        SocialPlanningAgent,
        AgentsStudio,
        AgentsSeo,
        AgentsGeo,
        AgentsStrategist,
        AgentsSocialIdeation,
        AgentsSocialImage,
        AgentsSocialVideo,
        AgentsPaidMeta,
        AgentsPaidGoogle,
        AgentsPaidTikTok,
        AgentsPaidBing,
        AgentsPaidAutoApply,
        AgentsDispatch,
        AgentsPaidMutations,
    ];
}
