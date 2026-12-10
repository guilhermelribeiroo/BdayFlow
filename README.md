# BdayFlow

Sistema completo de cadastro de usuÃ¡rios e endereÃ§os com envio automÃ¡tico e idempotente de felicitaÃ§Ãµes de aniversÃ¡rio (.NET 10, Angular 22 + PrimeNG 22, PostgreSQL, RabbitMQ e Mailpit).

## Executar localmente

PrÃ©-requisito: Docker Desktop com Docker Compose.

Na raiz do projeto:

```powershell
Copy-Item .env.example .env
docker compose up --build -d
docker compose ps
```

O arquivo `.env` Ã© opcional; os valores de desenvolvimento jÃ¡ tÃªm padrÃµes no `docker-compose.yml`. Na subida, a API aplica as migrations automaticamente e popula dados de exemplo (incluindo uma usuÃ¡ria aniversariante na data atual). Com `AGENDADOR_EXECUTAR_NA_INICIALIZACAO=true` (padrÃ£o), o Worker dispara a rotina do dia ao iniciar, permitindo visualizar o primeiro e-mail no Mailpit logo apÃ³s subir os containers.

Para acompanhar a execuÃ§Ã£o do Worker:

```powershell
docker compose logs -f worker
```

Os healthchecks de `api` (`/health` validando o PostgreSQL) e `worker` (`/health` validando que os consumidores RabbitMQ declararam as filas e estÃ£o ativos) aparecem em `docker compose ps`.

Para parar os serviÃ§os sem apagar os dados dos volumes:

```powershell
docker compose down
```

Para recriar o banco e o broker do zero:

```powershell
docker compose down -v
```

## Acessos

- **Frontend:** http://localhost:4200
- **API e Swagger:** http://localhost:8080/swagger
- **Caixa de e-mail de desenvolvimento (Mailpit):** http://localhost:8025
- **RabbitMQ Management:** http://localhost:15672
- **Grafana (métricas e traces):** http://localhost:3000 (usuário/senha padrão `admin`/`admin`)
- **Prometheus:** http://localhost:9090
- **Tempo (API de traces):** http://localhost:3200

O Mailpit apenas captura e-mails para desenvolvimento; nÃ£o os envia para destinatÃ¡rios externos.

## Disparar a rotina e conferir o e-mail

Por padrÃ£o, o Worker executa a rotina ao iniciar e diariamente Ã s `08:00` no fuso `America/Sao_Paulo`. Esses valores e o limite de tentativas podem ser alterados no `.env` (consulte [.env.example](./.env.example)).

Para solicitar uma execuÃ§Ã£o manual sob demanda:

- **Pelo Frontend:** acesse **NotificaÃ§Ãµes** em http://localhost:4200 e clique no botÃ£o de executar a rotina.
- **Pela API:**

```powershell
Invoke-RestMethod -Method Post `
  -Uri http://localhost:8080/api/v1/rotinas/aniversariantes/execucoes `
  -ContentType 'application/json' `
  -Body '{"data":"2026-12-10"}'
```

Sem `data` no corpo da requisiÃ§Ã£o, a API usa a data local atual (`America/Sao_Paulo`). ApÃ³s a execuÃ§Ã£o (`202 Accepted`), o e-mail pode ser visualizado em **http://localhost:8025** (Mailpit) e o registro de envio consultado na tela de notificaÃ§Ãµes ou em `GET http://localhost:8080/api/v1/notificacoes`.

## HistÃ³rico de notificaÃ§Ãµes

Consulte `GET http://localhost:8080/api/v1/notificacoes`. Exemplo com paginaÃ§Ã£o e filtros:

```text
http://localhost:8080/api/v1/notificacoes?pagina=1&tamanhoPagina=10&data=2026-12-10&status=Enviado
```

O histÃ³rico inclui status (`Pendente`, `Enviado` ou `Falha`), quantidade de tentativas, data de envio e mensagem de erro, quando houver.

## Dead-letter e retries

No RabbitMQ Management (`http://localhost:15672`, usuÃ¡rio `bdayflowuser` e senha `bdayflowdev` por padrÃ£o), abra **Queues and Streams** e consulte:

