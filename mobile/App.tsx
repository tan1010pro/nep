import { useState } from 'react';
import { StatusBar } from 'expo-status-bar';
import * as Crypto from 'expo-crypto';
import {
  ActivityIndicator, Pressable, ScrollView, StyleSheet, Text, TextInput, View,
} from 'react-native';

type Profile = { id: string; email: string; displayName: string };
type Session = { accessToken: string; user: Profile };
type Book = {
  id: string; name: string; currency: string;
  openingAmountVnd: number | null; trackingStartOn: string | null;
};

const apiUrl = process.env.EXPO_PUBLIC_API_URL?.replace(/\/$/, '');

class HttpError extends Error {
  constructor(public status: number, message: string) { super(message); }
}

async function api<T>(path: string, method = 'GET', data?: object, token?: string): Promise<T> {
  if (!apiUrl) throw new Error('Chưa đặt EXPO_PUBLIC_API_URL. Xem mobile/README.md.');
  const response = await fetch(`${apiUrl}${path}`, {
    method,
    headers: {
      'Content-Type': 'application/json',
      ...(token ? { Authorization: `Bearer ${token}` } : {}),
      ...(path === '/api/auth/logout' ? { 'X-Session-Request': '1' } : {}),
    },
    ...(data ? { body: JSON.stringify(data) } : {}),
  });
  if (!response.ok) {
    const error = await response.json().catch(() => null);
    throw new HttpError(response.status, error?.message ?? error?.code ?? `Yêu cầu thất bại (${response.status}).`);
  }
  return response.status === 204 ? undefined as T : response.json() as Promise<T>;
}

