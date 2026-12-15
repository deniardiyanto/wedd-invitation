import { Link } from 'react-router-dom';
import '../styles/admin.css';

const DEMO = import.meta.env.VITE_DEMO_SLUG || (import.meta.env.VITE_USE_SAMPLE === 'true' ? 'contoh' : '');

export default function Landing() {
  return (
    <div className="adm landing">
      <main>
        <p className="eyebrow">Undangan pernikahan digital</p>
        <h1 className="script">Kabarkan hari bahagia dengan indah</h1>
        <p className="lead">
          Buat undangan online lengkap: cerita pasangan, jadwal acara, galeri, RSVP, dan ucapan.
          Kelola tamu dan bagikan tautan personal lewat WhatsApp.
        </p>
        <div className="landing-actions">
          <Link className="adm-btn primary" to="/register">Daftar gratis</Link>
          <Link className="adm-btn" to="/login">Masuk</Link>
          {DEMO && <Link className="adm-btn ghost" to={`/i/${DEMO}`}>Lihat contoh undangan</Link>}
        </div>
      </main>
    </div>
  );
}
