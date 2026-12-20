import { useEffect, useState } from 'react';
import { Link, useParams } from 'react-router-dom';
import { admin } from '../../lib/api.js';
import { useAsync } from '../../hooks/hooks.js';
import { formatIdr } from '../../lib/format.js';
import { ErrorBox, fmtDateTime, Loading, Notice, PageHeader } from '../../components/admin/ui.jsx';
import { OrderBadge } from './BillingPage.jsx';

/**
 * Halaman bayar untuk penyedia TIRUAN (pengembangan/uji). Tombol di sini hanya meminta backend mengirim notifikasi
 * bertanda tangan ke jalur verifikasi yang sama dengan webhook asli; status tidak diubah dari browser.
 * Dengan penyedia asli, pengguna diarahkan ke halaman bayar penyedia dan halaman ini hanya menampilkan status.
 */
export default function PayMockPage() {
  const { orderId } = useParams();
  const order = useAsync((s) => admin.get(`/api/app/billing/orders/${orderId}`, s), [orderId]);
  const summary = useAsync((s) => admin.get('/api/app/billing', s), []);
  const [busy, setBusy] = useState('');
  const [error, setError] = useState('');
  const [current, setCurrent] = useState(null);

  useEffect(() => { if (order.data) setCurrent(order.data); }, [order.data]);

  // Menunggu notifikasi penyedia: cek status berkala selagi pesanan masih tertunda.
  useEffect(() => {
    if (!current || current.status !== 'Pending') return undefined;
    const t = setInterval(async () => {
      try { setCurrent(await admin.get(`/api/app/billing/orders/${orderId}`)); } catch { /* coba lagi pada putaran berikutnya */ }
    }, 4000);
    return () => clearInterval(t);
  }, [current, orderId]);

  const simulate = async (outcome) => {
    setBusy(outcome); setError('');
    try { setCurrent(await admin.post(`/api/app/billing/orders/${orderId}/simulate`, { outcome })); }
    catch (e) { setError(e.message); } finally { setBusy(''); }
  };

  const o = current;
  const mock = summary.data?.mockProvider;
  return (
    <>
      <PageHeader title="Pembayaran" />
      {order.loading && !o && <Loading />}
      {order.error && <ErrorBox error={order.error} onRetry={order.reload} />}
      {o && (
        <section className="adm-card pay-card">
          <h2>{o.planName} <OrderBadge status={o.status} /></h2>
          <p className="pay-amount">{formatIdr(o.amountIdr)}</p>
          <p className="adm-muted">Invoice <code>{o.invoiceNo}</code> · dibuat {fmtDateTime(o.createdAt)}</p>

          {o.status === 'Pending' && (
            <>
              <p className="adm-muted">Berlaku sampai {fmtDateTime(o.expiresAt)}.</p>
              {mock ? (
                <>
                  <Notice kind="error">{error}</Notice>
                  <div className="pay-demo">
                    <strong>Mode uji (penyedia tiruan)</strong>
                    <p className="adm-muted">Tidak ada uang sungguhan. Tombol di bawah mengirim notifikasi bertanda tangan yang diverifikasi backend, sama seperti webhook penyedia asli.</p>
                    <div className="adm-form-actions">
                      <button type="button" className="adm-btn primary" disabled={!!busy} onClick={() => simulate('paid')}>{busy === 'paid' ? 'Memproses…' : 'Simulasikan bayar berhasil'}</button>
                      <button type="button" className="adm-btn" disabled={!!busy} onClick={() => simulate('failed')}>Simulasikan gagal</button>
                    </div>
                  </div>
                </>
              ) : <p className="adm-muted">Selesaikan pembayaran di halaman penyedia. Status di sini diperbarui otomatis setelah penyedia mengonfirmasi.</p>}
            </>
          )}
          {o.status === 'Paid' && <Notice>Pembayaran diterima. Paket Anda sudah aktif{o.paidAt ? ` (${fmtDateTime(o.paidAt)})` : ''}.</Notice>}
          {(o.status === 'Failed' || o.status === 'Expired') && <Notice kind="error">Pesanan ini {o.status === 'Failed' ? 'gagal' : 'kedaluwarsa'}. Silakan buat pesanan baru.</Notice>}
          <p><Link className="adm-btn" to="/app/billing">Kembali ke Paket & Tagihan</Link></p>
        </section>
      )}
    </>
  );
}
