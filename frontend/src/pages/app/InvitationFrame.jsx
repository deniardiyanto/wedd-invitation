import { Link, NavLink, Outlet } from 'react-router-dom';
import { StatusBadge } from '../../components/admin/ui.jsx';
import { useInvitation } from '../../lib/invitationCtx.js';

const TABS = [
  ['', 'Ringkasan', true],
  ['design', 'Tampilan'],
  ['settings', 'Mempelai & Teks'],
  ['events', 'Acara'],
  ['story', 'Cerita'],
  ['gallery', 'Galeri'],
  ['gifts', 'Hadiah'],
  ['guests', 'Tamu & Tautan'],
  ['rsvp', 'RSVP'],
  ['wishes', 'Ucapan'],
];

/** Judul undangan + tab navigasi, dipakai semua halaman kelola satu undangan. */
export default function InvitationFrame() {
  const { id, invitation } = useInvitation();
  return (
    <>
      <div className="adm-inv-head">
        <Link to="/app" className="adm-muted">&larr; Semua undangan</Link>
        <div className="row">
          <h1>{invitation.title}</h1>
          <StatusBadge status={invitation.status} />
          {invitation.status === 'Published' && (
            <a href={invitation.publicPath} target="_blank" rel="noopener noreferrer">Buka undangan &#8599;</a>
          )}
        </div>
      </div>
      <nav className="adm-subnav" aria-label="Bagian undangan">
        {TABS.map(([to, label, end]) => (
          <NavLink key={label} end={end} to={to ? `/app/invitations/${id}/${to}` : `/app/invitations/${id}`}
            className={({ isActive }) => (isActive ? 'active' : '')}>{label}</NavLink>
        ))}
      </nav>
      <Outlet />
    </>
  );
}
