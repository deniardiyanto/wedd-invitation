import { useCallback, useEffect, useState } from 'react';
import { assetUrl } from '../../lib/api.js';
import { useCountdown } from '../../hooks/hooks.js';
import {
  dateParts, formatEventDate, formatTimeRange, googleCalendarUrl, initial, instagramUrl, safeHttpUrl,
} from '../../lib/format.js';
import { Ornament, SectionTitle } from './Chrome.jsx';

// ---------- Hero + kutipan ----------

export function Hero({ settings, firstDate, variant = 'overlay' }) {
  const photo = assetUrl(settings.coverPhotoUrl);
  if (variant === 'poster') {
    const date = firstDate ? dateParts(firstDate) : null;
    const line = `${settings.brideName} ✱ ${settings.groomName} ✱ ${date ? date.short : 'Save the date'} ✱ `;
    const track = line.repeat(6);
    return (
      <section id="home" className="sec hero hero-poster">
        <div className="ticker" aria-hidden="true"><div className="ticker-track"><span>{track}</span><span>{track}</span></div></div>
        <p className="poster-kicker" data-reveal>Pernikahan № {date ? date.year : ''}</p>
        <h1 className="poster-names" data-reveal>
          <span>{settings.brideName}</span><i aria-hidden="true">&amp;</i><span>{settings.groomName}</span>
        </h1>
        <figure className="poster-photo" data-reveal>
          {photo ? <img src={photo} alt={`${settings.brideName} dan ${settings.groomName}`} /> : <span className="poster-empty" aria-hidden="true" />}
          {date && <figcaption className="sticker"><b>{date.day}</b><span>{date.month}</span></figcaption>}
        </figure>
        {firstDate && <p className="poster-date" data-reveal>{formatEventDate(firstDate)}</p>}
        <div className="ticker ticker-b" aria-hidden="true"><div className="ticker-track"><span>{track}</span><span>{track}</span></div></div>
      </section>
    );
  }
  if (variant === 'framed') {
    return (
      <section id="home" className="sec hero hero-framed">
        <div data-reveal><Ornament /></div>
        <p className="eyebrow" data-reveal>The Wedding of</p>
        <div className="frame" data-reveal>
          {photo ? <img src={photo} alt={`${settings.brideName} dan ${settings.groomName}`} /> : <span className="frame-empty" aria-hidden="true" />}
          <p className="mono" aria-hidden="true">{initial(settings.brideName)} <span>&amp;</span> {initial(settings.groomName)}</p>
        </div>
        <h1 className="script hero-names" data-reveal>
          {settings.brideName}<span className="amp"> &amp; </span>{settings.groomName}
        </h1>
        {firstDate && <p className="hero-date" data-reveal>{formatEventDate(firstDate)}</p>}
      </section>
    );
  }
  return (
    <section id="home" className={`sec hero hero-${variant}`}>
      {photo && variant !== 'minimal' && <img className="hero-photo" src={photo} alt={`${settings.brideName} dan ${settings.groomName}`} />}
      <div className="hero-card" data-reveal>
        <p className="eyebrow">The Wedding of</p>
        <h1 className="script hero-names">
          {settings.brideName}<span className="amp"> &amp; </span>{settings.groomName}
        </h1>
        {firstDate && <p className="hero-date">{formatEventDate(firstDate)}</p>}
      </div>
    </section>
  );
}

export function Quote({ settings, variant = 'centered' }) {
  if (!settings.quoteText) return null;
  return (
    <section className={`sec quote quote-${variant}`} data-reveal>
      <Ornament />
      <blockquote>
        <p>&ldquo;{settings.quoteText}&rdquo;</p>
        {settings.quoteSource && <footer>{settings.quoteSource}</footer>}
      </blockquote>
    </section>
  );
}

// ---------- Mempelai ----------

