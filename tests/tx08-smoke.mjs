import assert from 'node:assert/strict';
import { randomUUID } from 'node:crypto';

const base = process.env.NEP_API_URL ?? 'http://127.0.0.1:5088';
const tx = '/api/books/me/transactions';
const cats = '/api/books/me/categories';
const day = offset => new Date(Date.now() + (7 + 24 * offset) * 3600000).toISOString().slice(0, 10);
const today = day(0);
const yesterday = day(-1);

async function call(token, path, method = 'GET', body) {
  const response = await fetch(base + path, {
    method,
    headers: {
      ...(token && { Authorization: `Bearer ${token}` }),
      ...(body && { 'Content-Type': 'application/json' }),
    },
    body: JSON.stringify(body),
  });
  const text = await response.text();
  return { status: response.status, data: text ? JSON.parse(text) : null };
}

async function expect(request, status, code) {
  const result = await request;
  assert.equal(result.status, status, `HTTP ${result.status} (${result.data?.code}) expected ${status}`);
  if (code) assert.equal(result.data.code, code);
  return result.data;
}

async function register() {
  const { accessToken } = await expect(call(null, '/api/auth/register', 'POST', {
    email: `tx08-${randomUUID()}@example.test`, displayName: 'TX08', password: `Test-${randomUUID()}!`,
  }), 200);
  const categories = await expect(call(accessToken, cats), 200);
  return {
    token: accessToken,
    expense: categories.find(c => c.kind === 'Expense').id,
    income: categories.find(c => c.kind === 'Income').id,
  };
}

async function dashboard(user, income, expense, balance, rows) {
  const d = await expect(call(user.token, '/api/dashboard'), 200);
  assert.deepEqual([d.income, d.expense, d.difference, d.currentBalanceVnd, d.transactionCount],
    [income, expense, income - expense, balance, rows.length]);
  const history = await expect(call(user.token, tx), 200);
  const view = items => items.map(x => [x.id, x.version, x.amountVnd, x.occurredOn, x.categoryId, x.kind, x.note])
    .sort((x, y) => x[0].localeCompare(y[0]));
  assert.deepEqual(view(d.transactions), view(rows));
  assert.deepEqual(view(history.items), view(rows));
}

const a = await register();
const b = await register();
await expect(call(a.token, '/api/books/me/opening-balance', 'PUT', {
  operationId: randomUUID(), openingAmountVnd: 1000000, trackingStartOn: today,
}), 200);
const other = await expect(call(a.token, cats, 'POST', {
  operationId: randomUUID(), kind: 'Expense', name: 'Ăn trưa',
}), 201);
const input = { operationId: randomUUID(), categoryId: a.expense, amountVnd: 45000, occurredOn: today };
const salary = { ...input, operationId: randomUUID(), categoryId: a.income, amountVnd: 200000 };
const cost = await expect(call(a.token, tx, 'POST', input), 201);
const pay = await expect(call(a.token, tx + '/income', 'POST', salary), 201);
assert.equal(cost.version, 1);
assert.equal(pay.version, 1);
assert.equal((await expect(call(a.token, tx + '/income', 'POST', salary), 200)).replayed, true);
await dashboard(a, 200000, 45000, 1155000, [cost, pay]);
const path = tx + '/' + cost.id;
const payPath = tx + '/' + pay.id;
const edit = { version: 1, categoryId: other.id, amountVnd: 60000, occurredOn: today, note: '  Phở  ' };
for (const [token, status] of [[null, 401], [b.token, 404]]) {
  await expect(call(token, path), status);
  await expect(call(token, path, 'PUT', edit), status);
  await expect(call(token, path + '?version=1', 'DELETE'), status);
}
await dashboard(b, 0, 0, null, []);
for (const [patch, status, code] of [
  [{ version: undefined }, 400, 'invalid_version'],
  [{ version: 0 }, 400, 'invalid_version'],
  [{ amountVnd: 0 }, 400, 'invalid_amount'],
  [{ amountVnd: 1000000000 }, 400, 'invalid_amount'],
  [{ occurredOn: day(1) }, 400, 'future_date'],
  [{ note: 'x'.repeat(501) }, 400, 'note_too_long'],
  [{ categoryId: b.expense }, 409, 'invalid_category'],
  [{ categoryId: a.income }, 409, 'invalid_category'],
]) {
  await expect(call(a.token, path, 'PUT', { ...edit, ...patch }), status, code);
}
await expect(call(a.token, path, 'DELETE'), 400, 'invalid_version');
await dashboard(a, 200000, 45000, 1155000, [cost, pay]);
console.log('PASS auth, book isolation, category, date, amount, note and version validation');

const edited = await expect(call(a.token, path, 'PUT', edit), 200);
assert.deepEqual(edited, { ...cost, ...edit, version: 2, note: 'Phở' });
assert.deepEqual(await expect(call(a.token, path), 200), edited);
await expect(call(a.token, path, 'PUT', edit), 409, 'version_conflict');
await expect(call(a.token, path + '?version=1', 'DELETE'), 409, 'version_conflict');
await dashboard(a, 200000, 60000, 1140000, [edited, pay]);
assert.equal((await expect(call(a.token, tx + '?categoryId=' + a.expense), 200)).items.length, 0);
const payEdit = { version: 1, categoryId: a.income, amountVnd: 250000, occurredOn: yesterday };
const past = await expect(call(a.token, payPath, 'PUT', payEdit), 200);
assert.equal(past.version, 2);
await dashboard(a, 250000, 60000, 940000, [edited, past]);
const current = await expect(call(a.token, payPath, 'PUT', { ...payEdit, version: 2, occurredOn: today }), 200);
assert.equal(current.version, 3);
await dashboard(a, 250000, 60000, 1190000, [edited, current]);
console.log('PASS edits, stale PUT/DELETE, filter, balance before and on tracking start');

const race = await Promise.all([61000, 62000].map(amountVnd =>
  call(a.token, path, 'PUT', { ...edit, version: 2, amountVnd })));
assert.deepEqual(race.map(r => r.status).sort(), [200, 409]);
assert.equal(race.find(r => r.status === 409).data.code, 'version_conflict');
const winner = race.find(r => r.status === 200).data;
assert.equal(winner.version, 3);
assert.ok([61000, 62000].includes(winner.amountVnd));
assert.deepEqual(await expect(call(a.token, path), 200), winner);
await dashboard(a, 250000, winner.amountVnd, 1250000 - winner.amountVnd, [winner, current]);
console.log('PASS concurrent PUTs, one winner and one 409');

assert.equal(await expect(call(a.token, path + '?version=3', 'DELETE'), 204), null);
await expect(call(a.token, path), 404, 'transaction_not_found');
await expect(call(a.token, path, 'PUT', { ...edit, version: 3 }), 404, 'transaction_not_found');
await expect(call(a.token, path + '?version=3', 'DELETE'), 404, 'transaction_not_found');
await dashboard(a, 250000, 0, 1250000, [current]);
await expect(call(a.token, payPath + '?version=3', 'DELETE'), 204);
await dashboard(a, 0, 0, 1000000, []);
// Replay the original POST after deleting an unmodified row.
const fresh = { ...input, operationId: randomUUID() };
const row = await expect(call(a.token, tx, 'POST', fresh), 201);
await expect(call(a.token, tx + '/' + row.id + '?version=1', 'DELETE'), 204);
await expect(call(a.token, tx, 'POST', fresh), 409, 'operation_conflict');
await dashboard(a, 0, 0, 1000000, []);
await dashboard(b, 0, 0, null, []);
console.log('PASS deletes, hidden rows, replay protection and final balances');

