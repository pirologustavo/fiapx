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

## Publicar uma versão e executar as imagens do GHCR

O workflow `.github/workflows/release.yml` publica as imagens da API e do worker no GHCR após os testes passarem, quando uma tag `vX.Y.Z` é enviada ao GitHub. Exemplo:

```bash
git tag v0.1.0
git push origin v0.1.0
```

No GitHub, acompanhe **Actions → Release containers**. O pacote resultante será `ghcr.io/pirologustavo/fiapx-api:v0.1.0` e `ghcr.io/pirologustavo/fiapx-worker:v0.1.0` (também recebe `latest`). Configure os pacotes como públicos em **Packages** para baixar sem autenticação; se mantiver privados, autentique o Docker com uma credencial que tenha `read:packages`.

Para iniciar a composição de release em uma máquina Docker, baixe/clone o repositório para obter os arquivos de monitoramento e defina as variáveis no PowerShell:

```powershell
$env:IMAGE_TAG = "v0.1.0"
$env:JWT_KEY = "segredo-local-com-mais-de-32-caracteres"
$env:POSTGRES_PASSWORD = "senha-local"
docker compose -f docker-compose.release.yml up -d --scale worker=3
```

Este fluxo publica as imagens e permite implantá-las via Compose em qualquer máquina Docker. Uma implantação automática por GitHub Actions requer um host de destino/runner de deploy configurado; nenhum servidor foi definido para o projeto.

## Demonstração local

O host de demonstração é o próprio computador com Docker Desktop. Não é necessário publicar imagens no GHCR nem configurar um servidor. Na raiz do repositório, execute `docker compose up --build -d --scale worker=3`; abra a interface em `http://localhost:8080`, Prometheus em `http://localhost:9090` e Grafana em `http://localhost:3000` (`admin` / `admin`). Envie vídeos pela interface e acompanhe os workers com `docker compose logs -f worker`. Os serviços e health checks locais foram verificados com sucesso.

## Configurar o deploy automático local pelo GitHub

O workflow de release também implanta a versão no Docker Desktop deste computador usando um runner self-hosted. O deploy usa um projeto Compose separado nas portas 8081 (aplicação), 9091 (Prometheus), 3001 (Grafana) e 8026 (Mailpit), preservando a demonstração de desenvolvimento em 8080/9090/3000/8025.

1. No repositório GitHub, abra **Settings → Actions → Runners → New self-hosted runner → Windows x64** e siga as instruções exibidas para baixar e configurar o runner neste computador. Ao configurar, adicione o label customizado `fiapx-demo`.
2. Mantenha o processo do runner em execução e o Docker Desktop iniciado. Configure o runner com o mesmo usuário Windows que tem acesso ao Docker Desktop; confirme nesse terminal que `docker info` funciona.
3. Em **Settings → Secrets and variables → Actions**, cadastre `DEMO_JWT_KEY` (segredo aleatório longo), `DEMO_POSTGRES_PASSWORD` e `DEMO_GRAFANA_PASSWORD`.
4. Envie uma tag de release, por exemplo `v0.1.0`. O workflow testa, publica as duas imagens no GHCR e então atualiza o Compose local.

Acompanhe o job `deploy-demo` em **Actions**. Após o deploy, a versão publicada estará em `http://localhost:8081`; seus painéis ficam em `http://localhost:9091` e `http://localhost:3001`. Este job só executa em tags de release confiáveis, nunca em pull requests.
