import { createContext, useCallback, useContext, useEffect, useMemo, useState } from 'react';
import { Navigate, useLocation } from 'react-router-dom';
import { authApi, tokenStore } from './api.js';

const AuthContext = createContext(null);
export const useAuth = () => useContext(AuthContext);

/** Halaman beranda sesuai peran. */
export const homeFor = (role) => (role === 'SuperAdmin' ? '/platform' : role === 'CustomerAdmin' ? '/app' : '/login');

const ANON = { status: 'anonymous', email: null, role: null, tenantName: null };

export function AuthProvider({ children }) {
  const [state, setState] = useState(tokenStore.get() ? { ...ANON, status: 'checking' } : ANON);

  // Validasi token yang tersimpan ke server (token bisa kedaluwarsa, dicabut, atau tenant ditangguhkan).
  useEffect(() => {
    if (!tokenStore.get()) return;
    authApi.me()
      .then((me) => setState({ status: 'authenticated', email: me.email, role: me.role, tenantName: me.tenantName }))
      .catch(() => { tokenStore.clear(); setState(ANON); });
  }, []);

  // Dipicu api.js saat server membalas 401.
  useEffect(() => {
    const onExpired = () => setState(ANON);
    window.addEventListener('auth:expired', onExpired);
    return () => window.removeEventListener('auth:expired', onExpired);
  }, []);

  const accept = useCallback((r) => {
    tokenStore.set(r.token);
    setState({ status: 'authenticated', email: r.email, role: r.role, tenantName: r.tenantName });
    return r;
  }, []);

  const login = useCallback(async (email, password) => accept(await authApi.login(email, password)), [accept]);
  const register = useCallback(
    async (tenantName, email, password) => accept(await authApi.register(tenantName, email, password)),
    [accept],
  );
  const logout = useCallback(() => { tokenStore.clear(); setState(ANON); }, []);

  const value = useMemo(() => ({ ...state, login, register, logout }), [state, login, register, logout]);
  return <AuthContext.Provider value={value}>{children}</AuthContext.Provider>;
}

/** Hanya untuk pengguna login dengan peran `role`. Peran lain diarahkan ke beranda miliknya. */
export function RequireAuth({ role, children }) {
  const auth = useAuth();
  const location = useLocation();
  if (auth.status === 'checking') return <div className="adm-center"><p>Memeriksa sesi…</p></div>;
  if (auth.status !== 'authenticated') return <Navigate to="/login" replace state={{ from: location.pathname }} />;
  if (role && auth.role !== role) return <Navigate to={homeFor(auth.role)} replace />;
  return children;
}
