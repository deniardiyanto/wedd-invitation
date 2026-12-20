import { useEffect, useState } from 'react';
import { admin } from '../../lib/api.js';
import { useAsync } from '../../hooks/hooks.js';
import { formatDuration, formatIdr } from '../../lib/format.js';
import { ErrorBox, Field, fmtDateTime, Loading, Modal, Notice, PageHeader, Pager } from '../../components/admin/ui.jsx';
import { OrderBadge } from '../app/BillingPage.jsx';

const EMPTY = {
  key: '', name: '', description: '', priceIdr: 0, durationDays: 365, maxInvitations: 3, maxGuestsPerInvitation: 100,
  maxPhotosPerInvitation: 15, allowPremiumTemplates: false, active: true, sortOrder: 10,
};

function PlanForm({ plan, onClose, onSaved }) {
  const isNew = !plan.id;
  const [v, setV] = useState({ ...EMPTY, ...plan });
  const [errors, setErrors] = useState({});
  const [formError, setFormError] = useState('');
  const [busy, setBusy] = useState(false);
  const set = (k) => (e) => setV({ ...v, [k]: e.target.type === 'checkbox' ? e.target.checked : e.target.value });

  const submit = async (e) => {
    e.preventDefault();
    const er = {};
    if (isNew && !/^[a-z0-9][a-z0-9-]{1,29}$/.test(v.key)) er.key = 'Huruf kecil, angka, strip; 2–30 karakter.';
    if (v.name.trim().length < 2) er.name = 'Nama minimal 2 karakter.';
    const num = (k, min, max) => { const n = Number(v[k]); if (!Number.isInteger(n) || n < min || n > max) er[k] = `Bilangan bulat ${min}–${max}.`; };
    num('priceIdr', 0, 1_000_000_000); num('durationDays', 0, 3650); num('maxInvitations', 1, 1000);
    num('maxGuestsPerInvitation', 1, 100000); num('maxPhotosPerInvitation', 0, 1000); num('sortOrder', 0, 1000);
    if (Number(v.priceIdr) > 0 && Number(v.durationDays) <= 0) er.durationDays = 'Paket berbayar wajib punya lama langganan.';
    setErrors(er);
    if (Object.keys(er).length) return;
    setBusy(true); setFormError('');
    const body = {
      key: v.key.trim(), name: v.name.trim(), description: (v.description || '').trim(), priceIdr: Number(v.priceIdr), durationDays: Number(v.durationDays),
      maxInvitations: Number(v.maxInvitations), maxGuestsPerInvitation: Number(v.maxGuestsPerInvitation), maxPhotosPerInvitation: Number(v.maxPhotosPerInvitation),
      allowPremiumTemplates: !!v.allowPremiumTemplates, active: !!v.active, sortOrder: Number(v.sortOrder),
    };
    try {
      if (isNew) await admin.post('/api/platform/plans', body); else await admin.put(`/api/platform/plans/${plan.id}`, body);
      onSaved();
    } catch (err) { setErrors(err.fields || {}); setFormError(err.message); } finally { setBusy(false); }
  };

  return (
    <Modal title={isNew ? 'Paket baru' : `Ubah paket ${plan.name}`} onClose={onClose}>
      <form className="adm-form" onSubmit={submit} noValidate>
        <Field label="Kunci *" error={errors.key} hint="Tidak dapat diubah setelah dibuat."><input value={v.key} disabled={!isNew} maxLength={30} onChange={set('key')} /></Field>
        <Field label="Nama *" error={errors.name}><input value={v.name} maxLength={60} onChange={set('name')} /></Field>
        <Field label="Deskripsi" error={errors.description}><input value={v.description} maxLength={300} onChange={set('description')} /></Field>
        <div className="adm-grid2">
          <Field label="Harga (Rp)" error={errors.priceIdr}><input type="number" min={0} value={v.priceIdr} onChange={set('priceIdr')} /></Field>
          <Field label="Lama (hari)" error={errors.durationDays} hint="0 hanya untuk paket gratis."><input type="number" min={0} value={v.durationDays} onChange={set('durationDays')} /></Field>
          <Field label="Maks. undangan aktif" error={errors.maxInvitations}><input type="number" min={1} value={v.maxInvitations} onChange={set('maxInvitations')} /></Field>
          <Field label="Maks. tamu / undangan" error={errors.maxGuestsPerInvitation}><input type="number" min={1} value={v.maxGuestsPerInvitation} onChange={set('maxGuestsPerInvitation')} /></Field>
          <Field label="Maks. foto / undangan" error={errors.maxPhotosPerInvitation}><input type="number" min={0} value={v.maxPhotosPerInvitation} onChange={set('maxPhotosPerInvitation')} /></Field>
          <Field label="Urutan" error={errors.sortOrder}><input type="number" min={0} value={v.sortOrder} onChange={set('sortOrder')} /></Field>
        </div>
        <label className="adm-check"><input type="checkbox" checked={!!v.allowPremiumTemplates} onChange={set('allowPremiumTemplates')} /> Boleh memakai template &amp; tema premium</label>
        <label className="adm-check"><input type="checkbox" checked={!!v.active} onChange={set('active')} /> Aktif (tampil dan bisa dibeli)</label>
        <p className="adm-muted">Perubahan harga tidak mengubah pesanan yang sudah dibuat. Perubahan batas langsung berlaku untuk pemeriksaan berikutnya.</p>
        <Notice kind="error">{formError}</Notice>
        <div className="adm-form-actions">
          <button type="button" className="adm-btn" onClick={onClose}>Batal</button>
          <button type="submit" className="adm-btn primary" disabled={busy}>{busy ? 'Menyimpan…' : 'Simpan'}</button>
        </div>
      </form>
    </Modal>
  );
}

