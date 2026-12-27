import assert from 'node:assert/strict';
import { randomUUID } from 'node:crypto';
const base = process.env.NEP_API_URL ?? 'http://127.0.0.1:5098';
const today = new Date(Date.now() + 7 * 3600000).toISOString().slice(0, 10);
async function call(token, path, method = 'GET', data) {
  const r = await fetch(base + path, { method, headers: { 'Content-Type': 'application/json', ...(token ? { Authorization: `Bearer ${token}` } : {}) }, ...(data === undefined ? {} : { body: JSON.stringify(data) }) });
  const body = await r.text();
  return { status: r.status, data: body ? JSON.parse(body) : null };
}
async function expect(promise, status, code) {
  const result = await promise;
  assert.equal(result.status, status, JSON.stringify(result));
  if (code) assert.equal(result.data?.code, code);
  return result.data;
}
async function register() {
  const email = `family-${randomUUID()}@example.test`;
  const result = await expect(call(null, '/api/auth/register', 'POST', {
    email, password: `Test-${randomUUID()}!`, displayName: 'Test'
  }), 200);
  return { email, token: result.accessToken };
}
const owner = await register(), editor = await register(), viewer = await register(), outsider = await register();
const root = '/api/family-books';
await expect(call(null, root), 401);
const create = { operationId: randomUUID(), name: 'Gia đình' };
const book = await expect(call(owner.token, root, 'POST', create), 201);
assert.equal(book.role, 'Owner');
const replayBook = await expect(call(owner.token, root, 'POST', create), 200);
assert.equal(replayBook.id, book.id); assert.equal(replayBook.replayed, true);
await expect(call(owner.token, root, 'POST', { ...create, name: 'Tên khác' }), 409, 'operation_conflict');
const path = `${root}/${book.id}`;
await expect(call(outsider.token, `${path}/members`), 404, 'family_not_found');
await expect(call(outsider.token, `${path}/transactions`), 404, 'family_not_found');
await expect(call(outsider.token, `${path}/members`, 'POST', { email: viewer.email, role: 'Viewer' }), 404, 'family_not_found');
await expect(call(owner.token, `${path}/members`, 'POST', { email: editor.email, role: 'Owner' }), 400, 'invalid_family_role');
await expect(call(owner.token, `${path}/members`, 'POST', { email: owner.email, role: 'Viewer' }), 409, 'already_owner');
await expect(call(owner.token, `${path}/members`, 'POST', { email: editor.email, role: 'Editor' }), 204);
await expect(call(owner.token, `${path}/members`, 'POST', { email: viewer.email, role: 'Viewer' }), 204);
await expect(call(owner.token, `${path}/members`, 'POST', { email: viewer.email, role: 'Viewer' }), 409, 'member_exists');
await expect(call(editor.token, `${path}/members`, 'POST', { email: outsider.email, role: 'Editor' }), 403, 'owner_required');
await expect(call(viewer.token, `${path}/members`, 'POST', { email: outsider.email, role: 'Editor' }), 403, 'owner_required');
assert.equal((await expect(call(owner.token, `${path}/members`), 200)).length, 3);
assert.equal((await expect(call(editor.token, root), 200))[0].role, 'Editor');
assert.equal((await expect(call(viewer.token, root), 200))[0].role, 'Viewer');
assert.equal((await expect(call(outsider.token, root), 200)).length, 0);
const payload = { operationId: randomUUID(), kind: 'Expense', amountVnd: 45000, occurredOn: today, note: 'Ăn trưa' };
await expect(call(viewer.token, `${path}/transactions`, 'POST', payload), 403, 'write_forbidden');
await expect(call(outsider.token, `${path}/transactions`, 'POST', payload), 404, 'family_not_found');
const row = await expect(call(editor.token, `${path}/transactions`, 'POST', payload), 201);
const replay = await expect(call(editor.token, `${path}/transactions`, 'POST', payload), 200);
assert.equal(replay.id, row.id); assert.equal(replay.replayed, true);
await expect(call(editor.token, `${path}/transactions`, 'POST', { ...payload, amountVnd: 46000 }), 409, 'operation_conflict');
await expect(call(owner.token, `${path}/transactions`, 'POST', payload), 409, 'operation_conflict');
await expect(call(owner.token, `${path}/transactions`, 'POST', { ...payload, operationId: randomUUID(), amountVnd: 0 }), 400, 'invalid_amount');
await expect(call(owner.token, `${path}/transactions`, 'POST', { ...payload, operationId: randomUUID(), kind: 'Unknown' }), 400, 'invalid_transaction_kind');
const raceInput = { ...payload, operationId: randomUUID(), kind: 'Income', amountVnd: 100000 };
const race = await Promise.all([1, 2].map(() => call(owner.token, `${path}/transactions`, 'POST', raceInput)));
assert.deepEqual(race.map(x => x.status).sort(), [200, 201]);
assert.equal(race[0].data.id, race[1].data.id);
const visible = await expect(call(viewer.token, `${path}/transactions`), 200);
assert.equal(visible.length, 2);
const personal = await expect(call(owner.token, '/api/dashboard'), 200);
assert.equal(personal.transactionCount, 0);
console.log('PASS family roles, isolation, retries, concurrency, validation, and personal book');
