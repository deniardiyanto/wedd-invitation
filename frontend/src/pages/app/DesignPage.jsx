import { useEffect, useMemo, useState } from 'react';
import { Link } from 'react-router-dom';
import { admin, publicApi } from '../../lib/api.js';
import { useAsync } from '../../hooks/hooks.js';
import { ErrorBox, Field, Loading, Notice } from '../../components/admin/ui.jsx';
import { useInvitation } from '../../lib/invitationCtx.js';
import { COLOR_LABELS, defaultOptions, SECTION_LABELS, SECTION_OPTIONS } from '../../lib/designConstants.js';
import { themeStyle } from '../../lib/theme.js';

const fromDesign = (d) => ({
  templateKey: d.templateKey, templateVersionId: d.templateVersionId, version: d.templateVersion,
  themeKey: d.themeKey, colors: { ...d.colorOverrides },
  sections: d.sections.map((s) => ({ ...s, title: s.title || '', options: { ...s.options } })),
});

/** Susun bagian template baru dengan mempertahankan pilihan lama (aktif/judul/opsi) untuk jenis yang sama. */
function mergeSections(templateSections, saved) {
  const byType = Object.fromEntries(saved.map((s) => [s.type, s]));
  return templateSections.map((t) => {
    const old = byType[t.type];
    return {
      type: t.type, variant: t.variant, required: t.required,
      enabled: t.required ? true : old ? old.enabled : t.defaultEnabled,
      title: old?.title || '',
      options: { ...defaultOptions(t.type), ...(old?.options || {}) },
    };
  });
}

function Swatches({ tokens }) {
  return (
    <span className="adm-swatches" aria-hidden="true">
      {['ivory', 'soft', 'accent', 'accentDeep', 'ornament'].map((k) => <i key={k} style={{ background: tokens.colors[k] }} />)}
    </span>
  );
}

