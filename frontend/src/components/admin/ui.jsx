import { useEffect, useRef, useState } from 'react';
import { admin, assetUrl } from '../../lib/api.js';
import { resizeImage } from '../../lib/image.js';
import { useInvBase } from '../../lib/invitationCtx.js';

export function Loading({ text = 'Memuat…' }) {
  return <p className="adm-muted" aria-busy="true">{text}</p>;
}

export function ErrorBox({ error, onRetry }) {
  return (
    <div className="adm-alert error" role="alert">
      <span>{error?.message || 'Terjadi kesalahan.'}</span>
      {onRetry && <button type="button" className="adm-btn sm" onClick={onRetry}>Coba lagi</button>}
    </div>
  );
}

export function Notice({ kind = 'ok', children }) {
  if (!children) return null;
  return <div className={`adm-alert ${kind}`} role={kind === 'error' ? 'alert' : 'status'}>{children}</div>;
}

export function PageHeader({ title, children }) {
  return (
    <header className="adm-head">
      <h1>{title}</h1>
      <div className="adm-actions">{children}</div>
    </header>
  );
}

/** Modal memakai <dialog> bawaan: fokus terkunci dan Esc menutup, tanpa pustaka tambahan. */
export function Modal({ title, onClose, children }) {
  const ref = useRef(null);
  const closeRef = useRef(onClose);
  closeRef.current = onClose;
  useEffect(() => {
    const d = ref.current;
    if (!d) return undefined;
    // Hanya penutupan oleh pengguna (Esc/klik latar) yang memanggil onClose. Penutupan saat
    // unmount (termasuk StrictMode di dev) dilepas dulu, kalau tidak modal langsung hilang lagi.
    const handle = () => { if (!d.open) closeRef.current?.(); }; // event 'close' basi dari penutupan sebelumnya diabaikan
    d.addEventListener('close', handle);
    if (!d.open) d.showModal();
    return () => { d.removeEventListener('close', handle); if (d.open) d.close(); };
  }, []);
  return (
    <dialog ref={ref} className="adm-modal" onClick={(e) => e.target === ref.current && closeRef.current?.()}>
      <div className="adm-modal-body">
        <div className="adm-modal-head">
          <h2>{title}</h2>
          <button type="button" className="adm-btn sm ghost" onClick={() => closeRef.current?.()} aria-label="Tutup">&times;</button>
        </div>
        {children}
      </div>
    </dialog>
  );
}

/** Input berlabel dengan pesan galat. */
export function Field({ label, error, hint, children }) {
  return (
    <label className="adm-field">
      <span>{label}</span>
      {children}
      {hint && !error && <small className="adm-muted">{hint}</small>}
      {error && <small className="adm-err-text">{error}</small>}
    </label>
  );
}

/** Input gambar: tempel URL atau unggah file (di-resize dulu di browser). */
export function ImageField({ label, value, onChange, error }) {
  const base = useInvBase();
  const [busy, setBusy] = useState(false);
  const [err, setErr] = useState('');
  const pick = async (e) => {
    const file = e.target.files?.[0];
    e.target.value = '';
    if (!file) return;
    setBusy(true); setErr('');
    try {
      const small = await resizeImage(file);
      const r = await admin.upload(`${base}/uploads/image`, small);
      onChange(r.url);
    } catch (ex) { setErr(ex.message); } finally { setBusy(false); }
  };
  return (
    <div className="adm-field">
      <span>{label}</span>
      <div className="adm-image-field">
        {value ? <img src={assetUrl(value)} alt="" /> : <div className="ph">Belum ada foto</div>}
        <div className="col">
          <input type="text" value={value || ''} placeholder="https://… atau unggah file" onChange={(e) => onChange(e.target.value)} />
          <div className="row">
            <label className="adm-btn sm">
              {busy ? 'Mengunggah…' : 'Unggah foto'}
              <input type="file" accept="image/jpeg,image/png,image/webp" onChange={pick} hidden disabled={busy} />
            </label>
            {value && <button type="button" className="adm-btn sm ghost" onClick={() => onChange('')}>Hapus</button>}
          </div>
        </div>
      </div>
      {(err || error) && <small className="adm-err-text">{err || error}</small>}
    </div>
  );
}

export function Pager({ page, pageSize, total, onPage }) {
  const pages = Math.max(1, Math.ceil(total / pageSize));
  if (pages <= 1) return null;
  return (
    <div className="adm-pager">
      <button type="button" className="adm-btn sm" disabled={page <= 1} onClick={() => onPage(page - 1)}>Sebelumnya</button>
      <span>Halaman {page} dari {pages}</span>
      <button type="button" className="adm-btn sm" disabled={page >= pages} onClick={() => onPage(page + 1)}>Berikutnya</button>
    </div>
  );
}

export const fmtDateTime = (iso) =>
  new Intl.DateTimeFormat('id-ID', { dateStyle: 'medium', timeStyle: 'short' }).format(new Date(iso));

const STATUS = {
  Draft: ['Draft', ''],
  Published: ['Terbit', 'ok'],
  Disabled: ['Nonaktif', 'no'],
  Archived: ['Diarsipkan', ''],
  Active: ['Aktif', 'ok'],
  Suspended: ['Ditangguhkan', 'no'],
  Retired: ['Ditarik', 'no'],
};

/** Label status undangan / tenant. */
export function StatusBadge({ status }) {
  const [label, kind] = STATUS[status] || [status, ''];
  return <span className={`badge ${kind}`}>{label}</span>;
}
