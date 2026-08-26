# Fluxo de Caixa do Lojista

Serviço de controle de lançamentos diários (débitos e créditos) com relatório consolidado de saldo por dia, construído como dois serviços independentes que se comunicam de forma assíncrona.

> **Em construção.** O README definitivo — pré-requisitos, como rodar, arquitetura, decisões técnicas e provas dos requisitos não funcionais — é entregue na fase final do plano. Até lá, o desenho completo da solução está no [PRD.md](PRD.md) e o andamento do trabalho em [`docs/`](docs/).

## Infraestrutura local

```bash
cp .env.example .env
docker compose up -d
```

Sobe PostgreSQL 17 (`localhost:5432`) e RabbitMQ 4 com management UI (`http://localhost:15672`). Portas e credenciais são configuráveis pelo `.env`.

## Build e testes

```bash
dotnet build
dotnet test
```
