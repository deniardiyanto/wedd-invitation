import { useState } from 'react';
import { Link, Navigate, useNavigate } from 'react-router-dom';
import { homeFor, useAuth } from '../../lib/auth.jsx';
import { Field, Notice } from '../../components/admin/ui.jsx';
import '../../styles/admin.css';

export default function RegisterPage() {
  const { status, role, register } = useAuth();
  const navigate = useNavigate();
  const [v, setV] = useState({ tenantName: '', email: '', password: '', confirm: '' });
  const [errors, setErrors] = useState({});
  const [formError, setFormError] = useState('');
  const [busy, setBusy] = useState(false);

  if (status === 'checking') return <div className="adm adm-center"><p>Memeriksa sesi…</p></div>;
  if (status === 'authenticated') return <Navigate to={homeFor(role)} replace />;

  const set = (patch) => setV((p) => ({ ...p, ...patch }));

  const submit = async (e) => {
    e.preventDefault();
    const er = {};
    if (v.tenantName.trim().length < 2) er.tenantName = 'Nama minimal 2 karakter.';
    if (!/^\S+@\S+\.\S+$/.test(v.email.trim())) er.email = 'Masukkan email yang valid.';
    if (v.password.length < 10) er.password = 'Kata sandi minimal 10 karakter.';
    if (v.password !== v.confirm) er.confirm = 'Konfirmasi tidak sama.';
    setErrors(er);
    if (Object.keys(er).length) return;
    setBusy(true); setFormError('');
    try {
      await register(v.tenantName.trim(), v.email.trim(), v.password);
      navigate('/app', { replace: true });
    } catch (err) {
      setErrors(err.fields || {});
      setFormError(err.message);
    } finally { setBusy(false); }
  };

  return (
    <div className="adm adm-center">
      <form className="adm-card adm-login" onSubmit={submit} noValidate>
        <h1>Daftar</h1>
        <p className="adm-muted">Buat akun untuk mengelola undangan Anda.</p>
        <Field label="Nama Anda / studio" error={errors.tenantName} hint="Nama organisasi akun, mis. nama Anda atau usaha Anda.">
          <input value={v.tenantName} maxLength={120} onChange={(e) => set({ tenantName: e.target.value })} />
        </Field>
        <Field label="Email" error={errors.email}>
          <input type="email" autoComplete="username" value={v.email} onChange={(e) => set({ email: e.target.value })} />
        </Field>
        <Field label="Kata sandi" error={errors.password} hint="Minimal 10 karakter.">
          <input type="password" autoComplete="new-password" value={v.password} onChange={(e) => set({ password: e.target.value })} />
        </Field>
        <Field label="Ulangi kata sandi" error={errors.confirm}>
          <input type="password" autoComplete="new-password" value={v.confirm} onChange={(e) => set({ confirm: e.target.value })} />
        </Field>
        <Notice kind="error">{formError}</Notice>
        <button type="submit" className="adm-btn primary" disabled={busy}>{busy ? 'Mendaftar…' : 'Daftar'}</button>
        <p className="adm-muted">Sudah punya akun? <Link to="/login">Masuk</Link></p>
      </form>
    </div>
  );
}
