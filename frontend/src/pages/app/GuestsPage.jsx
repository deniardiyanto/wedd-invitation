import { useEffect, useRef, useState } from 'react';
import { admin } from '../../lib/api.js';
import { useAsync } from '../../hooks/hooks.js';
import { DEFAULT_WA_TEMPLATE, fillTemplate, WA_PLACEHOLDERS, waLink, waShare } from '../../lib/format.js';
import { ErrorBox, Field, Loading, Modal, Notice, PageHeader, Pager } from '../../components/admin/ui.jsx';
import { useInvBase, useInvitation } from '../../lib/invitationCtx.js';

const PAGE_SIZE = 20;

function GuestForm({ guest, onClose, onSaved }) {
  const base = useInvBase();
  const [v, setV] = useState({ name: guest.name || '', phone: guest.phone || '', group: guest.group || '', maxGuests: guest.maxGuests || 2 });
  const [errors, setErrors] = useState({});
  const [saving, setSaving] = useState(false);
  const [formError, setFormError] = useState('');

  const submit = async (e) => {
    e.preventDefault();
    const er = {};
    if (v.name.trim().length < 2) er.name = 'Nama minimal 2 karakter.';
    if (v.phone && !/^[0-9+\-\s()]*$/.test(v.phone)) er.phone = 'Hanya angka, +, -, spasi.';
    if (!(v.maxGuests >= 1 && v.maxGuests <= 20)) er.maxGuests = 'Antara 1 dan 20.';
    setErrors(er);
    if (Object.keys(er).length) return;
    setSaving(true); setFormError('');
    const body = { name: v.name.trim(), phone: v.phone.trim() || null, group: v.group.trim() || null, maxGuests: Number(v.maxGuests) };
    try {
      if (guest.id) await admin.put(`${base}/guests/${guest.id}`, body); else await admin.post(`${base}/guests`, body);
      onSaved();
    } catch (err) { setErrors(err.fields || {}); setFormError(err.message); } finally { setSaving(false); }
  };

  return (
    <Modal title={guest.id ? 'Ubah tamu' : 'Tambah tamu'} onClose={onClose}>
      <form className="adm-form" onSubmit={submit} noValidate>
        <Field label="Nama tamu *" error={errors.name}><input value={v.name} maxLength={100} onChange={(e) => setV({ ...v, name: e.target.value })} /></Field>
        <Field label="No. WhatsApp" error={errors.phone} hint="Mis. 0812xxxxxxx"><input value={v.phone} maxLength={30} inputMode="tel" onChange={(e) => setV({ ...v, phone: e.target.value })} /></Field>
        <Field label="Kelompok" error={errors.group} hint="Mis. Keluarga, Teman kantor"><input value={v.group} maxLength={60} onChange={(e) => setV({ ...v, group: e.target.value })} /></Field>
        <Field label="Maks. jumlah tamu" error={errors.maxGuests}><input type="number" min={1} max={20} value={v.maxGuests} onChange={(e) => setV({ ...v, maxGuests: e.target.value })} /></Field>
        <Notice kind="error">{formError}</Notice>
        <div className="adm-form-actions">
          <button type="button" className="adm-btn" onClick={onClose}>Batal</button>
          <button type="submit" className="adm-btn primary" disabled={saving}>{saving ? 'Menyimpan…' : 'Simpan'}</button>
        </div>
      </form>
    </Modal>
  );
}

function BulkForm({ onClose, onSaved }) {
  const base = useInvBase();
  const [text, setText] = useState('');
  const [maxGuests, setMaxGuests] = useState(2);
  const [busy, setBusy] = useState(false);
  const [err, setErr] = useState('');

  const parse = () => text.split('\n').map((l) => l.trim()).filter(Boolean).map((line) => {
    const [name, phone, group] = line.split(/[,;\t]/).map((s) => s.trim());
    return { name, phone: phone || null, group: group || null, maxGuests: Number(maxGuests) };
  });

  const submit = async (e) => {
    e.preventDefault();
    const guests = parse();
    if (!guests.length) { setErr('Masukkan minimal satu nama.'); return; }
    if (guests.length > 500) { setErr('Maksimal 500 tamu per impor.'); return; }
    const bad = guests.findIndex((g) => !g.name || g.name.length < 2);
    if (bad >= 0) { setErr(`Baris ${bad + 1}: nama minimal 2 karakter.`); return; }
    setBusy(true); setErr('');
    try { await admin.post(`${base}/guests/bulk`, { guests }); onSaved(); }
    catch (ex) { setErr(ex.message); } finally { setBusy(false); }
  };

  return (
    <Modal title="Tambah banyak tamu" onClose={onClose}>
      <form className="adm-form" onSubmit={submit} noValidate>
        <Field label="Satu tamu per baris" hint="Format: Nama, No. WhatsApp, Kelompok (WhatsApp dan kelompok opsional)">
          <textarea rows={8} value={text} onChange={(e) => setText(e.target.value)} placeholder={'Deni Uty, 081234567890, Teman\nKeluarga Santoso'} />
        </Field>
        <Field label="Maks. jumlah tamu (untuk semua baris)"><input type="number" min={1} max={20} value={maxGuests} onChange={(e) => setMaxGuests(e.target.value)} /></Field>
        <Notice kind="error">{err}</Notice>
        <div className="adm-form-actions">
          <button type="button" className="adm-btn" onClick={onClose}>Batal</button>
          <button type="submit" className="adm-btn primary" disabled={busy}>{busy ? 'Menyimpan…' : 'Tambahkan'}</button>
        </div>
      </form>
    </Modal>
  );
}


