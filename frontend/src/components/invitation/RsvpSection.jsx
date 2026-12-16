import { useEffect, useMemo, useState } from 'react';
import { ApiError, publicApi } from '../../lib/api.js';
import { SectionTitle } from './Chrome.jsx';

const MAX_MESSAGE = 500;

function validate(v, maxGuests) {
  const e = {};
  const name = v.name.trim();
  if (name.length < 2) e.name = 'Nama minimal 2 karakter.';
  if (name.length > 80) e.name = 'Nama maksimal 80 karakter.';
  if (v.attending === null) e.attending = 'Pilih konfirmasi kehadiran.';
  if (v.attending && (v.guestCount < 1 || v.guestCount > maxGuests)) e.guestCount = `Jumlah tamu 1 sampai ${maxGuests}.`;
  if (v.message.length > MAX_MESSAGE) e.message = `Ucapan maksimal ${MAX_MESSAGE} karakter.`;
  return e;
}

const when = (iso) => new Intl.DateTimeFormat('id-ID', { day: 'numeric', month: 'short', year: 'numeric' }).format(new Date(iso));

function Wishes({ slug, refreshKey }) {
  const [items, setItems] = useState([]);
  const [total, setTotal] = useState(0);
  const [page, setPage] = useState(1);
  const [status, setStatus] = useState('loading'); // loading | ready | error
  const [loadingMore, setLoadingMore] = useState(false);

  useEffect(() => {
    const ctrl = new AbortController();
    setStatus('loading');
    publicApi.wishes(slug, 1, 10, ctrl.signal)
      .then((r) => { setItems(r.items); setTotal(r.total); setPage(1); setStatus('ready'); })
      .catch((e) => { if (e.name !== 'AbortError') setStatus('error'); });
    return () => ctrl.abort();
  }, [slug, refreshKey]);

  const more = async () => {
    setLoadingMore(true);
    try {
      const r = await publicApi.wishes(slug, page + 1, 10);
      setItems((prev) => [...prev, ...r.items.filter((n) => !prev.some((p) => p.id === n.id))]);
      setPage(page + 1);
      setTotal(r.total);
    } catch { setStatus('error'); } finally { setLoadingMore(false); }
  };

  return (
    <div className="wishes" aria-live="polite">
      <h3>{total > 0 ? `${total} Ucapan` : 'Ucapan & Doa'}</h3>
      {status === 'loading' && <p className="muted">Memuat ucapan…</p>}
      {status === 'error' && <p className="form-error" role="alert">Ucapan belum dapat dimuat. Coba muat ulang halaman.</p>}
      {status === 'ready' && items.length === 0 && <p className="muted">Jadilah yang pertama memberi ucapan.</p>}
      <ul>
        {items.map((w) => (
          <li key={w.id}>
            <p className="w-name">{w.name}</p>
            <p className="w-msg">{w.message}</p>
            <p className="w-date">{when(w.createdAt)}</p>
          </li>
        ))}
      </ul>
      {items.length < total && (
        <button type="button" className="btn btn-sm btn-ghost" onClick={more} disabled={loadingMore}>
          {loadingMore ? 'Memuat…' : 'Muat lebih banyak'}
        </button>
      )}
    </div>
  );
}

