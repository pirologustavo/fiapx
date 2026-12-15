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
