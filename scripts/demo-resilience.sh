 #!/usr/bin/env bash
#
# Demonstração executável do NFR-01: o serviço de lançamentos continua operante mesmo
# com o serviço de consolidação fora do ar, e o saldo converge sozinho quando ele volta.
#
# O roteiro é o do critério 5 do DoD: derruba o container do Consolidation, registra
# lançamentos que precisam continuar respondendo 201, mostra a fila durável acumulando
# os eventos, religa o serviço e faz polling até o saldo refletir tudo o que foi lançado
# durante a queda — sem nenhuma intervenção manual.
#
# A queda é feita com `stop -t 0` (SIGKILL imediato, sem shutdown gracioso). Um
# `docker compose kill` seria equivalente, mas a política `restart: unless-stopped`
# religaria o container na hora e tiraria o controle da janela de indisponibilidade.
#
# Parâmetros (variáveis de ambiente):
#   DEMO_LAUNCHES          lançamentos durante a queda            (5)
#   DEMO_AMOUNT            valor de cada lançamento               (10.00)
#   DEMO_TIMEOUT_SECONDS   prazo para o saldo convergir ao voltar (60)

set -euo pipefail

cd "$(dirname "${BASH_SOURCE[0]}")/.."

if [[ -f .env ]]; then
    set -a
    # shellcheck disable=SC1091
    source .env
    set +a
fi

TRANSACTIONS_URL="${TRANSACTIONS_API_URL:-http://localhost:${TRANSACTIONS_API_PORT:-5001}}"
CONSOLIDATION_URL="${CONSOLIDATION_API_URL:-http://localhost:${CONSOLIDATION_API_PORT:-5002}}"
MANAGEMENT_URL="http://localhost:${RABBITMQ_MANAGEMENT_PORT:-15672}"
SERVICE="consolidation-api"
QUEUE="transactions.registered"

LAUNCHES="${DEMO_LAUNCHES:-5}"
AMOUNT="${DEMO_AMOUNT:-10.00}"
TIMEOUT_SECONDS="${DEMO_TIMEOUT_SECONDS:-60}"
QUEUE_STATS_TIMEOUT_SECONDS=10

ACCOUNTING_DAY="$(TZ=America/Sao_Paulo date +%F)"

if command -v uuidgen >/dev/null 2>&1; then
    CORRELATION_ID="$(uuidgen | tr '[:upper:]' '[:lower:]')"
else
    CORRELATION_ID="$(python3 -c 'import uuid; print(uuid.uuid4())')"
fi

RUN_TAG="${CORRELATION_ID:0:8}"
SERVICE_IS_DOWN=0

fail() {
    printf '\n✗ %s\n' "$1" >&2
    exit 1
}

restore_service() {
    if ((SERVICE_IS_DOWN)); then
        printf '\nReligando %s para deixar o ambiente como estava...\n' "$SERVICE"
        docker compose start "$SERVICE" >/dev/null 2>&1 || true
    fi
}

trap restore_service EXIT

balance_of_the_day() {
    { curl -sf "$CONSOLIDATION_URL/api/daily-balance/$ACCOUNTING_DAY" 2>/dev/null \
        | sed -n 's/.*"balance":\([-0-9.]*\).*/\1/p'; } || true
}

queued_messages() {
    { curl -sf -u "${RABBITMQ_USER:-cashflow}:${RABBITMQ_PASSWORD:-cashflow}" \
        "$MANAGEMENT_URL/api/queues/%2F/$QUEUE" 2>/dev/null \
        | grep -o '"messages":[0-9]*' | head -1 | cut -d: -f2; } || true
}

queue_depth_reaching() {
    local expected="$1"
    local deadline=$(($(date +%s) + QUEUE_STATS_TIMEOUT_SECONDS))
    local depth

    while true; do
        depth="$(queued_messages)"

        if [[ -n "$depth" ]] && ((depth >= expected)); then
            break
        fi

        if (($(date +%s) >= deadline)); then
            break
        fi

        sleep 0.5
    done

    printf '%s' "${depth:-}"
}

equals() {
    awk -v left="$1" -v right="$2" 'BEGIN { exit !((left + 0) == (right + 0)) }'
}

printf 'Demonstração de resiliência (NFR-01)\n'
printf '  Transactions ..... %s\n' "$TRANSACTIONS_URL"
printf '  Consolidation .... %s\n' "$CONSOLIDATION_URL"
printf '  Dia contábil ..... %s\n' "$ACCOUNTING_DAY"
printf '  Correlation Id ... %s\n' "$CORRELATION_ID"
printf '  Lançamentos ...... %s de %s durante a queda\n' "$LAUNCHES" "$AMOUNT"
printf '  Prazo .............%ss para convergir ao voltar\n\n' "$TIMEOUT_SECONDS"

