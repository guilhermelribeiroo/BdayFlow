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

Para rodar apenas os testes unitários (sem Docker), execute os projetos que não usam Testcontainers:

```powershell
dotnet test .\backend\tests\BdayFlow.Domain.Tests\BdayFlow.Domain.Tests.csproj
dotnet test .\backend\tests\BdayFlow.Application.Tests\BdayFlow.Application.Tests.csproj
dotnet test .\backend\tests\BdayFlow.API.Tests\BdayFlow.API.Tests.csproj
```

> **Pré-requisito para integração e worker:** os projetos `BdayFlow.IntegrationTests` e `BdayFlow.Worker.Tests` utilizam **Testcontainers** e exigem o **Docker em execução** para subir containers temporários de PostgreSQL, RabbitMQ e Mailpit. No GitHub Actions, eles rodam no job separado de integração.

O workflow **Runtime smoke** sobe a stack do `docker-compose` em PRs que alteram Dockerfiles/compose e semanalmente, verificando que as imagens iniciam e que API, Worker e frontend respondem.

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

## Principais decisões técnicas

- **Outbox entre API, rotina e RabbitMQ:** agendador, endpoint manual e processador da rotina gravam mensagens em `mensagens_outbox`; o relay do Worker publica com confirmação do broker e entrega *at-least-once*. Isso evita perder mensagens em quedas durante HTTP ou seleção de aniversariantes.
- **Idempotência do envio:** índice único `(usuario_id, ano)`, tentativa persistida como `Pendente` antes do SMTP e `Message-ID` determinístico derivado do remetente. Em reprocessamento ou falha ambígua, o Worker consulta o Mailpit por esse ID e evita reenvio quando o e-mail já foi aceito. Sem Mailpit acessível, degrada para *at-least-once*, com `Warning` em log.
- **Retry e dead-letter:** falhas temporárias voltam por filas `retry.N` com atraso exponencial por mensagem (`Expiration`), a partir da base configurável `Notificacoes:AtrasoBaseSegundos` (padrão: 5s). Ao esgotar `Notificacoes:MaxTentativas`, a notificação vira `Falha` e a mensagem vai para `.dead`. Payload inválido vai direto para `.dead`, sem criar ou atualizar notificação.
- **Seleção no banco:** os aniversariantes do dia são selecionados no PostgreSQL retornando apenas IDs. Nascidos em 29/02 são incluídos em 28/02 apenas em anos não bissextos.
- **Consistência de endereços e exclusão:** a troca do endereço principal é transacional; a exclusão de usuário remove endereços e notificações em cascata. O `Location` de `POST /api/v1/usuarios/{id}/enderecos` aponta para o usuário, raiz do agregado. O campo `numero` é limitado a 10 dígitos.
- **Consulta de CEP com cache em memória:** `GET /api/v1/ceps/{cep}` faz proxy para o ViaCEP usando `IMemoryCache` (positivo por 12h, negativo por 10min; falhas transitórias não são cacheadas). A escolha foi pela simplicidade: a API roda em instância única no compose e não há nova infraestrutura para operar. A implementação fica atrás de `ICacheCep`, então evoluir para **Redis** será uma troca localizada quando houver várias réplicas da API precisando compartilhar o mesmo cache, necessidade de preservar entradas entre reinícios, maior volume/escala ou necessidade de observabilidade e evicção centralizadas. Até lá, um Redis adicionaria serviço, rede, autenticação/persistência e modos de falha sem benefício proporcional.
- **SMTP simples e configurável:** usa o `SmtpClient` embutido, com STARTTLS e credenciais opcionais. Ele não suporta TLS implícito (porta 465); para esse caso, seria necessária outra biblioteca, como MailKit.
- **Observabilidade:** `CorrelationId` é persistido na outbox, propagado ao RabbitMQ e usado em logs e activities dos consumidores. Traces e métricas são exportados por OTLP para Collector, Tempo, Prometheus e Grafana. Ver [Observabilidade](#observabilidade-opentelemetry-prometheus-grafana-e-tempo).
- **Demonstração reprodutível:** no compose, migrations e seed demo são ligados explicitamente. Fora dele, ambos ficam desligados por padrão; o seed é separado das migrations para não inserir dados fictícios em banco real.

## O que ficou pendente / melhorias futuras

- **Autenticação e autorização:** proteger endpoints administrativos com JWT/OAuth2.
- **E2E de frontend:** adicionar testes de navegador com Playwright ou Cypress. Já existe CI (build, unitários, integração, Docker e smoke de runtime) e E2E de backend cobrindo a rotina até o Mailpit.
- **Escala e multicanais:** paginação por cursor, seleção diária em lotes/particionada e abstração de canal para e-mail, SMS e outros meios.

## Licença

Este projeto está licenciado sob a Licença MIT. Consulte o arquivo `LICENSE` para mais detalhes.
