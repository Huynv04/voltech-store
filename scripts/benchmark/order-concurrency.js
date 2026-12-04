import http from 'k6/http';
import exec from 'k6/execution';
import { sleep } from 'k6';
import { Counter, Trend } from 'k6/metrics';

const buyers = 20;
const base = __ENV.BASE_URL || 'http://127.0.0.1:5249';
const productId = Number(__ENV.PRODUCT_ID);
const runId = __ENV.RUN_ID;
const accepted = new Counter('checkout_created');
const outOfStock = new Counter('checkout_out_of_stock');
const unexpected = new Counter('checkout_unexpected');
const launchOffset = new Trend('checkout_launch_offset_ms');
const checkoutStatuses = http.expectedStatuses(201, 409);

export const options = {
  scenarios: { checkout: { executor: 'per-vu-iterations', vus: buyers, iterations: 1, maxDuration: '20s' } },
  thresholds: {
    iterations: ['count==20'], checkout_created: ['count==1'],
    checkout_out_of_stock: ['count==19'], checkout_unexpected: ['count==0'],
    checkout_launch_offset_ms: ['max<250'],
  },
};

function post(path, body, token, responseCallback) {
  const headers = { 'Content-Type': 'application/json' };
  if (token) headers.Authorization = `Bearer ${token}`;
  return http.post(`${base}${path}`, JSON.stringify(body), { headers, timeout: '10s', responseCallback });
}

export function setup() {
  if (!/^http:\/\/(127\.0\.0\.1|localhost):\d+$/.test(base) ||
      !/^[a-f0-9]{32}$/.test(runId || '') || !Number.isSafeInteger(productId) || productId < 1) {
    throw new Error('Use the local benchmark runner to create an isolated fixture.');
  }
  const fixture = http.get(`${base}/api/products/${productId}`);
  if (fixture.status !== 200 || fixture.json('slug') !== `k6-order-${runId}` || fixture.json('stockQuantity') !== 1) {
    throw new Error('The API must point to the benchmark database and serve the stock-one fixture.');
  }

  const tokens = [];
  const password = `Bench-${runId}`;
  for (let i = 0; i < buyers; i++) {
    const account = post('/api/auth/register', {
      email: `k6-${runId}-${i}@example.test`, fullName: 'Benchmark Customer',
      phoneNumber: '0900000000', password, confirmPassword: password,
    });
    if (account.status !== 201 || !account.json('accessToken')) {
      throw new Error(`Registration ${i} failed with HTTP ${account.status}.`);
    }
    const token = account.json('accessToken');
    const cart = post('/api/cart/items', { productId, quantity: 1 }, token);
    if (cart.status !== 200 || cart.json('totalQuantity') !== 1) {
      throw new Error(`Cart ${i} failed with HTTP ${cart.status}.`);
    }
    tokens.push(token);
  }
  return { tokens, fireAt: Date.now() + 3000 };
}

export default function ({ tokens, fireAt }) {
  const delay = fireAt - Date.now();
  if (delay > 0) sleep(delay / 1000);
  launchOffset.add(Math.max(0, Date.now() - fireAt));
  const response = post('/api/orders', {
    receiverName: 'Benchmark Customer', receiverPhone: '0900000000',
    shippingAddress: 'Benchmark address, local testing', paymentMethod: 'COD',
  }, tokens[exec.scenario.iterationInTest], checkoutStatuses);
  const created = response.status === 201;
  const rejected = response.status === 409 && response.json('title') === 'Hết hàng';
  accepted.add(Number(created));
  outOfStock.add(Number(rejected));
  unexpected.add(Number(!created && !rejected));
}
