import { useState } from 'react';
import { Alert, Pressable, StyleSheet, Text, TextInput, View } from 'react-native';
import * as Crypto from 'expo-crypto';
import * as ImagePicker from 'expo-image-picker';
import { RecordingPresets, requestRecordingPermissionsAsync, setAudioModeAsync, useAudioRecorder } from 'expo-audio';

type Kind = 'Income' | 'Expense';
type Category = { id: string; name: string; kind: Kind; archivedAt: string | null };
type Request = <T>(path: string, method?: string, data?: object, token?: string) => Promise<T>;
type Draft = { kind: Kind | null; amountVnd: number | null; occurredOn: string | null; note: string | null };
type Payload = { operationId: string; categoryId: string; amountVnd: number; occurredOn: string; note: string; kind: Kind };
type Props = { token: string; apiUrl: string | undefined; request: Request; categories: Category[]; onSaved: () => void };

export default function QuickDraftPanel({ token, apiUrl, request, categories, onSaved }: Props) {
  const recorder = useAudioRecorder(RecordingPresets.HIGH_QUALITY);
  const [recording, setRecording] = useState(false);
  const [busy, setBusy] = useState(false);
  const [message, setMessage] = useState('');
  const [quickText, setQuickText] = useState('');
  const [hasDraft, setHasDraft] = useState(false);
  const [kind, setKind] = useState<Kind | null>(null);
  const [amount, setAmount] = useState('');
  const [date, setDate] = useState('');
  const [note, setNote] = useState('');
  const [categoryId, setCategoryId] = useState('');
  const [pending, setPending] = useState<Payload | null>(null);

  async function upload(path: string, uri: string, name: string, type: string) {
    if (!apiUrl) throw new Error('Chưa đặt EXPO_PUBLIC_API_URL.');
    const form = new FormData();
    form.append('file', { uri, name, type } as unknown as Blob);
    const response = await fetch(`${apiUrl}${path}`, {
      method: 'POST', headers: { Authorization: `Bearer ${token}` }, body: form,
    });
    const result = await response.json().catch(() => null);
    if (!response.ok) throw new Error(result?.message ?? `Không tạo được bản nháp (${response.status}).`);
    acceptDraft(result as Draft);
  }
  function acceptDraft(draft: Draft) {
    setKind(draft.kind === 'Income' || draft.kind === 'Expense' ? draft.kind : null);
    setAmount(typeof draft.amountVnd === 'number' && Number.isSafeInteger(draft.amountVnd) && draft.amountVnd > 0 ? String(draft.amountVnd) : '');
    setDate(typeof draft.occurredOn === 'string' ? draft.occurredOn : '');
    setNote(typeof draft.note === 'string' ? draft.note.slice(0, 500) : '');
    setCategoryId(''); setHasDraft(true);
    setMessage('Kiểm tra và sửa tất cả các trường trước khi lưu.');
  }
  async function fromText() {
    if (!quickText.trim()) { setMessage('Nhập nội dung giao dịch.'); return; }
    setBusy(true); setMessage('');
    try {
      const result = await request<Draft>('/api/books/me/quick-draft/text', 'POST', { text: quickText.trim() }, token);
      acceptDraft(result);
    } catch (e) { setMessage(e instanceof Error ? e.message : 'Không tạo được bản nháp.'); }
    finally { setBusy(false); }
  }
  async function start() {
    setBusy(true); setMessage('');
    try {
      const permission = await requestRecordingPermissionsAsync();
      if (!permission.granted) throw new Error('Cần quyền microphone để ghi âm.');
      await setAudioModeAsync({ allowsRecording: true, playsInSilentMode: true });
      await recorder.prepareToRecordAsync(); recorder.record(); setRecording(true);
    } catch (e) { setMessage(e instanceof Error ? e.message : 'Không ghi âm được.'); }
    finally { setBusy(false); }
  }
  async function stop() {
    setBusy(true); setMessage('');
    try {
      await recorder.stop(); setRecording(false);
      await setAudioModeAsync({ allowsRecording: false });
      if (!recorder.uri) throw new Error('Không tìm thấy bản ghi.');
      await upload('/api/books/me/quick-draft/audio', recorder.uri, 'recording.m4a', 'audio/mp4');
    } catch (e) { setRecording(false); setMessage(e instanceof Error ? e.message : 'Không xử lý được bản ghi.'); }
    finally { setBusy(false); }
  }
  async function photo() {
    setBusy(true); setMessage('');
    try {
      const permission = await ImagePicker.requestCameraPermissionsAsync();
      if (!permission.granted) throw new Error('Cần quyền camera để chụp hóa đơn.');
      const result = await ImagePicker.launchCameraAsync({ mediaTypes: ['images'], quality: 0.7 });
      if (!result.canceled) {
        const asset = result.assets[0];
        if (asset.mimeType && asset.mimeType !== 'image/jpeg') throw new Error('Ảnh phải là JPEG.');
        await upload('/api/books/me/quick-draft/receipt', asset.uri, 'receipt.jpg', 'image/jpeg');
      }
    } catch (e) { setMessage(e instanceof Error ? e.message : 'Không xử lý được ảnh.'); }
    finally { setBusy(false); }
  }
  async function save() {
    const value = Number(amount);
    if (!pending && (!kind || !categoryId || !/^\d{1,9}$/.test(amount) || value < 1 || !/^\d{4}-\d{2}-\d{2}$/.test(date))) {
      setMessage('Chọn loại và danh mục, nhập số nguyên dương và ngày YYYY-MM-DD.'); return;
    }
    if (!pending && !kind) return;
    const payload: Payload = pending ?? { operationId: Crypto.randomUUID(), categoryId, amountVnd: value, occurredOn: date, note: note.trim(), kind: kind! };
    setPending(payload); setBusy(true); setMessage('');
    try {
      const { kind: selectedKind, ...data } = payload;
      await request(selectedKind === 'Income' ? '/api/books/me/transactions/income' : '/api/books/me/transactions', 'POST', data, token);
      setPending(null); setHasDraft(false); setMessage('Đã lưu giao dịch.'); onSaved();
    } catch (e) {
      const status = typeof e === 'object' && e !== null && 'status' in e && typeof e.status === 'number' ? e.status : 0;
      if (status >= 400 && status < 500 && status !== 429) setPending(null);
      setMessage(status >= 400 && status < 500 && status !== 429 && e instanceof Error
        ? e.message : 'Chưa rõ kết quả. Bấm Gửi lại để dùng cùng mã và dữ liệu.');
    } finally { setBusy(false); }
  }
  return <View style={styles.box}>
    <Text style={styles.title}>Nhập nhanh bằng AI</Text>
    <Text>Nội dung chữ, âm thanh hoặc ảnh sẽ được gửi tới OpenAI để tạo bản nháp. Hãy kiểm tra trước khi lưu.</Text>
    <TextInput style={styles.input} value={quickText} onChangeText={setQuickText} maxLength={500}
      editable={!busy && !recording && !pending} placeholder="Ví dụ: ăn trưa 45000 hôm nay" />
    <Pressable disabled={busy || recording || !!pending} style={styles.button} onPress={fromText}>
      <Text style={styles.buttonText}>Tạo nháp từ chữ</Text>
    </Pressable>
    <Pressable disabled={busy || !!pending} style={styles.button} onPress={recording ? stop : start}>
      <Text style={styles.buttonText}>{recording ? 'Dừng và tạo nháp' : 'Bắt đầu ghi âm'}</Text>
    </Pressable>
    <Pressable disabled={busy || recording || !!pending} style={styles.button} onPress={photo}>
      <Text style={styles.buttonText}>Chụp hóa đơn</Text>
    </Pressable>
    {hasDraft && <View style={styles.box}>
      <Text>AI có thể đọc sai. Chọn loại, danh mục và kiểm tra thông tin.</Text>
      <View style={styles.row}>{(['Expense', 'Income'] as const).map(value => <Pressable key={value} disabled={busy || !!pending}
        onPress={() => { setKind(value); setCategoryId(''); }} style={styles.choice}><Text>{kind === value ? '✓ ' : ''}{value === 'Income' ? 'Thu' : 'Chi'}</Text></Pressable>)}</View>
      <TextInput style={styles.input} value={amount} editable={!busy && !pending} onChangeText={setAmount} keyboardType="numeric" placeholder="Số tiền VND" />
      <TextInput style={styles.input} value={date} editable={!busy && !pending} onChangeText={setDate} placeholder="Ngày YYYY-MM-DD" />
      <TextInput style={styles.input} value={note} editable={!busy && !pending} onChangeText={setNote} maxLength={500} placeholder="Ghi chú" />
      <Text>Chọn danh mục:</Text>
      <View style={styles.row}>{categories.filter(c => c.kind === kind && !c.archivedAt).map(c => <Pressable key={c.id} style={styles.choice}
        disabled={busy || !!pending} onPress={() => setCategoryId(c.id)}><Text>{categoryId === c.id ? '✓ ' : ''}{c.name}</Text></Pressable>)}</View>
      <Pressable style={styles.button} disabled={busy || recording} onPress={() => Alert.alert('Xác nhận', 'Lưu giao dịch sau khi kiểm tra?', [
        { text: 'Hủy', style: 'cancel' }, { text: 'Lưu', onPress: () => { void save(); } },
      ])}><Text style={styles.buttonText}>{pending ? 'Gửi lại' : 'Xác nhận và lưu'}</Text></Pressable>
    </View>}
    {busy && <Text>Đang xử lý...</Text>}
    {!!message && <Text>{message}</Text>}
  </View>;
}
const styles = StyleSheet.create({ box: { gap: 10, paddingVertical: 12 }, title: { fontSize: 22, fontWeight: '700' },
  row: { flexDirection: 'row', flexWrap: 'wrap', gap: 8 }, choice: { borderWidth: 1, borderColor: '#9bb2a2', borderRadius: 10, padding: 8 },
  input: { borderWidth: 1, borderColor: '#9bb2a2', borderRadius: 10, padding: 10 },
  button: { backgroundColor: '#245641', borderRadius: 10, padding: 12 }, buttonText: { color: 'white', textAlign: 'center' } });
