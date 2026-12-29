# 0062 — Snapshot do crawl de site no bucket de relatórios

## Status

Aceito em 2026-12-28.

## Contexto

A subfase 4.2 do [roadmap 01](../roadmaps/agentes-01-estrategia-seo-geo-roadmap.md) pede que o relatório GEO reutilize o crawl SEO do mesmo dia, sem um segundo download se o snapshot tiver menos de 24 horas. Até a 4.1 o `SiteCrawlSnapshot` vivia só em memória ([ADR 0057](0057-site-intelligence-seo-and-geo.md)). O HTML das páginas, `robots.txt`, `sitemap.xml` e `llms.txt` não cabem no SQL: bytes de arquivo ficam fora do banco ([ADR 0053](0053-minio-object-storage.md)). O PDF do relatório já usa o bucket `admetricspro-reports` ([ADR 0061](0061-site-report-html-pdf.md)). O número 0058 permanece reservado ao estrategista.

SiteIntelligence não pode referenciar `AWSSDK`. O browser não recebe endpoint do MinIO.

## Decisão

1. **Metadado no SQL, JSON no objeto.** A tabela `siteintel.SiteCrawlSnapshots` guarda `WorkspaceId`, `SeedUrl`, `CapturedAtUtc`, `PagesCrawled`, `ObjectKey`, `SourceKind` e `SourceRunId`. O JSON do snapshot (páginas, robots, sitemap, llms.txt e achados de coleta) vai para o bucket `admetricspro-reports`. Sem coluna `varbinary` e sem HTML no SQL.

2. **Chave com tenant.** `{tenantId:N}/{workspaceId:N}/crawl/{snapshotId:N}.json`. A chave passa por `ObjectKey.Create` antes do IO. Sem bucket por tenant.

3. **Porta do módulo.** `ISiteCrawlSnapshotStore` vive em `SiteIntelligence.Application`. `ObjectStoreSiteCrawlSnapshotStore` vive na Infrastructure e chama `IObjectStore`. Put do JSON ocorre antes da linha SQL. Falha de put devolve `Storage.WriteFailed` e não grava metadado. Commit SQL falho depois do put apaga o objeto.

4. **Falha de snapshot não falha a corrida SEO.** `BuildSeoReportCommand` tenta persistir o snapshot depois do crawl. Se o put falhar, o relatório SEO segue. O GEO posterior crawleia de novo.

5. **Reuso de 24 horas.** GEO lê o último snapshot do workspace. Reutiliza se `CapturedAtUtc` tiver menos de 24 horas (`TimeProvider`) e `SeedUrl` for a semente atual. Snapshot ausente, expirado, URL diferente, objeto sumido ou JSON inválido dispara `ISiteCrawler`. GEO que crawleia também persiste o snapshot. Reuso liquida `SiteCrawls: 0`.

## Consequências

### Positivas

- O GEO do mesmo dia não baixa o site de novo quando o SEO já crawleou.
- O HTML do cliente permanece fora do SQL, no mesmo bucket dos PDFs de relatório.
- A Application continua sem SDK S3; o isolamento por tenant segue na chave.

### Negativas / mitigações

- Um snapshot órfão pode ficar no bucket se o SQL falhar depois do put e o delete de compensação também falhar.
  - *Mitigação:* o store tenta apagar o objeto quando o commit falha; o GEO seguinte crawleia de novo se o metadado não existir.
- Falha de persistência do snapshot no SEO deixa o GEO crawlear outra vez.
  - *Mitigação:* o relatório SEO não depende do snapshot; o custo extra é um crawl, não uma corrida falha.
