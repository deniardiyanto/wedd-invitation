import { useState } from 'react';
import { authApi } from '../../lib/api.js';
import { Field, Notice, PageHeader } from '../../components/admin/ui.jsx';

export default function AccountPage() {
  const [v, setV] = useState({ current: '', next: '', confirm: '' });
  const [errors, setErrors] = useState({});
  const [msg, setMsg] = useState({ kind: 'ok', text: '' });
  const [busy, setBusy] = useState(false);

  const submit = async (e) => {
    e.preventDefault();
    const er = {};
    if (!v.current) er.currentPassword = 'Wajib diisi.';
    if (v.next.length < 10) er.newPassword = 'Minimal 10 karakter.';
    if (v.next !== v.confirm) er.confirm = 'Konfirmasi tidak sama.';
    setErrors(er);
    if (Object.keys(er).length) return;
    setBusy(true); setMsg({ kind: 'ok', text: '' });
    try {
      await authApi.changePassword(v.current, v.next);
      setV({ current: '', next: '', confirm: '' });
      setMsg({ kind: 'ok', text: 'Kata sandi diperbarui.' });
    } catch (err) {
      setErrors(err.fields || {});
      setMsg({ kind: 'error', text: err.message });
    } finally { setBusy(false); }
  };

  return (
    <>
      <PageHeader title="Akun" />
      <form className="adm-card adm-form" onSubmit={submit} noValidate style={{ maxWidth: 440 }}>
        <h2>Ganti kata sandi</h2>
        <Field label="Kata sandi saat ini" error={errors.currentPassword}>
          <input type="password" autoComplete="current-password" value={v.current} onChange={(e) => setV({ ...v, current: e.target.value })} />
        </Field>
        <Field label="Kata sandi baru" error={errors.newPassword} hint="Minimal 10 karakter.">
          <input type="password" autoComplete="new-password" value={v.next} onChange={(e) => setV({ ...v, next: e.target.value })} />
        </Field>
        <Field label="Ulangi kata sandi baru" error={errors.confirm}>
          <input type="password" autoComplete="new-password" value={v.confirm} onChange={(e) => setV({ ...v, confirm: e.target.value })} />
        </Field>
        <Notice kind={msg.kind}>{msg.text}</Notice>
        <button type="submit" className="adm-btn primary" disabled={busy}>{busy ? 'Menyimpan…' : 'Simpan'}</button>
      </form>
    </>
  );
}
