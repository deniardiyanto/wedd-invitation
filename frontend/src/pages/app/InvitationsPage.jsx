import { useState } from 'react';
import { Link, useNavigate } from 'react-router-dom';
import { admin } from '../../lib/api.js';
import { useAsync } from '../../hooks/hooks.js';
import { ErrorBox, Field, fmtDateTime, Loading, Modal, Notice, PageHeader, StatusBadge } from '../../components/admin/ui.jsx';

function CreateForm({ onClose }) {
  const navigate = useNavigate();
  const [v, setV] = useState({ title: '', slug: '' });
  const [errors, setErrors] = useState({});
  const [formError, setFormError] = useState('');
  const [busy, setBusy] = useState(false);

  const submit = async (e) => {
    e.preventDefault();
    const er = {};
    if (v.title.trim().length < 2) er.title = 'Judul minimal 2 karakter.';
    const slug = v.slug.trim().toLowerCase();
    if (slug && !/^[a-z0-9]+(-[a-z0-9]+)*$/.test(slug)) er.slug = 'Hanya huruf kecil, angka, dan tanda hubung.';
    if (slug && (slug.length < 3 || slug.length > 50)) er.slug = 'Alamat harus 3–50 karakter.';
    setErrors(er);
    if (Object.keys(er).length) return;
    setBusy(true); setFormError('');
    try {
      const inv = await admin.post('/api/app/invitations', { title: v.title.trim(), slug: slug || null });
      navigate(`/app/invitations/${inv.id}/settings`);
    } catch (err) {
      setErrors(err.fields || {});
      setFormError(err.message);
    } finally { setBusy(false); }
  };

  return (
    <Modal title="Undangan baru" onClose={onClose}>
      <form className="adm-form" onSubmit={submit} noValidate>
        <Field label="Judul (hanya untuk Anda) *" error={errors.title} hint="Mis. Pernikahan Laras & Bima">
          <input value={v.title} maxLength={120} onChange={(e) => setV({ ...v, title: e.target.value })} />
        </Field>
        <Field label="Alamat undangan (opsional)" error={errors.slug}
          hint={`${window.location.origin}/i/${v.slug.trim().toLowerCase() || 'dibuat-otomatis-dari-judul'}`}>
          <input value={v.slug} maxLength={50} placeholder="laras-bima" onChange={(e) => setV({ ...v, slug: e.target.value })} />
        </Field>
        <Notice kind="error">{formError}</Notice>
        <div className="adm-form-actions">
          <button type="button" className="adm-btn" onClick={onClose}>Batal</button>
          <button type="submit" className="adm-btn primary" disabled={busy}>{busy ? 'Membuat…' : 'Buat undangan'}</button>
        </div>
      </form>
    </Modal>
  );
}

export default function InvitationsPage() {
  const { data, error, loading, reload } = useAsync((s) => admin.get('/api/app/invitations', s), []);
  const [creating, setCreating] = useState(false);

  return (
    <>
      <PageHeader title="Undangan saya">
        <button type="button" className="adm-btn primary" onClick={() => setCreating(true)}>Undangan baru</button>
      </PageHeader>
      {loading && <Loading />}
      {error && <ErrorBox error={error} onRetry={reload} />}
      {data && data.length === 0 && <p className="adm-muted">Belum ada undangan. Klik “Undangan baru” untuk memulai.</p>}
      {data && data.length > 0 && (
        <div className="adm-table-wrap">
          <table className="adm-table">
            <thead><tr><th>Judul</th><th>Alamat</th><th>Status</th><th>Tamu</th><th>Diperbarui</th><th /></tr></thead>
            <tbody>
              {data.map((i) => (
                <tr key={i.id}>
                  <td data-label="Judul"><strong>{i.title}</strong></td>
                  <td data-label="Alamat"><code>/i/{i.slug}</code></td>
                  <td data-label="Status"><StatusBadge status={i.status} /></td>
                  <td data-label="Tamu">{i.guestCount}</td>
                  <td data-label="Diperbarui">{fmtDateTime(i.updatedAt)}</td>
                  <td className="actions">
                    <Link className="adm-btn sm primary" to={`/app/invitations/${i.id}`}>Kelola</Link>
                    {i.status === 'Published' && (
                      <a className="adm-btn sm" href={`/i/${i.slug}`} target="_blank" rel="noopener noreferrer">Buka</a>
                    )}
                  </td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      )}
      {creating && <CreateForm onClose={() => setCreating(false)} />}
    </>
  );
}