command -v docker >/dev/null 2>&1 || fail "docker não está disponível; esta demonstração roda contra o docker compose."

docker compose ps --status running --format '{{.Service}}' 2>/dev/null | grep -qx "$SERVICE" \
    || fail "O serviço $SERVICE não está rodando pelo compose. Suba o ambiente com 'docker compose up -d'."

curl -sf -o /dev/null "$TRANSACTIONS_URL/api/transactions?date=$ACCOUNTING_DAY" \
    || fail "Transactions.Api não respondeu em $TRANSACTIONS_URL."

BEFORE="$(balance_of_the_day)"
[[ -n "$BEFORE" ]] || fail "Consolidation.Api não respondeu em $CONSOLIDATION_URL."

printf '1. Saldo antes da queda ......... %s\n\n' "$BEFORE"

printf '2. Derrubando %s...\n' "$SERVICE"
docker compose stop -t 0 "$SERVICE" >/dev/null 2>&1 || fail "Não foi possível parar o $SERVICE."
SERVICE_IS_DOWN=1

if curl -sf -o /dev/null --max-time 3 "$CONSOLIDATION_URL/api/daily-balance/$ACCOUNTING_DAY" 2>/dev/null; then
    fail "O $SERVICE continuou respondendo depois de derrubado; a demonstração não prova nada assim."
fi

printf '   Consolidation fora do ar (consulta de saldo indisponível).\n\n'

printf '3. Registrando %s lançamentos com a consolidação fora...\n' "$LAUNCHES"

for ((launch = 1; launch <= LAUNCHES; launch++)); do
    HTTP_CODE="$(curl -s -o /dev/null -w '%{http_code}' \
        -X POST "$TRANSACTIONS_URL/api/transactions" \
        -H 'Content-Type: application/json' \
        -H "X-Correlation-Id: $CORRELATION_ID" \
        -d "{\"type\":\"Credit\",\"amount\":$AMOUNT,\"date\":\"$ACCOUNTING_DAY\",\"description\":\"Lançamento $launch durante a queda ($RUN_TAG)\"}")"

    [[ "$HTTP_CODE" == "201" ]] \
        || fail "O lançamento $launch respondeu $HTTP_CODE com a consolidação fora; o NFR-01 exige 201."

    printf '   Lançamento %s/%s ............... 201\n' "$launch" "$LAUNCHES"
done

QUEUED="$(queue_depth_reaching "$LAUNCHES")"

if [[ -n "$QUEUED" ]]; then
    printf '\n4. Fila durável %s .... %s mensagens aguardando consumo\n' "$QUEUE" "$QUEUED"
    printf '   Nada se perdeu: as mensagens são persistentes e a fila é durável.\n\n'
else
    printf '\n4. Fila durável %s .... profundidade indisponível (management do RabbitMQ fora de alcance)\n\n' "$QUEUE"
fi

EXPECTED="$(awk -v before="$BEFORE" -v amount="$AMOUNT" -v launches="$LAUNCHES" \
    'BEGIN { printf "%.2f", before + (amount * launches) }')"

printf '5. Religando %s...\n' "$SERVICE"
docker compose start "$SERVICE" >/dev/null 2>&1 || fail "Não foi possível religar o $SERVICE."
SERVICE_IS_DOWN=0

printf '   Saldo esperado após o catch-up .. %s\n\n' "$EXPECTED"
printf '6. Aguardando a convergência...\n'

STARTED_AT="$(date +%s)"
DEADLINE=$((STARTED_AT + TIMEOUT_SECONDS))

while true; do
    CURRENT="$(balance_of_the_day)"

    if [[ -n "$CURRENT" ]] && equals "$CURRENT" "$EXPECTED"; then
        ELAPSED=$(($(date +%s) - STARTED_AT))

        printf '\n✓ O saldo convergiu sozinho para %s em %ss.\n' "$CURRENT" "$ELAPSED"
        printf '  Nenhum lançamento foi recusado com a consolidação fora, e nenhum evento se perdeu.\n\n'
        printf '  Rastro dos lançamentos nos dois serviços:\n'
        printf '    docker compose logs transactions-api consolidation-api | grep %s\n' "$CORRELATION_ID"

        exit 0
    fi

    if (($(date +%s) >= DEADLINE)); then
        fail "O saldo não convergiu em ${TIMEOUT_SECONDS}s — parou em ${CURRENT:-sem resposta}, esperado $EXPECTED."
    fi

    sleep 0.5
done
