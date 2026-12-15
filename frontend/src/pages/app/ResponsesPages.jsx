import { useState } from 'react';
import { admin } from '../../lib/api.js';
import { useAsync } from '../../hooks/hooks.js';
import { ErrorBox, fmtDateTime, Loading, Notice, PageHeader, Pager } from '../../components/admin/ui.jsx';
import { useInvBase } from '../../lib/invitationCtx.js';

const PAGE_SIZE = 20;

export function RsvpPage() {
  const base = useInvBase();
  const [filter, setFilter] = useState(''); // '' | 'true' | 'false'
  const [page, setPage] = useState(1);
  const [flash, setFlash] = useState({ kind: 'ok', text: '' });
  const { data, error, loading, reload } = useAsync(
    (s) => admin.get(`${base}/rsvps?page=${page}&pageSize=${PAGE_SIZE}${filter ? `&attending=${filter}` : ''}`, s),
    [base, filter, page],
  );

  const exportCsv = async () => {
    try { await admin.download(`${base}/rsvps/export`, 'rsvp.csv'); }
    catch (e) { setFlash({ kind: 'error', text: e.message }); }
  };
  const remove = async (r) => {
    if (!window.confirm(`Hapus RSVP dari ${r.name}?`)) return;
    try { await admin.del(`${base}/rsvps/${r.id}`); reload(); } catch (e) { setFlash({ kind: 'error', text: e.message }); }
  };

  return (
    <>
      <PageHeader title="RSVP">
        <button type="button" className="adm-btn" onClick={exportCsv}>Ekspor CSV</button>
      </PageHeader>
      <div className="adm-tabs" role="tablist" aria-label="Filter kehadiran">
        {[['', 'Semua'], ['true', 'Hadir'], ['false', 'Tidak hadir']].map(([val, label]) => (
          <button key={label} type="button" role="tab" aria-selected={filter === val} className={filter === val ? 'active' : ''}
            onClick={() => { setFilter(val); setPage(1); }}>{label}</button>
        ))}
      </div>
      <Notice kind={flash.kind}>{flash.text}</Notice>
      {loading && <Loading />}
      {error && <ErrorBox error={error} onRetry={reload} />}
      {data && data.items.length === 0 && <p className="adm-muted">Belum ada RSVP.</p>}
      {data && data.items.length > 0 && (
        <div className="adm-table-wrap">
          <table className="adm-table">
            <thead><tr><th>Nama</th><th>Kehadiran</th><th>Jumlah</th><th>Tautan</th><th>Diperbarui</th><th /></tr></thead>
            <tbody>
              {data.items.map((r) => (
                <tr key={r.id}>
                  <td data-label="Nama"><strong>{r.name}</strong></td>
                  <td data-label="Kehadiran">{r.attending ? <span className="badge ok">Hadir</span> : <span className="badge no">Tidak hadir</span>}</td>
                  <td data-label="Jumlah">{r.attending ? r.guestCount : '—'}</td>
                  <td data-label="Tautan">{r.guestId ? 'Personal' : 'Umum'}</td>
                  <td data-label="Diperbarui">{fmtDateTime(r.updatedAt)}</td>
                  <td className="actions"><button type="button" className="adm-btn sm danger" onClick={() => remove(r)}>Hapus</button></td>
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

const STATUS_LABEL = { Approved: 'Tampil', Pending: 'Menunggu', Hidden: 'Disembunyikan' };

export function WishesPage() {
  const base = useInvBase();
  const [status, setStatus] = useState('');
  const [page, setPage] = useState(1);
  const [flash, setFlash] = useState({ kind: 'ok', text: '' });
  const { data, error, loading, reload } = useAsync(
    (s) => admin.get(`${base}/wishes?page=${page}&pageSize=${PAGE_SIZE}${status ? `&status=${status}` : ''}`, s),
    [base, status, page],
  );

  const setWishStatus = async (w, next) => {
    try { await admin.patch(`${base}/wishes/${w.id}/status`, { status: next }); reload(); }
    catch (e) { setFlash({ kind: 'error', text: e.message }); }
  };
  const remove = async (w) => {
    if (!window.confirm('Hapus ucapan ini secara permanen?')) return;
    try { await admin.del(`${base}/wishes/${w.id}`); reload(); } catch (e) { setFlash({ kind: 'error', text: e.message }); }
  };

  return (
    <>
      <PageHeader title="Moderasi Ucapan" />
      <p className="adm-muted">Ucapan “Tampil” terlihat oleh semua tamu. Atur “Ucapan baru langsung tampil” di Ringkasan undangan agar ucapan baru menunggu persetujuan.</p>
      <div className="adm-tabs" role="tablist" aria-label="Filter status">
        {[['', 'Semua'], ['Pending', 'Menunggu'], ['Approved', 'Tampil'], ['Hidden', 'Disembunyikan']].map(([val, label]) => (
          <button key={label} type="button" role="tab" aria-selected={status === val} className={status === val ? 'active' : ''}
            onClick={() => { setStatus(val); setPage(1); }}>{label}</button>
        ))}
      </div>
      <Notice kind={flash.kind}>{flash.text}</Notice>
      {loading && <Loading />}
      {error && <ErrorBox error={error} onRetry={reload} />}
      {data && data.items.length === 0 && <p className="adm-muted">Tidak ada ucapan.</p>}
      <ul className="adm-wishes">
        {data?.items.map((w) => (
          <li key={w.id} className="adm-card">
            <div className="top">
              <strong>{w.name}</strong>
              <span className={`badge ${w.status === 'Approved' ? 'ok' : w.status === 'Hidden' ? 'no' : ''}`}>{STATUS_LABEL[w.status]}</span>
              <small className="adm-muted">{fmtDateTime(w.createdAt)}</small>
            </div>
            <p>{w.message}</p>
            <div className="actions">
              {w.status !== 'Approved' && <button type="button" className="adm-btn sm primary" onClick={() => setWishStatus(w, 'Approved')}>Tampilkan</button>}
              {w.status !== 'Hidden' && <button type="button" className="adm-btn sm" onClick={() => setWishStatus(w, 'Hidden')}>Sembunyikan</button>}
              <button type="button" className="adm-btn sm danger" onClick={() => remove(w)}>Hapus</button>
            </div>
          </li>
        ))}
      </ul>
      {data && <Pager page={page} pageSize={PAGE_SIZE} total={data.total} onPage={setPage} />}
    </>
  );
}
