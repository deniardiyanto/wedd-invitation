import { NavLink, Navigate, Outlet, Route, Routes } from 'react-router-dom';
import { AuthProvider, RequireAuth, useAuth } from '../../lib/auth.jsx';
import '../../styles/admin.css';
import LoginPage from './LoginPage.jsx';
import Dashboard from './Dashboard.jsx';
import SettingsPage from './SettingsPage.jsx';
import { EventsPage, GiftsPage, StoryPage } from './ContentPages.jsx';
import GalleryPage from './GalleryPage.jsx';
import GuestsPage from './GuestsPage.jsx';
import { RsvpPage, WishesPage } from './ResponsesPages.jsx';
import AccountPage from './AccountPage.jsx';

const LINKS = [
  ['/admin', 'Ringkasan', true],
  ['/admin/settings', 'Mempelai & Teks'],
  ['/admin/events', 'Acara'],
  ['/admin/story', 'Cerita'],
  ['/admin/gallery', 'Galeri'],
  ['/admin/gifts', 'Hadiah'],
  ['/admin/guests', 'Tamu & Tautan'],
  ['/admin/rsvp', 'RSVP'],
  ['/admin/wishes', 'Ucapan'],
  ['/admin/account', 'Akun'],
];

function Layout() {
  const { email, logout } = useAuth();
  return (
    <div className="adm-shell">
      <aside className="adm-side">
        <div className="adm-brand">CMS Undangan</div>
        <nav aria-label="Menu admin">
          {LINKS.map(([to, label, end]) => (
            <NavLink key={to} to={to} end={end} className={({ isActive }) => (isActive ? 'active' : '')}>{label}</NavLink>
          ))}
        </nav>
        <div className="adm-user">
          <small>{email}</small>
          <a href="/" target="_blank" rel="noopener noreferrer">Lihat undangan</a>
          <button type="button" className="adm-btn sm" onClick={logout}>Keluar</button>
        </div>
      </aside>
      <main className="adm-main"><Outlet /></main>
    </div>
  );
}

export default function AdminApp() {
  return (
    <AuthProvider>
      <div className="adm">
        <Routes>
          <Route path="login" element={<LoginPage />} />
          <Route element={<RequireAuth><Layout /></RequireAuth>}>
            <Route index element={<Dashboard />} />
            <Route path="settings" element={<SettingsPage />} />
            <Route path="events" element={<EventsPage />} />
            <Route path="story" element={<StoryPage />} />
            <Route path="gallery" element={<GalleryPage />} />
            <Route path="gifts" element={<GiftsPage />} />
            <Route path="guests" element={<GuestsPage />} />
            <Route path="rsvp" element={<RsvpPage />} />
            <Route path="wishes" element={<WishesPage />} />
            <Route path="account" element={<AccountPage />} />
          </Route>
          <Route path="*" element={<Navigate to="/admin" replace />} />
        </Routes>
      </div>
    </AuthProvider>
  );
}