export default function RsvpSection({ slug, guest, guestName, token, title, showWishes = true, preview = false }) {
  const maxGuests = guest?.maxGuests ?? 5;
  const [values, setValues] = useState({
    name: guestName && guestName !== 'Tamu Undangan' ? guestName : '',
    attending: guest?.responded ? guest.attending : null,
    guestCount: guest?.guestCount || 1,
    message: '',
    website: '', // honeypot
  });
  const [touched, setTouched] = useState(false);
  const [submitting, setSubmitting] = useState(false);
  const [result, setResult] = useState(null); // { ok, text }
  const [serverErrors, setServerErrors] = useState({});
  const [refreshKey, setRefreshKey] = useState(0);

  const errors = useMemo(() => validate(values, maxGuests), [values, maxGuests]);
  const shown = { ...(touched ? errors : {}), ...serverErrors };
  const set = (patch) => { setValues((v) => ({ ...v, ...patch })); setServerErrors({}); setResult(null); };

  const submit = async (e) => {
    e.preventDefault();
    setTouched(true);
    if (Object.keys(errors).length) return;
    if (preview) { setResult({ ok: true, text: 'Pratinjau: formulir ini tidak mengirim data sungguhan.' }); return; }
    setSubmitting(true);
    setResult(null);
    try {
      const r = await publicApi.rsvp(slug, {
        name: values.name.trim(),
        attending: values.attending,
        guestCount: values.attending ? Number(values.guestCount) : 0,
        message: values.message.trim() || null,
        guestToken: token || null,
        website: values.website,
      });
      const pending = r.wishStatus === 'Pending';
      setResult({
        ok: true,
        text: pending
          ? 'Terima kasih! Konfirmasi Anda tersimpan. Ucapan akan tampil setelah ditinjau.'
          : 'Terima kasih! Konfirmasi kehadiran dan ucapan Anda sudah kami terima.',
      });
      setValues((v) => ({ ...v, message: '' }));
      setTouched(false);
      setRefreshKey((k) => k + 1);
    } catch (err) {
      if (err instanceof ApiError) {
        setServerErrors(err.fields);
        setResult({ ok: false, text: err.message });
      } else setResult({ ok: false, text: 'Terjadi kesalahan. Silakan coba lagi.' });
    } finally {
      setSubmitting(false);
    }
  };

  return (
    <section id="rsvp" className="sec rsvp">
      <SectionTitle eyebrow="RSVP & Wishes">{title || 'Konfirmasi & Ucapan'}</SectionTitle>
      <p className="lead" data-reveal>
        Silakan konfirmasi kehadiran dan tinggalkan ucapan atau doa untuk kami.
        {guest?.responded && ' Anda sudah pernah mengisi; kirim lagi untuk memperbarui.'}
      </p>

      <form className="rsvp-form" onSubmit={submit} noValidate data-reveal>
        <label className="field">
          <span>Nama</span>
          <input type="text" value={values.name} maxLength={80} autoComplete="name"
            onChange={(e) => set({ name: e.target.value })} aria-invalid={Boolean(shown.name)} />
          {shown.name && <small className="form-error">{shown.name}</small>}
        </label>

        <fieldset className="field">
          <legend>Kehadiran</legend>
          <div className="choices">
            <label className={`choice${values.attending === true ? ' on' : ''}`}>
              <input type="radio" name="attending" checked={values.attending === true} onChange={() => set({ attending: true })} />
              Hadir
            </label>
            <label className={`choice${values.attending === false ? ' on' : ''}`}>
              <input type="radio" name="attending" checked={values.attending === false} onChange={() => set({ attending: false })} />
              Tidak hadir
            </label>
          </div>
          {shown.attending && <small className="form-error">{shown.attending}</small>}
        </fieldset>

        {values.attending && (
          <label className="field">
            <span>Jumlah tamu</span>
            <select value={values.guestCount} onChange={(e) => set({ guestCount: Number(e.target.value) })}>
              {Array.from({ length: maxGuests }, (_, i) => i + 1).map((n) => <option key={n} value={n}>{n} orang</option>)}
            </select>
            {shown.guestCount && <small className="form-error">{shown.guestCount}</small>}
          </label>
        )}

        <label className="field">
          <span>Ucapan &amp; doa <em>(opsional)</em></span>
          <textarea rows={4} value={values.message} maxLength={MAX_MESSAGE + 50}
            onChange={(e) => set({ message: e.target.value })} aria-invalid={Boolean(shown.message)} />
          <small className="counter">{values.message.length}/{MAX_MESSAGE}</small>
          {shown.message && <small className="form-error">{shown.message}</small>}
        </label>

        {/* Honeypot anti-bot: disembunyikan dari manusia dan pembaca layar. */}
        <div className="hp" aria-hidden="true">
          <label>Website <input type="text" tabIndex={-1} autoComplete="off" value={values.website}
            onChange={(e) => setValues((v) => ({ ...v, website: e.target.value }))} /></label>
        </div>

        <button type="submit" className="btn" disabled={submitting}>{submitting ? 'Mengirim…' : 'Kirim'}</button>
        {result && <p className={result.ok ? 'form-ok' : 'form-error'} role={result.ok ? 'status' : 'alert'}>{result.text}</p>}
      </form>

      {showWishes && (preview
        ? <div className="wishes"><h3>Ucapan &amp; Doa</h3><p className="muted">Daftar ucapan tamu tampil di sini setelah undangan diterbitkan.</p></div>
        : <Wishes slug={slug} refreshKey={refreshKey} />)}
    </section>
  );
}
