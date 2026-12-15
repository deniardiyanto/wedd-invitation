import { useState } from 'react';
import { Link, Navigate, useLocation, useNavigate } from 'react-router-dom';
import { homeFor, useAuth } from '../../lib/auth.jsx';
import { Field, Notice } from '../../components/admin/ui.jsx';
import '../../styles/admin.css';

// Hanya kembali ke halaman asal bila masih di area yang sesuai peran.
const allowedReturn = (from, role) =>
  from && ((role === 'SuperAdmin' && from.startsWith('/platform')) || (role === 'CustomerAdmin' && from.startsWith('/app')));

export default function LoginPage() {
  const { status, role, login } = useAuth();
  const navigate = useNavigate();
  const location = useLocation();
  const [email, setEmail] = useState('');
  const [password, setPassword] = useState('');
  const [errors, setErrors] = useState({});
  const [formError, setFormError] = useState('');
  const [busy, setBusy] = useState(false);

  if (status === 'checking') return <div className="adm adm-center"><p>Memeriksa sesi…</p></div>;
  if (status === 'authenticated') return <Navigate to={homeFor(role)} replace />;

  const submit = async (e) => {
    e.preventDefault();
    const v = {};
    if (!/^\S+@\S+\.\S+$/.test(email.trim())) v.email = 'Masukkan email yang valid.';
    if (!password) v.password = 'Kata sandi wajib diisi.';
    setErrors(v);
    if (Object.keys(v).length) return;
    setBusy(true); setFormError('');
    try {
      const r = await login(email.trim(), password);
      const from = location.state?.from;
      navigate(allowedReturn(from, r.role) ? from : homeFor(r.role), { replace: true });
    } catch (err) {
      setFormError(err.message);
    } finally { setBusy(false); }
  };

  return (
    <div className="adm adm-center">
      <form className="adm-card adm-login" onSubmit={submit} noValidate>
        <h1>Masuk</h1>
        <Field label="Email" error={errors.email}>
          <input type="email" autoComplete="username" value={email} onChange={(e) => setEmail(e.target.value)} />
        </Field>
        <Field label="Kata sandi" error={errors.password}>
          <input type="password" autoComplete="current-password" value={password} onChange={(e) => setPassword(e.target.value)} />
        </Field>
        <Notice kind="error">{formError}</Notice>
        <button type="submit" className="adm-btn primary" disabled={busy}>{busy ? 'Masuk…' : 'Masuk'}</button>
        <p className="adm-muted">Belum punya akun? <Link to="/register">Daftar</Link></p>
      </form>
    </div>
  );
}
