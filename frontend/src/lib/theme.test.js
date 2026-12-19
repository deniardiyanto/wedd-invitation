import { describe, expect, it } from 'vitest';
import { coverOf, DEFAULT_DESIGN, motionOf, themeStyle } from './theme.js';

describe('themeStyle', () => {
  it('memetakan token ke variabel CSS', () => {
    const s = themeStyle(DEFAULT_DESIGN.theme.tokens);
    expect(s['--rose']).toBe('#b76e79');
    expect(s['--rose-deep']).toBe('#8e4a55');
    expect(s['--radius']).toBe('18px');
    expect(s['--btn-radius']).toBe('999px');
    expect(s['--serif']).toContain('Cormorant Garamond');
  });

  it('mengabaikan warna yang bukan #RRGGBB (tak ada injeksi CSS)', () => {
    const t = structuredClone(DEFAULT_DESIGN.theme.tokens);
    t.colors.accent = '#fff;background:url(//evil)';
    t.colors.ink = 'red';
    const s = themeStyle(t);
    expect(s['--rose']).toBeUndefined();
    expect(s['--ink']).toBeUndefined();
    expect(s['--paper']).toBe('#fffdf9');
  });

  it('mengabaikan font di luar daftar putih dan membatasi radius', () => {
    const t = structuredClone(DEFAULT_DESIGN.theme.tokens);
    t.fonts.heading = 'x; } body { display:none';
    t.radius = 999;
    const s = themeStyle(t);
    expect(s['--serif']).toBeUndefined();
    expect(s['--radius']).toBe('32px');
  });

  it('font "none" memakai font judul untuk tulisan tangan', () => {
    const t = structuredClone(DEFAULT_DESIGN.theme.tokens);
    t.fonts.script = 'none';
    t.fonts.heading = 'playfair';
    const s = themeStyle(t);
    expect(s['--script']).toBe(s['--serif']);
  });

  it('aman terhadap token kosong', () => {
    expect(themeStyle(null)).toEqual({});
    expect(themeStyle({})).toBeTypeOf('object');
  });
});

describe('motionOf / coverOf', () => {
  it('memakai nilai yang valid dan bawaan bila tidak dikenal', () => {
    expect(motionOf({ motion: 'blur' })).toBe('blur');
    expect(motionOf({ motion: 'x"; onload=alert(1)' })).toBe('rise');
    expect(motionOf(undefined)).toBe('rise');
    expect(coverOf({ coverEffect: 'split' })).toBe('split');
    expect(coverOf({ coverEffect: 'zzz' })).toBe('slide');
  });
});
