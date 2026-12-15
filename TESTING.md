# Validar arquitetura e testes

## Inicialização e processamento paralelo

```powershell
docker compose up --build -d --scale worker=3
docker compose ps
```

Abra `http://localhost:8080`, cadastre-se, faça login e envie vídeos pela interface. Três workers concorrentes reivindicam jobs do PostgreSQL sem processar o mesmo job duas vezes. Verifique os logs com `docker compose logs -f worker`.

## Monitoramento

- Prometheus: `http://localhost:9090` (targets em `/targets`).
- Grafana: `http://localhost:3000`, login local `admin` / `admin`; datasource Prometheus provisionado.
- API `/metrics`; workers expõem `/metrics` internamente na porta 8080.
- Contadores: `fiapx_video_jobs_completed_total` e `fiapx_video_jobs_failed_total`.
- Mailpit: `http://localhost:8025` para conferir e-mails de falha.

## Testes automatizados

```powershell
dotnet test .\tests\FiapX.Api.Tests\FiapX.Api.Tests.csproj
dotnet build .\src\FiapX.Worker\FiapX.Worker.csproj
```

O suite contém testes unitários e testes de integração HTTP que usam banco InMemory em ambiente `Testing`; não precisa iniciar PostgreSQL. CI roda os testes e compila o worker em push e pull request.

## Encerrar

```powershell
docker compose down
```

Para apagar banco, vídeos e configurações do Grafana junto com os containers: `docker compose down -v`.

## Release e entrega contínua

O workflow `Release containers` roda testes e build ao enviar uma tag `vX.Y.Z`, depois publica API e worker em GHCR com a tag de versão e `latest`. O Compose de release está em `docker-compose.release.yml`. Siga os passos no README para publicar e executar essa versão. Para download de imagens privadas, faça `docker login ghcr.io` com token que tenha `read:packages`; alternativamente, marque os pacotes como públicos.

Esse fluxo entrega imagens prontas para implantação e o job seguinte faz deploy no runner self-hosted local.

## Deploy automático no computador de demonstração

O workflow de release procura um runner com labels `self-hosted`, `Windows`, `X64` e `fiapx-demo`. Instale o runner pela página **Settings → Actions → Runners** do repositório, adicione o label customizado `fiapx-demo`, execute-o com o usuário que acessa o Docker Desktop e mantenha Docker Desktop e runner ligados. Configure os secrets `DEMO_JWT_KEY`, `DEMO_POSTGRES_PASSWORD` e `DEMO_GRAFANA_PASSWORD` em **Settings → Secrets and variables → Actions**.

Ao enviar uma tag `vX.Y.Z`, o job de deploy atualiza a stack Compose `fiapx-demo`. Essa stack fica separada do ambiente de desenvolvimento: aplicação em `localhost:8081`, Prometheus `localhost:9091`, Grafana `localhost:3001`, Mailpit `localhost:8026`. O deploy só aceita o fluxo de tag, não executa código de pull requests no runner local.

## Dashboard Grafana

A fonte Prometheus é provisionada automaticamente, mas os painéis são criados pela interface do Grafana. Abra **Explore**, escolha Prometheus e consulte `fiapx_video_jobs_completed_total` ou `fiapx_video_jobs_failed_total`. Para salvar painéis, vá a **Dashboards → New → New dashboard → Add visualization**, escolha Prometheus e use uma dessas métricas. O Grafana local de desenvolvimento usa `admin/admin`; no ambiente release, use a senha definida em `DEMO_GRAFANA_PASSWORD`.