export function PlansPage() {
  const { data, error, loading, reload } = useAsync((s) => admin.get('/api/platform/plans', s), []);
  const [editing, setEditing] = useState(null);
  const [flash, setFlash] = useState('');
  return (
    <>
      <PageHeader title="Paket"><button type="button" className="adm-btn primary" onClick={() => setEditing({})}>Paket baru</button></PageHeader>
      <p className="adm-muted">Batas di sini diperiksa backend pada setiap aksi (membuat undangan, menambah tamu/foto, memilih template premium). Paket <code>free</code> menjadi bawaan semua customer.</p>
      <Notice>{flash}</Notice>
      {loading && <Loading />}
      {error && <ErrorBox error={error} onRetry={reload} />}
      {data && (
        <div className="adm-table-wrap">
          <table className="adm-table">
            <thead><tr><th>Paket</th><th>Harga</th><th>Undangan</th><th>Tamu</th><th>Foto</th><th>Premium</th><th>Status</th><th /></tr></thead>
            <tbody>
              {data.map((p) => (
                <tr key={p.id}>
                  <td data-label="Paket"><strong>{p.name}</strong><div className="adm-muted"><code>{p.key}</code></div></td>
                  <td data-label="Harga">{formatIdr(p.priceIdr)}{p.priceIdr > 0 && <div className="adm-muted">/ {formatDuration(p.durationDays)}</div>}</td>
                  <td data-label="Undangan">{p.maxInvitations}</td>
                  <td data-label="Tamu">{p.maxGuestsPerInvitation}</td>
                  <td data-label="Foto">{p.maxPhotosPerInvitation}</td>
                  <td data-label="Premium">{p.allowPremiumTemplates ? 'Ya' : 'Tidak'}</td>
                  <td data-label="Status"><span className={`badge ${p.active ? 'ok' : 'no'}`}>{p.active ? 'Aktif' : 'Nonaktif'}</span></td>
                  <td className="actions"><button type="button" className="adm-btn sm" onClick={() => setEditing(p)}>Ubah</button></td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      )}
      {editing && <PlanForm plan={editing} onClose={() => setEditing(null)} onSaved={() => { setEditing(null); setFlash('Paket tersimpan.'); reload(); }} />}
    </>
  );
}

const STATUSES = [['', 'Semua status'], ['Pending', 'Menunggu bayar'], ['Paid', 'Lunas'], ['Failed', 'Gagal'], ['Expired', 'Kedaluwarsa']];

export function OrdersPage() {
  const [status, setStatus] = useState('');
  const [search, setSearch] = useState('');
  const [debounced, setDebounced] = useState('');
  const [page, setPage] = useState(1);
  const [exportError, setExportError] = useState('');
  useEffect(() => { const t = setTimeout(() => { setDebounced(search); setPage(1); }, 300); return () => clearTimeout(t); }, [search]);
  const { data, error, loading, reload } = useAsync(
    (s) => admin.get(`/api/platform/orders?status=${status}&search=${encodeURIComponent(debounced)}&page=${page}&pageSize=20`, s),
    [status, debounced, page],
  );
  const exportCsv = async () => {
    setExportError('');
    try { await admin.download(`/api/platform/orders/export.csv?status=${status}`, 'transaksi.csv'); } catch (e) { setExportError(e.message); }
  };
  return (
    <>
      <PageHeader title="Transaksi"><button type="button" className="adm-btn" onClick={exportCsv}>Unduh CSV</button></PageHeader>
      <Notice kind="error">{exportError}</Notice>
      <div className="adm-filters">
        <input className="adm-search" type="search" placeholder="Cari invoice atau nama customer…" value={search} onChange={(e) => setSearch(e.target.value)} aria-label="Cari transaksi" />
        <select value={status} onChange={(e) => { setStatus(e.target.value); setPage(1); }} aria-label="Filter status">
          {STATUSES.map(([k, l]) => <option key={k} value={k}>{l}</option>)}
        </select>
      </div>
      {loading && <Loading />}
      {error && <ErrorBox error={error} onRetry={reload} />}
      {data && data.items.length === 0 && <p className="adm-muted">Belum ada transaksi.</p>}
      {data && data.items.length > 0 && (
        <div className="adm-table-wrap">
          <table className="adm-table">
            <thead><tr><th>Invoice</th><th>Customer</th><th>Paket</th><th>Nominal</th><th>Status</th><th>Dibuat</th><th>Dibayar</th></tr></thead>
            <tbody>
              {data.items.map((o) => (
                <tr key={o.id}>
                  <td data-label="Invoice"><code>{o.invoiceNo}</code></td>
                  <td data-label="Customer">{o.tenantName}</td>
                  <td data-label="Paket">{o.planName}</td>
                  <td data-label="Nominal">{formatIdr(o.amountIdr)}</td>
                  <td data-label="Status"><OrderBadge status={o.status} /></td>
                  <td data-label="Dibuat">{fmtDateTime(o.createdAt)}</td>
                  <td data-label="Dibayar">{o.paidAt ? fmtDateTime(o.paidAt) : '—'}</td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      )}
      {data && <Pager page={page} pageSize={20} total={data.total} onPage={setPage} />}
    </>
  );
}

export function RevenuePage() {
  const { data, error, loading, reload } = useAsync((s) => admin.get('/api/platform/reports/revenue', s), []);
  const max = data ? Math.max(1, ...data.byMonth.map((m) => m.revenueIdr)) : 1;
  return (
    <>
      <PageHeader title="Laporan pendapatan" />
      {loading && <Loading />}
      {error && <ErrorBox error={error} onRetry={reload} />}
      {data && (
        <>
          <div className="adm-stats">
            <div className="adm-stat"><strong className="money">{formatIdr(data.revenueIdr)}</strong><span>Total pendapatan (lunas)</span></div>
            <div className="adm-stat"><strong>{data.paidOrders}</strong><span>Pesanan lunas</span></div>
            <div className="adm-stat"><strong>{data.activeSubscriptions}</strong><span>Langganan aktif</span></div>
            <div className="adm-stat"><strong>{data.pendingOrders}</strong><span>Menunggu bayar</span></div>
            <div className="adm-stat"><strong>{data.failedOrders + data.expiredOrders}</strong><span>Gagal / kedaluwarsa</span></div>
          </div>

          <h2 className="adm-h2">Per paket</h2>
          {data.byPlan.length === 0 ? <p className="adm-muted">Belum ada pesanan lunas.</p> : (
            <div className="adm-table-wrap">
              <table className="adm-table">
                <thead><tr><th>Paket</th><th>Pesanan lunas</th><th>Pendapatan</th></tr></thead>
                <tbody>{data.byPlan.map((p) => (
                  <tr key={p.key}><td data-label="Paket">{p.name}</td><td data-label="Pesanan">{p.paidOrders}</td><td data-label="Pendapatan">{formatIdr(p.revenueIdr)}</td></tr>
                ))}</tbody>
              </table>
            </div>
          )}

          <h2 className="adm-h2">Per bulan</h2>
          {data.byMonth.length === 0 ? <p className="adm-muted">Belum ada data.</p> : (
            <ul className="rev-bars">
              {data.byMonth.map((m) => (
                <li key={m.month}>
                  <span>{m.month}</span>
                  <i style={{ width: `${Math.max(2, (m.revenueIdr / max) * 100)}%` }} />
                  <b>{formatIdr(m.revenueIdr)} <small>({m.paidOrders})</small></b>
                </li>
              ))}
            </ul>
          )}
        </>
      )}
    </>
  );
}