function Person({ name, fullName, parents, instagram, photo, side }) {
  const ig = instagramUrl(instagram);
  const src = assetUrl(photo);
  return (
    <article className={`person ${side}`} data-reveal>
      <div className="portrait">
        {src ? <img src={src} alt={fullName} loading="lazy" /> : <span aria-hidden="true">{initial(name)}</span>}
      </div>
      <h3 className="script">{name}</h3>
      <p className="fullname">{fullName}</p>
      <p className="parents">{parents}</p>
      {ig && <a className="chip" href={ig} target="_blank" rel="noopener noreferrer">@{instagram.replace(/^@/, '')}</a>}
    </article>
  );
}

export function Couple({ settings, variant = 'cards', title }) {
  return (
    <section id="couple" className={`sec couple couple-${variant}`}>
      <SectionTitle eyebrow="We Are Getting Married">{title || 'Mempelai'}</SectionTitle>
      {settings.openingText && <p className="lead" data-reveal>{settings.openingText}</p>}
      <div className="couple-people">
        <Person side="bride" name={settings.brideName} fullName={settings.brideFullName} parents={settings.brideParents}
          instagram={settings.brideInstagram} photo={settings.bridePhotoUrl} />
        <p className="script amp-big" data-reveal>&amp;</p>
        <Person side="groom" name={settings.groomName} fullName={settings.groomFullName} parents={settings.groomParents}
          instagram={settings.groomInstagram} photo={settings.groomPhotoUrl} />
      </div>
    </section>
  );
}

// ---------- Cerita ----------

export function Story({ items, variant = 'timeline', title }) {
  if (!items.length) return null;
  return (
    <section id="story" className={`sec story story-${variant}`}>
      <SectionTitle eyebrow="Perjalanan Kami">{title || 'Cerita Cinta'}</SectionTitle>
      {variant === 'tracklist' ? (
        <ol className="tracklist">
          {items.map((s, i) => (
            <li key={s.id} data-reveal>
              <span className="no">{String(i + 1).padStart(2, '0')}</span>
              <span className="ttl">{s.title}</span>
              <span className="leader" aria-hidden="true" />
              <span className="yr">{s.dateLabel}</span>
              <p>{s.body}</p>
            </li>
          ))}
        </ol>
      ) : (
      <ol className={variant === 'cards' ? 'story-cards' : 'timeline'}>
        {items.map((s) => (
          <li key={s.id} data-reveal>
            <span className="dot" aria-hidden="true" />
            <p className="when">{s.dateLabel}</p>
            <h3>{s.title}</h3>
            <p>{s.body}</p>
          </li>
        ))}
      </ol>
      )}
    </section>
  );
}

// ---------- Hitung mundur + acara ----------

function Countdown({ target }) {
  const c = useCountdown(target);
  if (!c) return null;
  if (c.done) return <p className="countdown-done">Hari bahagia telah tiba.</p>;
  const cells = [['Hari', c.days], ['Jam', c.hours], ['Menit', c.minutes], ['Detik', c.seconds]];
  return (
    <div className="countdown" role="timer" aria-label="Hitung mundur menuju hari pernikahan">
      {cells.map(([label, v]) => (
        <div key={label} className="cd-cell">
          <strong>{String(v).padStart(2, '0')}</strong>
          <span>{label}</span>
        </div>
      ))}
    </div>
  );
}

