# FIAP X — processamento de vídeos

Projeto de desenvolvimento local para upload autenticado, processamento assíncrono e download de frames em ZIP.

## Arquitetura

- **API ASP.NET Core**: interface web, cadastro/login JWT, upload, status e download.
- **Worker ASP.NET Core**: serviço implantado separadamente; FFmpeg converte vídeo em PNG e ZIP.
- **PostgreSQL**: persistência dos usuários e fila durável. O claim usa `FOR UPDATE SKIP LOCKED`; tarefas são gravadas antes de responder ao upload.
- **Volume Docker compartilhado**: mantém vídeos pendentes e ZIPs disponíveis à API e aos workers.
- **Mailpit**: recebe e-mails de falha sem enviá-los externamente (`localhost:8025`).
- **Prometheus/Grafana**: métricas HTTP, runtime e contadores de jobs (`localhost:9090`, `localhost:3000`, usuário/senha local `admin/admin`).

## Iniciar

Requer Docker Desktop ativo:

```powershell
docker compose up --build -d
```

Interface: `http://localhost:8080`. Health: `/health`. Para escalar processamento sem duplicar tarefas:

```powershell
docker compose up --build -d --scale worker=3
```

Os workers não publicam porta no host, então podem ser replicados. A API mantém a porta 8080. Para acompanhar logs: `docker compose logs -f api worker`.

## Testes

Com .NET 8:

```powershell
dotnet test .\tests\FiapX.Api.Tests\FiapX.Api.Tests.csproj
dotnet build .\src\FiapX.Worker\FiapX.Worker.csproj
```

Testes unitários cobrem hash e falhas do processador/notificador. Testes de integração exercitam cadastro, login, autorização e listagem usando banco isolado em memória. GitHub Actions executa os testes, compila o worker e valida a configuração Docker Compose em pushes e pull requests.

## Entrega e publicação

O workflow atual faz CI. Publicar imagens e implantar continuamente requer um registry e destino de deploy configurados para o repositório. Nenhum destino externo foi configurado. O código deve ser publicado/versionado no GitHub pelo grupo: nesta cópia não há Git disponível no terminal para confirmar remoto ou publicar commits.

## Decisões e limites

O PostgreSQL funciona como fila durável por meio de operações atômicas com bloqueio de linha; não há RabbitMQ porque o requisito permite mensageria similar e esta solução reduz componentes locais. O worker escala horizontalmente no Compose. A API e o worker compartilham o assembly de serviços/dados, embora sejam processos e containers independentes. O ambiente é de desenvolvimento: credenciais do banco e Grafana são locais; não use essas configurações em produção.
