# Arquitetura lógica FIAP X

```mermaid
flowchart LR
    U[Usuário no navegador] --> API[API ASP.NET Core e interface web]
    API -->|Persiste usuário e job antes do 202| DB[(PostgreSQL: dados e fila durável)]
    W[Workers escaláveis] -->|Reivindicam jobs com SKIP LOCKED| DB
    W --> FF[FFmpeg: extrai frames e gera ZIP]
    W --> VOL[(Volume compartilhado)]
    API -->|Download autenticado| VOL
    W -->|Notificação de falha via SMTP| MAIL[Mailpit local]
    API -. métricas .-> P[Prometheus]
    W -. métricas .-> P
    P --> G[Grafana]
```

API e workers são processos/container separados. O PostgreSQL distribui jobs pendentes entre réplicas; o volume compartilhado mantém vídeos e resultados acessíveis aos serviços.
