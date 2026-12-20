import { useState } from 'react';
import { Link, useNavigate } from 'react-router-dom';
import { admin } from '../../lib/api.js';
import { useAsync } from '../../hooks/hooks.js';
import { formatDuration, formatIdr } from '../../lib/format.js';
import { ErrorBox, fmtDateTime, Loading, Notice, PageHeader } from '../../components/admin/ui.jsx';

export const ORDER_STATUS = {
  Pending: ['Menunggu bayar', ''], Paid: ['Lunas', 'ok'], Failed: ['Gagal', 'no'], Expired: ['Kedaluwarsa', 'no'],
};

export function OrderBadge({ status }) {
  const [label, cls] = ORDER_STATUS[status] || [status, ''];
  return <span className={`badge ${cls}`}>{label}</span>;
}

/** Ringkasan batas sebuah paket, dipakai di kartu paket dan ringkasan paket aktif. */
export function PlanFacts({ plan }) {
  return (
    <ul className="plan-facts">
      <li><strong>{plan.maxInvitations}</strong> undangan aktif</li>
      <li><strong>{plan.maxGuestsPerInvitation}</strong> tamu per undangan</li>
      <li><strong>{plan.maxPhotosPerInvitation}</strong> foto galeri per undangan</li>
      <li className={plan.allowPremiumTemplates ? '' : 'off'}>{plan.allowPremiumTemplates ? 'Template & tema premium' : 'Tanpa template premium'}</li>
    </ul>
  );
}

export default function BillingPage() {
  const navigate = useNavigate();
  const summary = useAsync((s) => admin.get('/api/app/billing', s), []);
  const plans = useAsync((s) => admin.get('/api/app/billing/plans', s), []);
  const orders = useAsync((s) => admin.get('/api/app/billing/orders', s), []);
  const [busy, setBusy] = useState('');
  const [error, setError] = useState('');

  const buy = async (plan) => {
    setBusy(plan.key); setError('');
    try {
      const order = await admin.post('/api/app/billing/checkout', { planKey: plan.key });
      // Tautan bayar penyedia asli berupa URL penuh; penyedia tiruan memakai halaman di aplikasi ini.
      if (/^https?:\/\//.test(order.payUrl || '')) window.location.assign(order.payUrl);
      else navigate(order.payUrl || `/app/bayar/${order.id}`);
    } catch (e) { setError(e.message); setBusy(''); }
  };

  const s = summary.data;
  return (
    <>
      <PageHeader title="Paket & Tagihan" />
      {summary.loading && <Loading />}
      {summary.error && <ErrorBox error={summary.error} onRetry={summary.reload} />}
      {s && (
        <section className="adm-card plan-current">
          <h2>Paket Anda: {s.plan.name} {s.isFree && <span className="badge">Bawaan</span>}</h2>
          <PlanFacts plan={s.plan} />
          <p className="adm-muted">
            Terpakai: {s.invitationsUsed} dari {s.plan.maxInvitations} undangan aktif.{' '}
            {s.isFree ? 'Anda memakai paket gratis.' : s.endsAt ? `Berlaku sampai ${fmtDateTime(s.endsAt)}.` : 'Tanpa batas waktu.'}
          </p>
          {!s.isFree && <p className="adm-muted">Undangan yang sudah terbit tetap tayang walau paket berakhir; batas baru berlaku untuk penambahan berikutnya.</p>}
        </section>
      )}

      <Notice kind="error">{error}</Notice>
      <h2 className="adm-h2">Pilih atau perpanjang paket</h2>
      {plans.loading && <Loading />}
      {plans.error && <ErrorBox error={plans.error} onRetry={plans.reload} />}
      {plans.data && (
        <div className="plan-grid">
          {plans.data.map((p) => {
            const current = s?.plan.key === p.key;
            return (
              <article key={p.id} className={`adm-card plan-card${current ? ' current' : ''}`}>
                <h3>{p.name}</h3>
                <p className="plan-price">{formatIdr(p.priceIdr)}{p.priceIdr > 0 && <small> / {formatDuration(p.durationDays)}</small>}</p>
                {p.description && <p className="adm-muted">{p.description}</p>}
                <PlanFacts plan={p} />
                {p.priceIdr > 0 ? (
                  <button type="button" className="adm-btn primary" disabled={!!busy} onClick={() => buy(p)}>
                    {busy === p.key ? 'Memproses…' : current ? 'Perpanjang' : 'Pilih paket'}
                  </button>
                ) : <span className="adm-muted">{current ? 'Paket Anda saat ini' : 'Paket bawaan'}</span>}
              </article>
            );
          })}
        </div>
      )}
      <p className="adm-muted">Mengganti ke paket lain berlaku segera tanpa prorata; membeli paket yang sama menambah masa berlaku.</p>

      <h2 className="adm-h2">Riwayat pesanan</h2>
      {orders.loading && <Loading />}
      {orders.error && <ErrorBox error={orders.error} onRetry={orders.reload} />}
      {orders.data && orders.data.length === 0 && <p className="adm-muted">Belum ada pesanan.</p>}
      {orders.data && orders.data.length > 0 && (
        <div className="adm-table-wrap">
          <table className="adm-table">
            <thead><tr><th>Invoice</th><th>Paket</th><th>Nominal</th><th>Status</th><th>Dibuat</th><th /></tr></thead>
            <tbody>
              {orders.data.map((o) => (
                <tr key={o.id}>
                  <td data-label="Invoice"><code>{o.invoiceNo}</code></td>
                  <td data-label="Paket">{o.planName}</td>
                  <td data-label="Nominal">{formatIdr(o.amountIdr)}</td>
                  <td data-label="Status"><OrderBadge status={o.status} /></td>
                  <td data-label="Dibuat">{fmtDateTime(o.createdAt)}</td>
                  <td className="actions">{o.status === 'Pending' && <Link className="adm-btn sm" to={`/app/bayar/${o.id}`}>Bayar</Link>}</td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      )}
    </>
  );
}
