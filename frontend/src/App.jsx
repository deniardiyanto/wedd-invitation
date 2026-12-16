import { lazy, Suspense } from 'react';
import { Link, Route, Routes } from 'react-router-dom';
import InvitationPage from './pages/InvitationPage.jsx';
import { AuthProvider } from './lib/auth.jsx';

// Halaman non-publik dimuat terpisah (code splitting) agar bundle tamu tetap ringan.
const Landing = lazy(() => import('./pages/Landing.jsx'));
const LoginPage = lazy(() => import('./pages/auth/LoginPage.jsx'));
const RegisterPage = lazy(() => import('./pages/auth/RegisterPage.jsx'));
const CustomerApp = lazy(() => import('./pages/app/CustomerApp.jsx'));
const TemplatePreviewPage = lazy(() => import('./pages/preview/TemplatePreviewPage.jsx'));
const PlatformApp = lazy(() => import('./pages/platform/PlatformApp.jsx'));

function NotFound() {
  return (
    <main className="state-screen">
      <h1 className="script">Halaman tidak ditemukan</h1>
      <p>Tautan yang Anda buka tidak tersedia.</p>
      <Link className="btn" to="/">Ke beranda</Link>
    </main>
  );
}

export default function App() {
  return (
    <AuthProvider>
      <Suspense fallback={<div className="state-screen"><p>Memuat…</p></div>}>
        <Routes>
          <Route path="/" element={<Landing />} />
          <Route path="/i/:slug" element={<InvitationPage />} />
          <Route path="/preview/template/:key" element={<TemplatePreviewPage />} />
          <Route path="/login" element={<LoginPage />} />
          <Route path="/register" element={<RegisterPage />} />
          <Route path="/app/*" element={<CustomerApp />} />
          <Route path="/platform/*" element={<PlatformApp />} />
          <Route path="*" element={<NotFound />} />
        </Routes>
      </Suspense>
    </AuthProvider>
  );
}
