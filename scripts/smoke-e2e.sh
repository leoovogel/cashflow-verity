#!/usr/bin/env bash
#
# Smoke de ponta a ponta: registra um lançamento na Transactions.Api e aguarda o saldo
# do dia refletir o valor no relatório da Consolidation.Api, dentro do prazo do critério 4
# do DoD. Falha se a convergência não acontecer — inclusive quando o consumidor está
# fora do ar.
#
# O prazo cobre o trajeto inteiro: publicação, consumo, gravação da projeção e expiração
# do cache de leitura do endpoint de saldo.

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
TIMEOUT_SECONDS="${SMOKE_TIMEOUT_SECONDS:-15}"

AMOUNT="123.45"
ACCOUNTING_DAY="$(TZ=America/Sao_Paulo date +%F)"

if command -v uuidgen >/dev/null 2>&1; then
    CORRELATION_ID="$(uuidgen | tr '[:upper:]' '[:lower:]')"
else
    CORRELATION_ID="$(python3 -c 'import uuid; print(uuid.uuid4())')"
fi

fail() {
    printf '\n✗ %s\n' "$1" >&2
    exit 1
}

balance_of_the_day() {
    curl -sf "$CONSOLIDATION_URL/api/daily-balance/$ACCOUNTING_DAY" 2>/dev/null \
        | sed -n 's/.*"balance":\([-0-9.]*\).*/\1/p'
}

equals() {
    awk -v left="$1" -v right="$2" 'BEGIN { exit !((left + 0) == (right + 0)) }'
}

printf 'Smoke de ponta a ponta\n'
printf '  Transactions ..... %s\n' "$TRANSACTIONS_URL"
printf '  Consolidation .... %s\n' "$CONSOLIDATION_URL"
printf '  Dia contábil ..... %s\n' "$ACCOUNTING_DAY"
printf '  Correlation Id ... %s\n' "$CORRELATION_ID"
printf '  Prazo ............ %ss\n\n' "$TIMEOUT_SECONDS"

curl -sf -o /dev/null "$TRANSACTIONS_URL/api/transactions?date=$ACCOUNTING_DAY" \
    || fail "Transactions.Api não respondeu em $TRANSACTIONS_URL."

curl -sf -o /dev/null "$CONSOLIDATION_URL/api/daily-balance/$ACCOUNTING_DAY" \
    || fail "Consolidation.Api não respondeu em $CONSOLIDATION_URL."

BEFORE="$(balance_of_the_day)"
printf 'Saldo antes ........ %s\n' "$BEFORE"

HEADERS="$(mktemp)"
trap 'rm -f "$HEADERS"' EXIT

HTTP_CODE="$(curl -s -o /dev/null -D "$HEADERS" -w '%{http_code}' \
    -X POST "$TRANSACTIONS_URL/api/transactions" \
    -H 'Content-Type: application/json' \
    -H "X-Correlation-Id: $CORRELATION_ID" \
    -d "{\"type\":\"Credit\",\"amount\":$AMOUNT,\"date\":\"$ACCOUNTING_DAY\",\"description\":\"Smoke de ponta a ponta (${CORRELATION_ID:0:8})\"}")"

[[ "$HTTP_CODE" == "201" ]] || fail "POST /api/transactions respondeu $HTTP_CODE; esperado 201."

grep -qi "^x-correlation-id: $CORRELATION_ID" "$HEADERS" \
    || fail "A resposta do POST não ecoou o X-Correlation-Id enviado."

printf 'Lançamento ......... %s de crédito registrado (201)\n' "$AMOUNT"

EXPECTED="$(awk -v before="$BEFORE" -v amount="$AMOUNT" 'BEGIN { printf "%.2f", before + amount }')"
printf 'Saldo esperado ..... %s\n\n' "$EXPECTED"

STARTED_AT="$(date +%s)"
DEADLINE=$((STARTED_AT + TIMEOUT_SECONDS))

while true; do
    CURRENT="$(balance_of_the_day)"

    if equals "$CURRENT" "$EXPECTED"; then
        printf '✓ Saldo convergiu para %s em %ss (prazo de %ss).\n' \
            "$CURRENT" "$(($(date +%s) - STARTED_AT))" "$TIMEOUT_SECONDS"
        exit 0
    fi

    if (($(date +%s) >= DEADLINE)); then
        fail "Saldo não convergiu em ${TIMEOUT_SECONDS}s — parou em ${CURRENT:-sem resposta}, esperado $EXPECTED. O consumidor do Consolidation está no ar?"
    fi

    sleep 0.5
done
