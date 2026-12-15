import { useState } from 'react';
import { admin } from '../../lib/api.js';
import { useAsync } from '../../hooks/hooks.js';
import { ErrorBox, Field, Loading, Modal, Notice, PageHeader } from './ui.jsx';

/**
 * Halaman CRUD generik untuk resource sederhana (acara, cerita, rekening).
 * fields: [{ name, label, type?, required?, max?, hint?, placeholder? }]
 * columns: [{ label, render(item) }]
 */
export default function ResourceManager({ title, endpoint, fields, columns, emptyItem, addLabel = 'Tambah' }) {
  const { data, error, loading, reload } = useAsync((signal) => admin.get(endpoint, signal), [endpoint]);
  const [editing, setEditing] = useState(null); // item atau emptyItem
  const [flash, setFlash] = useState('');

  const remove = async (item) => {
    if (!window.confirm('Hapus data ini? Tindakan tidak dapat dibatalkan.')) return;
    try { await admin.del(`${endpoint}/${item.id}`); setFlash('Data dihapus.'); reload(); }
    catch (e) { setFlash(''); window.alert(e.message); }
  };

  return (
    <>
      <PageHeader title={title}>
        <button type="button" className="adm-btn primary" onClick={() => setEditing({ ...emptyItem })}>{addLabel}</button>
      </PageHeader>
      <Notice>{flash}</Notice>
      {loading && <Loading />}
      {error && <ErrorBox error={error} onRetry={reload} />}
      {data && data.length === 0 && <p className="adm-muted">Belum ada data. Klik “{addLabel}” untuk menambahkan.</p>}
      {data && data.length > 0 && (
        <div className="adm-table-wrap">
          <table className="adm-table">
            <thead><tr>{columns.map((c) => <th key={c.label}>{c.label}</th>)}<th aria-label="Aksi" /></tr></thead>
            <tbody>
              {data.map((item) => (
                <tr key={item.id}>
                  {columns.map((c) => <td key={c.label} data-label={c.label}>{c.render(item)}</td>)}
                  <td className="actions">
                    <button type="button" className="adm-btn sm" onClick={() => setEditing(item)}>Ubah</button>
                    <button type="button" className="adm-btn sm danger" onClick={() => remove(item)}>Hapus</button>
                  </td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      )}
      {editing && (
        <ResourceForm title={editing.id ? `Ubah ${title}` : `Tambah ${title}`} endpoint={endpoint} fields={fields} item={editing}
          onClose={() => setEditing(null)}
          onSaved={() => { setEditing(null); setFlash('Perubahan tersimpan.'); reload(); }} />
      )}
    </>
  );
}

function ResourceForm({ title, endpoint, fields, item, onClose, onSaved }) {
  const [values, setValues] = useState(() => Object.fromEntries(fields.map((f) => [f.name, item[f.name] ?? ''])));
  const [errors, setErrors] = useState({});
  const [saving, setSaving] = useState(false);
  const [formError, setFormError] = useState('');

  const validate = () => {
    const e = {};
    for (const f of fields) {
      const v = String(values[f.name] ?? '').trim();
      if (f.required && !v) e[f.name] = 'Wajib diisi.';
      else if (f.max && v.length > f.max) e[f.name] = `Maksimal ${f.max} karakter.`;
      else if (f.type === 'url' && v && !/^https?:\/\//i.test(v)) e[f.name] = 'URL harus diawali http:// atau https://';
    }
    return e;
  };

  const submit = async (ev) => {
    ev.preventDefault();
    const e = validate();
    setErrors(e);
    if (Object.keys(e).length) return;
    setSaving(true); setFormError('');
    const body = Object.fromEntries(fields.map((f) => {
      const v = values[f.name];
      return [f.name, f.type === 'number' ? Number(v || 0) : typeof v === 'string' ? v.trim() : v];
    }));
    try {
      if (item.id) await admin.put(`${endpoint}/${item.id}`, body);
      else await admin.post(endpoint, body);
      onSaved();
    } catch (err) {
      setErrors(err.fields || {});
      setFormError(err.message);
    } finally { setSaving(false); }
  };

  return (
    <Modal title={title} onClose={onClose}>
      <form onSubmit={submit} noValidate className="adm-form">
        {fields.map((f) => (
          <Field key={f.name} label={`${f.label}${f.required ? ' *' : ''}`} error={errors[f.name]} hint={f.hint}>
            {f.type === 'textarea' ? (
              <textarea rows={4} value={values[f.name]} maxLength={f.max} onChange={(e) => setValues({ ...values, [f.name]: e.target.value })} />
            ) : (
              <input type={f.type === 'url' ? 'url' : f.type || 'text'} value={values[f.name]} maxLength={f.max}
                placeholder={f.placeholder} onChange={(e) => setValues({ ...values, [f.name]: e.target.value })} />
            )}
          </Field>
        ))}
        <Notice kind="error">{formError}</Notice>
        <div className="adm-form-actions">
          <button type="button" className="adm-btn" onClick={onClose}>Batal</button>
          <button type="submit" className="adm-btn primary" disabled={saving}>{saving ? 'Menyimpan…' : 'Simpan'}</button>
        </div>
      </form>
    </Modal>
  );
}
