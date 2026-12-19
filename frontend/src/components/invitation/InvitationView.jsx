import { useEffect, useMemo, useState } from 'react';
import { assetUrl } from '../../lib/api.js';
import { DesignCtx } from '../../lib/designCtx.js';
import { coverOf, DEFAULT_DESIGN, motionOf, surfaceOf, themeStyle } from '../../lib/theme.js';
import { useMusic, useReveal } from '../../hooks/hooks.js';
import Cover from './Cover.jsx';
import RsvpSection from './RsvpSection.jsx';
import { BottomNav, MusicButton } from './Chrome.jsx';
import { Closing, Couple, Events, Gallery, Gift, Hero, Quote, Story } from './Sections.jsx';

const NAV_BY_SECTION = {
  hero: { id: 'home', label: 'Beranda', icon: 'home' },
  couple: { id: 'couple', label: 'Mempelai', icon: 'couple' },
  events: { id: 'events', label: 'Acara', icon: 'event' },
  gallery: { id: 'gallery', label: 'Galeri', icon: 'gallery' },
  rsvp: { id: 'rsvp', label: 'RSVP', icon: 'rsvp' },
};

/**
 * Menyusun halaman undangan dari data + desain (template: urutan & varian bagian; tema: token CSS).
 * Dipakai oleh halaman publik, pratinjau draft, dan pratinjau katalog. Tidak ada kode dari data: hanya
 * komponen bawaan yang dipilih berdasarkan `type` dan `variant` dari daftar putih.
 */
export default function InvitationView({ data, slug, token = '', toName = '', preview = false }) {
  const design = data.design || DEFAULT_DESIGN;
  const [opened, setOpened] = useState(preview);
  const music = useMusic(preview ? '' : assetUrl(data.settings?.musicUrl));
  useReveal(opened, data);

  const style = useMemo(() => themeStyle(design.theme?.tokens), [design]);
  const ctx = useMemo(() => ({ ornament: design.theme?.tokens?.ornament || 'floral' }), [design]);

  useEffect(() => {
    if (!preview && data.settings) document.title = `The Wedding of ${data.settings.brideName} & ${data.settings.groomName}`;
  }, [data, preview]);

  const { settings, events, story, photos, gifts, guest } = data;
  const guestName = guest?.name || toName || 'Tamu Undangan';
  const firstDate = events[0]?.eventDate;
  const photo = assetUrl(settings.coverPhotoUrl);

  const nav = design.sections.map((s) => NAV_BY_SECTION[s.type]).filter(Boolean);

  const render = (s) => {
    const common = { variant: s.variant, title: s.title || undefined };
    switch (s.type) {
      case 'hero': return <Hero key={s.type} settings={settings} firstDate={firstDate} variant={s.variant} />;
      case 'quote': return <Quote key={s.type} settings={settings} variant={s.variant} />;
      case 'couple': return <Couple key={s.type} settings={settings} {...common} />;
      case 'story': return <Story key={s.type} items={story} {...common} />;
      case 'events': return <Events key={s.type} settings={settings} events={events} options={s.options} {...common} />;
      case 'gallery': return <Gallery key={s.type} photos={photos} {...common} />;
      case 'gift': return <Gift key={s.type} settings={settings} gifts={gifts} title={s.title || undefined} />;
      case 'rsvp':
        return (
          <RsvpSection key={s.type} slug={slug} guest={guest} guestName={guestName} token={token}
            title={s.title || undefined} showWishes={s.options?.showWishes !== false} preview={preview} />
        );
      case 'closing': return <Closing key={s.type} settings={settings} variant={s.variant} />;
      default: return null; // jenis tidak dikenal diabaikan (aman terhadap data katalog baru)
    }
  };

  return (
    <DesignCtx.Provider value={ctx}>
      <div className="stage" style={style} data-template={design.template?.key} data-theme={design.theme?.key}
        data-motion={motionOf(design.theme?.tokens)} data-cover={coverOf(design.theme?.tokens)}
        data-surface={surfaceOf(design.theme?.tokens)}>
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

          {design.sections.map(render)}

          <footer className="foot">
            <p>Dengan cinta, {settings.brideName} &amp; {settings.groomName}</p>
          </footer>
        </main>

        {opened && <MusicButton music={music} />}
        <BottomNav items={nav} visible={opened} />
      </div>
    </DesignCtx.Provider>
  );
}
