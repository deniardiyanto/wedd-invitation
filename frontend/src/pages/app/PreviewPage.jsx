import { Link } from 'react-router-dom';
import { admin } from '../../lib/api.js';
import { useAsync } from '../../hooks/hooks.js';
import { ErrorBox, Loading } from '../../components/admin/ui.jsx';
import { useInvitation } from '../../lib/invitationCtx.js';
import InvitationView from '../../components/invitation/InvitationView.jsx';

/** Pratinjau DRAFT (isi + desain saat ini), persis seperti yang akan dilihat tamu setelah diterbitkan. */
export default function PreviewPage() {
  const { id, base, invitation } = useInvitation();
  const { data, error, loading, reload } = useAsync((s) => admin.get(`${base}/preview`, s), [base]);

  return (
    <>
      <div className="tpl-bar" role="region" aria-label="Pratinjau draft">
        <Link to={`/app/invitations/${id}/design`}>&larr; Kembali</Link>
        <strong>Pratinjau draft: {invitation.title}</strong>
        <span>{invitation.status === 'Published' && invitation.hasUnpublishedChanges ? 'Ada perubahan yang belum diterbitkan' : 'Formulir RSVP tidak mengirim data'}</span>
      </div>
      {loading && <Loading text="Memuat pratinjau…" />}
      {error && <div style={{ padding: 16 }}><ErrorBox error={error} onRetry={reload} /></div>}
      {data && <InvitationView data={data} preview />}
    </>
  );
}