/** Template pesan WhatsApp: disimpan di peramban ini, per undangan. */
const tplKey = (id) => `wa-template:${id}`;
const loadTpl = (id) => { try { return localStorage.getItem(tplKey(id)) || DEFAULT_WA_TEMPLATE; } catch { return DEFAULT_WA_TEMPLATE; } };
const saveTpl = (id, text) => { try { if (text === DEFAULT_WA_TEMPLATE) localStorage.removeItem(tplKey(id)); else localStorage.setItem(tplKey(id), text); return true; } catch { return false; } };

function MessageEditor({ invitation, initial, onClose, onSaved }) {
  const [text, setText] = useState(initial);
  const [warn, setWarn] = useState('');
  const ref = useRef(null);
  const sample = { nama: 'Deni Uty', kelompok: 'Teman', mempelai: invitation.title, tautan: `${window.location.origin}/i/${invitation.slug}?g=contoh123` };

  const insert = (key) => {
    const el = ref.current;
    const tag = `{${key}}`;
    if (!el) { setText((t) => t + tag); return; }
    const a = el.selectionStart ?? text.length; const b = el.selectionEnd ?? text.length;
    const next = text.slice(0, a) + tag + text.slice(b);
    setText(next);
    requestAnimationFrame(() => { el.focus(); el.setSelectionRange(a + tag.length, a + tag.length); });
  };

  const save = (e) => {
    e.preventDefault();
    if (!text.trim()) { setWarn('Pesan tidak boleh kosong.'); return; }
    if (text.length > 1500) { setWarn('Pesan terlalu panjang (maks. 1500 karakter).'); return; }
    if (!text.includes('{tautan}') && !window.confirm('Pesan belum memuat {tautan}, jadi tamu tidak menerima tautan undangan. Tetap simpan?')) return;
    if (!saveTpl(invitation.id, text)) { setWarn('Peramban menolak menyimpan. Pesan hanya berlaku sampai halaman ditutup.'); }
    onSaved(text);
  };

  return (
    <Modal title="Teks pesan WhatsApp" onClose={onClose}>
      <form className="adm-form" onSubmit={save} noValidate>
        <Field label="Isi pesan" hint="Klik penanda di bawah untuk menyisipkannya di posisi kursor. Penanda diganti otomatis per tamu.">
          <textarea ref={ref} rows={9} value={text} maxLength={1500} onChange={(e) => setText(e.target.value)} />
        </Field>
        <div className="wa-chips">
          {WA_PLACEHOLDERS.map((p) => (
            <button type="button" key={p.key} className="adm-btn sm" onClick={() => insert(p.key)} title={p.label}>{`{${p.key}}`}</button>
          ))}
        </div>
        <div className="wa-preview" aria-live="polite">
          <span className="adm-muted">Pratinjau (contoh: Deni Uty)</span>
          <pre>{fillTemplate(text, sample)}</pre>
        </div>
        <Notice kind="error">{warn}</Notice>
        <div className="adm-form-actions">
          <button type="button" className="adm-btn ghost" onClick={() => setText(DEFAULT_WA_TEMPLATE)}>Kembalikan bawaan</button>
          <button type="button" className="adm-btn" onClick={onClose}>Batal</button>
          <button type="submit" className="adm-btn primary">Simpan</button>
        </div>
      </form>
    </Modal>
  );
}

