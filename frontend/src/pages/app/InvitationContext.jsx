import { useMemo } from 'react';
import { Outlet, useParams } from 'react-router-dom';
import { admin } from '../../lib/api.js';
import { useAsync } from '../../hooks/hooks.js';
import { ErrorBox, Loading } from '../../components/admin/ui.jsx';
import { InvitationCtx, useInvBase, useInvitation } from '../../lib/invitationCtx.js';

export { useInvBase, useInvitation };

export function InvitationShellProvider() {
  const { invitationId } = useParams();
  const base = `/api/app/invitations/${invitationId}`;
  const { data, error, loading, reload } = useAsync((s) => admin.get(base, s), [invitationId]);

  const value = useMemo(() => ({ id: invitationId, base, invitation: data, reload }), [invitationId, base, data, reload]);

  if (loading && !data) return <Loading text="Memuat undangan…" />;
  if (error) return <ErrorBox error={error.status === 404 ? { message: 'Undangan tidak ditemukan.' } : error} onRetry={reload} />;
  if (!data) return null;
  return <InvitationCtx.Provider value={value}><Outlet /></InvitationCtx.Provider>;
}