- `bdayflow.rotinas.aniversariantes.dead`: mensagens invÃ¡lidas ou nÃ£o processÃ¡veis da rotina.
- `bdayflow.emails.aniversariantes.dead`: e-mails que esgotaram as tentativas ou mensagens invÃ¡lidas.
- `bdayflow.emails.aniversariantes.retry.1`, `.retry.2`, etc.: mensagens aguardando nova tentativa com atraso exponencial (`5s`, `10s`, `20s`, ...).

Se o RabbitMQ jÃ¡ foi iniciado com outras credenciais, o volume `rabbitdata` preserva o usuÃ¡rio anterior; atualize o usuÃ¡rio no broker ou recrie o volume (`docker compose down -v`).

> Para um roteiro passo a passo de como validar a outbox e a entrega garantida ao RabbitMQ, consulte [docs/como-testar-outbox.md](./docs/como-testar-outbox.md).

## Observabilidade (OpenTelemetry, Prometheus, Grafana e Tempo)

A stack de observabilidade sobe junto com o `docker compose up`. O fluxo é:

```text
API / Worker --OTLP--> OpenTelemetry Collector --+--> Tempo      (traces)
                                                 +--> Prometheus (métricas) --> Grafana
```

- **OpenTelemetry Collector** (`otel-collector`, portas `4317`/`4318` OTLP e `8889` métricas Prometheus): recebe OTLP da API e do Worker e faz o fan-out para Tempo e Prometheus. A configuração está em [`observability/otel-collector/config.yaml`](./observability/otel-collector/config.yaml).
- **Tempo** (`tempo`, porta `3200`): armazena os traces (`bdayflow-api` e `bdayflow-worker`).
- **Prometheus** (`prometheus`, porta `9090`): raspa as métricas do Collector (`observability/prometheus/prometheus.yml`), incluindo os contadores `bdayflow.outbox.publicadas/falhas` e `bdayflow.emails.processados/falhas` (exportados como `bdayflow_*_total`).
- **Grafana** (`grafana`, porta `3000`): já provisionado com os datasources Prometheus e Tempo (com correlação traces → métricas e service map) e o dashboard **BdayFlow — Visão geral**.

O endpoint OTLP é definido pela variável `OTEL_EXPORTER_OTLP_ENDPOINT` (padrão `http://otel-collector:4317`). Para rodar a API/Worker fora do compose apontando para o Collector local, use `OpenTelemetry:OtlpEndpoint=http://localhost:4317`. Sem endpoint configurado, a instrumentação continua ativa, mas sem exportar.

Para conferir que está funcionando:

```powershell
docker compose logs -f otel-collector
# métricas cruas no formato Prometheus:
Invoke-WebRequest http://localhost:8889/metrics -UseBasicParsing | Select-Object -ExpandProperty Content
```

No Grafana, use **Explore** com o datasource **Tempo** e a query TraceQL `{}` para listar os traces recentes; as métricas aparecem no datasource **Prometheus** e no dashboard provisionado.

## Testes

### Backend

Execute toda a suÃ­te na raiz:

```powershell
dotnet test .\backend\backend.slnx
```

Para rodar apenas os testes unitÃ¡rios (sem precisar do Docker):

```powershell
dotnet test .\backend\backend.slnx --filter "FullyQualifiedName!~IntegrationTests&FullyQualifiedName!~WorkerConsumerTests"
```

> **PrÃ©-requisito para integraÃ§Ã£o e worker:** os projetos `BdayFlow.IntegrationTests` e `BdayFlow.Worker.Tests` (`WorkerConsumerTests`, `OutboxTests` e os testes da garantia de envio/Mailpit) utilizam **Testcontainers** e exigem o **Docker em execuÃ§Ã£o** para subir containers temporÃ¡rios de PostgreSQL, RabbitMQ e Mailpit.

### Frontend

Na pasta `frontend`:

```powershell
cd frontend
npm ci
npm test
```

Para validar o build de produÃ§Ã£o do Angular:

```powershell
npx ng build --configuration production
```

## Principais decisÃµes tÃ©cnicas e alternativas descartadas

