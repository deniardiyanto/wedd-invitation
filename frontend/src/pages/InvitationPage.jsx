import { useEffect, useMemo, useState } from 'react';
import { useParams, useSearchParams } from 'react-router-dom';
import { assetUrl, publicApi } from '../lib/api.js';
import { sanitizeGuestName } from '../lib/format.js';
import { useAsync, useMusic, useReveal } from '../hooks/hooks.js';
import Cover from '../components/invitation/Cover.jsx';
import RsvpSection from '../components/invitation/RsvpSection.jsx';
import { BottomNav, MusicButton } from '../components/invitation/Chrome.jsx';
import { Closing, Couple, Events, Gallery, Gift, Hero, Quote, Story } from '../components/invitation/Sections.jsx';

const NAV = [
  { id: 'home', label: 'Beranda', icon: 'home' },
  { id: 'couple', label: 'Mempelai', icon: 'couple' },
  { id: 'events', label: 'Acara', icon: 'event' },
  { id: 'gallery', label: 'Galeri', icon: 'gallery' },
  { id: 'rsvp', label: 'RSVP', icon: 'rsvp' },
];

export default function InvitationPage() {
  const { slug } = useParams();
  const [params] = useSearchParams();
  // /i/:slug adalah alamat undangan. ?g=<token> : tautan personal dari CMS (nama diambil dari server, tak bisa dipalsukan).
  // ?to=Nama+Tamu : nama bebas untuk tautan umum (disanitasi; React meng-escape saat render).
  const token = (params.get('g') || '').trim();
  const toName = useMemo(() => sanitizeGuestName(params.get('to')), [params]);

  const { data, error, loading, reload } = useAsync((signal) => publicApi.invitation(slug, token, signal), [slug, token]);
  const [opened, setOpened] = useState(false);
  const music = useMusic(assetUrl(data?.settings?.musicUrl));
  useReveal(opened, data);

  const guestName = data?.guest?.name || toName || 'Tamu Undangan';

  useEffect(() => {
    if (data?.settings) document.title = `The Wedding of ${data.settings.brideName} & ${data.settings.groomName}`;
  }, [data]);

  if (loading) return <main className="state-screen" aria-busy="true"><p className="script big">Memuat undangan…</p></main>;
  if (error || !data) {
    return (
      <main className="state-screen" role="alert">
        <h1 className="script">Undangan belum dapat dimuat</h1>
        <p>{error?.message || 'Terjadi kesalahan.'}</p>
        <button type="button" className="btn" onClick={reload}>Coba lagi</button>
      </main>
    );
  }

  const { settings, events, story, photos, gifts, guest } = data;
  const firstDate = events[0]?.eventDate;
  const photo = assetUrl(settings.coverPhotoUrl);

  return (
    <div className="stage">
      {/* Latar desktop: layar lebar menampilkan panel pasangan di samping kolom undangan. */}
      <aside className="desk-side" aria-hidden="true" style={photo ? { '--side-photo': `url("${photo}")` } : undefined}>
        <div>
          <p className="eyebrow light">The Wedding of</p>
          <p className="script side-names">{settings.brideName} &amp; {settings.groomName}</p>
        </div>
      </aside>

      <main className="invitation">
        {!opened && (
          <Cover settings={settings} firstDate={firstDate} guestName={guestName}
            onOpen={() => { setOpened(true); music.start(); }} />
        )}

        <Hero settings={settings} firstDate={firstDate} />
        <Quote settings={settings} />
        <Couple settings={settings} />
        <Story items={story} />
        <Events settings={settings} events={events} />
        <Gallery photos={photos} />
        <Gift settings={settings} gifts={gifts} />
        <RsvpSection slug={slug} guest={guest} guestName={guestName} token={token} />
        <Closing settings={settings} />

        <footer className="foot">
          <p>Dengan cinta, {settings.brideName} &amp; {settings.groomName}</p>
        </footer>
      </main>

      {opened && <MusicButton music={music} />}
      <BottomNav items={NAV} visible={opened} />
    </div>
  );
}
