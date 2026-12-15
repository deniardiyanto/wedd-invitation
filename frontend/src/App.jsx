import { lazy, Suspense } from 'react';
import { Link, Route, Routes } from 'react-router-dom';
import InvitationPage from './pages/InvitationPage.jsx';

// Admin dimuat terpisah (code splitting) agar bundle tamu tetap ringan.
const AdminApp = lazy(() => import('./pages/admin/AdminApp.jsx'));

function NotFound() {
  return (
    <main className="state-screen">
      <h1 className="script">Halaman tidak ditemukan</h1>
      <p>Tautan yang Anda buka tidak tersedia.</p>
      <Link className="btn" to="/">Ke undangan</Link>
    </main>
  );
}

export default function App() {
  return (
    <Suspense fallback={<div className="state-screen"><p>Memuat…</p></div>}>
      <Routes>
        <Route path="/" element={<InvitationPage />} />
        <Route path="/admin/*" element={<AdminApp />} />
        <Route path="*" element={<NotFound />} />
      </Routes>
    </Suspense>
  );
}
