# BdayFlow

Sistema completo de cadastro de usuários e endereços com envio automático e idempotente de felicitações de aniversário (.NET 10, Angular 22 + PrimeNG 22, PostgreSQL, RabbitMQ e Mailpit).

## Executar localmente

Pré-requisito: Docker Desktop com Docker Compose.

Na raiz do projeto:

```powershell
Copy-Item .env.example .env
docker compose up --build -d
docker compose ps
```

O arquivo `.env` é opcional e só sobrescreve padrões: os de comportamento da aplicação vivem no código e os de infraestrutura/credenciais de desenvolvimento, no `docker-compose.yml` (o `.env.example` lista os overrides possíveis, todos comentados). No compose, a API aplica as migrations automaticamente e popula dados de exemplo (`Database__Inicializar=true` e `Database__SeedDemo=true`), incluindo uma usuária aniversariante na data atual. Fora do compose, ambos ficam desligados por padrão no código: ligue `Database:Inicializar` para migrar e `Database:SeedDemo` apenas quando quiser os dados fictícios. Com `AGENDADOR_EXECUTAR_NA_INICIALIZACAO=true` (padrão), o Worker dispara a rotina do dia ao iniciar, permitindo visualizar o primeiro e-mail no Mailpit logo após subir os containers.

Para acompanhar a execução do Worker:

```powershell
docker compose logs -f worker
```

Os healthchecks de `api` (`/health` validando o PostgreSQL) e `worker` (`/health` validando que os consumidores RabbitMQ declararam as filas e estão ativos) aparecem em `docker compose ps`.

Para parar os serviços sem apagar os dados dos volumes:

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

O Mailpit apenas captura e-mails para desenvolvimento; não os envia para destinatários externos.

## Disparar a rotina e conferir o e-mail

Por padrão, o Worker executa a rotina ao iniciar e diariamente às `08:00` no fuso `America/Sao_Paulo`. Esses valores e o limite de tentativas podem ser alterados no `.env` (consulte [.env.example](./.env.example)).

Para solicitar uma execução manual sob demanda:

- **Pelo Frontend:** acesse **Notificações** em http://localhost:4200 e clique no botão de executar a rotina.
- **Pela API:**

```powershell
Invoke-RestMethod -Method Post `
  -Uri http://localhost:8080/api/v1/rotinas/aniversariantes/execucoes `
  -ContentType 'application/json' `
  -Body '{"data":"2026-12-10"}'
```

Sem `data` no corpo da requisição, a API usa a data local atual (`America/Sao_Paulo`). Após a execução (`202 Accepted`), o e-mail pode ser visualizado em **http://localhost:8025** (Mailpit) e o registro de envio consultado na tela de notificações ou em `GET http://localhost:8080/api/v1/notificacoes`.

## Histórico de notificações

Consulte `GET http://localhost:8080/api/v1/notificacoes`. Exemplo com paginação e filtros:

```text
http://localhost:8080/api/v1/notificacoes?pagina=1&tamanhoPagina=10&data=2026-12-10&status=Enviado
```

O histórico inclui status (`Pendente`, `Enviado` ou `Falha`), quantidade de tentativas, data de envio e mensagem de erro, quando houver.

## Dead-letter e retries

No RabbitMQ Management (`http://localhost:15672`, usuário `bdayflowuser` e senha `bdayflowdev` por padrão), abra **Queues and Streams** e consulte:

- `bdayflow.rotinas.aniversariantes.dead`: mensagens inválidas ou não processáveis da rotina.
- `bdayflow.emails.aniversariantes.dead`: e-mails que esgotaram as tentativas ou mensagens inválidas.
- `bdayflow.emails.aniversariantes.retry.1`, `.retry.2`, etc.: mensagens aguardando nova tentativa com atraso exponencial (`5s`, `10s`, `20s`, ...).

Se o RabbitMQ já foi iniciado com outras credenciais, o volume `rabbitdata` preserva o usuário anterior; atualize o usuário no broker ou recrie o volume (`docker compose down -v`).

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

Execute toda a suíte na raiz:

```powershell
dotnet test .\backend\backend.slnx
```

Para rodar apenas os testes unitários (sem precisar do Docker):

