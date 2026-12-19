import { useState } from 'react';
import { admin } from '../../lib/api.js';
import { useAsync } from '../../hooks/hooks.js';
import { ErrorBox, Field, fmtDateTime, Loading, Modal, Notice, PageHeader, StatusBadge } from '../../components/admin/ui.jsx';
import {
  BUTTON_SHAPES, COLOR_KEYS, COLOR_LABELS, COVER_EFFECTS, FONT_OPTIONS, MOTIONS, ORNAMENTS, SURFACES, SECTION_LABELS, SECTION_ORDER, SECTION_VARIANTS,
} from '../../lib/designConstants.js';
import { themeStyle } from '../../lib/theme.js';

const slugOk = (v) => /^[a-z0-9]+(-[a-z0-9]+)*$/.test(v) && v.length >= 2 && v.length <= 40;

// ---------- Editor bagian template ----------

function SectionsEditor({ value, onChange }) {
  const used = new Set(value.map((s) => s.type));
  const addable = SECTION_ORDER.filter((t) => !used.has(t));
  const update = (i, patch) => onChange(value.map((s, j) => (j === i ? { ...s, ...patch } : s)));
  const move = (i, dir) => {
    const j = i + dir;
    if (j < 1 || j >= value.length) return; // hero tetap paling atas
    const next = [...value];
    [next[i], next[j]] = [next[j], next[i]];
    onChange(next);
  };
  return (
    <div className="adm-sections">
      {value.map((s, i) => (
        <div key={s.type} className="adm-section-row">
          <div className="adm-row">
            <strong style={{ minWidth: 150 }}>{SECTION_LABELS[s.type]}</strong>
            <select value={s.variant} onChange={(e) => update(i, { variant: e.target.value })} aria-label={`Varian ${s.type}`}>
              {SECTION_VARIANTS[s.type].map((v) => <option key={v} value={v}>{v}</option>)}
            </select>
            <label className="adm-check">
              <input type="checkbox" checked={s.required} disabled={s.type === 'hero'}
                onChange={(e) => update(i, { required: e.target.checked, defaultEnabled: e.target.checked ? true : s.defaultEnabled })} /> Wajib
            </label>
            <label className="adm-check">
              <input type="checkbox" checked={s.defaultEnabled} disabled={s.required}
                onChange={(e) => update(i, { defaultEnabled: e.target.checked })} /> Aktif bawaan
            </label>
            <span className="adm-row" style={{ marginLeft: 'auto' }}>
              <button type="button" className="adm-btn sm ghost" disabled={i < 2} onClick={() => move(i, -1)} aria-label="Naik">&#9650;</button>
              <button type="button" className="adm-btn sm ghost" disabled={i === 0 || i === value.length - 1} onClick={() => move(i, 1)} aria-label="Turun">&#9660;</button>
              <button type="button" className="adm-btn sm ghost danger" disabled={s.type === 'hero'} onClick={() => onChange(value.filter((_, j) => j !== i))} aria-label="Hapus">&times;</button>
            </span>
          </div>
        </div>
      ))}
      {addable.length > 0 && (
        <select value="" onChange={(e) => e.target.value && onChange([...value, { type: e.target.value, variant: SECTION_VARIANTS[e.target.value][0], required: false, defaultEnabled: true }])}
          aria-label="Tambah bagian">
          <option value="">+ Tambah bagian…</option>
          {addable.map((t) => <option key={t} value={t}>{SECTION_LABELS[t]}</option>)}
        </select>
      )}
    </div>
  );
}

const newSections = () => SECTION_ORDER.map((t) => ({
  type: t, variant: SECTION_VARIANTS[t][0], required: t === 'hero' || t === 'rsvp', defaultEnabled: true,
}));

// ---------- Template ----------

