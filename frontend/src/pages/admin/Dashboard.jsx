import { Link } from 'react-router-dom';
import { admin } from '../../lib/api.js';
import { useAsync } from '../../hooks/hooks.js';
import { ErrorBox, Loading, PageHeader } from '../../components/admin/ui.jsx';

export default function Dashboard() {
  const { data, error, loading, reload } = useAsync((s) => admin.get('/api/admin/dashboard', s), []);
  const cards = data && [
    ['Tamu terdaftar', data.guests, '/admin/guests'],
    ['Sudah merespons (tautan personal)', data.guestsResponded, '/admin/rsvp'],
    ['Hadir', data.rsvpYes, '/admin/rsvp'],
    ['Tidak hadir', data.rsvpNo, '/admin/rsvp'],
    ['Total orang hadir', data.attendees, '/admin/rsvp'],
    ['Ucapan tampil', data.wishesApproved, '/admin/wishes'],
    ['Ucapan menunggu', data.wishesPending, '/admin/wishes'],
    ['Foto galeri', data.photos, '/admin/gallery'],
  ];
  return (
    <>
      <PageHeader title="Ringkasan" />
      {loading && <Loading />}
      {error && <ErrorBox error={error} onRetry={reload} />}
      {cards && (
        <div className="adm-stats">
          {cards.map(([label, value, to]) => (
            <Link key={label} to={to} className="adm-stat"><strong>{value}</strong><span>{label}</span></Link>
          ))}
        </div>
      )}
      <section className="adm-card">
        <h2>Langkah cepat</h2>
        <ol className="adm-steps">
          <li>Lengkapi <Link to="/admin/settings">data mempelai &amp; teks</Link>, lalu unggah foto dan musik.</li>
          <li>Atur <Link to="/admin/events">acara</Link> (tanggal, jam, lokasi, tautan peta).</li>
          <li>Tambahkan <Link to="/admin/guests">tamu</Link> dan bagikan tautan personal lewat WhatsApp.</li>
          <li>Pantau <Link to="/admin/rsvp">RSVP</Link> dan moderasi <Link to="/admin/wishes">ucapan</Link>.</li>
        </ol>
      </section>
    </>
  );
}
