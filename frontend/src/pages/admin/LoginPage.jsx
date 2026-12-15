import { useState } from 'react';
import { Navigate, useLocation, useNavigate } from 'react-router-dom';
import { useAuth } from '../../lib/auth.jsx';
import { Field, Notice } from '../../components/admin/ui.jsx';

export default function LoginPage() {
  const { status, login } = useAuth();
  const navigate = useNavigate();
  const location = useLocation();
  const [email, setEmail] = useState('');
  const [password, setPassword] = useState('');
  const [errors, setErrors] = useState({});
  const [formError, setFormError] = useState('');
  const [busy, setBusy] = useState(false);

  if (status === 'authenticated') return <Navigate to={location.state?.from || '/admin'} replace />;
  if (status === 'checking') return <div className="adm-center"><p>Memeriksa sesi…</p></div>;

  const submit = async (e) => {
    e.preventDefault();
    const v = {};
    if (!/^\S+@\S+\.\S+$/.test(email.trim())) v.email = 'Masukkan email yang valid.';
    if (!password) v.password = 'Kata sandi wajib diisi.';
    setErrors(v);
    if (Object.keys(v).length) return;
    setBusy(true); setFormError('');
    try {
      await login(email.trim(), password);
      navigate(location.state?.from || '/admin', { replace: true });
    } catch (err) {
      setFormError(err.message);
    } finally { setBusy(false); }
  };

  return (
    <div className="adm-center">
      <form className="adm-card adm-login" onSubmit={submit} noValidate>
        <h1>Masuk CMS</h1>
        <p className="adm-muted">Khusus pengelola undangan.</p>
        <Field label="Email" error={errors.email}>
          <input type="email" autoComplete="username" value={email} onChange={(e) => setEmail(e.target.value)} />
        </Field>
        <Field label="Kata sandi" error={errors.password}>
          <input type="password" autoComplete="current-password" value={password} onChange={(e) => setPassword(e.target.value)} />
        </Field>
        <Notice kind="error">{formError}</Notice>
        <button type="submit" className="adm-btn primary" disabled={busy}>{busy ? 'Masuk…' : 'Masuk'}</button>
      </form>
    </div>
  );
}
