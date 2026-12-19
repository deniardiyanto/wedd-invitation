// Cermin dari daftar putih di backend (Services/DesignRules.cs). Backend tetap memvalidasi ulang semuanya.

export const SECTION_ORDER = ['hero', 'quote', 'couple', 'story', 'events', 'gallery', 'gift', 'rsvp', 'closing'];

export const SECTION_LABELS = {
  hero: 'Pembuka (hero)', quote: 'Kutipan', couple: 'Mempelai', story: 'Cerita pasangan',
  events: 'Jadwal acara & lokasi', gallery: 'Galeri', gift: 'Hadiah', rsvp: 'RSVP & ucapan', closing: 'Penutup',
};

export const SECTION_VARIANTS = {
  hero: ['overlay', 'split', 'minimal', 'framed', 'poster'],
  quote: ['centered', 'pull'],
  couple: ['cards', 'inline', 'polaroid'],
  story: ['timeline', 'cards', 'tracklist'],
  events: ['cards', 'list', 'ticket'],
  gallery: ['masonry', 'grid', 'collage'],
  gift: ['cards'],
  rsvp: ['card'],
  closing: ['photo', 'plain', 'poster'],
};

/** Opsi boolean per bagian yang boleh diatur customer. */
export const SECTION_OPTIONS = {
  events: [['showMap', 'Tombol peta'], ['showCountdown', 'Hitung mundur']],
  rsvp: [['showWishes', 'Daftar ucapan']],
};

export const COLOR_LABELS = {
  ivory: 'Latar halaman', paper: 'Latar kartu', soft: 'Latar lembut', ink: 'Teks', muted: 'Teks redup',
  accent: 'Aksen', accentDeep: 'Aksen tua (judul, tombol)', ornament: 'Ornamen / emas',
};
export const COLOR_KEYS = Object.keys(COLOR_LABELS);

export const FONT_OPTIONS = {
  heading: [['cormorant', 'Cormorant Garamond'], ['playfair', 'Playfair Display'], ['lora', 'Lora'], ['baskerville', 'Libre Baskerville'], ['inter', 'Inter'], ['cinzel', 'Cinzel'], ['anton', 'Anton (poster)']],
  script: [['pinyon', 'Pinyon Script'], ['greatvibes', 'Great Vibes'], ['dancing', 'Dancing Script'], ['none', 'Tanpa tulisan tangan']],
  body: [['jost', 'Jost'], ['inter', 'Inter'], ['montserrat', 'Montserrat'], ['lora', 'Lora'], ['spacemono', 'Space Mono']],
};
export const BUTTON_SHAPES = [['pill', 'Pil'], ['rounded', 'Membulat'], ['square', 'Kotak']];
export const ORNAMENTS = [['floral', 'Bunga'], ['line', 'Garis'], ['dots', 'Titik'], ['gunungan', 'Gunungan (Jawa)'], ['burst', 'Bintang poster'], ['none', 'Tanpa ornamen']];
export const MOTIONS = [['none', 'Tanpa animasi'], ['fade', 'Memudar'], ['rise', 'Naik perlahan'], ['zoom', 'Zoom halus'], ['blur', 'Fokus (blur ke jelas)'], ['stamp', 'Cap (menempel)']];
export const COVER_EFFECTS = [['slide', 'Naik ke atas'], ['fade', 'Memudar'], ['split', 'Membelah dari tengah'], ['wipe', 'Tersapu ke samping']];
export const SURFACES = [['soft', 'Lembut (bayangan halus)'], ['flat', 'Rata (tanpa bayangan)'], ['brutal', 'Poster (garis tebal + bayangan keras)']];

export const defaultOptions = (type) => Object.fromEntries((SECTION_OPTIONS[type] || []).map(([k]) => [k, true]));
