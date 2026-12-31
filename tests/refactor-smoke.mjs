import assert from 'node:assert/strict';
import { randomUUID } from 'node:crypto';
const root = process.env.NEP_API_URL ?? 'http://127.0.0.1:5193';
async function call(path, method = 'GET', data, token, extra = {}) {
  const response = await fetch(root + path, { method, headers: { 'Content-Type': 'application/json', ...(token ? { Authorization: `Bearer ${token}` } : {}), ...extra }, ...(data === undefined ? {} : { body: JSON.stringify(data) }) });
  return { status: response.status, data: await response.json().catch(() => null) };
}
const register = await call('/api/auth/register', 'POST', { email: `refactor-${randomUUID()}@example.test`, password: `Test-${randomUUID()}!`, displayName: 'Refactor test' });
assert.equal(register.status, 200);
const token = register.data.accessToken;
assert.equal((await call('/api/auth/me')).status, 401);
const me = await call('/api/auth/me', 'GET', undefined, token);
assert.equal(me.status, 200); assert.equal(me.data.id, register.data.user.id);
const empty = await call('/api/books/me/quick-draft/text', 'POST', { text: '  ' }, token);
assert.equal(empty.status, 400); assert.equal(empty.data.code, 'invalid_text');
const noKey = await call('/api/books/me/quick-draft/text', 'POST', { text: 'ăn trưa 45000' }, token);
assert.equal(noKey.status, 503); assert.equal(noKey.data.code, 'ai_not_configured');
const dashboard = await call('/api/dashboard', 'GET', undefined, token);
assert.equal(dashboard.status, 200); assert.equal(dashboard.data.transactionCount, 0);
assert.equal((await call('/api/auth/logout', 'POST', {}, token, { 'X-Session-Request': '1' })).status, 204);
assert.equal((await call('/api/auth/me', 'GET', undefined, token)).status, 401);
console.log('PASS profile, quick draft validation, missing key, no write and revoked session');
