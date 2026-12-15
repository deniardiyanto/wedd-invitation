import { useEffect, useState } from 'react';
import { admin, assetUrl } from '../../lib/api.js';
import { useAsync } from '../../hooks/hooks.js';
import { ErrorBox, Field, ImageField, Loading, Notice, PageHeader } from '../../components/admin/ui.jsx';
import { useInvBase } from '../../lib/invitationCtx.js';

const LIMITS = {
  brideName: 40, brideFullName: 100, brideParents: 200, brideInstagram: 60,
  groomName: 40, groomFullName: 100, groomParents: 200, groomInstagram: 60,
  openingText: 600, quoteText: 800, quoteSource: 120, inviteText: 800, giftText: 600,
  prayerText: 800, prayerSource: 120, closingText: 800, musicTitle: 120,
};
const REQUIRED = ['brideName', 'brideFullName', 'groomName', 'groomFullName'];
const ZONES = [['WIB', 420], ['WITA', 480], ['WIT', 540]];

export default function SettingsPage() {
  const base = useInvBase();
  const { data, error, loading, reload } = useAsync((s) => admin.get(`${base}/settings`, s), [base]);
  const [v, setV] = useState(null);
  const [errors, setErrors] = useState({});
  const [saving, setSaving] = useState(false);
  const [msg, setMsg] = useState({ kind: 'ok', text: '' });
  const [audioBusy, setAudioBusy] = useState(false);

  useEffect(() => { if (data) setV(data); }, [data]);
  const set = (patch) => { setV((p) => ({ ...p, ...patch })); setMsg({ kind: 'ok', text: '' }); };

  const text = (name, label, opts = {}) => (
    <Field label={`${label}${REQUIRED.includes(name) ? ' *' : ''}`} error={errors[name]} hint={opts.hint}>
      {opts.area
        ? <textarea rows={opts.rows || 3} value={v[name] || ''} maxLength={LIMITS[name]} onChange={(e) => set({ [name]: e.target.value })} />
        : <input type="text" value={v[name] || ''} maxLength={LIMITS[name]} onChange={(e) => set({ [name]: e.target.value })} />}
    </Field>
  );

  const validate = () => {
    const e = {};
    for (const k of REQUIRED) if (!String(v[k] || '').trim()) e[k] = 'Wajib diisi.';
    for (const [k, max] of Object.entries(LIMITS)) if (String(v[k] || '').length > max) e[k] = `Maksimal ${max} karakter.`;
    return e;
  };

  const save = async (ev) => {
    ev.preventDefault();
    const e = validate();
    setErrors(e);
    if (Object.keys(e).length) { setMsg({ kind: 'error', text: 'Periksa kembali isian yang ditandai.' }); return; }
    setSaving(true);
    try {
      const saved = await admin.put(`${base}/settings`, v);
      setV(saved);
      setMsg({ kind: 'ok', text: 'Pengaturan tersimpan.' });
    } catch (err) {
      setErrors(err.fields || {});
      setMsg({ kind: 'error', text: err.message });
    } finally { setSaving(false); }
  };

  const uploadAudio = async (e) => {
    const file = e.target.files?.[0];
    e.target.value = '';
    if (!file) return;
    setAudioBusy(true);
    try { const r = await admin.upload(`${base}/uploads/audio`, file); set({ musicUrl: r.url }); }
    catch (err) { setMsg({ kind: 'error', text: err.message }); } finally { setAudioBusy(false); }
  };

  if (loading) return <Loading />;
  if (error?.status === 404) {
    return <><PageHeader title="Mempelai & Teks" /><Notice kind="error">Pengaturan belum dibuat. Isi Seed:SampleData=true di backend atau simpan form di bawah setelah mengisi nama.</Notice></>;
  }
  if (error) return <ErrorBox error={error} onRetry={reload} />;
  if (!v) return null;

  return (
    <form onSubmit={save} noValidate className="adm-form wide">
      <PageHeader title="Mempelai & Teks">
        <button type="submit" className="adm-btn primary" disabled={saving}>{saving ? 'Menyimpan…' : 'Simpan semua'}</button>
      </PageHeader>
      <Notice kind={msg.kind}>{msg.text}</Notice>

      <fieldset className="adm-card"><legend>Mempelai wanita</legend>
        {text('brideName', 'Nama panggilan')}
        {text('brideFullName', 'Nama lengkap')}
        {text('brideParents', 'Orang tua', { hint: 'Mis. “Putri dari Bapak … & Ibu …”' })}
        {text('brideInstagram', 'Instagram (tanpa @)')}
        <ImageField label="Foto" value={v.bridePhotoUrl} onChange={(u) => set({ bridePhotoUrl: u })} error={errors.bridePhotoUrl} />
      </fieldset>

      <fieldset className="adm-card"><legend>Mempelai pria</legend>
        {text('groomName', 'Nama panggilan')}
        {text('groomFullName', 'Nama lengkap')}
        {text('groomParents', 'Orang tua', { hint: 'Mis. “Putra dari Bapak … & Ibu …”' })}
        {text('groomInstagram', 'Instagram (tanpa @)')}
        <ImageField label="Foto" value={v.groomPhotoUrl} onChange={(u) => set({ groomPhotoUrl: u })} error={errors.groomPhotoUrl} />
      </fieldset>

      <fieldset className="adm-card"><legend>Foto utama</legend>
        <ImageField label="Foto sampul & beranda" value={v.coverPhotoUrl} onChange={(u) => set({ coverPhotoUrl: u })} error={errors.coverPhotoUrl} />
        <ImageField label="Foto penutup" value={v.closingPhotoUrl} onChange={(u) => set({ closingPhotoUrl: u })} error={errors.closingPhotoUrl} />
      </fieldset>

      <fieldset className="adm-card"><legend>Teks undangan</legend>
        {text('openingText', 'Kalimat pembuka', { area: true })}
        {text('quoteText', 'Kutipan / ayat', { area: true })}
        {text('quoteSource', 'Sumber kutipan')}
        {text('inviteText', 'Kalimat undangan (di bagian acara)', { area: true })}
        {text('giftText', 'Teks hadiah', { area: true })}
        {text('prayerText', 'Doa penutup', { area: true })}
        {text('prayerSource', 'Sumber doa')}
        {text('closingText', 'Ucapan terima kasih', { area: true })}
      </fieldset>

      <fieldset className="adm-card"><legend>Musik latar</legend>
        <Field label="URL musik (MP3)" error={errors.musicUrl} hint="Pastikan Anda berhak memakai lagu tersebut. Musik baru berbunyi setelah tamu menekan “Buka Undangan”.">
          <input type="text" value={v.musicUrl || ''} onChange={(e) => set({ musicUrl: e.target.value })} placeholder="https://… atau unggah MP3" />
        </Field>
        <div className="adm-row">
          <label className="adm-btn sm">{audioBusy ? 'Mengunggah…' : 'Unggah MP3 (maks 10 MB)'}
            <input type="file" accept="audio/mpeg,.mp3" hidden onChange={uploadAudio} disabled={audioBusy} />
          </label>
          {v.musicUrl && <button type="button" className="adm-btn sm ghost" onClick={() => set({ musicUrl: '' })}>Hapus musik</button>}
        </div>
        {v.musicUrl && <audio controls src={assetUrl(v.musicUrl)} style={{ width: '100%', marginTop: 10 }} />}
        {text('musicTitle', 'Judul lagu (opsional)')}
      </fieldset>

      <fieldset className="adm-card"><legend>Zona waktu acara</legend>
        <Field label="Zona waktu" hint="Dipakai untuk hitung mundur dan tautan kalender.">
          <select value={v.utcOffsetMinutes} onChange={(e) => {
            const off = Number(e.target.value);
            set({ utcOffsetMinutes: off, timeZoneLabel: ZONES.find(([, o]) => o === off)?.[0] || v.timeZoneLabel });
          }}>
            {ZONES.map(([label, off]) => <option key={label} value={off}>{label} (UTC+{off / 60})</option>)}
          </select>
        </Field>
      </fieldset>

      <div className="adm-form-actions sticky">
        <button type="submit" className="adm-btn primary" disabled={saving}>{saving ? 'Menyimpan…' : 'Simpan semua'}</button>
      </div>
    </form>
  );
}
