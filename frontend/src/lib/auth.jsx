import { createContext, useCallback, useContext, useEffect, useMemo, useState } from 'react';
import { Navigate, useLocation } from 'react-router-dom';
import { authApi, tokenStore } from './api.js';

const AuthContext = createContext(null);
export const useAuth = () => useContext(AuthContext);

export function AuthProvider({ children }) {
  const [state, setState] = useState({ status: tokenStore.get() ? 'checking' : 'anonymous', email: null });

  // Validasi token yang tersimpan ke server (token bisa kedaluwarsa/dicabut).
  useEffect(() => {
    if (!tokenStore.get()) return;
    authApi.me()
      .then((me) => setState({ status: 'authenticated', email: me.email }))
      .catch(() => { tokenStore.clear(); setState({ status: 'anonymous', email: null }); });
  }, []);

  // Dipicu api.js saat server membalas 401.
  useEffect(() => {
    const onExpired = () => setState({ status: 'anonymous', email: null });
    window.addEventListener('auth:expired', onExpired);
    return () => window.removeEventListener('auth:expired', onExpired);
  }, []);

  const login = useCallback(async (email, password) => {
    const r = await authApi.login(email, password);
    tokenStore.set(r.token);
    setState({ status: 'authenticated', email: r.email });
  }, []);

  const logout = useCallback(() => {
    tokenStore.clear();
    setState({ status: 'anonymous', email: null });
  }, []);

  const value = useMemo(() => ({ ...state, login, logout }), [state, login, logout]);
  return <AuthContext.Provider value={value}>{children}</AuthContext.Provider>;
}

export function RequireAuth({ children }) {
  const { status } = useAuth();
  const location = useLocation();
  if (status === 'checking') return <div className="adm-center"><p>Memeriksa sesi…</p></div>;
  if (status !== 'authenticated') return <Navigate to="/admin/login" replace state={{ from: location.pathname }} />;
  return children;
}
