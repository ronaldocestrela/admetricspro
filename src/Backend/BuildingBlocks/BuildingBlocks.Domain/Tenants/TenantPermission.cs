namespace BuildingBlocks.Domain.Tenants;

/// <summary>
/// Catálogo canônico de permissões operacionais e de governança para inquilinos no AdMetricsPro.
/// Define os privilégios granulares avaliados pelo sistema de controle de acesso baseado em funções (RBAC).
/// </summary>
public enum TenantPermission
{
    /// <summary>
    /// Gerenciamento de assinaturas, planos e faturamento exclusivo da agência (restrito a Owner).
    /// </summary>
    ManageBilling = 1,

    /// <summary>
    /// Gerenciamento de configurações globais do inquilino e integrações da agência.
    /// </summary>
    ManageSettings = 2,

    /// <summary>
    /// Consulta à trilha de auditoria operacional imutável do inquilino.
    /// </summary>
    ViewAuditLogs = 3,

    /// <summary>
    /// Gestão e convite de membros e operadores da agência.
    /// </summary>
    ManageTeamMembers = 4,

    /// <summary>
    /// Criação, alteração e alocação de squads internos de trabalho.
    /// </summary>
    ManageSquads = 5,

    /// <summary>
    /// Gestão de clientes gerenciados (Workspaces).
    /// </summary>
    ManageWorkspaces = 6,

    /// <summary>
    /// Visualização de campanhas, conjuntos e anúncios publicitários.
    /// </summary>
    ViewCampaigns = 7,

    /// <summary>
    /// Criação, edição e ajuste de orçamentos de campanhas publicitárias.
    /// </summary>
    EditCampaigns = 8,

    /// <summary>
    /// Configuração e ativação de regras de automação e travas de segurança.
    /// </summary>
    ManageAutomations = 9,

    /// <summary>
    /// Visualização de margens financeiras, markups e fees de agência (estritamente vedado a clientes finais/guests).
    /// </summary>
    ViewFinancialMargins = 10,

    /// <summary>
    /// Exportação de relatórios analíticos de performance.
    /// </summary>
    ExportReports = 11,

    /// <summary>
    /// Leitura do módulo de publicação orgânica e calendário social (alias de produto: social.read).
    /// </summary>
    SocialRead = 12,

    /// <summary>
    /// Conectar, reconectar e gerenciar credenciais OAuth orgânicas (alias: social.connections.manage).
    /// </summary>
    SocialConnectionsManage = 13,

    /// <summary>
    /// Registrar e gerenciar mídia orgânica (upload de binário e metadados) (alias: social.media.manage).
    /// </summary>
    SocialMediaManage = 14,

    /// <summary>
    /// Gravar DNA de marca e gerar cronograma/cópia com o copiloto social (alias: social.copilot.generate).
    /// </summary>
    SocialCopilotGenerate = 15,

    /// <summary>
    /// Leitura do módulo Agents: dossiê, execuções e aprovações (alias de produto: agents.read).
    /// </summary>
    AgentsRead = 16,

    /// <summary>
    /// Gravação do dossiê do cliente no módulo Agents (alias de produto: agents.dossier.write).
    /// </summary>
    AgentsDossierWrite = 17,

    /// <summary>
    /// Enfileirar uma execução de agente (alias de produto: agents.runs.write).
    /// </summary>
    AgentsRunsWrite = 18,

    /// <summary>
    /// Aprovar ou recusar uma proposta de agente (alias de produto: agents.proposal.decide).
    /// </summary>
    AgentsProposalDecide = 19,

    /// <summary>
    /// Decidir um pacote de ideias quando o contrato do workspace dispensa o portal (alias: social.approval.decide).
    /// </summary>
    SocialApprovalDecide = 20,

    /// <summary>
    /// Gravar a política de autonomia de mídia paga do workspace (alias: agents.paid.policy.write).
    /// </summary>
    AgentsPaidPolicyWrite = 21
}
