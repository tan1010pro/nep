import { useState } from 'react';
import { StatusBar } from 'expo-status-bar';
import * as Crypto from 'expo-crypto';
import FamilyPanel from './FamilyPanel';
import ReportPanel from './ReportPanel';
import QuickDraftPanel from './QuickDraftPanel';
import {
  ActivityIndicator,
  Alert,
  Modal,
  Pressable,
  ScrollView,
  StyleSheet,
  Text,
  TextInput,
  View,
} from 'react-native';

type Profile = {
  id: string;
  email: string;
  displayName: string;
};

type Session = {
  accessToken: string;
  user: Profile;
};

type Book = {
  id: string;
  name: string;
  currency: string;
  openingAmountVnd: number | null;
  trackingStartOn: string | null;
};

type Category = {
  id: string;
  kind: 'Income' | 'Expense';
  name: string;
  archivedAt: string | null;
};

type Transaction = {
  version: number;
  id: string;
  categoryId: string;
  kind: 'Income' | 'Expense';
  amountVnd: number;
  occurredOn: string;
  note: string;
};

type EditDraft = Omit<Transaction, 'amountVnd'> & { amount: string };

type TransactionHistoryPage = {
  items: Transaction[];
  page: number;
  pageSize: number;
  hasMore: boolean;
};

type HistoryFilter = {
  from: string;
  to: string;
  kind: 'All' | 'Income' | 'Expense';
  categoryId: string | null;
};

const emptyHistoryFilter: HistoryFilter = {
  from: '',
  to: '',
  kind: 'All',
  categoryId: null,
};

function historyPath(filter: HistoryFilter, page: number) {
  const parts = [`page=${page}`, 'pageSize=20'];
  if (filter.from) parts.push(`from=${encodeURIComponent(filter.from)}`);
  if (filter.to) parts.push(`to=${encodeURIComponent(filter.to)}`);
  if (filter.kind !== 'All') parts.push(`kind=${filter.kind}`);
  if (filter.categoryId) parts.push(`categoryId=${filter.categoryId}`);
  return `/api/books/me/transactions?${parts.join('&')}`;
}

type Dashboard = {
  currentBalanceVnd: number | null;
  expense: number;
  transactionCount: number;
};

const todayInVietnam = () =>
  new Date(Date.now() + 7 * 60 * 60 * 1000)
    .toISOString()
    .slice(0, 10);

const apiUrl = process.env.EXPO_PUBLIC_API_URL?.replace(/\/$/, '');

class HttpError extends Error {
  constructor(
    public status: number,
    message: string,
    public code?: string,
  ) {
    super(message);
  }
}

async function api<T>(
  path: string,
  method = 'GET',
  data?: object,
  token?: string,
): Promise<T> {
  if (!apiUrl) {
    throw new Error(
      'Chưa đặt EXPO_PUBLIC_API_URL. Xem mobile/README.md.',
    );
  }

  const response = await fetch(`${apiUrl}${path}`, {
    method,
    headers: {
      'Content-Type': 'application/json',
      ...(token ? { Authorization: `Bearer ${token}` } : {}),
      ...(path === '/api/auth/logout'
        ? { 'X-Session-Request': '1' }
        : {}),
    },
    ...(data ? { body: JSON.stringify(data) } : {}),
  });

  if (!response.ok) {
    const error = await response.json().catch(() => null);
    throw new HttpError(
      response.status,
      (response.status === 401 ? 'Phiên đăng nhập đã hết. Hãy đăng nhập lại.' : null) ??
        error?.message ??
        (response.status === 400 ? 'Kiểm tra ngày, số tiền và phiên bản giao dịch.' : null) ??
        error?.code ??
        `Yêu cầu thất bại (${response.status}).`,
      error?.code,
    );
  }

  return response.status === 204
    ? (undefined as T)
    : (response.json() as Promise<T>);
}