```powershell
dotnet test .\backend\backend.slnx --filter "FullyQualifiedName!~IntegrationTests&FullyQualifiedName!~WorkerConsumerTests"
```

> **Pré-requisito para integração e worker:** os projetos `BdayFlow.IntegrationTests` e `BdayFlow.Worker.Tests` (`WorkerConsumerTests`, `OutboxTests` e os testes da garantia de envio/Mailpit) utilizam **Testcontainers** e exigem o **Docker em execução** para subir containers temporários de PostgreSQL, RabbitMQ e Mailpit.

### Frontend

Na pasta `frontend`:

```powershell
cd frontend
npm ci
npm test
```

Para validar o build de produção do Angular:

```powershell
npx ng build --configuration production
```

## Principais decisões técnicas e alternativas descartadas

- **Separação entre fila de execução e fila de e-mails com padrão Outbox:** o agendador, o endpoint `POST /api/v1/rotinas/aniversariantes/execucoes` e o processador da rotina não publicam direto no RabbitMQ. Eles persistem mensagens (`SolicitarExecucaoAniversariantes` e `EnviarEmailAniversariante`) na tabela `mensagens_outbox` do PostgreSQL pelo `OutboxPublisher` (na seleção diária, o lote de e-mails é gravado de uma vez). O `RelayOutboxBackgroundService` no Worker lê pendências em lotes com `FOR UPDATE SKIP LOCKED`, publica no RabbitMQ com confirmação do broker (`publisher confirms`) e só então marca `processado_em` — garantindo entrega *at-least-once* ao broker mesmo com queda de processo ou indisponibilidade temporária do RabbitMQ.
  - *Alternativa descartada:* publicar diretamente no RabbitMQ dentro da requisição HTTP ou durante o loop de seleção de aniversariantes (risco de perda ou publicação parcial em quedas), ou processar o envio de forma síncrona na API.
- **Garantia efetiva no envio SMTP (sem provedor com idempotency key):** cada e-mail sai com `Message-ID` determinístico (`aniversario-{usuarioId}-{ano}@{dominio}`), em que o domínio vem do remetente configurado (`Smtp:Remetente`), alinhado à unicidade `(usuario_id, ano)`. A tentativa é persistida como `Pendente` antes do SMTP; ao reprocessar uma tentativa em aberto (queda antes da confirmação no banco) ou diante de falha/timeout ambíguo, o Worker consulta a API do Mailpit (`Mailpit:BaseUrl`, busca por `Message-ID`) e, se a mensagem já foi aceita, confirma `Enviado` sem reenviar. Isso fecha a janela de duplicata no ambiente com Mailpit. Para provedores reais, `Smtp:EnableSsl`, `Smtp:Username` e `Smtp:Password` (secreto) são configuráveis; sem eles, o comportamento local do Mailpit é mantido.
  - *Limite residual:* SMTP não tem deduplicação nativa; se o Mailpit estiver inacessível (ou `Mailpit:BaseUrl` não configurada), o fluxo degrada para *at-least-once* (reenvio possível) para evitar perda. A ausência da confirmação é registrada com `Warning` explícito no Worker.
- **Retry com intervalo crescente via filas com TTL e Dead-Letter:** falhas temporárias são republicadas em filas de espera (`retry.1`, `retry.2`, ...) com `x-message-ttl` exponencial (`5s * 2^(tentativa-1)`) e `dead-letter-routing-key` apontando de volta para a fila principal; ao esgotar `Notificacoes:MaxTentativas` (ou em payload inválido), a mensagem vai para a fila `.dead` e a notificação é marcada como `Falha`.
  - *Alternativa descartada:* `Thread.Sleep`/`Task.Delay` no consumidor (bloquearia canais/threads em falhas prolongadas) ou plugin `rabbitmq_delayed_message_exchange` (exigiria imagem customizada do RabbitMQ).
- **Idempotência garantida no banco:** além da verificação prévia no consumidor, a tabela `notificacoes_aniversario` possui índice único composto `(usuario_id, ano)` (`ux_notificacoes_usuario_ano`), impedindo envios duplicados no mesmo ano mesmo sob concorrência ou reentrega de mensagem.
  - *Alternativa descartada:* controle apenas em memória ou cache distribuído volátil.
