// Fungsi murni (mudah diuji) untuk format tanggal, nama tamu, tautan, dan hitung mundur.

const DAY = 86400000;

/** "2027-03-20" -> "Sabtu, 20 Maret 2027" (tidak bergantung zona waktu perangkat). */
export function formatEventDate(isoDate) {
  const [y, m, d] = String(isoDate).split('-').map(Number);
  if (!y || !m || !d) return '';
  return new Intl.DateTimeFormat('id-ID', {
    weekday: 'long', day: 'numeric', month: 'long', year: 'numeric', timeZone: 'UTC',
  }).format(new Date(Date.UTC(y, m - 1, d)));
}

/** "2027-03-20" -> { day: '20', month: 'Maret', year: '2027', short: '20 . 03 . 27' } */
export function dateParts(isoDate) {
  const [y, m, d] = String(isoDate).split('-').map(Number);
  const month = new Intl.DateTimeFormat('id-ID', { month: 'long', timeZone: 'UTC' }).format(new Date(Date.UTC(y, m - 1, d)));
  const pad = (n) => String(n).padStart(2, '0');
  return { day: pad(d), month, year: String(y), short: `${pad(d)} . ${pad(m)} . ${String(y).slice(-2)}` };
}

/** "08:00" -> "08.00" */
export const formatTime = (t) => (t ? t.replace(':', '.') : '');

/** Rentang jam: "08.00 - 10.00 WIB" atau "08.00 WIB - selesai". */
export function formatTimeRange(start, end, tz = 'WIB') {
  return end ? `${formatTime(start)} - ${formatTime(end)} ${tz}` : `${formatTime(start)} ${tz} - selesai`;
}

/** Nama tamu dari ?to=… : buang karakter kontrol, rapikan spasi, batasi 60 karakter. */
export function sanitizeGuestName(raw) {
  if (!raw) return '';
  return String(raw)
    // eslint-disable-next-line no-control-regex
    .replace(/[\u0000-\u001f\u007f<>]/g, ' ')
    .replace(/\s+/g, ' ')
    .trim()
    .slice(0, 60);
}

/** Hanya izinkan http(s); selain itu kembalikan ''. Mencegah javascript: pada href. */
export function safeHttpUrl(url) {
  if (!url) return '';
  try {
    const u = new URL(url);
    return u.protocol === 'http:' || u.protocol === 'https:' ? u.href : '';
  } catch {
    return '';
  }
}

/** "@laras.contoh" -> "https://instagram.com/laras.contoh" (hanya karakter yang valid). */
export function instagramUrl(handle) {
  const clean = String(handle || '').replace(/^@/, '').replace(/[^A-Za-z0-9._]/g, '');
  return clean ? `https://instagram.com/${clean}` : '';
}

/** Selisih waktu menjadi hari/jam/menit/detik; done=true bila sudah lewat. */
export function countdownParts(targetMs, nowMs) {
  const diff = targetMs - nowMs;
  if (!Number.isFinite(diff) || diff <= 0) return { done: true, days: 0, hours: 0, minutes: 0, seconds: 0 };
  return {
    done: false,
    days: Math.floor(diff / DAY),
    hours: Math.floor((diff % DAY) / 3600000),
    minutes: Math.floor((diff % 3600000) / 60000),
    seconds: Math.floor((diff % 60000) / 1000),
  };
}

const toCalStamp = (iso) => new Date(iso).toISOString().replace(/[-:]/g, '').replace(/\.\d{3}/, '');

/** Tautan "Tambahkan ke Google Calendar". Bila tak ada jam selesai, durasi diasumsikan 2 jam. */
export function googleCalendarUrl(event, title) {
  const start = new Date(event.startsAtUtc).getTime();
  const end = event.endsAtUtc ? new Date(event.endsAtUtc).getTime() : start + 2 * 3600000;
  const params = new URLSearchParams({
    action: 'TEMPLATE',
    text: `${title} - ${event.title}`,
    dates: `${toCalStamp(new Date(start).toISOString())}/${toCalStamp(new Date(end).toISOString())}`,
    location: `${event.venueName}, ${event.address}`,
  });
  return `https://www.google.com/calendar/render?${params.toString()}`;
}

/** Nomor lokal Indonesia -> format wa.me ("0812…" -> "62812…"). */
export function waLink(phone, text) {
  let digits = String(phone || '').replace(/\D/g, '');
  if (!digits) return '';
  if (digits.startsWith('0')) digits = '62' + digits.slice(1);
  return `https://wa.me/${digits}${text ? `?text=${encodeURIComponent(text)}` : ''}`;
}

/** Inisial untuk monogram. */
export const initial = (name) => (String(name || '?').trim()[0] || '?').toUpperCase();

/** Tautan WhatsApp tanpa nomor: pengguna memilih kontak sendiri di WhatsApp. */
export const waShare = (text) => `https://wa.me/?text=${encodeURIComponent(text || '')}`;

export const WA_PLACEHOLDERS = [
  { key: 'nama', label: 'Nama tamu' },
  { key: 'kelompok', label: 'Kelompok' },
  { key: 'mempelai', label: 'Judul undangan' },
  { key: 'tautan', label: 'Tautan personal' },
];

export const DEFAULT_WA_TEMPLATE = `Kepada Yth. {nama},

Dengan penuh hormat, kami mengundang Anda ke acara pernikahan {mempelai}.

Buka undangan digital kami di:
{tautan}

Merupakan kehormatan bagi kami bila Anda berkenan hadir. Terima kasih.`;

/** Ganti {nama}, {tautan}, dst. Placeholder yang tidak dikenal dibiarkan apa adanya. */
export function fillTemplate(template, vars) {
  return String(template || '').replace(/\{(\w+)\}/g, (m, k) => (Object.prototype.hasOwnProperty.call(vars, k) ? String(vars[k] ?? '') : m));
}

/** Rupiah bulat: 99000 -> "Rp 99.000". Nilai 0 -> "Gratis". */
export function formatIdr(n) {
  const v = Number(n);
  if (!Number.isFinite(v)) return '';
  if (v === 0) return 'Gratis';
  return 'Rp ' + Math.round(v).toString().replace(/\B(?=(\d{3})+(?!\d))/g, '.');
}

/** Lama langganan dalam teks: 365 -> "1 tahun", 30 -> "30 hari". */
export function formatDuration(days) {
  const d = Number(days);
  if (!d || d <= 0) return 'tanpa batas waktu';
  if (d % 365 === 0) return `${d / 365} tahun`;
  if (d % 30 === 0 && d >= 60) return `${d / 30} bulan`;
  return `${d} hari`;
}
