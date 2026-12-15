import { NavLink, Outlet } from 'react-router-dom';
import { useAuth } from '../../lib/auth.jsx';

/** Kerangka halaman login: sidebar + konten. Dipakai area customer (/app) dan platform (/platform). */
export default function AdminShell({ brand, links, extra }) {
  const { email, tenantName, logout } = useAuth();
  return (
    <div className="adm-shell">
      <aside className="adm-side">
        <div>
          <div className="adm-brand">{brand}</div>
          {tenantName && <small className="adm-tenant">{tenantName}</small>}
        </div>
        <nav aria-label="Menu">
          {links.map(([to, label, end]) => (
            <NavLink key={to} to={to} end={end} className={({ isActive }) => (isActive ? 'active' : '')}>{label}</NavLink>
          ))}
        </nav>
        <div className="adm-user">
          <small>{email}</small>
          {extra}
          <button type="button" className="adm-btn sm" onClick={logout}>Keluar</button>
        </div>
      </aside>
      <main className="adm-main"><Outlet /></main>
    </div>
  );
}
