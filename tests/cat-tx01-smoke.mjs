import { randomUUID } from 'node:crypto';

const base = process.env.NEP_API_URL ?? 'http://127.0.0.1:5088';
const today = new Date(Date.now() + 7 * 60 * 60 * 1000).toISOString().slice(0, 10);
const yesterday = new Date(Date.now() - 17 * 60 * 60 * 1000).toISOString().slice(0, 10);
const tomorrow = new Date(Date.now() + 31 * 60 * 60 * 1000).toISOString().slice(0, 10);
async function call(path, method = 'GET', body, token) {
  const response = await fetch(base + path, {
    method,
    headers: { 'Content-Type': 'application/json', ...(token ? { Authorization: `Bearer ${token}` } : {}) },
    ...(body === undefined ? {} : { body: JSON.stringify(body) }),
  });
  return { status: response.status, data: await response.json().catch(() => null) };
}
function equal(actual, expected, label) {
  if (actual !== expected) throw new Error(`${label}: got ${JSON.stringify(actual)}, expected ${JSON.stringify(expected)}`);
}
async function register() {
  const result = await call('/api/auth/register', 'POST', {
    email: `nep-${randomUUID()}@example.test`, password: `Test-${randomUUID()}!`, displayName: 'Smoke user',
  });
  equal(result.status, 200, 'register');
  return result.data.accessToken;
}

equal((await call('/api/health')).status, 200, 'health');
equal((await call('/api/books/me/categories')).status, 401, 'categories require auth');
equal((await call('/api/books/me/transactions')).status, 401, 'transactions require auth');
const a = await register();
const b = await register();
const defaults = await call('/api/books/me/categories', 'GET', undefined, a);
equal(defaults.status, 200, 'default categories');
equal(defaults.data.filter(item => item.name === 'Khác').length, 2, 'two default categories');
equal(defaults.data.find(item => item.kind === 'Expense')?.name, 'Khác', 'default expense category');
equal(defaults.data.find(item => item.kind === 'Income')?.name, 'Khác', 'default income category');

const categoryInput = { operationId: randomUUID(), kind: 'Expense', name: 'Ăn uống' };
const category = await call('/api/books/me/categories', 'POST', categoryInput, a);
equal(category.status, 201, 'create category');
equal((await call('/api/books/me/categories', 'POST', categoryInput, a)).data.id, category.data.id, 'category replay id');
equal((await call('/api/books/me/categories', 'POST', categoryInput, a)).status, 200, 'category replay status');
equal((await call('/api/books/me/categories', 'POST', { ...categoryInput, name: 'Đi lại' }, a)).status, 409, 'category operation conflict');
equal((await call('/api/books/me/categories', 'POST', { ...categoryInput, operationId: randomUUID(), name: '  Ăn uống  ' }, a)).status, 409, 'duplicate category name');
equal((await call(`/api/books/me/categories/${category.data.id}`, 'GET', undefined, b)).status, 404, 'other user category hidden');
equal((await call('/api/books/me/categories?kind=Expense', 'GET', undefined, a)).data.length, 2, 'expense category filter');
equal((await call('/api/books/me/categories?kind=Other', 'GET', undefined, a)).status, 400, 'invalid category filter');
equal((await call('/api/books/me/categories', 'POST', { ...categoryInput, operationId: randomUUID(), name: 'Ăn uống' }, b)).status, 201, 'same category name in other book');

const opening = await call('/api/books/me/opening-balance', 'PUT', {
  operationId: randomUUID(), openingAmountVnd: 1_000_000, trackingStartOn: today,
}, a);
equal(opening.status, 200, 'opening balance');
const expenseInput = { operationId: randomUUID(), categoryId: category.data.id, amountVnd: 45_000, occurredOn: today, note: 'Bữa trưa' };
equal((await call('/api/books/me/transactions', 'POST', { ...expenseInput, occurredOn: tomorrow }, a)).status, 400, 'future date');
equal((await call('/api/books/me/transactions', 'POST', { ...expenseInput, amountVnd: 0 }, a)).status, 400, 'zero amount');
equal((await call('/api/books/me/transactions', 'POST', { ...expenseInput, categoryId: defaults.data.find(item => item.kind === 'Income').id }, a)).status, 409, 'income category rejected');
equal((await call('/api/books/me/transactions', 'POST', expenseInput, b)).status, 409, 'other book category rejected');
const expense = await call('/api/books/me/transactions', 'POST', expenseInput, a);
equal(expense.status, 201, 'create expense');
equal((await call('/api/books/me/transactions', 'POST', expenseInput, a)).status, 200, 'expense replay');
equal((await call('/api/books/me/transactions', 'POST', { ...expenseInput, amountVnd: 46_000 }, a)).status, 409, 'expense operation conflict');
equal((await call(`/api/books/me/transactions/${expense.data.id}`, 'GET', undefined, b)).status, 404, 'other user expense hidden');
const dashboard = await call('/api/dashboard', 'GET', undefined, a);
equal(dashboard.status, 200, 'dashboard');
equal(dashboard.data.currentBalanceVnd, 955_000, 'current balance');
equal(dashboard.data.expense, 45_000, 'total expense');
equal(dashboard.data.transactionCount, 1, 'replay did not duplicate');
equal((await call('/api/dashboard', 'GET', undefined, b)).data.transactionCount, 0, 'other book has no expense');
equal((await call('/api/books/me/transactions', 'GET', undefined, a)).data.items.length, 1, 'recent expense list');
equal((await call('/api/books/me/transactions', 'POST', {
  ...expenseInput, operationId: randomUUID(), amountVnd: 10_000, occurredOn: yesterday,
}, a)).status, 201, 'expense before tracking start');
const afterHistorical = await call('/api/dashboard', 'GET', undefined, a);
equal(afterHistorical.data.expense, 55_000, 'total expense includes historical');
equal(afterHistorical.data.currentBalanceVnd, 955_000, 'balance excludes expense before tracking start');
console.log('CAT-01 and TX-01 smoke passed.');