- **SeparaÃ§Ã£o entre fila de execuÃ§Ã£o e fila de e-mails com padrÃ£o Outbox:** o agendador, o endpoint `POST /api/v1/rotinas/aniversariantes/execucoes` e o processador da rotina nÃ£o publicam direto no RabbitMQ. Eles persistem mensagens (`SolicitarExecucaoAniversariantes` e `EnviarEmailAniversariante`) na tabela `mensagens_outbox` do PostgreSQL pelo `OutboxPublisher` (na seleÃ§Ã£o diÃ¡ria, o lote de e-mails Ã© gravado de uma vez). O `RelayOutboxBackgroundService` no Worker lÃª pendÃªncias em lotes com `FOR UPDATE SKIP LOCKED`, publica no RabbitMQ com confirmaÃ§Ã£o do broker (`publisher confirms`) e sÃ³ entÃ£o marca `processado_em` â€” garantindo entrega *at-least-once* ao broker mesmo com queda de processo ou indisponibilidade temporÃ¡ria do RabbitMQ.
  - *Alternativa descartada:* publicar diretamente no RabbitMQ dentro da requisiÃ§Ã£o HTTP ou durante o loop de seleÃ§Ã£o de aniversariantes (risco de perda ou publicaÃ§Ã£o parcial em quedas), ou processar o envio de forma sÃ­ncrona na API.
- **Garantia efetiva no envio SMTP (sem provedor com idempotency key):** cada e-mail sai com `Message-ID` determinÃ­stico (`aniversario-{usuarioId}-{ano}`), alinhado Ã  unicidade `(usuario_id, ano)`. A tentativa Ã© persistida como `Pendente` antes do SMTP; ao reprocessar uma tentativa em aberto (queda antes da confirmaÃ§Ã£o no banco) ou diante de falha/timeout ambÃ­guo, o Worker consulta a API do Mailpit (`Mailpit:BaseUrl`, busca por `Message-ID`) e, se a mensagem jÃ¡ foi aceita, confirma `Enviado` sem reenviar. Isso fecha a janela de duplicata no ambiente com Mailpit.
  - *Limite residual:* SMTP nÃ£o tem deduplicaÃ§Ã£o nativa; se o Mailpit estiver inacessÃ­vel para confirmaÃ§Ã£o, o fluxo degrada para *at-least-once* (reenvio possÃ­vel) para evitar perda.
- **Retry com intervalo crescente via filas com TTL e Dead-Letter:** falhas temporÃ¡rias sÃ£o republicadas em filas de espera (`retry.1`, `retry.2`, ...) com `x-message-ttl` exponencial (`5s * 2^(tentativa-1)`) e `dead-letter-routing-key` apontando de volta para a fila principal; ao esgotar `Notificacoes:MaxTentativas` (ou em payload invÃ¡lido), a mensagem vai para a fila `.dead` e a notificaÃ§Ã£o Ã© marcada como `Falha`.
  - *Alternativa descartada:* `Thread.Sleep`/`Task.Delay` no consumidor (bloquearia canais/threads em falhas prolongadas) ou plugin `rabbitmq_delayed_message_exchange` (exigiria imagem customizada do RabbitMQ).
- **IdempotÃªncia garantida no banco:** alÃ©m da verificaÃ§Ã£o prÃ©via no consumidor, a tabela `notificacoes_aniversario` possui Ã­ndice Ãºnico composto `(usuario_id, ano)` (`ux_notificacoes_usuario_ano`), impedindo envios duplicados no mesmo ano mesmo sob concorrÃªncia ou reentrega de mensagem.
  - *Alternativa descartada:* controle apenas em memÃ³ria ou cache distribuÃ­do volÃ¡til.
- **SeleÃ§Ã£o de aniversariantes no banco e regra de 29/02:** o filtro por mÃªs e dia (incluindo nascidos em `29/02` no dia `28/02` em anos nÃ£o bissextos) Ã© executado diretamente via consulta SQL parametrizada no PostgreSQL, retornando apenas os IDs.
  - *Alternativa descartada:* carregar todos os usuÃ¡rios em memÃ³ria para filtrar na aplicaÃ§Ã£o.
