import { useEffect, useState } from 'react';
import { Route, Routes } from 'react-router-dom';
import { RequireAuth } from '../../lib/auth.jsx';
import { admin } from '../../lib/api.js';
import { useAsync } from '../../hooks/hooks.js';
import '../../styles/admin.css';
import AdminShell from '../../components/admin/Shell.jsx';
import AccountPage from '../app/AccountPage.jsx';
import { TemplatesPage, ThemesPage } from './CatalogPages.jsx';
import { OrdersPage, PlansPage, RevenuePage } from './BillingPages.jsx';
import { ErrorBox, fmtDateTime, Loading, Notice, PageHeader, Pager, StatusBadge } from '../../components/admin/ui.jsx';

const LINKS = [
  ['/platform', 'Ringkasan', true],
  ['/platform/tenants', 'Customer'],
  ['/platform/templates', 'Template'],
  ['/platform/themes', 'Tema'],
  ['/platform/plans', 'Paket'],
  ['/platform/orders', 'Transaksi'],
  ['/platform/revenue', 'Laporan'],
  ['/platform/audit', 'Log aktivitas'],
  ['/platform/account', 'Akun'],
];

function Overview() {
  const { data, error, loading, reload } = useAsync((s) => admin.get('/api/platform/overview', s), []);
  const cards = data && [
    ['Customer', data.tenants], ['Ditangguhkan', data.suspendedTenants],
    ['Undangan', data.invitations], ['Undangan terbit', data.publishedInvitations],
    ['Tamu (semua)', data.guests], ['RSVP (semua)', data.rsvps],
  ];
  return (
    <>
      <PageHeader title="Ringkasan platform" />
      {loading && <Loading />}
      {error && <ErrorBox error={error} onRetry={reload} />}
      {cards && <div className="adm-stats">{cards.map(([l, v]) => <div key={l} className="adm-stat"><strong>{v}</strong><span>{l}</span></div>)}</div>}
      <p className="adm-muted">Paket, transaksi, dan laporan akan hadir di fase berikutnya.</p>
    </>
  );
}

const PAGE_SIZE = 20;

function Tenants() {
  const [search, setSearch] = useState('');
  const [debounced, setDebounced] = useState('');
  const [page, setPage] = useState(1);
  const [flash, setFlash] = useState({ kind: 'ok', text: '' });
  useEffect(() => { const t = setTimeout(() => { setDebounced(search); setPage(1); }, 300); return () => clearTimeout(t); }, [search]);

  const { data, error, loading, reload } = useAsync(
    (s) => admin.get(`/api/platform/tenants?search=${encodeURIComponent(debounced)}&page=${page}&pageSize=${PAGE_SIZE}`, s),
    [debounced, page],
  );

  const toggle = async (t) => {
    const target = t.status === 'Active' ? 'Suspended' : 'Active';
    const msg = target === 'Suspended'
      ? `Tangguhkan “${t.name}”? Customer tidak bisa login dan semua undangannya tidak bisa dibuka tamu.`
      : `Aktifkan kembali “${t.name}”?`;
    if (!window.confirm(msg)) return;
    try { await admin.patch(`/api/platform/tenants/${t.id}/status`, { status: target }); setFlash({ kind: 'ok', text: 'Status diperbarui.' }); reload(); }
    catch (e) { setFlash({ kind: 'error', text: e.message }); }
  };

  return (
    <>
      <PageHeader title="Customer" />
      <Notice kind={flash.kind}>{flash.text}</Notice>
      <input className="adm-search" type="search" placeholder="Cari nama atau email…" value={search}
        onChange={(e) => setSearch(e.target.value)} aria-label="Cari customer" />
      {loading && <Loading />}
      {error && <ErrorBox error={error} onRetry={reload} />}
      {data && data.items.length === 0 && <p className="adm-muted">Tidak ada customer.</p>}
      {data && data.items.length > 0 && (
        <div className="adm-table-wrap">
          <table className="adm-table">
            <thead><tr><th>Nama</th><th>Pemilik</th><th>Status</th><th>Undangan</th><th>Terbit</th><th>Daftar</th><th /></tr></thead>
            <tbody>
              {data.items.map((t) => (
                <tr key={t.id}>
                  <td data-label="Nama"><strong>{t.name}</strong></td>
                  <td data-label="Pemilik">{t.ownerEmail || '—'}</td>
                  <td data-label="Status"><StatusBadge status={t.status} /></td>
                  <td data-label="Undangan">{t.invitations}</td>
                  <td data-label="Terbit">{t.publishedInvitations}</td>
                  <td data-label="Daftar">{fmtDateTime(t.createdAt)}</td>
                  <td className="actions">
                    <button type="button" className={`adm-btn sm ${t.status === 'Active' ? 'danger' : 'primary'}`} onClick={() => toggle(t)}>
                      {t.status === 'Active' ? 'Tangguhkan' : 'Aktifkan'}
                    </button>
                  </td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      )}
      {data && <Pager page={page} pageSize={PAGE_SIZE} total={data.total} onPage={setPage} />}
    </>
  );
}

function Audit() {
  const [page, setPage] = useState(1);
  const { data, error, loading, reload } = useAsync((s) => admin.get(`/api/platform/audit?page=${page}&pageSize=50`, s), [page]);
  return (
    <>
      <PageHeader title="Log aktivitas" />
      {loading && <Loading />}
      {error && <ErrorBox error={error} onRetry={reload} />}
      {data && (
        <div className="adm-table-wrap">
          <table className="adm-table">
            <thead><tr><th>Waktu</th><th>Aksi</th><th>Objek</th><th>Detail</th><th>Tenant</th><th>User</th><th>IP</th></tr></thead>
            <tbody>
              {data.items.map((a) => (
                <tr key={a.id}>
                  <td data-label="Waktu">{fmtDateTime(a.createdAt)}</td>
                  <td data-label="Aksi"><code>{a.action}</code></td>
                  <td data-label="Objek">{a.entityType ? `${a.entityType}${a.entityId ? ` #${a.entityId}` : ''}` : '—'}</td>
                  <td data-label="Detail">{a.detail || '—'}</td>
                  <td data-label="Tenant">{a.tenantId ?? '—'}</td>
                  <td data-label="User">{a.userId ?? '—'}</td>
                  <td data-label="IP">{a.ip || '—'}</td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      )}
      {data && <Pager page={page} pageSize={50} total={data.total} onPage={setPage} />}
    </>
  );
}

function Layout() {
  return <AdminShell brand="Panel Platform" links={LINKS} />;
}

export default function PlatformApp() {
  return (
    <div className="adm">
      <Routes>
        <Route element={<RequireAuth role="SuperAdmin"><Layout /></RequireAuth>}>
          <Route index element={<Overview />} />
          <Route path="tenants" element={<Tenants />} />
          <Route path="templates" element={<TemplatesPage />} />
          <Route path="themes" element={<ThemesPage />} />
          <Route path="plans" element={<PlansPage />} />
          <Route path="orders" element={<OrdersPage />} />
          <Route path="revenue" element={<RevenuePage />} />
          <Route path="audit" element={<Audit />} />
          <Route path="account" element={<AccountPage />} />
        </Route>
      </Routes>
    </div>
  );
}