export default function App() {
  const [mode, setMode] = useState<'login' | 'register'>('login');
  const [email, setEmail] = useState('');
  const [password, setPassword] = useState('');
  const [displayName, setDisplayName] = useState('');
  const [session, setSession] = useState<Session | null>(null);
  const [book, setBook] = useState<Book | null>(null);
  const [amount, setAmount] = useState('');
  const [startOn, setStartOn] = useState('');
  const [operationId, setOperationId] = useState<string | null>(null);
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState('');

  async function authenticate() {
    setBusy(true); setError('');
    try {
      const result = await api<Session>(`/api/auth/${mode}`, 'POST', mode === 'login'
        ? { email: email.trim(), password }
        : { email: email.trim(), password, displayName: displayName.trim() });
      const ownBook = await api<Book>('/api/books/me', 'GET', undefined, result.accessToken);
      setSession(result);
      setBook(ownBook);
      setPassword('');
    } catch (cause) {
      setError(cause instanceof Error ? cause.message : 'Không thể kết nối API.');
    } finally { setBusy(false); }
  }

  async function saveOpeningBalance() {
    if (!session) return;
    if (!/^\d+$/.test(amount) || !Number.isSafeInteger(Number(amount)) ||
        !/^\d{4}-\d{2}-\d{2}$/.test(startOn)) {
      setError('Nhập số tiền VND nguyên không âm và ngày dạng YYYY-MM-DD.');
      return;
    }
    const id = operationId ?? Crypto.randomUUID();
    setOperationId(id);
    setBusy(true); setError('');
    try {
      await api('/api/books/me/opening-balance', 'PUT', {
        operationId: id, openingAmountVnd: Number(amount), trackingStartOn: startOn,
      }, session.accessToken);
      setBook(await api<Book>('/api/books/me', 'GET', undefined, session.accessToken));
      setOperationId(null);
    } catch (cause) {
      if (cause instanceof HttpError && cause.status < 500) setOperationId(null);
      setError(cause instanceof Error ? cause.message : 'Chưa rõ kết quả lưu. Thử lại cùng dữ liệu.');
    } finally { setBusy(false); }
  }

  async function logout() {
    if (!session) return;
    setBusy(true); setError('');
    try {
      await api('/api/auth/logout', 'POST', undefined, session.accessToken);
      setSession(null); setBook(null); setOperationId(null); setPassword('');
    } catch (cause) {
      setError(cause instanceof Error ? cause.message : 'Không thể đăng xuất trên server.');
    } finally { setBusy(false); }
  }

  return (
    <ScrollView contentContainerStyle={styles.screen} keyboardShouldPersistTaps="handled">
      <StatusBar style="dark" />
      <View style={styles.card}>
        <Text style={styles.brand}>nếp.</Text>
        <Text style={styles.subtitle}>Sổ thu chi cá nhân</Text>
        {!session ? (
          <>
            <Text style={styles.heading}>{mode === 'login' ? 'Đăng nhập' : 'Tạo tài khoản'}</Text>
            {mode === 'register' && (
              <TextInput style={styles.input} placeholder="Tên hiển thị" value={displayName}
                onChangeText={setDisplayName} autoCapitalize="words" />
            )}
            <TextInput style={styles.input} placeholder="Email" value={email} onChangeText={setEmail}
              autoCapitalize="none" keyboardType="email-address" autoComplete="email" />
            <TextInput style={styles.input} placeholder="Mật khẩu" value={password} onChangeText={setPassword}
              secureTextEntry autoComplete={mode === 'login' ? 'current-password' : 'new-password'} />
            <Pressable style={styles.button} onPress={authenticate} disabled={busy}>
              <Text style={styles.buttonText}>{mode === 'login' ? 'Đăng nhập' : 'Đăng ký'}</Text>
            </Pressable>
            <Pressable onPress={() => { setMode(mode === 'login' ? 'register' : 'login'); setError(''); }}>
              <Text style={styles.link}>{mode === 'login' ? 'Chưa có tài khoản? Đăng ký' : 'Đã có tài khoản? Đăng nhập'}</Text>
            </Pressable>
          </>
        ) : (
          <>
            <Text style={styles.heading}>Chào {session.user.displayName}</Text>
            <Text style={styles.label}>Sổ của bạn</Text>
            <Text style={styles.bookName}>{book?.name ?? 'Đang tải sổ'}</Text>
            {book?.openingAmountVnd == null ? (
              <>
                <Text style={styles.note}>Thiết lập mốc theo dõi lần đầu.</Text>
                <TextInput style={styles.input} placeholder="Số dư ban đầu (VND)" value={amount}
                  onChangeText={setAmount} keyboardType="numeric" editable={!operationId} />
                <TextInput style={styles.input} placeholder="Ngày bắt đầu (YYYY-MM-DD)" value={startOn}
                  onChangeText={setStartOn} autoCapitalize="none" editable={!operationId} />
                <Pressable style={styles.button} onPress={saveOpeningBalance} disabled={busy}>
                  <Text style={styles.buttonText}>Lưu số dư ban đầu</Text>
                </Pressable>
              </>
            ) : (
              <>
                <Text style={styles.amount}>{book.openingAmountVnd.toLocaleString('vi-VN')} ₫</Text>
                <Text style={styles.note}>Số dư ban đầu · từ {book.trackingStartOn}</Text>
              </>
            )}
            <Pressable onPress={logout} disabled={busy}>
              <Text style={styles.link}>Đăng xuất</Text>
            </Pressable>
          </>
        )}
        {busy && <ActivityIndicator style={styles.loading} />}
        {!!error && <Text style={styles.error}>{error}</Text>}
      </View>
    </ScrollView>
  );
}

const styles = StyleSheet.create({
  screen: { flexGrow: 1, backgroundColor: '#f4f6f1', justifyContent: 'center', padding: 20 },
  card: { backgroundColor: '#fff', borderRadius: 18, padding: 24, gap: 12, elevation: 2 },
  brand: { color: '#245641', fontSize: 34, fontWeight: '800' },
  subtitle: { color: '#566b5c', marginBottom: 12 },
  heading: { color: '#183d31', fontSize: 24, fontWeight: '700' },
  label: { color: '#566b5c', marginTop: 8 },
  bookName: { color: '#183d31', fontSize: 20, fontWeight: '600' },
  input: { borderWidth: 1, borderColor: '#9bb2a2', borderRadius: 10, padding: 12, fontSize: 16 },
  button: { backgroundColor: '#245641', borderRadius: 10, padding: 14, alignItems: 'center', marginTop: 6 },
  buttonText: { color: '#fff', fontWeight: '700', fontSize: 16 },
  link: { color: '#245641', textAlign: 'center', marginTop: 10, fontWeight: '600' },
  note: { color: '#566b5c' },
  amount: { color: '#183d31', fontSize: 28, fontWeight: '700' },
  loading: { marginTop: 10 },
  error: { color: '#a33a2b', marginTop: 8 },
});
