import { randomUUID } from 'node:crypto';

const base = process.env.NEP_API_URL ?? 'http://127.0.0.1:5088';
const call = async (path, method = 'GET', body, token) => {
  const response = await fetch(base + path, {
    method,
    headers: { 'Content-Type': 'application/json', ...(token ? { Authorization: `Bearer ${token}` } : {}) },
    ...(body === undefined ? {} : { body: JSON.stringify(body) }),
  });
  return { status: response.status, data: await response.json().catch(() => null) };
};
const assert = (value, expected, label) => {
  if (value !== expected) throw new Error(`${label}: got ${value}, expected ${expected}`);
};
assert((await call('/api/health')).status, 200, 'health');
assert((await call('/api/dashboard')).status, 401, 'anonymous dashboard');
const createUser = async () => {
  const response = await call('/api/auth/register', 'POST', {
    email: `nep-${randomUUID()}@example.test`, password: `Test-${randomUUID()}!`, displayName: 'Smoke user',
  });
  assert(response.status, 200, 'register');
  return response.data;
};
const an = await createUser();
const binh = await createUser();
const anBook = await call('/api/dashboard', 'GET', undefined, an.accessToken);
const binhBook = await call('/api/dashboard', 'GET', undefined, binh.accessToken);
assert(anBook.status, 200, 'An dashboard');
assert(binhBook.status, 200, 'Binh dashboard');
if (anBook.data.book.id === binhBook.data.book.id) throw new Error('Users share a book');
const body = { operationId: randomUUID(), openingAmountVnd: 350000, trackingStartOn: '2026-12-09' };
const saved = await call('/api/books/me/opening-balance', 'PUT', body, an.accessToken);
assert(saved.status, 200, 'BAL-01 saved');
assert(saved.data.bookId, anBook.data.book.id, 'Owner book');
assert(saved.data.openingAmountVnd, 350000, 'Opening amount');
const anBookAfter = await call('/api/books/me', 'GET', undefined, an.accessToken);
assert(anBookAfter.status, 200, 'An book read');
assert(anBookAfter.data.openingAmountVnd, 350000, 'An persisted amount');
const binhBookBefore = await call('/api/books/me', 'GET', undefined, binh.accessToken);
assert(binhBookBefore.data.openingAmountVnd, null, 'Binh book still unset');
const replay = await call('/api/books/me/opening-balance', 'PUT', body, an.accessToken);
assert(replay.status, 200, 'BAL-01 replay');
assert(replay.data.replayed, true, 'Replay marker');
assert((await call('/api/books/me/opening-balance', 'PUT', { ...body, openingAmountVnd: 1 }, an.accessToken)).status, 409, 'Changed payload');
assert((await call('/api/books/me/opening-balance', 'PUT', { ...body, openingAmountVnd: 0 }, binh.accessToken)).status, 200, 'Binh own book');
console.log('PASS: health, auth, separate books, BAL-01 save/replay/conflict/zero.');