function TemplateForm({ initial, themes, onClose, onSaved }) {
  const isNew = !initial;
  const [f, setF] = useState(initial
    ? { key: initial.key, name: initial.name, description: initial.description, isPremium: initial.isPremium, sortOrder: initial.sortOrder, defaultThemeKey: initial.defaultThemeKey, status: initial.status }
    : { key: '', name: '', description: '', isPremium: false, sortOrder: 10, defaultThemeKey: themes[0]?.key || '', status: 'Active' });
  const [sections, setSections] = useState(newSections());
  const [errors, setErrors] = useState({});
  const [error, setError] = useState('');
  const [busy, setBusy] = useState(false);

  const submit = async (e) => {
    e.preventDefault();
    const er = {};
    if (isNew && !slugOk(f.key)) er.key = 'Huruf kecil, angka, strip (2–40 karakter).';
    if (f.name.trim().length < 2) er.name = 'Nama minimal 2 karakter.';
    setErrors(er);
    if (Object.keys(er).length) return;
    setBusy(true); setError('');
    try {
      const body = { ...f, name: f.name.trim(), sortOrder: Number(f.sortOrder) || 0 };
      if (isNew) await admin.post('/api/platform/templates', { ...body, sections });
      else await admin.put(`/api/platform/templates/${initial.id}`, body);
      onSaved();
    } catch (err) { setErrors(err.fields || {}); setError(err.message); } finally { setBusy(false); }
  };

  return (
    <Modal title={isNew ? 'Template baru' : `Ubah ${initial.name}`} onClose={onClose}>
      <form className="adm-form" onSubmit={submit} noValidate>
        <Field label="Kunci" error={errors.key} hint={isNew ? 'Tidak bisa diubah nanti.' : undefined}>
          <input value={f.key} disabled={!isNew} maxLength={40} onChange={(e) => setF({ ...f, key: e.target.value.toLowerCase() })} />
        </Field>
        <Field label="Nama" error={errors.name}><input value={f.name} maxLength={80} onChange={(e) => setF({ ...f, name: e.target.value })} /></Field>
        <Field label="Deskripsi" error={errors.description}>
          <textarea rows={2} value={f.description} maxLength={400} onChange={(e) => setF({ ...f, description: e.target.value })} />
        </Field>
        <Field label="Tema bawaan" error={errors.defaultThemeKey}>
          <select value={f.defaultThemeKey} onChange={(e) => setF({ ...f, defaultThemeKey: e.target.value })}>
            {themes.map((t) => <option key={t.key} value={t.key}>{t.name}</option>)}
          </select>
        </Field>
        <div className="adm-row">
          <Field label="Urutan"><input type="number" min={0} max={1000} value={f.sortOrder} onChange={(e) => setF({ ...f, sortOrder: e.target.value })} /></Field>
          <Field label="Status">
            <select value={f.status} onChange={(e) => setF({ ...f, status: e.target.value })}>
              <option value="Active">Aktif (bisa dipilih)</option><option value="Archived">Diarsipkan</option>
            </select>
          </Field>
          <label className="adm-check"><input type="checkbox" checked={f.isPremium} onChange={(e) => setF({ ...f, isPremium: e.target.checked })} /> Premium (belum dibatasi)</label>
        </div>
        {isNew && (
          <>
            <h3>Bagian versi 1</h3>
            <SectionsEditor value={sections} onChange={setSections} />
            {errors.sections && <small className="adm-err-text">{errors.sections}</small>}
          </>
        )}
        <Notice kind="error">{error}</Notice>
        <div className="adm-form-actions">
          <button type="button" className="adm-btn" onClick={onClose}>Batal</button>
          <button type="submit" className="adm-btn primary" disabled={busy}>{busy ? 'Menyimpan…' : 'Simpan'}</button>
        </div>
      </form>
    </Modal>
  );
}

function NewVersionForm({ template, onClose, onSaved }) {
  const latest = template.versions[0];
  const [sections, setSections] = useState(latest.sections.map((s) => ({ ...s })));
  const [notes, setNotes] = useState('');
  const [error, setError] = useState('');
  const [busy, setBusy] = useState(false);

  const submit = async (e) => {
    e.preventDefault();
    setBusy(true); setError('');
    try {
      await admin.post(`/api/platform/templates/${template.id}/versions`, { changeNotes: notes.trim() || null, sections });
      onSaved();
    } catch (err) { setError(err.message); } finally { setBusy(false); }
  };

  return (
    <Modal title={`Versi baru ${template.name} (v${latest.number + 1})`} onClose={onClose}>
      <form className="adm-form" onSubmit={submit} noValidate>
        <p className="adm-muted">Versi lama tidak berubah. Undangan yang sudah memakai versi lama tetap sama sampai customer memperbarui dan menerbitkan ulang.</p>
        <Field label="Catatan perubahan"><input value={notes} maxLength={300} onChange={(e) => setNotes(e.target.value)} /></Field>
        <SectionsEditor value={sections} onChange={setSections} />
        <Notice kind="error">{error}</Notice>
        <div className="adm-form-actions">
          <button type="button" className="adm-btn" onClick={onClose}>Batal</button>
          <button type="submit" className="adm-btn primary" disabled={busy}>{busy ? 'Menyimpan…' : 'Terbitkan versi'}</button>
        </div>
      </form>
    </Modal>
  );
}

