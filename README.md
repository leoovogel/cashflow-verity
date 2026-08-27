# Fluxo de Caixa do Lojista

Serviço de controle de lançamentos diários (débitos e créditos) com relatório consolidado de saldo por dia, construído como dois serviços independentes que se comunicam de forma assíncrona.

> **Em construção.** O README definitivo — arquitetura com diagramas, decisões técnicas com trade-offs e provas dos requisitos não funcionais — é entregue na fase final do plano.

## Subir tudo com um comando

```bash
cp .env.example .env
docker compose up -d
```

Sobe PostgreSQL 17, RabbitMQ 4 (management em `http://localhost:15672`) e as duas APIs, cada uma esperando o banco e o broker ficarem saudáveis antes de iniciar. Portas e credenciais são configuráveis pelo `.env`.

| Serviço | Endereço | Swagger |
|---------|----------|---------|
| Transactions API | `http://localhost:5001` | `/swagger` |
| Consolidation API | `http://localhost:5002` | `/swagger` |

```bash
curl -X POST http://localhost:5001/api/transactions \
  -H 'Content-Type: application/json' \
  -d '{"type":"Credit","amount":150.00,"description":"Venda balcão"}'

curl http://localhost:5002/api/daily-balance/$(TZ=America/Sao_Paulo date +%F)
```

## Rodar as APIs fora do compose

As APIs não trazem endereço nem credencial embutidos: banco e broker vêm do ambiente. Carregue o `.env` no shell antes de subir qualquer coisa fora do compose:

```bash
set -a && source .env && set +a

dotnet run --project src/Transactions.Api    # http://localhost:5001
dotnet run --project src/Consolidation.Api   # http://localhost:5002
```

As mesmas variáveis (`ConnectionStrings__Ledger`, `ConnectionStrings__Consolidation`, `RabbitMq__Uri`) são lidas pelos comandos do `dotnet ef`. Em `Development` as migrations são aplicadas automaticamente no start.

## Saúde dos serviços

```bash
curl http://localhost:5001/health
curl http://localhost:5002/health
```

Cada serviço reporta as dependências que verifica. Sem o PostgreSQL, ambos respondem `503`. Sem o RabbitMQ, o Transactions responde `200 Degraded` — segue registrando lançamentos, que é o NFR-01 —, enquanto o Consolidation responde `503`, porque sem consumo os saldos param de convergir.

## Rastreabilidade

Toda requisição carrega um `X-Correlation-Id` (gerado se ausente, sempre devolvido na resposta). O id acompanha o lançamento até o reflexo no saldo, no outro serviço:

```bash
docker compose logs transactions-api consolidation-api | grep "<seu-correlation-id>"
```

Os logs saem em JSON estruturado (Serilog), com o `CorrelationId` como propriedade.

## Smoke de ponta a ponta

Com o ambiente no ar:

```bash
./scripts/smoke-e2e.sh
```

Registra um lançamento na `Transactions.Api` e aguarda o saldo do dia refletir o valor no `GET /api/daily-balance/{date}` da `Consolidation.Api`, falhando se não convergir em 15 segundos.

## Build e testes

```bash
dotnet build
dotnet test
```

A suíte roda inteira sem Docker.
