import { Outlet, Route, Routes } from 'react-router-dom';
import { RequireAuth } from '../../lib/auth.jsx';
import '../../styles/admin.css';
import AdminShell from '../../components/admin/Shell.jsx';
import AccountPage from './AccountPage.jsx';
import InvitationsPage from './InvitationsPage.jsx';
import InvitationFrame from './InvitationFrame.jsx';
import InvitationOverview from './InvitationOverview.jsx';
import { InvitationShellProvider } from './InvitationContext.jsx';
import SettingsPage from './SettingsPage.jsx';
import { EventsPage, GiftsPage, StoryPage } from './ContentPages.jsx';
import GalleryPage from './GalleryPage.jsx';
import DesignPage from './DesignPage.jsx';
import PreviewPage from './PreviewPage.jsx';
import GuestsPage from './GuestsPage.jsx';
import { RsvpPage, WishesPage } from './ResponsesPages.jsx';
import BillingPage from './BillingPage.jsx';
import PayMockPage from './PayMockPage.jsx';

const LINKS = [
  ['/app', 'Undangan saya', true],
  ['/app/billing', 'Paket & Tagihan'],
  ['/app/account', 'Akun'],
];

function Layout() {
  return <AdminShell brand="Undangan Digital" links={LINKS} />;
}

export default function CustomerApp() {
  return (
    <div className="adm">
      <Routes>
        <Route element={<RequireAuth role="CustomerAdmin"><Outlet /></RequireAuth>}>
          <Route element={<Layout />}>
            <Route index element={<InvitationsPage />} />
            <Route path="billing" element={<BillingPage />} />
            <Route path="bayar/:orderId" element={<PayMockPage />} />
            <Route path="account" element={<AccountPage />} />
            <Route path="invitations/:invitationId" element={<InvitationShellProvider />}>
              <Route element={<InvitationFrame />}>
                <Route index element={<InvitationOverview />} />
                <Route path="design" element={<DesignPage />} />
                <Route path="settings" element={<SettingsPage />} />
                <Route path="events" element={<EventsPage />} />
                <Route path="story" element={<StoryPage />} />
                <Route path="gallery" element={<GalleryPage />} />
                <Route path="gifts" element={<GiftsPage />} />
                <Route path="guests" element={<GuestsPage />} />
                <Route path="rsvp" element={<RsvpPage />} />
                <Route path="wishes" element={<WishesPage />} />
              </Route>
            </Route>
          </Route>
          {/* Pratinjau tampil layar penuh, tanpa sidebar CMS. */}
          <Route path="invitations/:invitationId" element={<InvitationShellProvider />}>
            <Route path="preview" element={<PreviewPage />} />
          </Route>
        </Route>
      </Routes>
    </div>
  );
}