export default function App() {
  const [mode, setMode] = useState<'login' | 'register'>('login');
  const [email, setEmail] = useState('');
  const [password, setPassword] = useState('');
  const [displayName, setDisplayName] = useState('');

  const [session, setSession] = useState<Session | null>(null);
  const [book, setBook] = useState<Book | null>(null);
  const [categories, setCategories] = useState<Category[]>([]);
  const [transactions, setTransactions] = useState<Transaction[]>([]);
  const [historyDraft, setHistoryDraft] =
    useState<HistoryFilter>(emptyHistoryFilter);
  const [historyApplied, setHistoryApplied] =
    useState<HistoryFilter>(emptyHistoryFilter);
  const [historyPage, setHistoryPage] = useState(1);
  const [historyHasMore, setHistoryHasMore] = useState(false);
  const [dashboard, setDashboard] = useState<Dashboard | null>(null);

  const [amount, setAmount] = useState('');
  const [startOn, setStartOn] = useState('');
  const [operationId, setOperationId] = useState<string | null>(null);

  const [categoryName, setCategoryName] = useState('');
  const [categoryOperationId, setCategoryOperationId] =
    useState<string | null>(null);

  const [expenseCategoryId, setExpenseCategoryId] =
    useState<string | null>(null);
  const [expenseAmount, setExpenseAmount] = useState('');
  const [expenseDate, setExpenseDate] = useState(todayInVietnam());
  const [expenseNote, setExpenseNote] = useState('');
  const [expenseOperationId, setExpenseOperationId] =
    useState<string | null>(null);

  const [incomeCategoryId, setIncomeCategoryId] =
    useState<string | null>(null);
  const [incomeAmount, setIncomeAmount] = useState('');
  const [incomeDate, setIncomeDate] = useState(todayInVietnam());
  const [incomeNote, setIncomeNote] = useState('');
  const [incomeOperationId, setIncomeOperationId] =
    useState<string | null>(null);

  const [edit, setEdit] = useState<EditDraft | null>(null);
  const [editError, setEditError] = useState('');
  const [editingCategory, setEditingCategory] = useState<Category | null>(null);
  const [categoryDraft, setCategoryDraft] = useState('');
  const [editingBalance, setEditingBalance] = useState<Book | null>(null);
  const [balanceDraft, setBalanceDraft] = useState('');
  const [startDraft, setStartDraft] = useState('');
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState('');

  async function refreshData(token: string) {
    const [ownBook, ownCategories, ownDashboard, firstPage] =
      await Promise.all([
        api<Book>('/api/books/me', 'GET', undefined, token),
        api<Category[]>(
          '/api/books/me/categories/all',
          'GET',
          undefined,
          token,
        ),
        api<Dashboard>(
          '/api/dashboard',
          'GET',
          undefined,
          token,
        ),
        api<TransactionHistoryPage>(
          historyPath(historyApplied, 1),
          'GET',
          undefined,
          token,
        ),
      ]);

    setBook(ownBook);
    setCategories(ownCategories);
    setDashboard(ownDashboard);
    setTransactions(firstPage.items);
    setHistoryPage(1);
    setHistoryHasMore(firstPage.hasMore);
  }

  async function authenticate() {
    setBusy(true);
    setError('');

    try {
      const result = await api<Session>(
        `/api/auth/${mode}`,
        'POST',
        mode === 'login'
          ? { email: email.trim(), password }
          : {
              email: email.trim(),
              password,
              displayName: displayName.trim(),
            },
      );

      await refreshData(result.accessToken);
      setSession(result);
      setPassword('');
    } catch (cause) {
      setError(
        cause instanceof Error
          ? cause.message
          : 'Không thể kết nối API.',
      );
    } finally {
      setBusy(false);
    }
  }

  async function saveOpeningBalance() {
    if (!session) return;

    if (
      !/^\d+$/.test(amount) ||
      !Number.isSafeInteger(Number(amount)) ||
      !/^\d{4}-\d{2}-\d{2}$/.test(startOn)
    ) {
      setError(
        'Nhập số tiền VND nguyên không âm và ngày dạng YYYY-MM-DD.',
      );
      return;
    }

    const id = operationId ?? Crypto.randomUUID();
    setOperationId(id);
    setBusy(true);
    setError('');

    try {
      await api(
        '/api/books/me/opening-balance',
        'PUT',
        {
          operationId: id,
          openingAmountVnd: Number(amount),
          trackingStartOn: startOn,
        },
        session.accessToken,
      );

      await refreshData(session.accessToken);
      setOperationId(null);
    } catch (cause) {
      if (cause instanceof HttpError && cause.status < 500) {
        setOperationId(null);
      }

      setError(
        cause instanceof Error
          ? cause.message
          : 'Chưa rõ kết quả lưu. Thử lại cùng dữ liệu.',
      );
    } finally {
      setBusy(false);
    }
  }

  async function createCategory() {
    if (!session || !categoryName.trim()) {
      setError('Nhập tên danh mục Chi.');
      return;
    }

    const id = categoryOperationId ?? Crypto.randomUUID();
    setCategoryOperationId(id);
    setBusy(true);
    setError('');

    try {
      const created = await api<Category>(
        '/api/books/me/categories',
        'POST',
        {
          operationId: id,
          kind: 'Expense',
          name: categoryName.trim(),
        },
        session.accessToken,
      );

      await refreshData(session.accessToken);
      setExpenseCategoryId(created.id);
      setCategoryName('');
      setCategoryOperationId(null);
    } catch (cause) {
      if (cause instanceof HttpError && cause.status < 500) {
        setCategoryOperationId(null);
      }

      setError(
        cause instanceof Error
          ? cause.message
          : 'Chưa rõ kết quả tạo. Thử lại cùng dữ liệu.',
      );
    } finally {
      setBusy(false);
    }
  }

  async function createExpense() {
    if (
      !session ||
      !expenseCategoryId ||
      !/^\d+$/.test(expenseAmount) ||
      !Number.isSafeInteger(Number(expenseAmount)) ||
      Number(expenseAmount) < 1 ||
      !/^\d{4}-\d{2}-\d{2}$/.test(expenseDate)
    ) {
      setError(
        'Chọn danh mục, nhập số tiền nguyên dương và ngày dạng YYYY-MM-DD.',
      );
      return;
    }

    const id = expenseOperationId ?? Crypto.randomUUID();
    setExpenseOperationId(id);
    setBusy(true);
    setError('');

    try {
      await api(
        '/api/books/me/transactions',
        'POST',
        {
          operationId: id,
          categoryId: expenseCategoryId,
          amountVnd: Number(expenseAmount),
          occurredOn: expenseDate,
          note: expenseNote.trim(),
        },
        session.accessToken,
      );

      await refreshData(session.accessToken);
      setExpenseAmount('');
      setExpenseNote('');
      setExpenseOperationId(null);
    } catch (cause) {
      if (cause instanceof HttpError && cause.status < 500) {
        setExpenseOperationId(null);
      }

      setError(
        cause instanceof Error
          ? cause.message
          : 'Chưa rõ kết quả ghi. Thử lại cùng dữ liệu.',
      );
    } finally {
      setBusy(false);
    }
  }

  async function createIncome() {
    if (
      !session ||
      !incomeCategoryId ||
      !/^\d+$/.test(incomeAmount) ||
      !Number.isSafeInteger(Number(incomeAmount)) ||
      Number(incomeAmount) < 1 ||
      !/^\d{4}-\d{2}-\d{2}$/.test(incomeDate)
    ) {
      setError(
        'Chọn danh mục Thu, nhập số tiền nguyên dương và ngày dạng YYYY-MM-DD.',
      );
      return;
    }

    const id = incomeOperationId ?? Crypto.randomUUID();
    setIncomeOperationId(id);
    setBusy(true);
    setError('');

    try {
      await api(
        '/api/books/me/transactions/income',
        'POST',
        {
          operationId: id,
          categoryId: incomeCategoryId,
          amountVnd: Number(incomeAmount),
          occurredOn: incomeDate,
          note: incomeNote.trim(),
        },
        session.accessToken,
      );

      await refreshData(session.accessToken);
      setIncomeAmount('');
      setIncomeNote('');
      setIncomeOperationId(null);
    } catch (cause) {
      if (cause instanceof HttpError && cause.status < 500) {
        setIncomeOperationId(null);
      }

      setError(
        cause instanceof Error
          ? cause.message
          : 'Chưa rõ kết quả ghi Thu. Thử lại cùng dữ liệu.',
      );
    } finally {
      setBusy(false);
    }
  }

  function startEdit({ amountVnd, ...row }: Transaction) {
    setEditError('');
    setEdit({ ...row, amount: String(amountVnd) });
  }

  function saveEdit() {
    if (!edit) return;
    const { categoryId, amount, occurredOn, note, version } = edit;
    const date = new Date(occurredOn);
    if (!/^\d{1,9}$/.test(amount) || Number(amount) < 1) {
      setEditError('Nhập số tiền từ 1 đến 999.999.999đ, không có dấu phân cách.');
      return;
    }
    if (!/^\d{4}-\d{2}-\d{2}$/.test(occurredOn) ||
        Number.isNaN(date.getTime()) || date.toISOString().slice(0, 10) !== occurredOn ||
        occurredOn > todayInVietnam()) {
      setEditError('Nhập ngày có thật dạng YYYY-MM-DD, tối đa là hôm nay.');
      return;
    }
    return changeTransaction({
      method: 'PUT', id: edit.id,
      data: { version, categoryId, amountVnd: Number(amount), occurredOn, note: note.trim() },
    });
  }

  function confirmDelete(row: Transaction) {
    const kind = row.kind === 'Income' ? 'Thu' : 'Chi';
    Alert.alert(
      'Xóa giao dịch?',
      `${kind} ${row.amountVnd.toLocaleString('vi-VN')} ₫ ngày ${row.occurredOn} sẽ bị loại khỏi lịch sử và tổng Thu/Chi.`,
      [
        { text: 'Hủy', style: 'cancel' },
        {
          text: 'Xóa', style: 'destructive',
          onPress: () => changeTransaction({ method: 'DELETE', id: row.id, version: row.version }),
        },
      ],
    );
  }

  async function reloadHistory(message = '') {
    if (!session) return;
    setBusy(true);
    setError('');
    try {
      await refreshData(session.accessToken);
      if (message) Alert.alert('Đã tải lại lịch sử và số dư', message);
    } catch (cause) {
      // Never display a known stale balance as current after a write.
      setDashboard(null);
      setTransactions([]);
      setHistoryHasMore(false);
      const reason = cause instanceof HttpError ? cause.message : 'Kiểm tra kết nối.';
      Alert.alert('Chưa tải được dữ liệu', [message, reason, 'Bấm Tải lại lịch sử và số dư.'].join(' '));
    } finally {
      setBusy(false);
    }
  }

  async function changeTransaction(change:
    | { method: 'PUT'; id: string; data: Omit<Transaction, 'id' | 'kind'> }
    | { method: 'DELETE'; id: string; version: number }
  ) {
    if (!session || busy) return;
    const path = `/api/books/me/transactions/${change.id}`;
    setBusy(true);
    setError('');
    setEditError('');
    let message = change.method === 'PUT' ? 'Đã lưu thay đổi.' : 'Đã xóa giao dịch.';
    try {
      if (change.method === 'PUT') {
        await api<Transaction>(path, 'PUT', change.data, session.accessToken);
      } else {
        await api(`${path}?version=${change.version}`, 'DELETE', undefined, session.accessToken);
      }
    } catch (cause) {
      if (cause instanceof HttpError && cause.code === 'version_conflict') {
        message = 'Giao dịch đã thay đổi. Hãy kiểm tra bản mới trước khi thao tác lại.';
      } else if (cause instanceof HttpError && cause.status === 404) {
        message = 'Giao dịch đã bị xóa hoặc không thuộc sổ này.';
      } else if (cause instanceof HttpError && cause.status < 500) {
        if (change.method === 'PUT') setEditError(cause.message);
        else Alert.alert('Chưa xóa được giao dịch', cause.message);
        setBusy(false);
        return;
      } else {
        message = 'Chưa rõ kết quả ghi. Kiểm tra lịch sử trước khi thử lại.';
      }
    }
    setEdit(null);
    await reloadHistory(message);
  }

  async function changeCategory(row: Category, action: 'rename' | 'archive') {
    if (!session || busy) return;
    const name = categoryDraft.trim();
    if (action === 'rename' && (!name || name.length > 50)) {
      setError('Tên danh mục cần có từ 1 đến 50 ký tự.');
      return;
    }
    setBusy(true);
    setError('');
    let message = action === 'rename' ? 'Đã đổi tên danh mục.' : 'Đã lưu trữ danh mục.';
    try {
      const path = `/api/books/me/categories/${row.id}`;
      await api(action === 'rename' ? path : `${path}/archive`,
        action === 'rename' ? 'PUT' : 'POST',
        { expectedName: row.name, name: action === 'rename' ? name : null },
        session.accessToken);
      setEditingCategory(null);
      if (action === 'archive') {
        if (expenseCategoryId === row.id && !expenseOperationId) setExpenseCategoryId(null);
        if (incomeCategoryId === row.id && !incomeOperationId) setIncomeCategoryId(null);
      }
    } catch (cause) {
      if (cause instanceof HttpError && cause.code === 'category_name_exists') {
        setError(cause.message);
        setBusy(false);
        return;
      }
      message = cause instanceof HttpError ? cause.message :
        'Chưa rõ kết quả. Kiểm tra danh mục sau khi tải lại.';
      setEditingCategory(null);
    }
    await reloadHistory(message);
  }

  function confirmArchive(row: Category) {
    Alert.alert('Lưu trữ danh mục?', 'Danh mục sẽ không chọn được cho giao dịch mới. Lịch sử cũ vẫn còn.',
      [{ text: 'Hủy', style: 'cancel' },
       { text: 'Lưu trữ', style: 'destructive', onPress: () => changeCategory(row, 'archive') }]);
  }

  function beginBalanceEdit() {
    if (!book || book.openingAmountVnd == null || !book.trackingStartOn) return;
    setEditingBalance(book);
    setBalanceDraft(String(book.openingAmountVnd));
    setStartDraft(book.trackingStartOn);
    setError('');
  }

  async function saveBalanceEdit() {
    if (!session || !editingBalance || busy) return;
    const d = new Date(startDraft);
    if (!/^\d+$/.test(balanceDraft) || !Number.isSafeInteger(Number(balanceDraft)) ||
        !/^\d{4}-\d{2}-\d{2}$/.test(startDraft) || Number.isNaN(d.getTime()) ||
        d.toISOString().slice(0, 10) !== startDraft || startDraft > todayInVietnam()) {
      setError('Nhập số dư nguyên không âm và ngày hợp lệ, không sau hôm nay.');
      return;
    }
    setBusy(true);
    setError('');
    let message = 'Đã cập nhật mốc số dư.';
    try {
      await api('/api/books/me/opening-balance/edit', 'PUT', {
        expectedAmount: editingBalance.openingAmountVnd,
        expectedStartOn: editingBalance.trackingStartOn,
        amount: Number(balanceDraft), startOn: startDraft,
      }, session.accessToken);
      setEditingBalance(null);
    } catch (cause) {
      if (cause instanceof HttpError && cause.status < 500 && cause.code !== 'balance_conflict') {
        setError(cause.message);
        setBusy(false);
        return;
      }
      message = cause instanceof HttpError ? cause.message :
        'Chưa rõ kết quả. Kiểm tra mốc số dư sau khi tải lại.';
      setEditingBalance(null);
    }
    await reloadHistory(message);
  }

  async function applyHistory() {
    if (!session) return;

    const filter: HistoryFilter = {
      ...historyDraft,
      from: historyDraft.from.trim(),
      to: historyDraft.to.trim(),
    };

    if (
      (filter.from && !/^\d{4}-\d{2}-\d{2}$/.test(filter.from)) ||
      (filter.to && !/^\d{4}-\d{2}-\d{2}$/.test(filter.to)) ||
      (filter.from && filter.to && filter.from > filter.to)
    ) {
      setError('Nhập khoảng ngày YYYY-MM-DD hợp lệ. Ngày đầu không được sau ngày cuối.');
      return;
    }

    setBusy(true);
    setError('');
    try {
      const firstPage = await api<TransactionHistoryPage>(
        historyPath(filter, 1), 'GET', undefined, session.accessToken,
      );
      setTransactions(firstPage.items);
      setHistoryPage(1);
      setHistoryHasMore(firstPage.hasMore);
      setHistoryApplied(filter);
    } catch (cause) {
      setError(cause instanceof Error ? cause.message : 'Không tải được lịch sử.');
    } finally {
      setBusy(false);
    }
  }

  async function loadMoreHistory() {
    if (!session || !historyHasMore || busy) return;

    const nextPage = historyPage + 1;
    setBusy(true);
    setError('');
    try {
      const next = await api<TransactionHistoryPage>(
        historyPath(historyApplied, nextPage),
        'GET', undefined, session.accessToken,
      );
      setTransactions(current => [...current, ...next.items]);
      setHistoryPage(nextPage);
      setHistoryHasMore(next.hasMore);
    } catch (cause) {
      setError(cause instanceof Error ? cause.message : 'Không tải được trang tiếp.');
    } finally {
      setBusy(false);
    }
  }

  async function logout() {
    if (!session) return;

    setBusy(true);
    setError('');

    try {
      await api(
        '/api/auth/logout',
        'POST',
        undefined,
        session.accessToken,
      );

      setSession(null);
      setEdit(null);
      setEditingCategory(null);
      setEditingBalance(null);
      setEditError('');
      setBook(null);
      setCategories([]);
      setTransactions([]);
      setHistoryDraft(emptyHistoryFilter);
      setHistoryApplied(emptyHistoryFilter);
      setHistoryPage(1);
      setHistoryHasMore(false);
      setDashboard(null);
      setOperationId(null);
      setCategoryOperationId(null);
      setExpenseOperationId(null);
      setIncomeCategoryId(null);
      setIncomeOperationId(null);
      setPassword('');
    } catch (cause) {
      setError(
        cause instanceof Error
          ? cause.message
          : 'Không thể đăng xuất trên server.',
      );
    } finally {
      setBusy(false);
    }
  }

  return (
    <ScrollView
      contentContainerStyle={styles.screen}
      keyboardShouldPersistTaps="handled"
    >
      <StatusBar style="dark" />

      <View style={styles.card}>
        <Text style={styles.brand}>nếp.</Text>
        <Text style={styles.subtitle}>Sổ thu chi cá nhân</Text>

        {!session ? (
          <>
            <Text style={styles.heading}>
              {mode === 'login' ? 'Đăng nhập' : 'Tạo tài khoản'}
            </Text>

            {mode === 'register' && (
              <TextInput
                style={styles.input}
                placeholder="Tên hiển thị"
                value={displayName}
                onChangeText={setDisplayName}
                autoCapitalize="words"
              />
            )}

            <TextInput
              style={styles.input}
              placeholder="Email"
              value={email}
              onChangeText={setEmail}
              autoCapitalize="none"
              keyboardType="email-address"
              autoComplete="email"
            />

            <TextInput
              style={styles.input}
              placeholder="Mật khẩu"
              value={password}
              onChangeText={setPassword}
              secureTextEntry
              autoComplete={
                mode === 'login'
                  ? 'current-password'
                  : 'new-password'
              }
            />

            <Pressable
              style={styles.button}
              onPress={authenticate}
              disabled={busy}
            >
              <Text style={styles.buttonText}>
                {mode === 'login' ? 'Đăng nhập' : 'Đăng ký'}
              </Text>
            </Pressable>

            <Pressable
              onPress={() => {
                setMode(
                  mode === 'login' ? 'register' : 'login',
                );
                setError('');
              }}
            >
              <Text style={styles.link}>
                {mode === 'login'
                  ? 'Chưa có tài khoản? Đăng ký'
                  : 'Đã có tài khoản? Đăng nhập'}
              </Text>
            </Pressable>
          </>
        ) : (
          <>
            <Text style={styles.heading}>
              Chào {session.user.displayName}
            </Text>

            <Text style={styles.label}>Sổ của bạn</Text>
            <Text style={styles.bookName}>
              {book?.name ?? 'Đang tải sổ'}
            </Text>

            {book?.openingAmountVnd == null ? (
              <>
                <Text style={styles.note}>
                  Thiết lập mốc theo dõi lần đầu.
                </Text>

                <TextInput
                  style={styles.input}
                  placeholder="Số dư ban đầu (VND)"
                  value={amount}
                  onChangeText={setAmount}
                  keyboardType="numeric"
                  editable={!operationId}
                />

                <TextInput
                  style={styles.input}
                  placeholder="Ngày bắt đầu (YYYY-MM-DD)"
                  value={startOn}
                  onChangeText={setStartOn}
                  autoCapitalize="none"
                  editable={!operationId}
                />

                <Pressable
                  style={styles.button}
                  onPress={saveOpeningBalance}
                  disabled={busy}
                >
                  <Text style={styles.buttonText}>
                    Lưu số dư ban đầu
                  </Text>
                </Pressable>
              </>
            ) : (
              <>
                <Text style={styles.amount}>
                  {book.openingAmountVnd.toLocaleString('vi-VN')} ₫
                </Text>
                <Text style={styles.note}>
                  Số dư ban đầu · từ {book.trackingStartOn}
                </Text>
              </>
            )}

            {dashboard?.currentBalanceVnd != null && (
              <>
                <Text style={styles.label}>
                  Số dư hiện tại
                </Text>
                <Text style={styles.amount}>
                  {dashboard.currentBalanceVnd.toLocaleString(
                    'vi-VN',
                  )}{' '}
                  ₫
                </Text>
              </>
            )}

            {book?.openingAmountVnd != null && (
              <View>
                <Pressable onPress={beginBalanceEdit} disabled={busy}>
                  <Text style={styles.link}>Chỉnh mốc số dư</Text>
                </Pressable>
                {editingBalance && (
                  <View>
                    <Text style={styles.note}>Nhập lại số dư ban đầu và ngày bắt đầu. Số dư hiện tại sẽ được tính lại.</Text>
                    <TextInput style={styles.input} keyboardType="numeric" value={balanceDraft}
                      onChangeText={setBalanceDraft} editable={!busy} placeholder="Số dư ban đầu" />
                    <TextInput style={styles.input} value={startDraft} onChangeText={setStartDraft}
                      editable={!busy} placeholder="Ngày bắt đầu YYYY-MM-DD" />
                    <Pressable style={styles.button} disabled={busy} onPress={saveBalanceEdit}>
                      <Text style={styles.buttonText}>Lưu mốc</Text>
                    </Pressable>
                    <Pressable disabled={busy} onPress={() => setEditingBalance(null)}>
                      <Text style={styles.link}>Hủy chỉnh mốc</Text>
                    </Pressable>
                  </View>
                )}
              </View>
            )}

            <Text style={styles.heading}>Quản lý danh mục</Text>
            {categories.filter(c => !c.archivedAt).map(c => (
              <View style={styles.transaction} key={c.id}>
                <Text>{c.kind === 'Income' ? 'Thu' : 'Chi'} · {c.name}</Text>
                {editingCategory?.id === c.id && (
                  <TextInput style={styles.input} value={categoryDraft} maxLength={50}
                    onChangeText={setCategoryDraft} editable={!busy} />
                )}
                <View style={styles.choices}>
                  {editingCategory?.id === c.id ? (
                    <>
                      <Pressable disabled={busy} style={styles.choice} onPress={() => changeCategory(c, 'rename')}><Text>Lưu tên</Text></Pressable>
                      <Pressable disabled={busy} style={styles.choice} onPress={() => setEditingCategory(null)}><Text>Hủy</Text></Pressable>
                    </>
                  ) : (
                    <Pressable disabled={busy} style={styles.choice}
                      onPress={() => { setEditingCategory(c); setCategoryDraft(c.name); setError(''); }}>
                      <Text>Đổi tên</Text>
                    </Pressable>
                  )}
                  <Pressable disabled={busy} style={styles.choice} onPress={() => confirmArchive(c)}>
                    <Text style={styles.danger}>Lưu trữ</Text>
                  </Pressable>
                </View>
              </View>
            ))}

            <Text style={styles.heading}>Danh mục Chi</Text>

            <View style={styles.choices}>
              {categories
                .filter(item => item.kind === 'Expense' && !item.archivedAt)
                .map(item => (
                  <Pressable
                    key={item.id}
                    disabled={busy || !!expenseOperationId}
                    style={[
                      styles.choice,
                      expenseCategoryId === item.id &&
                        styles.choiceSelected,
                    ]}
                    onPress={() =>
                      setExpenseCategoryId(item.id)
                    }
                  >
                    <Text>{item.name}</Text>
                  </Pressable>
                ))}
            </View>

            <TextInput
              style={styles.input}
              placeholder="Tên danh mục Chi mới"
              value={categoryName}
              onChangeText={setCategoryName}
              editable={!busy && !categoryOperationId}
            />

            <Pressable
              style={styles.button}
              onPress={createCategory}
              disabled={busy}
            >
              <Text style={styles.buttonText}>
                Thêm danh mục Chi
              </Text>
            </Pressable>

            <Text style={styles.heading}>Ghi khoản Chi</Text>

            <TextInput
              style={styles.input}
              placeholder="Số tiền (VND)"
              value={expenseAmount}
              onChangeText={setExpenseAmount}
              keyboardType="numeric"
              editable={!busy && !expenseOperationId}
            />

            <TextInput
              style={styles.input}
              placeholder="Ngày chi (YYYY-MM-DD)"
              value={expenseDate}
              onChangeText={setExpenseDate}
              editable={!busy && !expenseOperationId}
            />

            <TextInput
              style={styles.input}
              placeholder="Ghi chú (tùy chọn)"
              value={expenseNote}
              onChangeText={setExpenseNote}
              editable={!busy && !expenseOperationId}
            />

            <Pressable
              style={styles.button}
              onPress={createExpense}
              disabled={busy}
            >
              <Text style={styles.buttonText}>
                Lưu khoản Chi
              </Text>
            </Pressable>

            <Text style={styles.heading}>Ghi khoản Thu</Text>

            <View style={styles.choices}>
              {categories
                .filter(item => item.kind === 'Income' && !item.archivedAt)
                .map(item => (
                  <Pressable
                    key={item.id}
                    disabled={busy || !!incomeOperationId}
                    style={[
                      styles.choice,
                      incomeCategoryId === item.id &&
                        styles.choiceSelected,
                    ]}
                    onPress={() =>
                      setIncomeCategoryId(item.id)
                    }
                  >
                    <Text>{item.name}</Text>
                  </Pressable>
                ))}
            </View>

            <TextInput
              style={styles.input}
              placeholder="Số tiền Thu (VND)"
              value={incomeAmount}
              onChangeText={setIncomeAmount}
              keyboardType="numeric"
              editable={!busy && !incomeOperationId}
            />

            <TextInput
              style={styles.input}
              placeholder="Ngày thu (YYYY-MM-DD)"
              value={incomeDate}
              onChangeText={setIncomeDate}
              editable={!busy && !incomeOperationId}
            />

            <TextInput
              style={styles.input}
              placeholder="Ghi chú Thu (tùy chọn)"
              value={incomeNote}
              onChangeText={setIncomeNote}
              editable={!busy && !incomeOperationId}
            />

            <Pressable
              style={styles.button}
              onPress={createIncome}
              disabled={busy}
            >
              <Text style={styles.buttonText}>
                Lưu khoản Thu
              </Text>
            </Pressable>

            <Text style={styles.heading}>Lịch sử giao dịch</Text>

            <TextInput
              style={styles.input}
              placeholder="Từ ngày (YYYY-MM-DD)"
              value={historyDraft.from}
              onChangeText={from => setHistoryDraft(current => ({ ...current, from }))}
              editable={!busy}
            />
            <TextInput
              style={styles.input}
              placeholder="Đến ngày (YYYY-MM-DD)"
              value={historyDraft.to}
              onChangeText={to => setHistoryDraft(current => ({ ...current, to }))}
              editable={!busy}
            />

            <View style={styles.choices}>
              {(['All', 'Income', 'Expense'] as const).map(kind => (
                <Pressable
                  key={kind}
                  disabled={busy}
                  style={[styles.choice, historyDraft.kind === kind && styles.choiceSelected]}
                  onPress={() => setHistoryDraft(current => ({
                    ...current, kind, categoryId: null,
                  }))}
                >
                  <Text>{kind === 'All' ? 'Tất cả' : kind === 'Income' ? 'Thu' : 'Chi'}</Text>
                </Pressable>
              ))}
            </View>

            <Text style={styles.label}>Danh mục trong lịch sử</Text>
            <View style={styles.choices}>
              <Pressable
                disabled={busy}
                style={[styles.choice, !historyDraft.categoryId && styles.choiceSelected]}
                onPress={() => setHistoryDraft(current => ({ ...current, categoryId: null }))}
              >
                <Text>Tất cả danh mục</Text>
              </Pressable>
              {categories
                .filter(item => historyDraft.kind === 'All' || item.kind === historyDraft.kind)
                .map(item => (
                  <Pressable
                    key={item.id}
                    disabled={busy}
                    style={[styles.choice, historyDraft.categoryId === item.id && styles.choiceSelected]}
                    onPress={() => setHistoryDraft(current => ({ ...current, categoryId: item.id }))}
                  >
                    <Text>{item.name}</Text>
                  </Pressable>
                ))}
            </View>

            <Pressable style={styles.button} onPress={applyHistory} disabled={busy}>
              <Text style={styles.buttonText}>Áp dụng bộ lọc</Text>
            </Pressable>

            <Pressable onPress={() => reloadHistory()} disabled={busy}>
              <Text style={styles.link}>Tải lại lịch sử và số dư</Text>
            </Pressable>

            {transactions.length === 0 && (
              <Text style={styles.note}>
                {dashboard ? 'Chưa có giao dịch.' : 'Chưa tải được lịch sử và số dư.'}
              </Text>
            )}

            {transactions.map(item => (
              <View
                key={item.id}
                style={styles.transaction}
              >
                <Text>
                  {item.kind === 'Income' ? 'Thu' : 'Chi'}
                  {' · '}
                  {categories.find(
                    category =>
                      category.id === item.categoryId,
                  )?.name ?? 'Danh mục'}
                  {categories.find(category => category.id === item.categoryId)?.archivedAt ? ' (đã lưu trữ)' : ''}
                </Text>

                <Text>
                  {item.occurredOn}
                  {' · '}
                  {item.kind === 'Income' ? '+' : '-'}
                  {item.amountVnd.toLocaleString('vi-VN')} ₫
                </Text>

                {!!item.note && (
                  <Text style={styles.note}>
                    {item.note}
                  </Text>
                )}
                <View style={styles.choices}>
                  <Pressable style={styles.choice} disabled={busy} onPress={() => startEdit(item)}>
                    <Text style={styles.action}>Sửa</Text>
                  </Pressable>
                  <Pressable style={styles.choice} disabled={busy} onPress={() => confirmDelete(item)}>
                    <Text style={styles.danger}>Xóa</Text>
                  </Pressable>
                </View>
              </View>
            ))}

            {edit && (
              <Modal
                animationType="slide"
                onRequestClose={() => { if (!busy) setEdit(null); }}
              >
                <ScrollView contentContainerStyle={styles.screen} keyboardShouldPersistTaps="handled">
                  <View style={styles.card}>
                    <Text style={styles.heading}>
                      Sửa khoản {edit.kind === 'Income' ? 'Thu' : 'Chi'}
                    </Text>
                    <Text style={styles.label}>Danh mục</Text>
                    <View style={styles.choices}>
                      {categories.filter(c => c.kind === edit.kind && (!c.archivedAt || c.id === edit.categoryId)).map(c => (
                        <Pressable
                          key={c.id}
                          disabled={busy}
                          style={[styles.choice, edit.categoryId === c.id && styles.choiceSelected]}
                          onPress={() => setEdit({ ...edit, categoryId: c.id })}
                        >
                          <Text>{c.name}</Text>
                        </Pressable>
                      ))}
                    </View>
                    <Text style={styles.label}>Số tiền (VND)</Text>
                    <TextInput
                      style={styles.input}
                      keyboardType="numeric"
                      editable={!busy}
                      value={edit.amount}
                      onChangeText={amount => setEdit({ ...edit, amount })}
                    />
                    <Text style={styles.label}>Ngày (YYYY-MM-DD)</Text>
                    <TextInput
                      style={styles.input}
                      editable={!busy}
                      value={edit.occurredOn}
                      onChangeText={occurredOn => setEdit({ ...edit, occurredOn })}
                    />
                    <Text style={styles.label}>Ghi chú</Text>
                    <TextInput
                      style={styles.input}
                      editable={!busy}
                      multiline
                      maxLength={500}
                      value={edit.note}
                      onChangeText={note => setEdit({ ...edit, note })}
                    />
                    {!!editError && <Text style={styles.error}>{editError}</Text>}
                    <Pressable style={styles.button} disabled={busy} onPress={saveEdit}>
                      <Text style={styles.buttonText}>{busy ? 'Đang lưu…' : 'Lưu thay đổi'}</Text>
                    </Pressable>
                    <Pressable disabled={busy} onPress={() => setEdit(null)}>
                      <Text style={styles.link}>Hủy</Text>
                    </Pressable>
                  </View>
                </ScrollView>
              </Modal>
            )}

            {historyHasMore && (
              <Pressable style={styles.button} onPress={loadMoreHistory} disabled={busy}>
                <Text style={styles.buttonText}>Xem thêm</Text>
              </Pressable>
            )}

            <QuickDraftPanel token={session.accessToken} apiUrl={apiUrl} request={api}
              categories={categories} onSaved={() => { void reloadHistory(); }} />
            <ReportPanel token={session.accessToken} request={api} />
            <FamilyPanel token={session.accessToken} request={api} />

            <Pressable
              onPress={logout}
              disabled={busy}
            >
              <Text style={styles.link}>
                Đăng xuất
              </Text>
            </Pressable>
          </>
        )}

        {busy && (
          <ActivityIndicator style={styles.loading} />
        )}

        {!!error && (
          <Text style={styles.error}>{error}</Text>
        )}
      </View>
    </ScrollView>
  );
}

