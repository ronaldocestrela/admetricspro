# 0061 — PDF do relatório de site a partir de template HTML

## Status

Aceito em 2026-12-28.

## Contexto

A subfase 3.3 do [roadmap 01](../roadmaps/agentes-01-estrategia-seo-geo-roadmap.md) pede o PDF do relatório SEO. O agregado `SiteReport` já persiste achados, sumário, ações, velocidade e avisos no schema `siteintel` ([ADR 0057](0057-site-intelligence-seo-and-geo.md)). Os bytes de arquivo ficam fora do SQL ([ADR 0053](0053-minio-object-storage.md)). SiteIntelligence não pode referenciar `Analytics.*`.

O gerador white-label de Analytics usa QuestPDF e um modelo próprio. QuestPDF não converte HTML. Chromium headless foi rejeitado no [ADR 0037](0037-white-label-automated-reports-generator.md). Os números 0058–0060 ficam reservados aos roadmaps 01–03.

## Decisão

1. **Template HTML no módulo + conversão gerenciada.** `SiteReportHtmlTemplate` monta capa, velocidade (`NotMeasured` explícito), sumário ou aviso `Site.SummaryUnavailable`, ações e achados. Evidência e recomendação são escapadas. O HTML não inclui script, URL de storage nem o HTML do site auditado. A porta `ISiteReportPdfGenerator` vive na Application. O adaptador **PeachPDF** (HTML/CSS in-process, BSD-3-Clause) fica só em `SiteIntelligence.Infrastructure`.

2. **Porta de storage no kernel.** `IReportPdfStore`, `ReportPdfObjectKeyFormatter` e `ObjectStoreReportPdfStore` passam para BuildingBlocks. Analytics e SiteIntelligence consomem o mesmo contrato. O bucket continua `admetricspro-reports`. A chave é `{tenantId:N}/{workspaceId:N}/{reportId:N}.pdf`.

3. **SQL só com a chave.** `SiteReport.PdfObjectKey` é `nvarchar(512)` nullable. Sem coluna `varbinary`. O agregado é a fonte de recomposição; não há `RenderModelJson` neste módulo.

4. **Put antes da chave.** `GenerateSiteReportPdfCommand` renderiza, faz put e só então grava `PdfObjectKey`. Put falho devolve `Storage.WriteFailed` e deixa o JSON intacto. Commit SQL falho depois do put apaga o objeto. Descarte com chave apaga o PDF.

5. **Falha de PDF não invalida a proposta.** Depois de `BuildSeoReportCommand` bem-sucedido, `HostAgentRunExecutor` tenta o PDF e ignora a falha. A corrida `Seo` e a proposta `PendingApproval` seguem válidas. Replay do mesmo `RunId` tenta de novo se a chave ainda estiver nula.

6. **Download só pela API.** `GET /api/v1/site-reports/{id}/pdf?workspaceId=` exige JWT Tenant e `agents.read`. Sem chave, a consulta tenta gerar uma vez. O browser não recebe endpoint do MinIO nem URL pré-assinada. `SiteReportDto.PdfAvailable` informa a tela da subfase 3.4.

## Consequências

### Positivas

- O PDF reusa o bucket e a chave já usados pelos relatórios white-label, sem acoplar SiteIntelligence a Analytics.
- A proposta SEO permanece consultável em JSON quando o storage falha.
- PeachPDF evita Chromium e mantém a suíte unitária sem rede.

### Negativas / mitigações

- PeachPDF cobre um subconjunto de CSS. O template usa HTML simples e estilo inline mínimo.
  - *Mitigação:* o conteúdo do PDF é o agregado já persistido, não o layout do site auditado.
- Um PDF GEO reutiliza o mesmo pipeline a partir da subfase 4.2 e omite a seção Velocidade; esta decisão não entrega a tela Blazor.
  - *Mitigação:* `pdfAvailable` e o `GET` autenticado já existem para a 3.4.
