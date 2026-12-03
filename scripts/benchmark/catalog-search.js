import http from 'k6/http';
import { check } from 'k6';

const baseUrl = (__ENV.BASE_URL || 'http://127.0.0.1:5238').replace(/\/$/, '');
const searchTerm = __ENV.SEARCH_TERM || 'ThinkPad';
const categoryId = Number(__ENV.CATEGORY_ID || '1');
const url = `${baseUrl}/api/products?searchTerm=${encodeURIComponent(searchTerm)}&categoryId=${categoryId}&minPrice=100`;

export const options = {
  scenarios: {
    catalog_search: {
      executor: 'constant-arrival-rate',
      rate: Number(__ENV.SEARCH_RATE || '30'),
      timeUnit: '1s',
      duration: __ENV.SEARCH_DURATION || '30s',
      preAllocatedVUs: 15,
      maxVUs: 30,
    },
  },
  summaryTrendStats: ['avg', 'med', 'p(95)', 'p(99)', 'max'],
  thresholds: {
    'http_req_duration{phase:measured}': ['p(95)<200'],
    'http_req_failed{phase:measured}': ['rate==0'],
    checks: ['rate==1'],
    dropped_iterations: ['count<1'],
  },
};

export function setup() {
  for (let i = 0; i < 10; i++) {
    const response = http.get(url, { tags: { phase: 'warmup' } });
    if (response.status !== 200 || response.json('totalCount') < 1 || !response.json('items')?.length) {
      throw new Error('Query warm-up did not return products. Check Benchmark seed, category and search term.');
    }
  }
}

export default function () {
  const response = http.get(url, { tags: { phase: 'measured' }, timeout: '5s' });
  check(response, {
    'catalog response is HTTP 200': (r) => r.status === 200,
    'catalog page contains items': (r) => r.status === 200 && r.json('items')?.length > 0,
  });
}