export default function DesignPage() {
  const { id, base, invitation, reload: reloadInvitation } = useInvitation();
  const catalog = useAsync((s) => publicApi.catalog(s), []);
  const design = useAsync((s) => admin.get(`${base}/design`, s), [base]);

  const [form, setForm] = useState(null);
  const [saving, setSaving] = useState(false);
  const [publishing, setPublishing] = useState(false);
  const [msg, setMsg] = useState({ kind: 'ok', text: '' });
  const [errors, setErrors] = useState({});

  useEffect(() => { if (design.data) setForm(fromDesign(design.data)); }, [design.data]);

  const d = design.data;
  const templates = catalog.data?.templates || [];
  const themes = catalog.data?.themes || [];

  const dirty = useMemo(() => d && form && JSON.stringify(form) !== JSON.stringify(fromDesign(d)), [d, form]);

  if ((design.loading && !d) || (catalog.loading && !catalog.data)) return <Loading />;
  if (design.error) return <ErrorBox error={design.error} onRetry={design.reload} />;
  if (catalog.error) return <ErrorBox error={catalog.error} onRetry={catalog.reload} />;
  if (!d || !form) return null;

  const currentTheme = themes.find((t) => t.key === form.themeKey);
  const mergedTokens = currentTheme && {
    ...currentTheme.tokens,
    colors: { ...currentTheme.tokens.colors, ...form.colors },
  };

  const pickTemplate = (t) => {
    if (t.key === form.templateKey && t.versionId === form.templateVersionId) return;
    setForm({
      ...form, templateKey: t.key, templateVersionId: t.versionId, version: t.version,
      sections: mergeSections(t.sections, form.sections),
    });
  };

  const setSection = (type, patch) =>
    setForm({ ...form, sections: form.sections.map((s) => (s.type === type ? { ...s, ...patch } : s)) });

  const setColor = (k, v) => setForm({ ...form, colors: { ...form.colors, [k]: v } });

  const save = async () => {
    setSaving(true); setErrors({}); setMsg({ kind: 'ok', text: '' });
    try {
      await admin.put(`${base}/design`, {
        templateVersionId: form.templateVersionId,
        themeKey: form.themeKey,
        colorOverrides: form.colors,
        sections: form.sections.map((s) => ({ type: s.type, enabled: s.enabled, title: s.title.trim() || null, options: s.options })),
      });
      await design.reload();
      reloadInvitation();
      setMsg({ kind: 'ok', text: 'Tampilan tersimpan di draft. Gunakan Pratinjau untuk melihat hasilnya.' });
    } catch (err) {
      setErrors(err.fields || {});
      setMsg({ kind: 'error', text: err.message });
    } finally { setSaving(false); }
  };

  const republish = async () => {
    setPublishing(true); setMsg({ kind: 'ok', text: '' });
    try {
      await admin.post(`${base}/publish`, {});
      reloadInvitation();
      setMsg({ kind: 'ok', text: 'Perubahan diterbitkan. Tamu kini melihat versi terbaru.' });
    } catch (err) { setMsg({ kind: 'error', text: err.message }); } finally { setPublishing(false); }
  };

  const published = invitation.status === 'Published';
  const inCatalog = templates.some((t) => t.key === form.templateKey && t.versionId === form.templateVersionId);
  const latest = templates.find((t) => t.key === d.templateKey);

  return (
    <>
      <section className="adm-card">
        <h2>Tampilan undangan</h2>
        <p className="adm-muted">
          Template menentukan susunan bagian; tema menentukan warna, huruf, dan bentuk. Perubahan disimpan sebagai draft dan baru
          tampil ke tamu setelah diterbitkan.
        </p>
        <div className="adm-actions">
          <Link className="adm-btn" to={`/app/invitations/${id}/preview`}>Pratinjau draft</Link>
          {published && (
            <button type="button" className="adm-btn primary" disabled={publishing || dirty || !invitation.hasUnpublishedChanges} onClick={republish}>
              {publishing ? 'Menerbitkan…' : 'Terbitkan perubahan'}
            </button>
          )}
        </div>
        {published && (
          <p className="adm-muted">
            Versi tayang: #{invitation.publishedNumber}.{' '}
            {invitation.hasUnpublishedChanges ? 'Draft berbeda dari yang tayang.' : 'Draft sama dengan yang tayang.'}
            {dirty && ' Simpan dulu perubahan di bawah sebelum menerbitkan.'}
          </p>
        )}
        {!published && <p className="adm-muted">Terbitkan undangan dari tab Ringkasan setelah isinya lengkap.</p>}
        <Notice kind={msg.kind}>{msg.text}</Notice>
      </section>

      {d.updateAvailable && (
        <section className="adm-card adm-callout">
          <strong>Versi baru template tersedia: v{d.latestVersion}</strong> (Anda memakai v{d.templateVersion}).
          <p className="adm-muted">Undangan Anda tidak berubah sampai Anda memperbarui dan menerbitkan ulang.</p>
          {latest && form.templateVersionId !== latest.versionId && (
            <button type="button" className="adm-btn sm" onClick={() => pickTemplate(latest)}>Pilih versi terbaru</button>
          )}
        </section>
      )}
      {d.templateArchived && (
        <section className="adm-card adm-callout">
          Template <strong>{d.templateName}</strong> sudah diarsipkan. Undangan Anda tetap tampil seperti biasa, tetapi template ini tidak bisa dipilih lagi setelah Anda menggantinya.
        </section>
      )}

      <section className="adm-card">
        <h2>1. Template</h2>
        <div className="adm-choices">
          {!inCatalog && (
            <div className="adm-choice on">
              <strong>{d.templateName} · v{form.version}</strong>
              <span className="adm-muted">Versi yang sedang dipakai</span>
            </div>
          )}
          {templates.map((t) => {
            const on = t.key === form.templateKey && t.versionId === form.templateVersionId;
            return (
              <div key={t.key} className={`adm-choice${on ? ' on' : ''}`}>
                <strong>{t.name} <small>v{t.version}</small></strong>
                <span className="adm-muted">{t.description}</span>
                <div className="adm-actions">
                  <button type="button" className={`adm-btn sm${on ? ' primary' : ''}`} aria-pressed={on} onClick={() => pickTemplate(t)}>
                    {on ? 'Dipilih' : 'Pilih'}
                  </button>
                  <a className="adm-btn sm ghost" href={`/preview/template/${t.key}?theme=${encodeURIComponent(form.themeKey)}`} target="_blank" rel="noopener noreferrer">
                    Pratinjau
                  </a>
                </div>
              </div>
            );
          })}
        </div>
      </section>

      <section className="adm-card">
        <h2>2. Tema</h2>
        <div className="adm-choices">
          {themes.map((t) => (
            <button key={t.key} type="button" className={`adm-choice${t.key === form.themeKey ? ' on' : ''}`}
              aria-pressed={t.key === form.themeKey} onClick={() => setForm({ ...form, themeKey: t.key })}>
              <strong>{t.name}</strong>
              <Swatches tokens={t.tokens} />
              <span className="adm-muted">{t.description}</span>
            </button>
          ))}
        </div>
        {errors.themeKey && <p className="adm-error">{errors.themeKey}</p>}

        <h3>Sesuaikan warna (opsional)</h3>
        <div className="adm-colors">
          {['accent', 'accentDeep', 'ornament', 'soft'].map((k) => (
            <label key={k} className="adm-color">
              <input type="color" value={form.colors[k] || currentTheme?.tokens.colors[k] || '#000000'} onChange={(e) => setColor(k, e.target.value)} />
              <span>{COLOR_LABELS[k]}</span>
            </label>
          ))}
          {Object.keys(form.colors).length > 0 && (
            <button type="button" className="adm-btn sm ghost" onClick={() => setForm({ ...form, colors: {} })}>Atur ulang warna</button>
          )}
        </div>
        {mergedTokens && (
          <div className="theme-sample" style={themeStyle(mergedTokens)} aria-label="Contoh tema">
            <p className="eyebrow">The Wedding of</p>
            <h3 className="script">Laras &amp; Bima</h3>
            <p className="lead" style={{ margin: '0 auto 12px' }}>Contoh huruf dan warna tema.</p>
            <button type="button" className="btn btn-sm" tabIndex={-1}>Tombol</button>
          </div>
        )}
      </section>

      <section className="adm-card">
        <h2>3. Bagian undangan</h2>
        <p className="adm-muted">Urutan mengikuti template. Matikan bagian yang tidak Anda perlukan atau ubah judulnya.</p>
        <div className="adm-sections">
          {form.sections.map((s) => (
            <div key={s.type} className="adm-section-row">
              <label className="adm-check">
                <input type="checkbox" checked={s.enabled} disabled={s.required}
                  onChange={(e) => setSection(s.type, { enabled: e.target.checked })} />
                <span><strong>{SECTION_LABELS[s.type] || s.type}</strong> <small className="adm-muted">({s.variant}{s.required ? ', wajib' : ''})</small></span>
              </label>
              {s.enabled && (
                <div className="adm-section-fields">
                  {s.type !== 'hero' && s.type !== 'quote' && s.type !== 'closing' && (
                    <input value={s.title} maxLength={60} placeholder="Judul bagian (kosongkan untuk bawaan)" aria-label={`Judul ${SECTION_LABELS[s.type]}`}
                      onChange={(e) => setSection(s.type, { title: e.target.value })} />
                  )}
                  {(SECTION_OPTIONS[s.type] || []).map(([k, label]) => (
                    <label key={k} className="adm-check">
                      <input type="checkbox" checked={s.options[k] !== false}
                        onChange={(e) => setSection(s.type, { options: { ...s.options, [k]: e.target.checked } })} />
                      {label}
                    </label>
                  ))}
                </div>
              )}
            </div>
          ))}
        </div>
        {errors.design && <p className="adm-error">{errors.design}</p>}
      </section>

      <div className="adm-form-actions sticky">
        {dirty && <span className="adm-muted">Ada perubahan yang belum disimpan.</span>}
        <button type="button" className="adm-btn ghost" disabled={!dirty || saving} onClick={() => setForm(fromDesign(d))}>Batalkan</button>
        <button type="button" className="adm-btn primary" disabled={!dirty || saving} onClick={save}>{saving ? 'Menyimpan…' : 'Simpan tampilan'}</button>
      </div>
    </>
  );
}
