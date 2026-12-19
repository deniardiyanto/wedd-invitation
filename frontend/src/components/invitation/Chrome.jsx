import { useActiveSection } from '../../hooks/hooks.js';
import { useDesign } from '../../lib/designCtx.js';

export function Ornament() {
  const { ornament } = useDesign();
  if (ornament === 'none') return null;
  if (ornament === 'line') {
    return (
      <svg className="ornament" viewBox="0 0 220 24" role="presentation" aria-hidden="true">
        <path d="M4 12h96M120 12h96" stroke="currentColor" strokeWidth="1" strokeLinecap="round" opacity=".6" />
        <path d="M110 6l6 6-6 6-6-6z" fill="currentColor" opacity=".85" />
      </svg>
    );
  }
  if (ornament === 'gunungan') {
    // Garis gunungan (kayon) gambar sendiri: lengkung runcing bertingkat dengan hiasan sisi.
    return (
      <svg className="ornament orn-gunungan" viewBox="0 0 220 44" role="presentation" aria-hidden="true" fill="none" stroke="currentColor" strokeWidth="1.2" strokeLinecap="round" strokeLinejoin="round">
        <path d="M4 38h70M146 38h70" opacity=".6" />
        <path d="M110 3c9 9 19 17 19 35h-38c0-18 10-26 19-35z" />
        <path d="M110 13c5 6 9 12 9 25h-18c0-13 4-19 9-25z" opacity=".8" />
        <path d="M110 24v14M104 30c2 0 4 1 6 4 2-3 4-4 6-4" opacity=".8" />
        <path d="M82 38c0-6 4-10 9-10M138 38c0-6-4-10-9-10" opacity=".7" />
        <circle cx="76" cy="38" r="1.6" fill="currentColor" stroke="none" /><circle cx="144" cy="38" r="1.6" fill="currentColor" stroke="none" />
      </svg>
    );
  }
  if (ornament === 'burst') {
    // Tiga bintang/asterisk tebal ala stiker poster.
    const star = (cx) => (
      <g key={cx} transform={`translate(${cx} 12)`}>
        <path d="M0-9V9M-9 0H9M-6.4-6.4L6.4 6.4M-6.4 6.4L6.4-6.4" />
      </g>
    );
    return (
      <svg className="ornament orn-burst" viewBox="0 0 220 24" role="presentation" aria-hidden="true" fill="none" stroke="currentColor" strokeWidth="3.2" strokeLinecap="square">
        {[70, 110, 150].map(star)}
      </svg>
    );
  }
  if (ornament === 'dots') {
    return (
      <svg className="ornament" viewBox="0 0 220 24" role="presentation" aria-hidden="true">
        <g fill="currentColor"><circle cx="90" cy="12" r="2.5" opacity=".6" /><circle cx="110" cy="12" r="4" /><circle cx="130" cy="12" r="2.5" opacity=".6" /></g>
      </svg>
    );
  }
  return (
    <svg className="ornament" viewBox="0 0 220 24" role="presentation" aria-hidden="true">
      <path d="M4 12h84M132 12h84" stroke="currentColor" strokeWidth="1" strokeLinecap="round" opacity=".5" />
      <path d="M110 4c-6 5-14 6-14 11 0 3 3 5 6 5 4 0 6-3 8-6 2 3 4 6 8 6 3 0 6-2 6-5 0-5-8-6-14-11z"
        fill="currentColor" opacity=".85" />
    </svg>
  );
}

export function SectionTitle({ eyebrow, children }) {
  return (
    <header className="sec-title" data-reveal>
      {eyebrow && <p className="eyebrow">{eyebrow}</p>}
      <h2 className="script">{children}</h2>
      <Ornament />
    </header>
  );
}

export function MusicButton({ music }) {
  if (!music.available) return null;
  return (
    <button
      type="button"
      className={`music-btn${music.playing ? ' on' : ''}`}
      onClick={music.toggle}
      aria-pressed={music.playing}
      aria-label={music.playing ? 'Jeda musik latar' : 'Putar musik latar'}
    >
      <svg viewBox="0 0 24 24" width="20" height="20" aria-hidden="true" fill="none" stroke="currentColor" strokeWidth="1.8" strokeLinecap="round" strokeLinejoin="round">
        {music.playing ? (
          <>
            <path d="M9 18V6l10-2v12" /><circle cx="6.5" cy="18" r="2.5" /><circle cx="16.5" cy="16" r="2.5" />
          </>
        ) : (
          <>
            <path d="M9 18V6l10-2v12" /><circle cx="6.5" cy="18" r="2.5" /><circle cx="16.5" cy="16" r="2.5" />
            <path d="M3 3l18 18" />
          </>
        )}
      </svg>
    </button>
  );
}

const ICONS = {
  home: 'M3 11l9-8 9 8M5 10v10h5v-6h4v6h5V10',
  couple: 'M12 21s-7-4.4-7-10a4 4 0 017-2.6A4 4 0 0119 11c0 5.6-7 10-7 10z',
  event: 'M5 5h14v15H5zM5 10h14M9 3v4M15 3v4',
  gallery: 'M4 5h16v14H4zM4 16l5-5 4 4 3-3 4 4',
  rsvp: 'M4 5h16v11H9l-5 4z',
};

export function BottomNav({ items, visible }) {
  const active = useActiveSection(items.map((i) => i.id), visible);
  if (!visible) return null;
  return (
    <nav className="bottom-nav" aria-label="Navigasi bagian undangan">
      {items.map((i) => (
        <a key={i.id} href={`#${i.id}`} className={active === i.id ? 'active' : ''}
          aria-current={active === i.id ? 'true' : undefined}
          onClick={(e) => {
            e.preventDefault();
            document.getElementById(i.id)?.scrollIntoView({ behavior: 'smooth', block: 'start' });
          }}>
          <svg viewBox="0 0 24 24" width="20" height="20" fill="none" stroke="currentColor" strokeWidth="1.6" strokeLinecap="round" strokeLinejoin="round" aria-hidden="true">
            <path d={ICONS[i.icon]} />
          </svg>
          <span>{i.label}</span>
        </a>
      ))}
    </nav>
  );
}
