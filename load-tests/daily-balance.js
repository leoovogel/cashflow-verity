// Prova do NFR-02: o relatório de saldo diário sustenta 50 requisições por segundo
// com perda máxima de 5%. A perda é medida como qualquer resposta que não seja 200 —
// o 429 do rate limiter conta como perda, porque é rejeição, ainda que controlada.
//
// Uso:
//   ACCOUNTING_DAY=$(TZ=America/Sao_Paulo date +%F) k6 run load-tests/daily-balance.js
//
// Parâmetros (variáveis de ambiente):
//   CONSOLIDATION_URL  endereço da Consolidation.Api      (http://localhost:5002)
//   ACCOUNTING_DAY     dia consultado                     (hoje em UTC)
//   RATE               requisições por segundo            (50)
//   DURATION           duração do platô                   (60s)
//   COLD               uma data distinta por requisição   (false)
//
// COLD=true mede o pior caso: nenhuma requisição aproveita o cache, e toda leitura
// chega ao banco.

import http from 'k6/http';
import exec from 'k6/execution';
import { check } from 'k6';
import { Rate } from 'k6/metrics';

const consolidationUrl = __ENV.CONSOLIDATION_URL || 'http://localhost:5002';
const accountingDay = __ENV.ACCOUNTING_DAY || new Date().toISOString().slice(0, 10);
const requestsPerSecond = Number(__ENV.RATE || 50);
const duration = __ENV.DURATION || '60s';
const coldCache = (__ENV.COLD || 'false') === 'true';

const served = new Rate('balance_served');
const rateLimited = new Rate('balance_rate_limited');
const failed = new Rate('balance_failed');

export const options = {
    scenarios: {
        daily_balance: {
            executor: 'constant-arrival-rate',
            rate: requestsPerSecond,
            timeUnit: '1s',
            duration: duration,
            preAllocatedVUs: Math.max(20, requestsPerSecond),
            maxVUs: Math.max(200, requestsPerSecond * 4),
        },
    },
    thresholds: {
        balance_served: ['rate>=0.95'],
        balance_failed: ['rate==0'],
        http_req_duration: ['p(95)<1000'],
    },
};

function dateOfThisRequest() {
    if (!coldCache) {
        return accountingDay;
    }

    const day = new Date(`${accountingDay}T00:00:00Z`);
    day.setUTCDate(day.getUTCDate() - exec.scenario.iterationInTest - 1);

    return day.toISOString().slice(0, 10);
}

export default function () {
    const response = http.get(`${consolidationUrl}/api/daily-balance/${dateOfThisRequest()}`, {
        tags: { name: 'GET /api/daily-balance/{date}' },
    });

    served.add(response.status === 200);
    rateLimited.add(response.status === 429);
    failed.add(response.status >= 500 || response.status === 0);

    check(response, {
        'saldo do dia servido': (r) => r.status === 200,
    });
}
