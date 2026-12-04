import assert from 'node:assert/strict';
import { once } from 'node:events';

const base = new URL(process.env.SMOKE_URL || 'http://127.0.0.1:8080');
assert.ok(['127.0.0.1', 'localhost'].includes(base.hostname), 'Use a local Compose demo stack.');

async function request(path, options, expected = 200) {
  const response = await fetch(new URL(path, base), { ...options, signal: AbortSignal.timeout(5000) });
  assert.equal(response.status, expected, path);
  return response;
}

assert.equal(await (await request('/health')).text(), 'Healthy');
assert.match(await (await request('/account/orders')).text(), /<app-root>/);
const page = await (await request('/api/products')).json();
assert.ok(page.totalCount >= 20, 'Compose demo catalog must be seeded.');
await request('/orderHub/negotiate?negotiateVersion=1', { method: 'POST' }, 401);

const login = await request('/api/auth/login', {
  method: 'POST',
  headers: { 'Content-Type': 'application/json' },
  body: JSON.stringify({ email: 'admin@volttech.vn', password: 'Admin@123' }),
});
const { accessToken } = await login.json();
assert.ok(accessToken);
const hub = new URL('/orderHub', base);
hub.protocol = hub.protocol === 'https:' ? 'wss:' : 'ws:';
hub.searchParams.set('access_token', accessToken);
const socket = new WebSocket(hub);
const signal = AbortSignal.timeout(5000);
try {
  await once(socket, 'open', { signal });
  const message = once(socket, 'message', { signal });
  socket.send('{"protocol":"json","version":1}\x1e');
  const [event] = await message;
  const [handshake] = String(event.data).split('\x1e');
  assert.deepEqual(JSON.parse(handshake), {});
} finally {
  socket.close();
}

console.log('Compose smoke passed: health, Angular deep link, catalog, anonymous rejection and authenticated SignalR WebSocket.');