export function TemplatesPage() {
  const templates = useAsync((s) => admin.get('/api/platform/templates', s), []);
  const themes = useAsync((s) => admin.get('/api/platform/themes', s), []);
  const [modal, setModal] = useState(null); // { kind: 'new' | 'edit' | 'version', template? }
  const [flash, setFlash] = useState({ kind: 'ok', text: '' });

  const done = (text) => { setModal(null); setFlash({ kind: 'ok', text }); templates.reload(); };

  const toggleVersion = async (t, v) => {
    const target = v.status === 'Published' ? 'Retired' : 'Published';
    if (target === 'Retired' && !window.confirm(`Tarik v${v.number}? Versi ini tidak bisa dipilih customer lagi; undangan yang sudah memakainya tidak terganggu.`)) return;
    try { await admin.patch(`/api/platform/templates/${t.id}/versions/${v.id}/status`, { status: target }); setFlash({ kind: 'ok', text: 'Status versi diperbarui.' }); templates.reload(); }
    catch (e) { setFlash({ kind: 'error', text: e.message }); }
  };

  const loading = (templates.loading && !templates.data) || (themes.loading && !themes.data);
  return (
    <>
      <PageHeader title="Template">
        <button type="button" className="adm-btn primary" disabled={!themes.data} onClick={() => setModal({ kind: 'new' })}>Template baru</button>
      </PageHeader>
      <p className="adm-muted">Template menentukan susunan dan jenis bagian. Versi bersifat tetap: perubahan = versi baru, sehingga undangan yang sedang tayang tidak berubah mendadak.</p>
      <Notice kind={flash.kind}>{flash.text}</Notice>
      {loading && <Loading />}
      {templates.error && <ErrorBox error={templates.error} onRetry={templates.reload} />}
      {templates.data?.map((t) => (
        <section key={t.id} className="adm-card">
          <div className="adm-row" style={{ justifyContent: 'space-between' }}>
            <h2>{t.name} <code>{t.key}</code> <StatusBadge status={t.status} />{t.isPremium && <span className="badge">Premium</span>}</h2>
            <div className="adm-actions">
              <a className="adm-btn sm ghost" href={`/preview/template/${t.key}`} target="_blank" rel="noopener noreferrer">Pratinjau</a>
              <button type="button" className="adm-btn sm" onClick={() => setModal({ kind: 'edit', template: t })}>Ubah</button>
              <button type="button" className="adm-btn sm primary" onClick={() => setModal({ kind: 'version', template: t })}>Versi baru</button>
            </div>
          </div>
          <p className="adm-muted">{t.description} Tema bawaan: <code>{t.defaultThemeKey}</code>.</p>
          <div className="adm-table-wrap">
            <table className="adm-table">
              <thead><tr><th>Versi</th><th>Status</th><th>Bagian</th><th>Dipakai</th><th>Catatan</th><th>Dibuat</th><th /></tr></thead>
              <tbody>
                {t.versions.map((v) => (
                  <tr key={v.id}>
                    <td data-label="Versi"><strong>v{v.number}</strong></td>
                    <td data-label="Status"><StatusBadge status={v.status} /></td>
                    <td data-label="Bagian">{v.sections.map((s) => `${s.type}:${s.variant}`).join(', ')}</td>
                    <td data-label="Dipakai">{v.inUseBy} undangan</td>
                    <td data-label="Catatan">{v.changeNotes || '—'}</td>
                    <td data-label="Dibuat">{fmtDateTime(v.createdAt)}</td>
                    <td className="actions">
                      <button type="button" className={`adm-btn sm ${v.status === 'Published' ? 'danger' : ''}`} onClick={() => toggleVersion(t, v)}>
                        {v.status === 'Published' ? 'Tarik' : 'Aktifkan'}
                      </button>
                    </td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
        </section>
      ))}
      {modal?.kind === 'new' && <TemplateForm themes={themes.data || []} onClose={() => setModal(null)} onSaved={() => done('Template dibuat.')} />}
      {modal?.kind === 'edit' && <TemplateForm initial={modal.template} themes={themes.data || []} onClose={() => setModal(null)} onSaved={() => done('Template diperbarui.')} />}
      {modal?.kind === 'version' && <NewVersionForm template={modal.template} onClose={() => setModal(null)} onSaved={() => done('Versi baru diterbitkan.')} />}
    </>
  );
}

// ---------- Tema ----------

const BLANK_TOKENS = {
  colors: { ivory: '#faf6f0', paper: '#ffffff', soft: '#f0e6e0', ink: '#2f2a2a', muted: '#7a706c', accent: '#b76e79', accentDeep: '#8e4a55', ornament: '#b8955a' },
  fonts: { heading: 'cormorant', script: 'pinyon', body: 'jost' },
  radius: 16, buttonShape: 'pill', ornament: 'line',
};

function ThemeForm({ initial, onClose, onSaved }) {
  const isNew = !initial;
  const [f, setF] = useState(initial
    ? { key: initial.key, name: initial.name, description: initial.description, isPremium: initial.isPremium, sortOrder: initial.sortOrder, status: initial.status }
    : { key: '', name: '', description: '', isPremium: false, sortOrder: 10, status: 'Active' });
  const [tokens, setTokens] = useState(initial ? structuredClone(initial.tokens) : structuredClone(BLANK_TOKENS));
  const [errors, setErrors] = useState({});
  const [error, setError] = useState('');
  const [busy, setBusy] = useState(false);

  const color = (k, v) => setTokens({ ...tokens, colors: { ...tokens.colors, [k]: v } });
  const font = (k, v) => setTokens({ ...tokens, fonts: { ...tokens.fonts, [k]: v } });

  const submit = async (e) => {
    e.preventDefault();
    const er = {};
    if (isNew && !slugOk(f.key)) er.key = 'Huruf kecil, angka, strip (2–40 karakter).';
    if (f.name.trim().length < 2) er.name = 'Nama minimal 2 karakter.';
    for (const k of COLOR_KEYS) if (!/^#[0-9a-fA-F]{6}$/.test(tokens.colors[k])) er.colors = 'Semua warna harus berformat #RRGGBB.';
    setErrors(er);
    if (Object.keys(er).length) return;
    setBusy(true); setError('');
    try {
      const body = { ...f, name: f.name.trim(), sortOrder: Number(f.sortOrder) || 0, tokens: { ...tokens, radius: Number(tokens.radius) || 0 } };
      if (isNew) await admin.post('/api/platform/themes', body);
      else await admin.put(`/api/platform/themes/${initial.id}`, body);
      onSaved();
    } catch (err) { setErrors(err.fields || {}); setError(err.message); } finally { setBusy(false); }
  };

  return (
    <Modal title={isNew ? 'Tema baru' : `Ubah ${initial.name}`} onClose={onClose}>
      <form className="adm-form" onSubmit={submit} noValidate>
        {!isNew && <p className="adm-muted">Perubahan memengaruhi draft undangan yang memakai tema ini. Undangan yang sudah terbit tidak berubah sampai customer menerbitkan ulang.</p>}
        <Field label="Kunci" error={errors.key}><input value={f.key} disabled={!isNew} maxLength={40} onChange={(e) => setF({ ...f, key: e.target.value.toLowerCase() })} /></Field>
        <Field label="Nama" error={errors.name}><input value={f.name} maxLength={80} onChange={(e) => setF({ ...f, name: e.target.value })} /></Field>
        <Field label="Deskripsi"><input value={f.description} maxLength={400} onChange={(e) => setF({ ...f, description: e.target.value })} /></Field>

        <h3>Warna</h3>
        <div className="adm-colors">
          {COLOR_KEYS.map((k) => (
            <label key={k} className="adm-color">
              <input type="color" value={tokens.colors[k]} onChange={(e) => color(k, e.target.value)} />
              <span>{COLOR_LABELS[k]}</span>
            </label>
          ))}
        </div>
        {(errors.colors || errors.tokens) && <small className="adm-err-text">{errors.colors || errors.tokens}</small>}

        <h3>Huruf & bentuk</h3>
        <div className="adm-row">
          <Field label="Judul"><select value={tokens.fonts.heading} onChange={(e) => font('heading', e.target.value)}>{FONT_OPTIONS.heading.map(([v, l]) => <option key={v} value={v}>{l}</option>)}</select></Field>
          <Field label="Tulisan tangan"><select value={tokens.fonts.script} onChange={(e) => font('script', e.target.value)}>{FONT_OPTIONS.script.map(([v, l]) => <option key={v} value={v}>{l}</option>)}</select></Field>
          <Field label="Isi"><select value={tokens.fonts.body} onChange={(e) => font('body', e.target.value)}>{FONT_OPTIONS.body.map(([v, l]) => <option key={v} value={v}>{l}</option>)}</select></Field>
        </div>
        <div className="adm-row">
          <Field label="Sudut (0–32)"><input type="number" min={0} max={32} value={tokens.radius} onChange={(e) => setTokens({ ...tokens, radius: e.target.value })} /></Field>
          <Field label="Tombol"><select value={tokens.buttonShape} onChange={(e) => setTokens({ ...tokens, buttonShape: e.target.value })}>{BUTTON_SHAPES.map(([v, l]) => <option key={v} value={v}>{l}</option>)}</select></Field>
          <Field label="Ornamen"><select value={tokens.ornament} onChange={(e) => setTokens({ ...tokens, ornament: e.target.value })}>{ORNAMENTS.map(([v, l]) => <option key={v} value={v}>{l}</option>)}</select></Field>
        </div>
        <div className="adm-row">
          <Field label="Animasi saat scroll"><select value={tokens.motion || 'rise'} onChange={(e) => setTokens({ ...tokens, motion: e.target.value })}>{MOTIONS.map(([v, l]) => <option key={v} value={v}>{l}</option>)}</select></Field>
          <Field label="Efek buka cover"><select value={tokens.coverEffect || 'slide'} onChange={(e) => setTokens({ ...tokens, coverEffect: e.target.value })}>{COVER_EFFECTS.map(([v, l]) => <option key={v} value={v}>{l}</option>)}</select></Field>
          <Field label="Gaya kartu & tombol"><select value={tokens.surface || 'soft'} onChange={(e) => setTokens({ ...tokens, surface: e.target.value })}>{SURFACES.map(([v, l]) => <option key={v} value={v}>{l}</option>)}</select></Field>
        </div>

        <div className="theme-sample" style={themeStyle(tokens)} aria-label="Contoh tema">
          <p className="eyebrow">The Wedding of</p>
          <h3 className="script">Laras &amp; Bima</h3>
          <p className="lead" style={{ margin: '0 auto 12px' }}>Contoh huruf dan warna tema.</p>
          <button type="button" className="btn btn-sm" tabIndex={-1}>Tombol</button>
        </div>

        <div className="adm-row">
          <Field label="Urutan"><input type="number" min={0} max={1000} value={f.sortOrder} onChange={(e) => setF({ ...f, sortOrder: e.target.value })} /></Field>
          <Field label="Status">
            <select value={f.status} onChange={(e) => setF({ ...f, status: e.target.value })}><option value="Active">Aktif</option><option value="Archived">Diarsipkan</option></select>
          </Field>
          <label className="adm-check"><input type="checkbox" checked={f.isPremium} onChange={(e) => setF({ ...f, isPremium: e.target.checked })} /> Premium (belum dibatasi)</label>
        </div>
        <Notice kind="error">{error}</Notice>
        <div className="adm-form-actions">
          <button type="button" className="adm-btn" onClick={onClose}>Batal</button>
          <button type="submit" className="adm-btn primary" disabled={busy}>{busy ? 'Menyimpan…' : 'Simpan'}</button>
        </div>
      </form>
    </Modal>
  );
}

export function ThemesPage() {
  const themes = useAsync((s) => admin.get('/api/platform/themes', s), []);
  const [modal, setModal] = useState(null); // { theme? }
  const [flash, setFlash] = useState({ kind: 'ok', text: '' });
  const done = (text) => { setModal(null); setFlash({ kind: 'ok', text }); themes.reload(); };

  return (
    <>
      <PageHeader title="Tema">
        <button type="button" className="adm-btn primary" onClick={() => setModal({})}>Tema baru</button>
      </PageHeader>
      <p className="adm-muted">Tema hanya berisi token yang aman (warna, huruf dari daftar, bentuk). Tidak ada CSS atau kode bebas.</p>
      <Notice kind={flash.kind}>{flash.text}</Notice>
      {themes.loading && !themes.data && <Loading />}
      {themes.error && <ErrorBox error={themes.error} onRetry={themes.reload} />}
      {themes.data && (
        <div className="adm-table-wrap">
          <table className="adm-table">
            <thead><tr><th>Tema</th><th>Warna</th><th>Status</th><th>Dipakai</th><th /></tr></thead>
            <tbody>
              {themes.data.map((t) => (
                <tr key={t.id}>
                  <td data-label="Tema"><strong>{t.name}</strong> <code>{t.key}</code>{t.isPremium && <span className="badge">Premium</span>}<br /><small className="adm-muted">{t.description}</small></td>
                  <td data-label="Warna">
                    <span className="adm-swatches">{['ivory', 'soft', 'accent', 'accentDeep', 'ornament'].map((k) => <i key={k} style={{ background: t.tokens.colors[k] }} />)}</span>
                  </td>
                  <td data-label="Status"><StatusBadge status={t.status} /></td>
                  <td data-label="Dipakai">{t.inUseBy} undangan</td>
                  <td className="actions"><button type="button" className="adm-btn sm" onClick={() => setModal({ theme: t })}>Ubah</button></td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      )}
      {modal && <ThemeForm initial={modal.theme} onClose={() => setModal(null)} onSaved={() => done(modal.theme ? 'Tema diperbarui.' : 'Tema dibuat.')} />}
    </>
  );
}
