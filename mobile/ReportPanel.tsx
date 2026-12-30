import { useState } from 'react';
import { Pressable, StyleSheet, Text, TextInput, View } from 'react-native';
 
type Request = <T>(path: string, method?: string, data?: object, token?: string) => Promise<T>;
type Report = { year: number; month: number; incomeVnd: number; expenseVnd: number;
  differenceVnd: number; transactionCount: number };
type Props = { token: string; request: Request };
 
export default function ReportPanel({ token, request }: Props) {
  const [period, setPeriod] = useState(() => {
    const now = new Date(Date.now() + 7 * 3600000).toISOString();
    return now.slice(0, 7);
  });
  const [report, setReport] = useState<Report | null>(null);
  const [advice, setAdvice] = useState('');
  const [error, setError] = useState('');
  const [busy, setBusy] = useState(false);
  const path = () => {
    const match = /^(\d{4})-(\d{2})$/.exec(period);
    if (!match || Number(match[1]) < 1 || Number(match[1]) > 9998 ||
        Number(match[2]) < 1 || Number(match[2]) > 12) return null;
    return `year=${Number(match[1])}&month=${Number(match[2])}`;
  };
  async function load() {
    const query = path();
    setReport(null); setAdvice(''); setError('');
    if (!query) { setError('Nhập tháng hợp lệ theo dạng YYYY-MM.'); return; }
    setBusy(true);
    try { setReport(await request<Report>(`/api/books/me/reports/monthly?${query}`, 'GET', undefined, token)); }
    catch (cause) { setError(cause instanceof Error ? cause.message : 'Không tải được báo cáo.'); }
    finally { setBusy(false); }
  }
  async function ask() {
    if (!report) return;
    setBusy(true); setAdvice(''); setError('');
    try {
      const result = await request<{ advice: string }>(
        `/api/books/me/reports/monthly/advice?year=${report.year}&month=${report.month}`,
        'POST', {}, token);
      setAdvice(result.advice);
    } catch (cause) { setError(cause instanceof Error ? cause.message : 'Không lấy được gợi ý AI.'); }
    finally { setBusy(false); }
  }
  return <View style={styles.box}>
    <Text style={styles.title}>Báo cáo tháng</Text>
    <TextInput style={styles.input} value={period} placeholder="YYYY-MM" editable={!busy}
      onChangeText={value => { setPeriod(value); setReport(null); setAdvice(''); setError(''); }} />
    <Pressable style={styles.button} onPress={load} disabled={busy}><Text style={styles.buttonText}>Xem báo cáo</Text></Pressable>
    {report && <View>
      <Text>Tháng {report.month}/{report.year}</Text>
      <Text>Thu: {report.incomeVnd.toLocaleString('vi-VN')} ₫</Text>
      <Text>Chi: {report.expenseVnd.toLocaleString('vi-VN')} ₫</Text>
      <Text>Chênh lệch: {report.differenceVnd.toLocaleString('vi-VN')} ₫</Text>
      <Text>Số giao dịch: {report.transactionCount}</Text>
      <Text>Bấm nút sẽ gửi số liệu tổng hợp của tháng tới OpenAI để tạo gợi ý.</Text>
      <Pressable style={styles.button} onPress={ask} disabled={busy || report.transactionCount === 0}>
        <Text style={styles.buttonText}>Nhận gợi ý AI</Text>
      </Pressable>
    </View>}
    {busy && <Text>Đang xử lý...</Text>}
    {!!advice && <Text>Gợi ý AI (hãy tự cân nhắc):{'\n'}{advice}</Text>}
    {!!error && <Text style={styles.error}>{error}</Text>}
  </View>;
}
 
const styles = StyleSheet.create({
  box: { gap: 10, paddingVertical: 14 },
  title: { fontSize: 22, fontWeight: '700', color: '#183d31' },
  input: { borderWidth: 1, borderColor: '#9bb2a2', borderRadius: 10, padding: 12 },
  button: { backgroundColor: '#245641', borderRadius: 10, padding: 12, marginTop: 6 },
  buttonText: { color: 'white', textAlign: 'center', fontWeight: '700' },
  error: { color: '#a33a2b' },
});
