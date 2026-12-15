# FIAP X — Processador de Vídeos (Microsserviços)
### MVP - Hackathon

```mermaid
flowchart LR
    U[Usuário no navegador] --> API[API ASP.NET Core e interface web]
    API -->|Persiste usuário e job| DB[(PostgreSQL: dados e fila durável)]
    W[Workers escaláveis] -->|Reivindicam jobs com SKIP LOCKED| DB
    W --> FF[FFmpeg: extrai frames e gera ZIP]
    W --> VOL[(Volume compartilhado)]
    API -->|Download autenticado| VOL
    W -->|Falha via SMTP| MAIL[Mailpit local]
    API -. métricas .-> P[Prometheus]
    W -. métricas .-> P
    P --> G[Grafana]
```

Versão textual: [docs/architecture.md](docs/architecture.md).

Sistema para envio autenticado de vídeos, extração assíncrona de frames e download das imagens em ZIP. A interface web acompanha o status de cada processamento e permite ao usuário baixar o resultado.

### Arquitetura e Tecnologias
A aplicação foi dividida em serviços independentes para separar o recebimento de requisições do processamento de mídia e permitir escalar os workers conforme a demanda.

```text
src/
├── FiapX.Domain/          # Entidades e estados do domínio
├── FiapX.Application/     # Casos de uso e contratos (interfaces)
├── FiapX.Infrastructure/  # EF Core, PostgreSQL, FFmpeg, SMTP e armazenamento
├── FiapX.Api/             # Composição HTTP, autenticação, endpoints e interface web
└── FiapX.Worker/          # Processo independente que consome a fila e processa vídeos
tests/
└── FiapX.Api.Tests/       # Testes unitários e HTTP de integração
```

As dependências de domínio e aplicação apontam para dentro. API e Worker são pontos de composição que usam Infrastructure para ligar os contratos às implementações externas. O Worker não referencia mais o projeto da API.

* **Linguagem e framework:** C# / .NET 8 / ASP.NET Core
* **Interface:** HTML, CSS e JavaScript servidos pela API
* **Persistência e fila:** PostgreSQL; jobs são gravados antes da confirmação do upload
* **Processamento:** workers ASP.NET Core e FFmpeg
* **Armazenamento de mídia:** volume Docker compartilhado entre API e workers
* **Containers:** Docker e Docker Compose
* **Notificações:** SMTP; Mailpit captura mensagens no ambiente local
* **Monitoramento:** Prometheus e Grafana
* **CI/CD:** GitHub Actions, GHCR e runner self-hosted para deploy no computador de demonstração
* **Testes:** xUnit, testes unitários e testes HTTP de integração com banco InMemory

## Ecossistema de serviços

- **API:** cadastro, login JWT, interface web, upload de vídeo, consulta de status e download do ZIP.
- **Worker:** reivindica jobs pendentes, executa o FFmpeg, cria ZIPs e envia notificação quando o processamento falha.
- **PostgreSQL:** persiste usuários e jobs, além de atuar como fila durável.
- **Prometheus e Grafana:** coletam métricas da API e dos workers e permitem visualizá-las em dashboards.
- **Mailpit:** recebe e-mails SMTP de desenvolvimento sem enviá-los a destinatários reais.

## Fluxo assíncrono de processamento

A API recebe o vídeo autenticado, grava o arquivo no volume compartilhado e persiste o job no PostgreSQL antes de responder `202 Accepted`. Os workers consultam a fila no banco e reivindicam os jobs com `FOR UPDATE SKIP LOCKED`; várias réplicas podem trabalhar em paralelo sem reivindicar a mesma linha ao mesmo tempo.

O worker passa o vídeo ao FFmpeg, extrai um frame por segundo e compacta as imagens em ZIP no volume compartilhado. A API permite consultar o status e baixar o resultado apenas ao dono do job. Em caso de falha, o status é salvo como `failed` e um e-mail é enviado via SMTP. No ambiente local, a mensagem pode ser consultada no Mailpit.

Os estados expostos são `queued`, `processing`, `completed` e `failed`. O PostgreSQL funciona como fila persistente; optamos por não adicionar RabbitMQ/Kafka porque a fila transacional no banco atende ao fluxo deste MVP e reduz serviços necessários para executá-lo.

## Como executar o projeto
### Opção 1: Ambiente local de desenvolvimento (Docker Compose)

Requer Docker Desktop iniciado. Na raiz do repositório, execute:

```powershell
docker compose up --build -d --scale worker=3
```

A interface fica em `http://localhost:8080`. A API responde em `/health`. Para acompanhar processamento e logs:

```powershell
docker compose ps
docker compose logs -f api worker
```

O Compose inicia PostgreSQL, API, três workers, Mailpit, Prometheus e Grafana. A stack usa volumes persistentes para banco, vídeos e dados do Grafana.

### Opção 2: Demonstração publicada pelo CD