- **Seleção de aniversariantes no banco e regra de 29/02:** o filtro por mês e dia (incluindo nascidos em `29/02` no dia `28/02` em anos não bissextos) é executado diretamente via consulta SQL parametrizada no PostgreSQL, retornando apenas os IDs.
  - *Alternativa descartada:* carregar todos os usuários em memória para filtrar na aplicação.
- **Execução na inicialização (`AGENDADOR_EXECUTAR_NA_INICIALIZACAO=true`):** combinada ao seed de um aniversariante para a data corrente, permite demonstrar o fluxo completo imediatamente no `docker compose up` sem perda de segurança, pois a rotina é idempotente.
- **Troca transacional de endereço principal:** a `UnidadeDeTrabalho` detecta quando um endereço passa a `principal = true` em usuário existente e rebaixa o principal anterior via `ExecuteUpdateAsync` dentro da transação antes do `SaveChangesAsync`, evitando violação transitória do índice parcial `ux_enderecos_usuario_principal` independente da ordem dos `UPDATE`s gerados pelo EF Core.
- **Remoção em cascata do histórico ao excluir usuário (`OnDelete(Cascade)`):** optou-se por remover endereços e notificações vinculados ao excluir um usuário (sem manter registros órfãos nem PII em histórico sem dono). Em cenários com exigência de auditoria legal após exclusão, a evolução seria anonimização ou soft-delete.
- **`Location` de `POST /api/v1/usuarios/{id}/enderecos`:** aponta para `GET /api/v1/usuarios/{id}`, pois o usuário é a raiz de agregação e não há endpoint isolado `GET /enderecos/{enderecoId}`.
- **`System.Net.Mail.SmtpClient` e limite de 10 dígitos em `numero`:** o `SmtpClient` foi mantido pela simplicidade de integração sem dependências adicionais contra o Mailpit (alternativa mais moderna para produção: `MailKit`); ele usa STARTTLS quando `Smtp:EnableSsl=true` e **não suporta TLS implícito (porta 465)**, então provedores que só oferecem essa porta exigiriam a troca para `MailKit`. O campo `numero` do endereço limita a 10 dígitos numéricos na modelagem do banco para compatibilidade predial padrão.

## O que ficou pendente / melhorias futuras
- **Observabilidade e correlação distribuída (implementada):** cada execução carrega um `CorrelationId`/`traceId` (requisição HTTP/`Activity` ou gerado pelo agendador), persistido na `mensagens_outbox` e propagado ao RabbitMQ (`CorrelationId` + header `x-correlation-id`). Consumidores extraem o id, abrem escopo de log estruturado (`CorrelationId`, fila, `UsuarioId`/`Ano`, tentativa/resultado) e criam `Activity` para rastreio. A instrumentação OpenTelemetry (ASP.NET Core/HTTP/runtime) expõe os contadores `bdayflow.outbox.publicadas/falhas` e `bdayflow.emails.processados/falhas` e exporta via OTLP (`OpenTelemetry:OtlpEndpoint`/`OTEL_EXPORTER_OTLP_ENDPOINT`) para o Collector local, que alimenta Prometheus/Grafana (métricas) e Tempo (traces). Ver [Observabilidade](#observabilidade-opentelemetry-prometheus-grafana-e-tempo).
- **Autenticação e autorização:** proteção dos endpoints administrativos da API com JWT/OAuth2.
- **Cache de CEP no backend:** expor endpoint proxy/cache na API para consultas de CEP em vez de o frontend chamar diretamente o ViaCEP.
- **Pipeline de CI e testes E2E:** workflow (ex.: GitHub Actions) executando build, testes unitários/integração/frontend e suíte E2E (Playwright ou Cypress).
- **Escala para milhões de usuários e múltiplos canais:** paginação por cursor (*keyset pagination*) e particionamento/fan-out por lotes na seleção diária, além de abstração de canal (`IEmail` -> `INotificadorCanal` para suportar e-mail e SMS mantendo histórico por canal).

## Licença

Este projeto está licenciado sob a Licença MIT. Consulte o arquivo `LICENSE` para mais detalhes.
