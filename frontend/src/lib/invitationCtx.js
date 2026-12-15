import { createContext, useContext } from 'react';

export const InvitationCtx = createContext(null);

/** { id, base, invitation, reload } untuk undangan yang sedang dikelola. */
export const useInvitation = () => useContext(InvitationCtx);
/** Awalan URL API milik undangan ini: /api/app/invitations/{id}. Semua halaman kelola memakainya. */
export const useInvBase = () => useContext(InvitationCtx).base;