export default function GuestsPage() {
  const { base, invitation } = useInvitation();
  const [search, setSearch] = useState('');
  const [debounced, setDebounced] = useState('');
  const [page, setPage] = useState(1);
  const [editing, setEditing] = useState(null);
  const [bulk, setBulk] = useState(false);
  const [flash, setFlash] = useState('');
  const [tpl, setTpl] = useState(() => loadTpl(invitation.id));
  const [editMsg, setEditMsg] = useState(false);

  useEffect(() => { const t = setTimeout(() => { setDebounced(search); setPage(1); }, 300); return () => clearTimeout(t); }, [search]);

  const { data, error, loading, reload } = useAsync(
    (s) => admin.get(`${base}/guests?search=${encodeURIComponent(debounced)}&page=${page}&pageSize=${PAGE_SIZE}`, s),
    [base, debounced, page],
  );

  const inviteLink = (slug) => `${window.location.origin}/i/${invitation.slug}?g=${slug}`;
  const copy = async (slug) => {
    try { await navigator.clipboard.writeText(inviteLink(slug)); setFlash('Tautan disalin.'); }
    catch { window.prompt('Salin tautan ini:', inviteLink(slug)); }
  };
  const remove = async (g) => {
    if (!window.confirm(`Hapus tamu “${g.name}”? RSVP-nya juga akan terhapus.`)) return;
    try { await admin.del(`${base}/guests/${g.id}`); setFlash('Tamu dihapus.'); reload(); } catch (e) { window.alert(e.message); }
  };
  const regenerate = async (g) => {
    if (!window.confirm('Buat tautan baru? Tautan lama tidak akan berfungsi lagi.')) return;
    try { await admin.post(`${base}/guests/${g.id}/regenerate-link`); setFlash('Tautan baru dibuat.'); reload(); } catch (e) { window.alert(e.message); }
  };
  const message = (g) => fillTemplate(tpl, { nama: g.name, kelompok: g.group || '', mempelai: invitation.title, tautan: inviteLink(g.slug) });

  const status = (g) => (g.attending == null ? <span className="badge">Belum</span>
    : g.attending ? <span className="badge ok">Hadir ({g.guestCount})</span> : <span className="badge no">Tidak hadir</span>);

  return (
    <>
      <PageHeader title="Tamu & Tautan Undangan">
        <button type="button" className="adm-btn" onClick={() => setEditMsg(true)}>Teks WhatsApp</button>
        <button type="button" className="adm-btn" onClick={() => setBulk(true)}>Tambah banyak</button>
        <button type="button" className="adm-btn primary" onClick={() => setEditing({})}>Tambah tamu</button>
      </PageHeader>
      <p className="adm-muted">Setiap tamu punya tautan personal (<code>?g=…</code>) yang tidak bisa ditebak. Untuk tautan umum, gunakan <code>/i/{invitation.slug}?to=Nama+Tamu</code>. Atur teks yang dikirim lewat tombol <strong>Teks WhatsApp</strong>.</p>
      <Notice>{flash}</Notice>
      <input className="adm-search" type="search" placeholder="Cari nama atau kelompok…" value={search} onChange={(e) => setSearch(e.target.value)} aria-label="Cari tamu" />

      {loading && <Loading />}
      {error && <ErrorBox error={error} onRetry={reload} />}
      {data && data.items.length === 0 && <p className="adm-muted">Tidak ada tamu{debounced ? ' yang cocok' : ''}.</p>}
      {data && data.items.length > 0 && (
        <div className="adm-table-wrap">
          <table className="adm-table">
            <thead><tr><th>Nama</th><th>Kelompok</th><th>Maks</th><th>Status</th><th>Aksi</th></tr></thead>
            <tbody>
              {data.items.map((g) => (
                <tr key={g.id}>
                  <td data-label="Nama"><strong>{g.name}</strong>{g.phone && <div className="adm-muted">{g.phone}</div>}</td>
                  <td data-label="Kelompok">{g.group || '—'}</td>
                  <td data-label="Maks">{g.maxGuests}</td>
                  <td data-label="Status">{status(g)}</td>
                  <td className="actions">
                    <button type="button" className="adm-btn sm" onClick={() => copy(g.slug)}>Salin tautan</button>
                    <a className="adm-btn sm wa" href={waLink(g.phone, message(g)) || waShare(message(g))} target="_blank" rel="noopener noreferrer"
                      title={g.phone ? 'Kirim ke nomor tamu' : 'Tamu tanpa nomor: pilih kontak di WhatsApp'}>
                      {g.phone ? 'WhatsApp' : 'Bagikan ke WA'}
                    </a>
                    <button type="button" className="adm-btn sm" onClick={() => setEditing(g)}>Ubah</button>
                    <button type="button" className="adm-btn sm ghost" onClick={() => regenerate(g)}>Tautan baru</button>
                    <button type="button" className="adm-btn sm danger" onClick={() => remove(g)}>Hapus</button>
                  </td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      )}
      {data && <Pager page={page} pageSize={PAGE_SIZE} total={data.total} onPage={setPage} />}

      {editing && <GuestForm guest={editing} onClose={() => setEditing(null)} onSaved={() => { setEditing(null); setFlash('Tersimpan.'); reload(); }} />}
      {editMsg && <MessageEditor invitation={invitation} initial={tpl} onClose={() => setEditMsg(false)} onSaved={(t) => { setTpl(t); setEditMsg(false); setFlash('Teks pesan disimpan di peramban ini.'); }} />}
      {bulk && <BulkForm onClose={() => setBulk(false)} onSaved={() => { setBulk(false); setFlash('Tamu ditambahkan.'); reload(); }} />}
    </>
  );
}
