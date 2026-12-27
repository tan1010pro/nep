import { useState } from 'react';
import * as Crypto from 'expo-crypto';
import { Alert, Pressable, StyleSheet, Text, TextInput, View } from 'react-native';

type FamilyBook = { id: string; name: string; role: 'Owner' | 'Editor' | 'Viewer' };
type FamilyMember = { userId: string; displayName: string; role: string };
type FamilyRow = { id: string; kind: 'Income' | 'Expense'; amountVnd: number; occurredOn: string; note: string };
type Request = <T>(path: string, method?: string, data?: object, token?: string) => Promise<T>;
type Props = { token: string; request: Request };
type PendingBook = { operationId: string; name: string };
type PendingRow = { operationId: string; kind: 'Income' | 'Expense'; amountVnd: number; occurredOn: string; note: string };
const today = () => new Date(Date.now() + 7 * 3600000).toISOString().slice(0, 10);
const statusOf = (cause: unknown) =>
  typeof cause === 'object' && cause !== null && 'status' in cause && typeof cause.status === 'number' ? cause.status : 0;
const messageOf = (cause: unknown) => cause instanceof Error ? cause.message : 'Không kết nối được.';

export default function FamilyPanel({ token, request }: Props) {
  const [busy, setBusy] = useState(false);
  const [message, setMessage] = useState('');
  const [books, setBooks] = useState<FamilyBook[]>([]);
  const [selected, setSelected] = useState<FamilyBook | null>(null);
  const [members, setMembers] = useState<FamilyMember[]>([]);
  const [rows, setRows] = useState<FamilyRow[]>([]);
  const [bookName, setBookName] = useState('');
  const [pendingBook, setPendingBook] = useState<PendingBook | null>(null);
  const [email, setEmail] = useState('');
  const [role, setRole] = useState<'Editor' | 'Viewer'>('Viewer');
  const [kind, setKind] = useState<'Income' | 'Expense'>('Expense');
  const [amount, setAmount] = useState('');
  const [date, setDate] = useState(today());
  const [note, setNote] = useState('');
  const [pendingRow, setPendingRow] = useState<PendingRow | null>(null);

  async function loadBooks() {
    setBusy(true); setMessage('');
    try { setBooks(await request<FamilyBook[]>('/api/family-books', 'GET', undefined, token)); }
    catch (cause) { setMessage(messageOf(cause)); }
    finally { setBusy(false); }
  }

  async function createBook() {
    const name = bookName.trim();
    if (!pendingBook && (!name || name.length > 80)) {
      setMessage('Tên sổ cần từ 1 đến 80 ký tự.'); return;
    }
    const payload = pendingBook ?? { operationId: Crypto.randomUUID(), name };
    setPendingBook(payload); setBusy(true); setMessage('');
    try {
      await request('/api/family-books', 'POST', payload, token);
    } catch (cause) {
      const status = statusOf(cause);
      if (status >= 400 && status < 500) setPendingBook(null);
      setMessage(status ? messageOf(cause) : 'Chưa rõ kết quả. Bấm Tạo lại để gửi cùng mã và cùng tên.');
      setBusy(false);
      return;
    }
    setPendingBook(null); setBookName('');
    try {
      setBooks(await request<FamilyBook[]>('/api/family-books', 'GET', undefined, token));
      setMessage('Đã tạo sổ. Chọn sổ trong danh sách.');
    } catch { setMessage('Đã tạo sổ, chưa tải được danh sách. Bấm Tải danh sách sổ.'); }
    finally { setBusy(false); }
  }

  async function selectBook(book: FamilyBook) {
    if (pendingRow && selected?.id !== book.id) { setMessage('Hãy gửi lại khoản đang chờ trước khi đổi sổ.'); return; }
    setSelected(book); setMembers([]); setRows([]); setBusy(true); setMessage('');
    try {
      const prefix = `/api/family-books/${book.id}`;
      const [people, transactions] = await Promise.all([
        request<FamilyMember[]>(`${prefix}/members`, 'GET', undefined, token),
        request<FamilyRow[]>(`${prefix}/transactions`, 'GET', undefined, token),
      ]);
      setMembers(people); setRows(transactions);
    } catch (cause) { setMessage(messageOf(cause)); }
    finally { setBusy(false); }
  }

  async function addMember() {
    if (!selected || !email.trim()) { setMessage('Nhập email tài khoản đã đăng ký.'); return; }
    setBusy(true); setMessage('');
    try {
      await request(`/api/family-books/${selected.id}/members`, 'POST', { email: email.trim(), role }, token);
      setEmail('');
      setMembers(await request<FamilyMember[]>(`/api/family-books/${selected.id}/members`, 'GET', undefined, token));
      setMessage('Đã thêm thành viên.');
    } catch (cause) { setMessage(messageOf(cause)); }
    finally { setBusy(false); }
  }

  async function addRow() {
    if (!selected) return;
    if (!pendingRow && (!/^\d{1,9}$/.test(amount) || Number(amount) < 1 ||
        !/^\d{4}-\d{2}-\d{2}$/.test(date) || Number.isNaN(new Date(date).getTime()) ||
        new Date(date).toISOString().slice(0, 10) !== date || date > today())) {
      setMessage('Nhập số tiền nguyên dương và ngày hợp lệ, không sau hôm nay.'); return;
    }
    const payload = pendingRow ?? { operationId: Crypto.randomUUID(), kind, amountVnd: Number(amount), occurredOn: date, note: note.trim() };
    setPendingRow(payload); setBusy(true); setMessage('');
    try {
      await request(`/api/family-books/${selected.id}/transactions`, 'POST', payload, token);
    } catch (cause) {
      const status = statusOf(cause);
      if (status >= 400 && status < 500) setPendingRow(null);
      setMessage(status ? messageOf(cause) : 'Chưa rõ kết quả. Bấm Ghi lại để gửi cùng mã và cùng dữ liệu.');
      setBusy(false);
      return;
    }
    setPendingRow(null); setAmount(''); setNote('');
    try {
      setRows(await request<FamilyRow[]>(`/api/family-books/${selected.id}/transactions`, 'GET', undefined, token));
      setMessage('Đã ghi giao dịch.');
    } catch { setMessage('Đã ghi, chưa tải được lịch sử. Bấm Tải lại sổ đang chọn.'); }
    finally { setBusy(false); }
  }

  function clearPending() {
    Alert.alert('Bỏ lần gửi đang chờ?', 'Nếu lần gửi trước đã thành công, tạo yêu cầu mới có thể làm dữ liệu bị trùng. Hãy tải lại và kiểm tra trước.',
      [{ text: 'Hủy', style: 'cancel' }, { text: 'Bỏ lần gửi', style: 'destructive', onPress: () => { setPendingBook(null); setPendingRow(null); } }]);
  }

  return (
    <View style={styles.panel}>
      <Text style={styles.heading}>Sổ gia đình</Text>
      <Text style={styles.note}>Sổ riêng với sổ cá nhân. Danh sách hiển thị tối đa 50 giao dịch.</Text>
      <TextInput style={styles.input} placeholder="Tên sổ gia đình" value={bookName}
        onChangeText={setBookName} editable={!busy && !pendingBook} maxLength={80} />
      <Pressable style={styles.button} disabled={busy} onPress={createBook}>
        <Text style={styles.buttonText}>{pendingBook ? 'Tạo lại cùng mã' : 'Tạo sổ'}</Text>
      </Pressable>
      <Pressable style={styles.button} disabled={busy} onPress={loadBooks}>
        <Text style={styles.buttonText}>Tải danh sách sổ</Text>
      </Pressable>
      {books.map(book => (
        <Pressable key={book.id} style={styles.choice} disabled={busy} onPress={() => selectBook(book)}>
          <Text>{book.name} · {book.role}</Text>
        </Pressable>
      ))}
      {selected && (
        <View>
          <Text style={styles.heading}>{selected.name} · {selected.role}</Text>
          <Text style={styles.note}>Thành viên</Text>
          {members.map(member => <Text key={member.userId}>{member.displayName} · {member.role}</Text>)}
          {selected.role === 'Owner' && (
            <View>
              <TextInput style={styles.input} placeholder="Email tài khoản đã đăng ký" value={email}
                onChangeText={setEmail} autoCapitalize="none" keyboardType="email-address" editable={!busy} />
              <View style={styles.choices}>
                {(['Viewer', 'Editor'] as const).map(value => (
                  <Pressable key={value} style={styles.choice} disabled={busy} onPress={() => setRole(value)}>
                    <Text>{role === value ? '✓ ' : ''}{value === 'Viewer' ? 'Chỉ xem' : 'Được ghi'}</Text>
                  </Pressable>
                ))}
              </View>
              <Pressable style={styles.button} disabled={busy} onPress={addMember}>
                <Text style={styles.buttonText}>Thêm thành viên</Text>
              </Pressable>
            </View>
          )}
          {selected.role !== 'Viewer' && (
            <View>
              <Text style={styles.note}>Ghi khoản Thu hoặc Chi</Text>
              <View style={styles.choices}>
                {(['Expense', 'Income'] as const).map(value => (
                  <Pressable key={value} style={styles.choice} disabled={busy || !!pendingRow} onPress={() => setKind(value)}>
                    <Text>{kind === value ? '✓ ' : ''}{value === 'Income' ? 'Thu' : 'Chi'}</Text>
                  </Pressable>
                ))}
              </View>
              <TextInput style={styles.input} placeholder="Số tiền VND" keyboardType="numeric"
                value={amount} onChangeText={setAmount} editable={!busy && !pendingRow} />
              <TextInput style={styles.input} placeholder="Ngày YYYY-MM-DD"
                value={date} onChangeText={setDate} editable={!busy && !pendingRow} />
              <TextInput style={styles.input} placeholder="Ghi chú"
                value={note} onChangeText={setNote} editable={!busy && !pendingRow} maxLength={500} />
              <Pressable style={styles.button} disabled={busy} onPress={addRow}>
                <Text style={styles.buttonText}>{pendingRow ? 'Ghi lại cùng mã' : 'Ghi giao dịch'}</Text>
              </Pressable>
            </View>
          )}
          <Text style={styles.note}>Giao dịch gần đây</Text>
          {rows.map(row => <Text key={row.id}>{row.occurredOn} · {row.kind === 'Income' ? '+' : '-'}{row.amountVnd.toLocaleString('vi-VN')} ₫ {row.note}</Text>)}
          <Pressable disabled={busy} onPress={() => selectBook(selected)}>
            <Text style={styles.link}>Tải lại sổ đang chọn</Text>
          </Pressable>
        </View>
      )}
      {(pendingBook || pendingRow) && <Pressable disabled={busy} onPress={clearPending}><Text style={styles.link}>Bỏ lần gửi đang chờ</Text></Pressable>}
      {!!message && <Text style={styles.message}>{message}</Text>}
    </View>
  );
}

const styles = StyleSheet.create({
  panel: { borderTopWidth: 1, borderColor: '#dbe5dd', paddingTop: 14, gap: 8 },
  heading: { color: '#183d31', fontSize: 20, fontWeight: '700', marginTop: 8 },
  note: { color: '#566b5c', marginTop: 8 },
  input: { borderWidth: 1, borderColor: '#9bb2a2', borderRadius: 10, padding: 12, fontSize: 16, marginTop: 8 },
  button: { backgroundColor: '#245641', borderRadius: 10, padding: 12, alignItems: 'center', marginTop: 6 },
  buttonText: { color: '#fff', fontWeight: '700' },
  choices: { flexDirection: 'row', flexWrap: 'wrap', gap: 8 },
  choice: { borderWidth: 1, borderColor: '#9bb2a2', borderRadius: 10, padding: 10, marginTop: 6 },
  link: { color: '#245641', fontWeight: '600', marginTop: 8 },
  message: { color: '#a33a2b', marginTop: 8 },
});
