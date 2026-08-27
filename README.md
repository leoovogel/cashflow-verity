# Fluxo de Caixa do Lojista

Controle de lançamentos diários (entradas e saídas) com relatório consolidado de saldo por dia, construído como **dois serviços independentes** que se comunicam apenas de forma assíncrona — o registro de lançamentos continua funcionando mesmo com a consolidação inteira fora do ar.

| | |
|---|---|
| **Stack** | .NET 10 · ASP.NET Core · EF Core 10 · PostgreSQL 17 · RabbitMQ 4 · Docker Compose |
| **Testes** | 236 testes, `dotnet test` verde sem Docker |
| **Provas** | NFR-01 por script executável · NFR-02 por k6 (100% de sucesso a 50 req/s) |
| **Demo** | [`demo/dashboard.html`](demo/dashboard.html) — opera as duas APIs pelo navegador, sem build |

**Índice** — [Subir tudo](#subir-tudo-com-um-comando) · [Roteiro de avaliação](#roteiro-de-avaliação-em-5-minutos) · [Página de demo](#página-de-demonstração) · [API](#contratos-de-api) · [Arquitetura](#arquitetura) · [Idempotência](#idempotência-derivada-no-servidor) · [Núcleo contábil](#o-núcleo-contábil-e-a-inversão-de-terminologia) · [Provas dos NFRs](#provas-dos-requisitos-não-funcionais) · [Decisões](#decisões-técnicas-e-trade-offs) · [Testes](#testes) · [Limitações](#limitações-conhecidas) · [Melhorias futuras](#melhorias-futuras)

---

## Subir tudo com um comando

**Pré-requisitos:** Docker e Docker Compose. Nada mais — o SDK do .NET vem nas imagens de build.

```bash
cp .env.example .env
docker compose up -d
```

Sobem PostgreSQL 17, RabbitMQ 4 (management em `http://localhost:15672`) e as duas APIs, cada uma esperando o banco e o broker ficarem saudáveis antes de iniciar. Migrations e o seed do plano de contas são aplicados automaticamente no start. Portas e credenciais são configuráveis pelo `.env`.

| Serviço | Endereço | Swagger |
|---------|----------|---------|
| Transactions API | `http://localhost:5001` | [`/swagger`](http://localhost:5001/swagger) |
| Consolidation API | `http://localhost:5002` | [`/swagger`](http://localhost:5002/swagger) |
| RabbitMQ management | `http://localhost:15672` | usuário e senha do `.env` (`cashflow`/`cashflow`) |

Registrar um lançamento e ver o saldo do dia:

```bash
curl -X POST http://localhost:5001/api/transactions \
  -H 'Content-Type: application/json' \
  -d '{"type":"Credit","amount":150.00,"description":"Venda balcão"}'

curl http://localhost:5002/api/daily-balance/$(TZ=America/Sao_Paulo date +%F)
```

## Roteiro de avaliação em 5 minutos

Quatro comandos, cada um provando um critério diferente:

```bash
./scripts/smoke-e2e.sh
```
Registra um lançamento e aguarda o saldo refletir o valor no relatório do **outro serviço**, falhando se não convergir em 15 s. Converge em 4–6 s.

```bash
./scripts/demo-resilience.sh
```
Prova do NFR-01: derruba o container do Consolidation, registra 5 lançamentos que precisam continuar respondendo `201`, mostra a fila durável acumulando os eventos, religa e faz polling até o saldo convergir sozinho. Deixa o ambiente como encontrou, inclusive se falhar no meio.

```bash
ACCOUNTING_DAY=$(TZ=America/Sao_Paulo date +%F) k6 run load-tests/daily-balance.js
```
Prova do NFR-02: 50 req/s por 60 s no endpoint de saldo. Falha se a taxa de sucesso cair abaixo de 95%. Requer [k6](https://k6.io/docs/get-started/installation/); os resultados medidos estão [documentados abaixo](#nfr-02--50-reqs-com-perda-máxima-de-5).

```bash
dotnet test
```
251 testes, sem precisar de Docker. Requer o SDK do .NET 10.

## Página de demonstração

Um arquivo, sem build e sem dependência externa: [`demo/dashboard.html`](demo/dashboard.html) opera as duas APIs pelo navegador — registra lançamentos, consulta o saldo do dia e torna visível o que normalmente só aparece nos logs.

```bash
open demo/dashboard.html
```

Abrir o arquivo direto funciona porque o CORS de desenvolvimento aceita qualquer origem, inclusive a origem `null` do `file://`. Uma única coisa não funciona assim: a **profundidade da fila** — a Management API do RabbitMQ recusa a origem `null`, então a página avisa e deriva o estado do broker do `/health` da Transactions API. Para ver a fila também, sirva a página por http:

```bash
python3 -m http.server 8080 --directory demo   # http://localhost:8080/dashboard.html
```

O que dá para ver:

| | |
|---|---|
| **Idempotência** | Duplo clique no **mesmo lançamento** volta `200` com o recurso original — a chave é derivada do payload pelo servidor, sem o navegador pedir nada. O envio N× em paralelo devolve `1× 201 + (N−1)× 200`, e o header `Idempotency-Key` forjado pelo cliente aparece no console marcado como **ignorado** |
| **NFR-01 ao vivo** | Com o comando copiável da página, derrube o Consolidation: os `201` continuam, o badge fica vermelho, a fila sobe e o saldo estagna. Religue e veja a fila drenar e o saldo convergir sozinho |
| **Contrato de erro** | Valor negativo, valor `abc`, tipo inválido, JSON quebrado, data futura — cada um com o `400` em português que o backend devolve |
| **Rate limit e cache** | A rajada de consultas mostra o corte na capacidade configurada e o `Retry-After` do `429`; o `updatedAt` congelado por até 5 s expõe o custo da leitura O(1) |
| **Rastreabilidade** | Cada requisição vira uma linha no console, com o correlation ecoado, “copiar como curl” e o comando de `grep` que encontra o mesmo id nos logs dos **dois** serviços |

O painel do desenvolvedor abre pela lateral na **engrenagem do topo** e controla o header forjado, correlation, payload cru, intervalos de polling e endereços; o roteiro de cenários embutido diz o que disparar e o que esperar de cada um. No topo da página, um contador mostra a chave derivada do último lançamento e quanto ainda falta para a janela dela fechar. A lista de lançamentos do dia vem do mais recente para o mais antigo, com rolagem própria e cabeçalho fixo.

O mesmo painel tem um **zerar tudo**, com confirmação em dois cliques: cada API expõe `POST /api/dev/reset`, e cada uma limpa **só o próprio schema** — nenhum serviço alcança o schema do outro. Apaga todos os lançamentos e todos os saldos consolidados, de qualquer data; o plano de contas do ledger e o histórico de migrations ficam de pé. A rota é registrada **apenas em `Development`**, pelo mesmo gate do CORS: fora dele ela não existe, e a requisição responde `404`. O store de idempotência em memória não é zerado — a janela aberta fecha sozinha em até 30 s.

> O CORS que permite essas chamadas é registrado **apenas em `Development`** — fora dele, nenhuma política existe nas APIs. A página é auxílio de demonstração: a prova formal dos NFRs continua sendo o k6, os scripts e a suíte de testes.

## Contratos de API

### Transactions API — porta 5001

| Método | Rota | Sucesso | Erros |
|--------|------|---------|-------|
| `POST` | `/api/transactions` | `201` + `Location` + o lançamento criado; payload repetido dentro da janela de idempotência ⇒ `200` com o recurso original | `400` ProblemDetails |
| `GET` | `/api/transactions?date=2026-08-25` | `200` com os lançamentos do dia | `400` data mal formada |
| `GET` | `/health` | `200` (ou `200 Degraded`) | `503` |

```json
{ "type": "Credit", "amount": 150.00, "date": "2026-08-25", "description": "Venda balcão" }
```

`date` é opcional — omitida, assume o dia corrente em `America/Sao_Paulo`. Data futura é rejeitada; retroativa é aceita.

**Headers de resposta:** o `POST` é seguro para retry **sem o cliente pedir nada** — o servidor deriva a `Idempotency-Key` do próprio payload e a devolve em `Idempotency-Key`, com a validade em `Idempotency-Expires-At`. Repetir o mesmo payload dentro dessa janela (30 s por padrão) devolve `200` com o lançamento original em vez de duplicá-lo, inclusive quando as repetições chegam ao mesmo tempo: nessa corrida, o índice único decide o vencedor e os demais recebem o mesmo `200`. Um `Idempotency-Key` **enviado** pelo cliente é ignorado (e registrado no log). `X-Correlation-Id` (opcional) é gerado quando ausente e **sempre** devolvido na resposta. Veja [Idempotência derivada no servidor](#idempotência-derivada-no-servidor).

### Consolidation API — porta 5002

| Método | Rota | Sucesso | Erros |
|--------|------|---------|-------|
| `GET` | `/api/daily-balance/{date}` | `200`; dia sem lançamentos responde `200` com zeros | `400` data mal formada; `429` acima do limite |
| `GET` | `/health` | `200` | `503` |

```json
{ "date": "2026-08-25", "totalCredits": 3500.00, "totalDebits": 1200.50, "balance": 2299.50, "updatedAt": "2026-08-25T18:42:11Z" }
```

Um dia sem movimento responde com zeros e `updatedAt: null` — um relatório gerencial responde para qualquer data válida, e não inventa um instante de atualização que nunca houve.

Erros seguem [ProblemDetails (RFC 7807)](https://datatracker.ietf.org/doc/html/rfc7807), com mensagens em português — o consumidor da API é o lojista brasileiro, ainda que todo o código esteja em inglês.

## Arquitetura

Dois processos deployáveis independentes, sem nenhuma chamada HTTP síncrona entre eles no caminho de escrita.

```mermaid
flowchart LR
    C[Lojista] -->|"POST /api/transactions"| L[Transactions.Api]
    C -->|"GET /api/daily-balance/{date}"| K[Consolidation.Api]
    L -->|"grava 2 partidas balanceadas"| DBL[("PostgreSQL<br/>schema ledger")]
    L -->|"publica TransactionRegistered"| MQ[["RabbitMQ<br/>fila durável"]]
    MQ -->|consome| W["Consumer<br/>BackgroundService"]
    W -->|"upsert idempotente"| DBC[("PostgreSQL<br/>schema consolidation")]
    K -->|"leitura O(1) + cache"| DBC
    subgraph consolidation ["Consolidation — processo 2"]
        K
        W
    end
    subgraph transactions ["Transactions — processo 1"]
        L
    end
```

Os dois bancos do diagrama são **schemas separados na mesma instância** do PostgreSQL: o bounded context fica materializado no modelo de dados sem o custo de operar duas instâncias, e cada serviço só enxerga o seu — nenhum deles lê a tabela do outro. Cada um tem sua própria connection string e pode apontar para outro servidor sem tocar no vizinho.

O caminho de um lançamento até o saldo:

```mermaid
sequenceDiagram
    participant Lojista
    participant T as Transactions.Api
    participant DB as ledger
    participant MQ as RabbitMQ
    participant W as Consumer
    participant P as consolidation

    Lojista->>T: POST /api/transactions
    T->>T: valida o payload e deriva a Idempotency-Key
    T->>DB: grava transação com 2 partidas (∑D = ∑C)
    DB-->>T: commit
    T-->>Lojista: 201 Created
    Note over T,MQ: publicação acontece depois do commit
    T->>MQ: TransactionRegistered (persistente, confirms)
    MQ->>W: entrega (at-least-once)
    W->>P: dedupe por TransactionId + incremento atômico
    W->>MQ: ack manual
```

O `201` não espera pela publicação, e uma falha ao publicar **não** desfaz o registro: é essa decisão que sustenta o NFR-01. O preço dela está em [Limitações](#limitações-conhecidas).

### Idempotência derivada no servidor

A `Idempotency-Key` **não vem do cliente**. Quem a define é a Transactions API, a partir do próprio lançamento:

```
fingerprint = SHA-256("v1|Credit|150.00|2026-08-25|Venda balcão")   # a forma canônica que o ledger persiste
chave       = SHA-256(fingerprint + "|" + instante em que a janela abriu)
```

O `fingerprint` é calculado **depois** da validação e da normalização do domínio — do mesmo objeto que vai para o banco — então descrição com espaço sobrando, valor com três casas e data omitida caem todos na mesma chave. `CorrelationId` e demais metadados de transporte ficam de fora: eles mudam a cada tentativa e destruiriam a deduplicação.

Uma janela em memória guarda `fingerprint → chave` por 30 s (configurável em `Idempotency__Window`). Dentro dela, o mesmo payload reencontra a mesma chave e o `POST` devolve `200` com o lançamento original; passada a janela, uma nova chave é emitida e a repetição volta a ser uma venda de verdade — duas vendas idênticas de R$ 150 no mesmo dia são um evento normal no balcão.

| | |
|---|---|
| **O que isso corrige** | A chave era um dado escolhido pelo cliente. Quem interceptasse ou adivinhasse uma chave podia reusá-la para fazer um lançamento diferente responder `200` com o recurso de outro, ou omiti-la de propósito para duplicar um lançamento. Nenhum dos dois é possível agora: a chave é função do payload |
| **Onde a corrida é decidida** | A janela em memória é otimização de leitura, não a garantia. Quem decide continua sendo o **índice único** de `idempotency_key` no PostgreSQL: o perdedor do `23505` relê pela chave e devolve o mesmo `200` |
| **O que se paga** | A janela é **de processo** — com duas instâncias da Transactions API, cada uma tem a sua, e o mesmo payload em instâncias diferentes vira dois lançamentos. Migrá-la para o **Redis** (`SET fingerprint chave NX EX 30`) é o próximo passo, e a porta `IIdempotencyKeyStore` já isola essa troca |

### Por que a consulta é rápida por construção

O saldo não é agregado no momento da consulta. Cada evento consumido incrementa uma linha pré-computada em `daily_balances`, e o `GET` é uma leitura por chave primária — custo constante, independente de o lojista ter mil ou dez milhões de lançamentos no histórico. O cache de memória na frente é margem, não a razão do desempenho: [o NFR-02 passa igual com o cache desligado](#nfr-02--50-reqs-com-perda-máxima-de-5).

### Camadas e estrutura

Clean Architecture enxuta, com as camadas como projetos separados para tornar a fronteira explícita — `Api → Application → Domain`, com `Infrastructure` implementando as portas. O domínio não conhece EF Core nem RabbitMQ.

```
src/
├── Transactions.Domain/          # núcleo contábil: Transaction, LedgerEntry, Money, AccountingDay
├── Transactions.Application/     # casos de uso e portas (repositório, publisher)
├── Transactions.Infrastructure/  # EF Core, RabbitMQ, janela de idempotência, health checks
├── Transactions.Api/             # controllers, validação, middlewares, composição
├── Consolidation.Application/    # projeção, handler de consumo e casos de uso
├── Consolidation.Infrastructure/ # EF Core, consumer RabbitMQ, cache
├── Consolidation.Api/            # controller de consulta, rate limiting, middlewares
└── Shared.Contracts/             # somente o contrato do evento
tests/
├── Transactions.UnitTests/       # domínio e casos de uso
├── Transactions.IntegrationTests/
├── Consolidation.UnitTests/
├── Consolidation.IntegrationTests/
└── Consistency.IntegrationTests/ # cruza os dois serviços: projeção vs. ledger
```

**A assimetria é deliberada:** Transactions tem domínio rico (invariantes contábeis, value object `Money`) e usa as quatro camadas; Consolidation é uma projeção de leitura cujo "domínio" é um registro com cálculo trivial — Domain e Application são um projeto só. Separar ali seria cerimônia sem retorno.

## O núcleo contábil e a inversão de terminologia

Internamente, todo lançamento vira uma transação de **partidas dobradas** sobre um plano de contas fixo (`Cash`, `Revenue`, `Expenses`). É impossível construir uma transação desbalanceada: a factory posta as duas pernas e valida ∑débitos = ∑créditos antes de devolver o objeto.

**A parte que confunde, e por isso está aqui em destaque:** o "crédito" do lojista é um **débito** na contabilidade.

| O lojista diz | Significa | No ledger vira |
|---|---|---|
| `Credit` — entrou dinheiro | Venda, recebimento | **Débito** em `Cash` + **Crédito** em `Revenue` |
| `Debit` — saiu dinheiro | Pagamento, despesa | **Crédito** em `Cash` + **Débito** em `Expenses` |

Não é um erro de sinal: em contabilidade, uma conta de ativo como `Cash` **aumenta com débito**. A API e o evento falam a língua do lojista (`type: "Credit"` = entrada de caixa); o domínio fala a da contabilidade; o mapeamento é explícito, único e coberto por teste.

O relatório também fala a língua do lojista: `totalCredits` são as entradas de caixa do dia, e `balance = totalCredits − totalDebits`. O teste anti-drift atravessa exatamente essa fronteira — recomputa o saldo somando as partidas da conta `Cash` no ledger e exige que bata com o valor que a projeção acumulou evento a evento.

## Provas dos requisitos não funcionais

### NFR-01 — o registro sobrevive à queda da consolidação

```bash
./scripts/demo-resilience.sh
```

```
1. Saldo antes da queda ......... 1420.30
2. Derrubando consolidation-api...
   Consolidation fora do ar (consulta de saldo indisponível).
3. Registrando 5 lançamentos com a consolidação fora...
   Lançamento 1/5 ............... 201
   ...
4. Fila durável transactions.registered .... 5 mensagens aguardando consumo
5. Religando consolidation-api...
6. ✓ O saldo convergiu sozinho para 1470.30 em 6s.
```

Com 25 lançamentos acumulados durante a queda, o catch-up completo também levou 6 s. O isolamento é de runtime, não de código: são dois processos, e o `POST` só depende do banco de lançamentos.

O mesmo isolamento é coberto por teste automatizado, sem Docker: em `BrokerOutageTests`, um publisher que **lança exceção** ainda produz `201`, com as partidas balanceadas persistidas, o lançamento listável pela API e a janela de idempotência honrada.

### NFR-02 — 50 req/s com perda máxima de 5%

```bash
ACCOUNTING_DAY=$(TZ=America/Sao_Paulo date +%F) k6 run load-tests/daily-balance.js
```

Medido contra o compose (macOS arm64, k6 v1.6.1 no mesmo host dos containers):

| Cenário | Servidos | `429` | `5xx` | p95 | Transações no banco |
|---|---|---|---|---|---|
| Normal | **100%** (3000/3000) | 0 | 0 | 7,10 ms | 46 |
| **Sem cache** (`COLD=true`) | **100%** (3000/3000) | 0 | 0 | 9,64 ms | 5977 |

O orçamento é 5% de perda; o realizado foi 0%. A segunda linha é a que importa para julgar o desenho: `COLD=true` usa uma data distinta por requisição, então **nenhuma** leitura aproveita o cache e todas vão ao banco — o requisito é cumprido do mesmo jeito.

**Capacidade e calibração.** Com o rate limiter fora do caminho, o serviço sustentou 100% de sucesso até 2000 req/s (p95 de 5 ms), com a latência disparando a 4000 (p95 de 334 ms). O limite ficou em **500 req/s**: 10× o exigido pelo NFR e 4× abaixo do joelho medido, margem que absorve máquinas mais modestas que a de calibração. Acima dele, a rejeição é controlada — a 800 req/s, 39,65% de `429` com `Retry-After` e ProblemDetails, e **zero 5xx**.

Os tetos de conexão (`Maximum Pool Size` de 30 e 20) também saíram de medição: uma rajada em 300 datas frias chegava a 36 conexões de um serviço só, num PostgreSQL compartilhado que aceita 100 por padrão.

## Decisões técnicas e trade-offs

| Decisão | Por quê | O que se paga |
|---|---|---|
| **Dois processos, integração só assíncrona** | É o que torna o NFR-01 verificável: num monólito modular, uma exceção não tratada derruba os dois lados | Consistência eventual entre lançamento e saldo (milissegundos a poucos segundos) |
| **Mono-repo com uma solution** | O enunciado pede um repositório; `dotnet build`/`dotnet test` únicos para quem avalia | `Shared.Contracts` acopla o build dos dois serviços — em produção seria pacote NuGet versionado |
| **Ledger de partidas dobradas** | Domínio financeiro de verdade: a invariante ∑D=∑C torna um saldo errado impossível de nascer | Três tabelas em vez de uma, e a inversão de terminologia que exigiu [documentação explícita](#o-núcleo-contábil-e-a-inversão-de-terminologia) |
| **Projeção incremental em vez de agregação na consulta** | Consulta com custo constante e previsível | A projeção pode divergir do ledger — daí o teste anti-drift que recomputa do zero e compara |
| **Publish depois do commit, sem outbox** | O `201` não fica refém do broker | Janela residual de perda do evento, [documentada abaixo](#limitações-conhecidas) |
| **`Idempotency-Key` derivada do payload, não enviada pelo cliente** | Chave escolhida pelo cliente é superfície de ataque e de erro: dá para omiti-la e duplicar, ou reusar a de outro lançamento. Derivada, ela é função do que está sendo cobrado | Duas vendas legitimamente idênticas dentro da janela precisam de algo diferente no payload — ou de esperar a janela fechar |
| **Dedupe por `TransactionId` na mesma transação do incremento** | RabbitMQ é at-least-once; sem isso, uma reentrega inflaria o saldo em silêncio | Uma tabela a mais e uma escrita a mais por evento |
| **`RabbitMQ.Client` puro, sem MassTransit** | Recovery, canal, topologia e ack explícitos — e sem a licença comercial da v9 | Código de infraestrutura próprio para reconexão e consumo resiliente |
| **Sem MediatR** | Indireção sem ganho para poucos endpoints; a v13 passou a ser comercial | Nenhum pipeline pronto de behaviors — não é necessário aqui |
| **`decimal` em toda a pilha, VO `Money`** | Ponto flutuante para dinheiro é erro eliminatório | ~20 linhas de value object |
| **Dia contábil em `America/Sao_Paulo` via `TimeProvider`** | "Hoje" em UTC diverge do dia do lojista entre 21h e a meia-noite | Fuso injetado e testado com relógio fake, em vez de `DateTime.Now` |
| **Rate limit global, não por cliente** | O limite protege a **capacidade do serviço**, não é anti-abuso; particionar por IP mediria outra coisa | Um cliente ruidoso pode consumir o orçamento dos demais |
| **Middlewares duplicados nos dois serviços** | Semelhança acidental: se um serviço mudar o dele, nada deve quebrar no outro | Código parecido em dois lugares — deliberado, ao contrário do contrato do evento, que é compartilhado de propósito |

## Testes

```bash
dotnet test
```

194 testes, organizados por aquilo que provam — nomes descrevem a regra de negócio, não o método sob teste:

| Onde | O que provam |
|---|---|
| `Transactions.UnitTests` | Invariantes do domínio: valor > 0, ∑D=∑C, data futura rejeitada, mapeamento lojista→contábil, dia contábil às 23h BRT ≠ dia UTC |
| `Transactions.IntegrationTests` | Pipeline HTTP real: `201` com partidas balanceadas, `400` ProblemDetails, replay do mesmo payload na janela, chave forjada pelo cliente ignorada, **corrida de payloads idênticos em paralelo**, correlação ecoada, e o [isolamento com o broker fora](#nfr-01--o-registro-sobrevive-à-queda-da-consolidação) |
| `Consolidation.UnitTests` | Aplicação do evento na projeção e a regra "dia sem lançamentos ⇒ zeros" |
| `Consolidation.IntegrationTests` | Consulta, cache com proteção contra estouro simultâneo, rate limit, health checks e **concorrência real no upsert** |
| `Consistency.IntegrationTests` | Anti-drift: o saldo recomputado do ledger bate com o incremental da projeção, inclusive sob reentregas e consumo fora de ordem |

**Quatro testes exigem PostgreSQL** — os de concorrência real (upsert simultâneo do saldo e corrida de payloads idênticos), que o SQLite não reproduz porque serializa as escritas. Eles se **pulam sozinhos** quando não há banco alcançável, e o `dotnet test` segue verde sem Docker. Para executá-los de verdade, com o compose no ar:

```bash
set -a && source .env && set +a && dotnet test
```

O CI faz exatamente isso: sobe um serviço PostgreSQL e roda a suíte inteira com a conexão no ambiente.

## Rodar fora do compose

As APIs não trazem endereço nem credencial embutidos: banco e broker vêm do ambiente.

```bash
set -a && source .env && set +a

dotnet run --project src/Transactions.Api    # http://localhost:5001
dotnet run --project src/Consolidation.Api   # http://localhost:5002
```

As mesmas variáveis (`ConnectionStrings__Ledger`, `ConnectionStrings__Consolidation`, `RabbitMq__Uri`) são lidas pelos comandos do `dotnet ef`.

## Observabilidade e rastreabilidade

`/health` reporta cada dependência verificada, e os status são opinativos de propósito:

| Situação | Transactions | Consolidation |
|---|---|---|
| Tudo no ar | `200 Healthy` | `200 Healthy` |
| Broker fora | `200 Degraded` — segue registrando lançamentos, que é o NFR-01 | `503` — sem consumo, os saldos param de convergir |
| Banco fora | `503` | `503` |

Tirar do balanceador um serviço que continua aceitando lançamentos seria puni-lo por estar funcionando.

Toda requisição carrega um `X-Correlation-Id` (gerado se ausente, sempre devolvido). O id acompanha o lançamento até o reflexo no saldo, **no outro serviço**:

```bash
docker compose logs transactions-api consolidation-api | grep "<seu-correlation-id>"
```

Os logs saem em JSON estruturado (Serilog), com `CorrelationId` como propriedade — o mesmo formato em todos os ambientes.

## Limitações conhecidas

Registradas porque conhecê-las vale mais do que escondê-las:

1. **Janela de perda entre o commit e a publicação.** Se o broker estiver fora, ou o processo morrer exatamente entre gravar e publicar, o evento daquele lançamento pode nunca chegar à consolidação — o lançamento fica no ledger, mas o saldo não o reflete. Há retry com backoff no publish, mas isso reduz a janela, não a fecha. O **outbox transacional** é a correção definitiva e está entre as melhorias futuras. O ledger continua íntegro: a fonte da verdade nunca perde nada.
2. **Os testes de integração usam SQLite.** É o que mantém `dotnet test` verde sem Docker, ao custo de duas infidelidades: o provider ignora schemas (a separação `ledger`/`consolidation` só é exercitada contra o PostgreSQL real) e guarda `decimal` como texto. Regras de negócio e contratos são validados ali; concorrência real exige o PostgreSQL, e por isso aqueles quatro testes são explicitamente marcados.
3. **O transporte RabbitMQ não tem teste automatizado.** A lógica de consumo — dedupe e incremento — vive num handler isolado do transporte e é testada sem Docker; o consumer em si é verificado contra o compose e pela demo de resiliência. Testcontainers fecharia essa lacuna.
4. **Migrations são aplicadas no start** em `Development`, que é como o compose roda. É conveniente para demonstração e não é prática para produção, onde a migration é um passo de deploy próprio.
5. **A janela de idempotência é de processo.** Ela vive na memória da instância da Transactions API. Com mais de uma instância atrás de um balanceador, o mesmo payload pode cair em instâncias diferentes e virar dois lançamentos dentro da janela — o índice único no PostgreSQL continua impedindo a duplicata da *mesma chave*, mas as chaves derivadas em instâncias distintas são diferentes. Migrar a janela para Redis fecha isso e está entre as melhorias futuras. Reiniciar o processo tem o mesmo efeito: a janela recomeça vazia.
6. **O cache é de processo.** Com múltiplas instâncias do Consolidation, cada uma teria o seu, e a defasagem de leitura seria o TTL de 5 s por instância. Cache distribuído só se justifica quando houver mais de uma.
7. **Os números de carga são de uma máquina.** Foram medidos localmente, com o gerador de carga disputando CPU com os serviços. Servem para calibrar e comparar, não como capacidade de produção.
8. **Sem autenticação e single-tenant**, como o enunciado descreve. Um único lojista, nenhuma noção de usuário.

## Melhorias futuras

- **Outbox transacional** com relay dedicado, fechando a janela da limitação 1.
- **Dead-letter queue** com política de retry e reprocessamento, para eventos que falham repetidamente.
- **Testcontainers** no CI, validando schemas, SQL atômico e o transporte real.
- **Endpoint de reconciliação contábil** — o recompute que hoje é teste, exposto sob demanda para auditoria.
- **Saldo acumulado** (carrying balance) além do resultado líquido diário, e paginação no `GET /transactions`.
- **Plano de contas configurável e relatórios por conta** (DRE simplificada) — evolução natural do ledger de partidas dobradas.
- **Distinção entre competência e caixa**, com data de liquidação.
- **Janela de idempotência no Redis** (`SET fingerprint chave NX EX 30`), substituindo a implementação em memória por trás da porta `IIdempotencyKeyStore` — é o que torna a derivação correta com múltiplas instâncias da Transactions API.
- **Quorum queues** para operação em cluster, e cache distribuído para múltiplas instâncias.
- **OpenTelemetry** com tracing distribuído, sucedendo o Correlation ID artesanal.
- **Autenticação e multi-tenancy**, quando deixar de ser um único lojista — o identificador do lojista passaria a compor o `fingerprint` da idempotência, isolando a janela por conta.
- **Versionamento do contrato de eventos** via schema registry ou pacote NuGet.