Uma tag `vX.Y.Z` inicia o workflow de release: os testes e builds são executados, as imagens da API e do worker são publicadas no GHCR e o runner self-hosted atualiza a stack `fiapx-demo` neste computador.

A demonstração publicada fica em `http://localhost:8081`; Prometheus em `http://localhost:9091`; Grafana em `http://localhost:3001`; Mailpit em `http://localhost:8026`. Ela usa um projeto Compose e volumes próprios, separados da stack local de desenvolvimento.

Para executar o release, envie uma tag pelo Git:

```bash
git tag v0.1.0
git push origin v0.1.0
```

O runner precisa estar online no computador de demonstração, com o label `fiapx-demo`, Docker Desktop ativo e acesso ao GHCR. A configuração do runner está descrita na seção [CI/CD](#cicd).

## Credenciais e configuração

O cadastro de usuários é feito na interface. Não há usuário administrativo inicial. A senha informada no cadastro deve ter pelo menos 10 caracteres e é armazenada com hash BCrypt.

Para o deploy de demonstração, configure em **GitHub → Settings → Secrets and variables → Actions**:

- `DEMO_JWT_KEY`: chave aleatória longa usada para assinar tokens JWT.
- `DEMO_POSTGRES_PASSWORD`: senha do PostgreSQL da stack de demonstração.
- `DEMO_GRAFANA_PASSWORD`: senha do Grafana da stack de demonstração.

O Compose de desenvolvimento usa credenciais locais de conveniência. O projeto é destinado ao desenvolvimento e à demonstração da disciplina.

## Testes automatizados

A suíte contém cinco testes unitários e de integração HTTP para hash de senhas, notificador, validação de vídeo, cadastro, login e endpoints protegidos. Os testes de integração usam PostgreSQL InMemory e não requerem que a aplicação esteja rodando.

Com Docker Desktop, execute os testes no SDK .NET 8 em container:

```powershell
docker run --rm -v "${PWD}:/src" -w /src mcr.microsoft.com/dotnet/sdk:8.0 dotnet test tests/FiapX.Api.Tests/FiapX.Api.Tests.csproj
```

O workflow CI executa `dotnet test`, compila o worker e valida a configuração Docker Compose em pushes e pull requests.

## Monitoramento

- **Prometheus:** `http://localhost:9090` na stack dev e `http://localhost:9091` na demo publicada. Consulte `/targets`; os jobs `fiapx-api` e `fiapx-worker` devem estar `up`.
- **Grafana:** `http://localhost:3000` (dev) ou `http://localhost:3001` (demo). Login `admin`; a senha da demo é `DEMO_GRAFANA_PASSWORD`.
- **Mailpit:** `http://localhost:8025` (dev) ou `http://localhost:8026` (demo).

A fonte Prometheus é provisionada no Grafana. Para criar um dashboard, abra **Dashboards → New → New dashboard → Add visualization**, selecione Prometheus e use métricas como `fiapx_video_jobs_completed_total` e `fiapx_video_jobs_failed_total`. A API e os workers também expõem `/metrics`.

## CI/CD

O workflow **CI** roda em push e pull request, executando testes, build do worker e validação do Compose. O workflow **Release containers** roda ao enviar tags `v*.*.*`: testa a solução, publica `ghcr.io/pirologustavo/fiapx-api` e `ghcr.io/pirologustavo/fiapx-worker` com a versão e `latest`, e então executa o deploy local.

### Configurar o runner self-hosted

1. No GitHub, abra **Settings → Actions → Runners → New self-hosted runner → Windows x64** e siga as instruções para baixar/configurar o runner neste PC. Adicione o label `fiapx-demo`.
2. Execute o runner com o mesmo usuário do Docker Desktop. O runner precisa permanecer ativo enquanto o deploy ocorre. No PowerShell do runner, inclua o diretório da CLI Docker no `PATH` se necessário:

   ```powershell
   $env:Path = "C:\Users\SEU_USUARIO\AppData\Local\Programs\DockerDesktop\resources\bin;$env:Path"
   .\run.cmd
   ```

3. Cadastre os três secrets listados acima.
4. Envie uma tag de release e acompanhe **Actions → Release containers**. O job `deploy-demo` atualiza o Compose `fiapx-demo` após a publicação das imagens.

O deploy usa `cmd` no runner Windows, evitando dependência do PowerShell 7. O job de deploy só é executado para tags de release; workflows de pull request não executam no runner self-hosted.

## Encerrar os ambientes

Na raiz do repositório, pare a stack de desenvolvimento preservando os dados:

```powershell
docker compose down
```

Para parar a stack de demonstração publicada:

```powershell
docker compose -p fiapx-demo -f docker-compose.release.yml down
```

Adicionar `-v` apaga também os volumes de banco, vídeos e Grafana daquela stack.

## Repositório

Código-fonte: [github.com/pirologustavo/fiapx](https://github.com/pirologustavo/fiapx)

## Autor
  - Gustavo Pirolo - Cientista da Computação & Trainee Software Development
  - Apelido do Servidor: Gustavo Pirolo - RM371637