export function Events({ settings, events, variant = 'cards', title: heading, options = {} }) {
  if (!events.length) return null;
  const title = `${settings.brideName} & ${settings.groomName}`;
  const showMap = options.showMap !== false;
  const showCountdown = options.showCountdown !== false;
  return (
    <section id="events" className={`sec events events-${variant}`}>
      <SectionTitle eyebrow="Save The Date">{heading || 'Acara'}</SectionTitle>
      {showCountdown && <div data-reveal><Countdown target={events[0].startsAtUtc} /></div>}
      {settings.inviteText && <p className="lead" data-reveal>{settings.inviteText}</p>}
      <div className="event-list">
        {events.map((e) => {
          const map = safeHttpUrl(e.mapUrl);
          const actions = (
            <div className="actions">
              {showMap && map && <a className="btn btn-sm" href={map} target="_blank" rel="noopener noreferrer">Lihat Peta</a>}
              <a className="btn btn-sm btn-ghost" href={googleCalendarUrl(e, title)} target="_blank" rel="noopener noreferrer">
                Tambah ke Kalender
              </a>
            </div>
          );
          if (variant === 'ticket') {
            const p = dateParts(e.eventDate);
            return (
              <article key={e.id} className="event-card ticket" data-reveal>
                <div className="stub" aria-hidden="true"><b>{p.day}</b><span>{p.month.slice(0, 3)}</span><i>{p.year}</i></div>
                <div className="ticket-body">
                  <p className="admit">Admit {String(e.sortOrder || 1).padStart(2, '0')}</p>
                  <h3 className="script">{e.title}</h3>
                  <p className="event-date">{formatEventDate(e.eventDate)}</p>
                  <p className="event-time">{formatTimeRange(e.startTime, e.endTime, settings.timeZoneLabel)}</p>
                  <p className="venue">{e.venueName}</p>
                  <p className="address">{e.address}</p>
                  {actions}
                </div>
              </article>
            );
          }
          return (
            <article key={e.id} className="event-card" data-reveal>
              <h3 className="script">{e.title}</h3>
              <p className="event-date">{formatEventDate(e.eventDate)}</p>
              <p className="event-time">{formatTimeRange(e.startTime, e.endTime, settings.timeZoneLabel)}</p>
              <p className="venue">{e.venueName}</p>
              <p className="address">{e.address}</p>
              {actions}
            </article>
          );
        })}
      </div>
    </section>
  );
}

// ---------- Galeri ----------

function Lightbox({ photos, index, onClose, onChange }) {
  const photo = photos[index];
  const prev = useCallback(() => onChange((index - 1 + photos.length) % photos.length), [index, photos.length, onChange]);
  const next = useCallback(() => onChange((index + 1) % photos.length), [index, photos.length, onChange]);

  useEffect(() => {
    const onKey = (e) => {
      if (e.key === 'Escape') onClose();
      if (e.key === 'ArrowLeft') prev();
      if (e.key === 'ArrowRight') next();
    };
    document.addEventListener('keydown', onKey);
    const prevOverflow = document.body.style.overflow;
    document.body.style.overflow = 'hidden';
    return () => { document.removeEventListener('keydown', onKey); document.body.style.overflow = prevOverflow; };
  }, [onClose, prev, next]);

  const [startX, setStartX] = useState(null);
  return (
    <div className="lightbox" role="dialog" aria-modal="true" aria-label="Pratinjau foto" onClick={onClose}
      onTouchStart={(e) => setStartX(e.touches[0].clientX)}
      onTouchEnd={(e) => {
        if (startX == null) return;
        const dx = e.changedTouches[0].clientX - startX;
        if (Math.abs(dx) > 50) (dx > 0 ? prev : next)();
        setStartX(null);
      }}>
      <button type="button" className="lb-close" onClick={onClose} aria-label="Tutup">&times;</button>
      {photos.length > 1 && (
        <>
          <button type="button" className="lb-nav left" onClick={(e) => { e.stopPropagation(); prev(); }} aria-label="Foto sebelumnya">&#8249;</button>
          <button type="button" className="lb-nav right" onClick={(e) => { e.stopPropagation(); next(); }} aria-label="Foto berikutnya">&#8250;</button>
        </>
      )}
      <figure onClick={(e) => e.stopPropagation()}>
        <img src={assetUrl(photo.url)} alt={photo.caption || `Foto ${index + 1}`} />
        {photo.caption && <figcaption>{photo.caption}</figcaption>}
      </figure>
    </div>
  );
}

