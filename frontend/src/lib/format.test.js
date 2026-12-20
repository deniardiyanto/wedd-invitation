import { describe, it, expect } from 'vitest';
import {
  formatEventDate, dateParts, formatTimeRange, sanitizeGuestName, safeHttpUrl,
  instagramUrl, countdownParts, googleCalendarUrl, waLink, waShare, fillTemplate, DEFAULT_WA_TEMPLATE, formatIdr, formatDuration,
} from './format.js';

describe('format', () => {
  it('memformat tanggal Indonesia', () => {
    expect(formatEventDate('2027-03-20')).toBe('Sabtu, 20 Maret 2027');
    expect(dateParts('2027-03-20').short).toBe('20 . 03 . 27');
  });

  it('memformat rentang jam', () => {
    expect(formatTimeRange('08:00', '10:00', 'WIB')).toBe('08.00 - 10.00 WIB');
    expect(formatTimeRange('08:00', null, 'WIB')).toBe('08.00 WIB - selesai');
  });

  it('membersihkan nama tamu dari URL', () => {
    expect(sanitizeGuestName('Deni Uty')).toBe('Deni Uty');
    expect(sanitizeGuestName('  Deni   <b>Uty</b> ')).toBe('Deni b Uty /b');
    expect(sanitizeGuestName('x'.repeat(200)).length).toBe(60);
    expect(sanitizeGuestName(null)).toBe('');
  });

  it('hanya mengizinkan URL http(s)', () => {
    expect(safeHttpUrl('https://maps.google.com/?q=a')).toContain('https://maps.google.com');
    expect(safeHttpUrl('javascript:alert(1)')).toBe('');
    expect(safeHttpUrl('')).toBe('');
  });

  it('menyusun URL Instagram yang aman', () => {
    expect(instagramUrl('@laras.contoh')).toBe('https://instagram.com/laras.contoh');
    expect(instagramUrl('a/../b?x=1')).toBe('https://instagram.com/a..bx1');
    expect(instagramUrl('')).toBe('');
  });

  it('menghitung mundur', () => {
    const now = Date.UTC(2027, 0, 1, 0, 0, 0);
    const target = now + (2 * 86400 + 3 * 3600 + 4 * 60 + 5) * 1000;
    expect(countdownParts(target, now)).toEqual({ done: false, days: 2, hours: 3, minutes: 4, seconds: 5 });
    expect(countdownParts(now - 1, now).done).toBe(true);
  });

  it('membuat tautan kalender dengan durasi bawaan 2 jam', () => {
    const url = googleCalendarUrl(
      { title: 'Akad', startsAtUtc: '2027-03-20T01:00:00Z', endsAtUtc: null, venueName: 'V', address: 'A' },
      'Laras & Bima',
    );
    expect(url).toContain('dates=20270320T010000Z%2F20270320T030000Z');
  });

  it('menormalkan nomor WhatsApp', () => {
    expect(waLink('0812-3456-7890')).toBe('https://wa.me/6281234567890');
    expect(waLink('')).toBe('');
  });
});

describe('template pesan WhatsApp', () => {
  it('mengisi placeholder dan membiarkan yang tidak dikenal', () => {
    expect(fillTemplate('Halo {nama}, {tautan} {xyz}', { nama: 'Deni', tautan: 'http://a/b' })).toBe('Halo Deni, http://a/b {xyz}');
  });
  it('nilai kosong menjadi string kosong dan tidak error', () => {
    expect(fillTemplate('Kelompok: {kelompok}.', { kelompok: null })).toBe('Kelompok: .');
    expect(fillTemplate(undefined, {})).toBe('');
  });
  it('bawaan memuat nama dan tautan; waShare meng-encode teks', () => {
    expect(DEFAULT_WA_TEMPLATE).toContain('{nama}');
    expect(DEFAULT_WA_TEMPLATE).toContain('{tautan}');
    expect(waShare('a b\nc')).toBe('https://wa.me/?text=a%20b%0Ac');
  });
});

describe('rupiah dan durasi', () => {
  it('memformat rupiah dengan titik ribuan', () => {
    expect(formatIdr(99000)).toBe('Rp 99.000');
    expect(formatIdr(1250000)).toBe('Rp 1.250.000');
    expect(formatIdr(0)).toBe('Gratis');
    expect(formatIdr('abc')).toBe('');
  });
  it('memformat lama langganan', () => {
    expect(formatDuration(365)).toBe('1 tahun');
    expect(formatDuration(30)).toBe('30 hari');
    expect(formatDuration(90)).toBe('3 bulan');
    expect(formatDuration(0)).toBe('tanpa batas waktu');
  });
});