- **ExecuÃ§Ã£o na inicializaÃ§Ã£o (`AGENDADOR_EXECUTAR_NA_INICIALIZACAO=true`):** combinada ao seed de um aniversariante para a data corrente, permite demonstrar o fluxo completo imediatamente no `docker compose up` sem perda de seguranÃ§a, pois a rotina Ã© idempotente.
- **Troca transacional de endereÃ§o principal:** a `UnidadeDeTrabalho` detecta quando um endereÃ§o passa a `principal = true` em usuÃ¡rio existente e rebaixa o principal anterior via `ExecuteUpdateAsync` dentro da transaÃ§Ã£o antes do `SaveChangesAsync`, evitando violaÃ§Ã£o transitÃ³ria do Ã­ndice parcial `ux_enderecos_usuario_principal` independente da ordem dos `UPDATE`s gerados pelo EF Core.
- **RemoÃ§Ã£o em cascata do histÃ³rico ao excluir usuÃ¡rio (`OnDelete(Cascade)`):** optou-se por remover endereÃ§os e notificaÃ§Ãµes vinculados ao excluir um usuÃ¡rio (sem manter registros Ã³rfÃ£os nem PII em histÃ³rico sem dono). Em cenÃ¡rios com exigÃªncia de auditoria legal apÃ³s exclusÃ£o, a evoluÃ§Ã£o seria anonimizaÃ§Ã£o ou soft-delete.
- **`Location` de `POST /api/v1/usuarios/{id}/enderecos`:** aponta para `GET /api/v1/usuarios/{id}`, pois o usuÃ¡rio Ã© a raiz de agregaÃ§Ã£o e nÃ£o hÃ¡ endpoint isolado `GET /enderecos/{enderecoId}`.
- **`System.Net.Mail.SmtpClient` e limite de 10 dÃ­gitos em `numero`:** o `SmtpClient` foi mantido pela simplicidade de integraÃ§Ã£o sem dependÃªncias adicionais contra o Mailpit (alternativa mais moderna para produÃ§Ã£o: `MailKit`); o campo `numero` do endereÃ§o limita a 10 dÃ­gitos numÃ©ricos na modelagem do banco para compatibilidade predial padrÃ£o.

## O que ficou pendente / melhorias futuras
- **Observabilidade e correlação distribuída (implementada):** cada execução carrega um `CorrelationId`/`traceId` (requisição HTTP/`Activity` ou gerado pelo agendador), persistido na `mensagens_outbox` e propagado ao RabbitMQ (`CorrelationId` + header `x-correlation-id`). Consumidores extraem o id, abrem escopo de log estruturado (`CorrelationId`, fila, `UsuarioId`/`Ano`, tentativa/resultado) e criam `Activity` para rastreio. A instrumentação OpenTelemetry (ASP.NET Core/HTTP/runtime) expõe os contadores `bdayflow.outbox.publicadas/falhas` e `bdayflow.emails.processados/falhas` e exporta via OTLP (`OpenTelemetry:OtlpEndpoint`/`OTEL_EXPORTER_OTLP_ENDPOINT`) para o Collector local, que alimenta Prometheus/Grafana (métricas) e Tempo (traces). Ver [Observabilidade](#observabilidade-opentelemetry-prometheus-grafana-e-tempo).
- **AutenticaÃ§Ã£o e autorizaÃ§Ã£o:** proteÃ§Ã£o dos endpoints administrativos da API com JWT/OAuth2.
- **Cache de CEP no backend:** expor endpoint proxy/cache na API para consultas de CEP em vez de o frontend chamar diretamente o ViaCEP.
- **Pipeline de CI e testes E2E:** workflow (ex.: GitHub Actions) executando build, testes unitÃ¡rios/integraÃ§Ã£o/frontend e suÃ­te E2E (Playwright ou Cypress).
- **Escala para milhÃµes de usuÃ¡rios e mÃºltiplos canais:** paginaÃ§Ã£o por cursor (*keyset pagination*) e particionamento/fan-out por lotes na seleÃ§Ã£o diÃ¡ria, alÃ©m de abstraÃ§Ã£o de canal (`IEmail` -> `INotificadorCanal` para suportar e-mail e SMS mantendo histÃ³rico por canal).