export function Gallery({ photos, variant = 'masonry', title }) {
  const [open, setOpen] = useState(null);
  if (!photos.length) return null;
  return (
    <section id="gallery" className="sec gallery">
      <SectionTitle eyebrow="Momen Kami">{title || 'Galeri'}</SectionTitle>
      <div className={`masonry gal-${variant}`}>
        {photos.map((p, i) => (
          <button key={p.id} type="button" className="tile" data-reveal onClick={() => setOpen(i)}
            aria-label={p.caption ? `Buka foto: ${p.caption}` : `Buka foto ${i + 1}`}>
            <img src={assetUrl(p.url)} alt={p.caption || `Foto ${i + 1}`} loading="lazy" />
          </button>
        ))}
      </div>
      {open !== null && <Lightbox photos={photos} index={open} onClose={() => setOpen(null)} onChange={setOpen} />}
    </section>
  );
}

// ---------- Hadiah ----------

function CopyButton({ text }) {
  const [state, setState] = useState('idle');
  const copy = async () => {
    try {
      await navigator.clipboard.writeText(text);
      setState('done');
    } catch {
      // Fallback untuk browser tanpa Clipboard API / konteks tidak aman.
      const ta = Object.assign(document.createElement('textarea'), { value: text });
      document.body.appendChild(ta);
      ta.select();
      try { document.execCommand('copy'); setState('done'); } catch { setState('error'); }
      ta.remove();
    }
    setTimeout(() => setState('idle'), 2000);
  };
  return (
    <button type="button" className="btn btn-sm btn-ghost" onClick={copy} aria-live="polite">
      {state === 'done' ? 'Tersalin' : state === 'error' ? 'Gagal menyalin' : 'Salin nomor'}
    </button>
  );
}

export function Gift({ settings, gifts, title }) {
  const [shown, setShown] = useState(false);
  if (!gifts.length) return null;
  return (
    <section id="gift" className="sec gift">
      <SectionTitle eyebrow="Tanda Kasih">{title || 'Hadiah Pernikahan'}</SectionTitle>
      {settings.giftText && <p className="lead" data-reveal>{settings.giftText}</p>}
      <div data-reveal className="center">
        <button type="button" className="btn" aria-expanded={shown} onClick={() => setShown((v) => !v)}>
          {shown ? 'Sembunyikan Rekening' : 'Tampilkan Rekening'}
        </button>
      </div>
      {shown && (
        <div className="gift-list">
          {gifts.map((g) => (
            <article key={g.id} className="gift-card">
              <p className="bank">{g.bank}</p>
              <p className="acct">{g.accountNumber}</p>
              <p className="holder">a.n. {g.accountHolder}</p>
              <CopyButton text={g.accountNumber} />
            </article>
          ))}
        </div>
      )}
    </section>
  );
}

// ---------- Penutup ----------

export function Closing({ settings, variant = 'photo' }) {
  const photo = variant === 'plain' || variant === 'poster' ? '' : assetUrl(settings.closingPhotoUrl);
  return (
    <section className={`sec closing closing-${variant}`}>
      {photo && <img className="closing-photo" src={photo} alt="" loading="lazy" data-reveal />}
      <div data-reveal>
        {settings.prayerText && (
          <blockquote className="prayer">
            <p>{settings.prayerText}</p>
            {settings.prayerSource && <footer>{settings.prayerSource}</footer>}
          </blockquote>
        )}
        {settings.closingText && <p className="lead">{settings.closingText}</p>}
        <p className="eyebrow">Kami yang berbahagia,</p>
        {variant === 'poster'
          ? <p className="poster-names closing-poster-names"><span>{settings.brideName}</span><i aria-hidden="true">&amp;</i><span>{settings.groomName}</span></p>
          : <p className="script closing-names">{settings.brideName} &amp; {settings.groomName}</p>}
      </div>
    </section>
  );
}

export { dateParts };
