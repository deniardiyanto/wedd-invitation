import { useEffect, useState } from 'react';
import { Link } from 'react-router-dom';
import { admin } from '../../lib/api.js';
import { useAsync } from '../../hooks/hooks.js';
import { ErrorBox, Field, Loading, Notice, StatusBadge } from '../../components/admin/ui.jsx';
import { useInvitation } from '../../lib/invitationCtx.js';

// Tindakan yang tersedia per status (aturan sebenarnya dijaga backend).
const ACTIONS = {
  Draft: [['Published', 'Terbitkan', 'primary'], ['Archived', 'Arsipkan', 'danger']],
  Published: [['Disabled', 'Nonaktifkan', ''], ['Archived', 'Arsipkan', 'danger']],
  Disabled: [['Published', 'Terbitkan lagi', 'primary'], ['Archived', 'Arsipkan', 'danger']],
  Archived: [['Draft', 'Pulihkan ke draft', '']],
};

const CONFIRM = {
  Disabled: 'Nonaktifkan undangan? Tautan publik akan menampilkan “tidak ditemukan” sampai diterbitkan lagi.',
  Archived: 'Arsipkan undangan ini? Tautan publik berhenti berfungsi dan undangan tidak dihitung ke batas paket.',
};

export default function InvitationOverview() {
  const { base, invitation, reload } = useInvitation();
  const stats = useAsync((s) => admin.get(`${base}/dashboard`, s), [base]);

  const [form, setForm] = useState({ title: invitation.title, slug: invitation.slug, autoApproveWishes: invitation.autoApproveWishes });
  const [errors, setErrors] = useState({});
  const [msg, setMsg] = useState({ kind: 'ok', text: '' });
  const [busy, setBusy] = useState(false);

  useEffect(() => {
    setForm({ title: invitation.title, slug: invitation.slug, autoApproveWishes: invitation.autoApproveWishes });
  }, [invitation]);

  const setStatus = async (target) => {
    if (CONFIRM[target] && !window.confirm(CONFIRM[target])) return;
    setBusy(true); setMsg({ kind: 'ok', text: '' });
    try {
      await admin.post(`${base}/status`, { status: target });
      reload();
      setMsg({ kind: 'ok', text: 'Status diperbarui.' });
    } catch (err) {
      setMsg({ kind: 'error', text: err.fields?.status || err.message });
    } finally { setBusy(false); }
  };

  const republish = async () => {
    setBusy(true); setMsg({ kind: 'ok', text: '' });
    try {
      await admin.post(`${base}/publish`, {});
      reload();
      setMsg({ kind: 'ok', text: 'Perubahan diterbitkan.' });
    } catch (err) {
      setMsg({ kind: 'error', text: err.message });
    } finally { setBusy(false); }
  };

  const save = async (e) => {
    e.preventDefault();
    const er = {};
    if (form.title.trim().length < 2) er.title = 'Judul minimal 2 karakter.';
    const slug = form.slug.trim().toLowerCase();
    if (!/^[a-z0-9]+(-[a-z0-9]+)*$/.test(slug) || slug.length < 3 || slug.length > 50) er.slug = '3–50 karakter: huruf kecil, angka, tanda hubung.';
    setErrors(er);
    if (Object.keys(er).length) return;
    setBusy(true); setMsg({ kind: 'ok', text: '' });
    try {
      await admin.put(base, { title: form.title.trim(), slug, autoApproveWishes: form.autoApproveWishes });
      reload();
      setMsg({ kind: 'ok', text: 'Tersimpan.' });
    } catch (err) {
      setErrors(err.fields || {});
      setMsg({ kind: 'error', text: err.message });
    } finally { setBusy(false); }
  };

  const s = stats.data;
  const cards = s && [
    ['Tamu terdaftar', s.guests], ['Sudah merespons (tautan personal)', s.guestsResponded],
    ['Hadir', s.rsvpYes], ['Tidak hadir', s.rsvpNo], ['Total orang hadir', s.attendees],
    ['Ucapan tampil', s.wishesApproved], ['Ucapan menunggu', s.wishesPending], ['Foto galeri', s.photos],
  ];

  return (
    <>
      <section className="adm-card">
        <h2>Status <StatusBadge status={invitation.status} /></h2>
        <p className="adm-muted">
          {invitation.status === 'Draft' && 'Undangan masih draft dan belum bisa dibuka tamu. Lengkapi nama mempelai dan minimal satu acara, lalu terbitkan.'}
          {invitation.status === 'Published' && (<>Undangan tayang di <code>{window.location.origin}{invitation.publicPath}</code>. Tamu melihat versi terbit #{invitation.publishedNumber}; perubahan baru tampil setelah Anda menerbitkan ulang.</>)}
          {invitation.status === 'Disabled' && 'Undangan dinonaktifkan sementara; tamu melihat “tidak ditemukan”.'}
          {invitation.status === 'Archived' && 'Undangan diarsipkan dan tidak dihitung ke batas undangan aktif.'}
        </p>
        <div className="adm-actions">
          {ACTIONS[invitation.status].map(([target, label, kind]) => (
            <button key={target} type="button" className={`adm-btn ${kind}`} disabled={busy} onClick={() => setStatus(target)}>{label}</button>
          ))}
        </div>
        {invitation.status === 'Published' && invitation.hasUnpublishedChanges && (
          <div className="adm-callout">
            <strong>Ada perubahan yang belum diterbitkan.</strong> Tamu masih melihat versi #{invitation.publishedNumber}.
            <div className="adm-actions">
              <button type="button" className="adm-btn primary" disabled={busy} onClick={republish}>Terbitkan perubahan</button>
              <Link className="adm-btn" to={`/app/invitations/${invitation.id}/preview`}>Pratinjau draft</Link>
            </div>
          </div>
        )}
        <Notice kind={msg.kind}>{msg.text}</Notice>
      </section>

      {stats.loading && <Loading />}
      {stats.error && <ErrorBox error={stats.error} onRetry={stats.reload} />}
      {cards && (
        <div className="adm-stats">
          {cards.map(([label, value]) => <div key={label} className="adm-stat"><strong>{value}</strong><span>{label}</span></div>)}
        </div>
      )}

      <form className="adm-card adm-form" onSubmit={save} noValidate style={{ maxWidth: 560 }}>
        <h2>Pengaturan undangan</h2>
        <Field label="Judul (hanya untuk Anda)" error={errors.title}>
          <input value={form.title} maxLength={120} onChange={(e) => setForm({ ...form, title: e.target.value })} />
        </Field>
        <Field label="Alamat undangan" error={errors.slug}
          hint={invitation.status === 'Published' ? 'Tidak dapat diubah saat terbit. Nonaktifkan dulu bila perlu.' : `${window.location.origin}/i/${form.slug}`}>
          <input value={form.slug} maxLength={50} disabled={invitation.status === 'Published'} onChange={(e) => setForm({ ...form, slug: e.target.value })} />
        </Field>
        <label className="adm-check">
          <input type="checkbox" checked={form.autoApproveWishes} onChange={(e) => setForm({ ...form, autoApproveWishes: e.target.checked })} />
          Ucapan baru langsung tampil (hilangkan centang untuk moderasi manual)
        </label>
        <div className="adm-form-actions">
          <button type="submit" className="adm-btn primary" disabled={busy}>{busy ? 'Menyimpan…' : 'Simpan'}</button>
        </div>
      </form>
    </>
  );
}
