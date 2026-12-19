import { COLOR_KEYS } from './designConstants.js';

const HEX = /^#[0-9a-fA-F]{6}$/;

export const FONT_STACKS = {
  heading: {
    cormorant: "'Cormorant Garamond', Georgia, 'Times New Roman', serif",
    playfair: "'Playfair Display', Georgia, serif",
    lora: "'Lora', Georgia, serif",
    baskerville: "'Libre Baskerville', Georgia, serif",
    inter: "'Inter', system-ui, -apple-system, 'Segoe UI', sans-serif",
    cinzel: "'Cinzel', 'Cormorant Garamond', Georgia, serif",
    anton: "'Anton', Impact, 'Arial Narrow Bold', sans-serif",
  },
  script: {
    pinyon: "'Pinyon Script', 'Cormorant Garamond', cursive",
    greatvibes: "'Great Vibes', 'Cormorant Garamond', cursive",
    dancing: "'Dancing Script', 'Cormorant Garamond', cursive",
  },
  body: {
    jost: "'Jost', system-ui, -apple-system, 'Segoe UI', sans-serif",
    inter: "'Inter', system-ui, -apple-system, 'Segoe UI', sans-serif",
    montserrat: "'Montserrat', system-ui, -apple-system, 'Segoe UI', sans-serif",
    lora: "'Lora', Georgia, serif",
    spacemono: "'Space Mono', ui-monospace, 'Courier New', monospace",
  },
};

const BUTTON_RADIUS = { pill: '999px', rounded: '10px', square: '2px' };

// Pemetaan token -> variabel CSS yang dipakai invitation.css.
const COLOR_VARS = {
  ivory: '--ivory', paper: '--paper', soft: '--blush', ink: '--ink', muted: '--muted',
  accent: '--rose', accentDeep: '--rose-deep', ornament: '--gold',
};

/**
 * Token tema -> objek style (variabel CSS). Hanya nilai yang lolos daftar putih yang dipakai; nilai lain diabaikan,
 * jadi data katalog tidak pernah bisa menyisipkan CSS bebas (lapis kedua setelah validasi backend).
 */
export function themeStyle(tokens) {
  const style = {};
  if (!tokens) return style;
  for (const k of COLOR_KEYS) {
    const v = tokens.colors?.[k];
    if (typeof v === 'string' && HEX.test(v)) style[COLOR_VARS[k]] = v;
  }
  const heading = FONT_STACKS.heading[tokens.fonts?.heading];
  const script = FONT_STACKS.script[tokens.fonts?.script] || heading; // "none": pakai font judul
  const body = FONT_STACKS.body[tokens.fonts?.body];
  if (heading) style['--serif'] = heading;
  if (script) style['--script'] = script;
  if (body) style['--sans'] = body;
  const r = Number(tokens.radius);
  if (Number.isFinite(r)) style['--radius'] = `${Math.min(32, Math.max(0, Math.round(r)))}px`;
  const br = BUTTON_RADIUS[tokens.buttonShape];
  if (br) style['--btn-radius'] = br;
  return style;
}

export const ORNAMENT_KINDS = ['floral', 'line', 'dots', 'gunungan', 'burst', 'none'];
export const MOTION_KINDS = ['none', 'fade', 'rise', 'zoom', 'blur', 'stamp'];
export const COVER_KINDS = ['slide', 'fade', 'split', 'wipe'];
export const SURFACE_KINDS = ['soft', 'flat', 'brutal'];

/** Nilai animasi dari tema, dibatasi ke daftar putih; selain itu pakai bawaan. */
export const motionOf = (tokens) => (MOTION_KINDS.includes(tokens?.motion) ? tokens.motion : 'rise');
export const surfaceOf = (tokens) => (SURFACE_KINDS.includes(tokens?.surface) ? tokens.surface : 'soft');
export const coverOf = (tokens) => (COVER_KINDS.includes(tokens?.coverEffect) ? tokens.coverEffect : 'slide');

/** Desain bawaan bila data tidak membawa `design` (mode contoh / backend lama): sama dengan tampilan Fase 1. */
export const DEFAULT_DESIGN = {
  template: { key: 'classic', name: 'Classic', version: 1 },
  theme: {
    key: 'classic-gold', name: 'Klasik Emas',
    tokens: {
      colors: { ivory: '#faf6f0', paper: '#fffdf9', soft: '#f4e6e2', ink: '#3b2f2f', muted: '#7d6e69', accent: '#b76e79', accentDeep: '#8e4a55', ornament: '#b8955a' },
      fonts: { heading: 'cormorant', script: 'pinyon', body: 'jost' },
      radius: 18, buttonShape: 'pill', ornament: 'floral',
    },
  },
  sections: [
    { type: 'hero', variant: 'overlay' }, { type: 'quote', variant: 'centered' }, { type: 'couple', variant: 'cards' },
    { type: 'story', variant: 'timeline' }, { type: 'events', variant: 'cards' }, { type: 'gallery', variant: 'masonry' },
    { type: 'gift', variant: 'cards' }, { type: 'rsvp', variant: 'card' }, { type: 'closing', variant: 'photo' },
  ].map((s) => ({ ...s, title: null, options: {} })),
};
