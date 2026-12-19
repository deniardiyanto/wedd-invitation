import { useEffect, useState } from 'react';
import { assetUrl } from '../../lib/api.js';
import { dateParts } from '../../lib/format.js';
import { Ornament } from './Chrome.jsx';

/** Halaman pembuka layar penuh. Tombol "Buka Undangan" adalah gestur pengguna yang memulai musik. */
export default function Cover({ settings, firstDate, guestName, onOpen }) {
  const [leaving, setLeaving] = useState(false);
  const [gone, setGone] = useState(false);

  // Kunci scroll selama cover tampil.
  useEffect(() => {
    document.body.style.overflow = gone ? '' : 'hidden';
    return () => { document.body.style.overflow = ''; };
  }, [gone]);

  const open = () => {
    onOpen();
    setLeaving(true);
    window.scrollTo(0, 0);
    setTimeout(() => setGone(true), 900);
  };

  if (gone) return null;
  const photo = assetUrl(settings.coverPhotoUrl);

  return (
    <section className={`cover${leaving ? ' leaving' : ''}`} aria-label="Pembuka undangan">
      {photo && <img className="cover-bg" src={photo} alt="" />}
      <div className="cover-shade" />
      <div className="cover-inner">
        <div className="cover-orn"><Ornament /></div>
        <p className="eyebrow light">The Wedding of</p>
        <h1 className="script cover-names">
          {settings.brideName} <span className="amp">&amp;</span> {settings.groomName}
        </h1>
        {firstDate && <p className="cover-date">{dateParts(firstDate).short}</p>}

        <div className="cover-guest">
          <p>Kepada Yth. Bapak/Ibu/Saudara/i</p>
          <p className="guest-name">{guestName}</p>
          <p className="small">Mohon maaf apabila terdapat kesalahan penulisan nama atau gelar.</p>
        </div>

        <button type="button" className="btn btn-light" onClick={open}>
          Buka Undangan
        </button>
      </div>
    </section>
  );
}