const styles = StyleSheet.create({
  screen: {
    flexGrow: 1,
    backgroundColor: '#f4f6f1',
    justifyContent: 'center',
    padding: 20,
  },
  card: {
    backgroundColor: '#fff',
    borderRadius: 18,
    padding: 24,
    gap: 12,
    elevation: 2,
  },
  brand: {
    color: '#245641',
    fontSize: 34,
    fontWeight: '800',
  },
  subtitle: {
    color: '#566b5c',
    marginBottom: 12,
  },
  heading: {
    color: '#183d31',
    fontSize: 24,
    fontWeight: '700',
  },
  label: {
    color: '#566b5c',
    marginTop: 8,
  },
  bookName: {
    color: '#183d31',
    fontSize: 20,
    fontWeight: '600',
  },
  input: {
    borderWidth: 1,
    borderColor: '#9bb2a2',
    borderRadius: 10,
    padding: 12,
    fontSize: 16,
  },
  button: {
    backgroundColor: '#245641',
    borderRadius: 10,
    padding: 14,
    alignItems: 'center',
    marginTop: 6,
  },
  buttonText: {
    color: '#fff',
    fontWeight: '700',
    fontSize: 16,
  },
  link: {
    color: '#245641',
    textAlign: 'center',
    marginTop: 10,
    fontWeight: '600',
  },
  note: {
    color: '#566b5c',
  },
  amount: {
    color: '#183d31',
    fontSize: 28,
    fontWeight: '700',
  },
  loading: {
    marginTop: 10,
  },
  error: {
    color: '#a33a2b',
    marginTop: 8,
  },
  choices: {
    flexDirection: 'row',
    flexWrap: 'wrap',
    gap: 8,
  },
  choice: {
    borderWidth: 1,
    borderColor: '#9bb2a2',
    borderRadius: 20,
    padding: 10,
  },
  choiceSelected: {
    backgroundColor: '#c6e5d1',
    borderColor: '#245641',
  },
  action: { color: '#245641', fontWeight: '600', paddingHorizontal: 8 },
  danger: { color: '#a33a2b', fontWeight: '600', paddingHorizontal: 8 },
  transaction: {
    borderTopWidth: 1,
    borderColor: '#dbe5dd',
    paddingVertical: 10,
    gap: 3,
  },
});
