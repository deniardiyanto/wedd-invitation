// Data contoh (fiktif) untuk mode VITE_USE_SAMPLE=true. Bentuknya sama dengan respons
// GET /api/public/invitation, jadi mudah dipakai sebagai acuan saat mengganti isi.

/** Gambar placeholder SVG (data URI) agar demo tidak bergantung pada aset luar. */
export function placeholder(label, hue = 12, w = 800, h = 1000) {
  const svg = `<svg xmlns="http://www.w3.org/2000/svg" width="${w}" height="${h}" viewBox="0 0 ${w} ${h}">
  <defs><linearGradient id="g" x1="0" y1="0" x2="1" y2="1">
    <stop offset="0" stop-color="hsl(${hue},45%,88%)"/><stop offset="1" stop-color="hsl(${hue + 25},35%,72%)"/>
  </linearGradient></defs>
  <rect width="100%" height="100%" fill="url(#g)"/>
  <circle cx="${w * 0.78}" cy="${h * 0.2}" r="${w * 0.22}" fill="hsla(${hue},60%,96%,.45)"/>
  <circle cx="${w * 0.15}" cy="${h * 0.85}" r="${w * 0.3}" fill="hsla(${hue + 40},40%,95%,.35)"/>
  <text x="50%" y="52%" text-anchor="middle" font-family="Georgia,serif" font-size="${w * 0.12}" fill="hsla(${hue},30%,25%,.55)">${label}</text>
  </svg>`;
  return `data:image/svg+xml;utf8,${encodeURIComponent(svg)}`;
}

export const sampleInvitation = {
  settings: {
    brideName: 'Laras', brideFullName: 'Laras Ayu Pramesti',
    brideParents: 'Putri dari Bapak Hendra Wijaya & Ibu Sri Rahayu', brideInstagram: 'laras.contoh',
    bridePhotoUrl: placeholder('L', 350, 600, 750),
    groomName: 'Bima', groomFullName: 'Bima Satria Nugraha, S.T.',
    groomParents: 'Putra dari Bapak Agus Santoso & Ibu Dewi Lestari', groomInstagram: 'bima.contoh',
    groomPhotoUrl: placeholder('B', 150, 600, 750),
    coverPhotoUrl: placeholder('L & B', 12, 900, 1400),
    closingPhotoUrl: placeholder('Terima kasih', 30, 900, 1100),
    openingText: 'Dengan penuh syukur, kami mengabarkan bahwa dua hati yang saling menemukan akan segera menjadi satu keluarga.',
    quoteText: 'Dari sekian banyak kemungkinan di dunia ini, kami bersyukur dipertemukan, saling memilih, dan memutuskan untuk berjalan bersama.',
    quoteSource: 'Untuk kita, hari ini dan seterusnya',
    inviteText: 'Merupakan kebahagiaan bagi kami apabila Bapak/Ibu/Saudara/i berkenan hadir dan memberikan doa restu pada acara pernikahan kami.',
    giftText: 'Kehadiran dan doa Anda sudah menjadi hadiah terindah. Bila ingin berbagi tanda kasih, Anda dapat menggunakan rekening berikut.',
    prayerText: 'Semoga cinta yang kami bangun menjadi rumah yang tenang, penuh tawa, dan saling menguatkan. Terima kasih atas doa terbaik Anda.',
    prayerSource: 'Doa kami untuk kita semua',
    closingText: 'Atas kehadiran, doa, dan restu Bapak/Ibu/Saudara/i, kami mengucapkan terima kasih yang sebesar-besarnya.',
    musicUrl: '', musicTitle: '',
    timeZoneLabel: 'WIB', utcOffsetMinutes: 420,
  },
  events: [
    {
      id: 1, title: 'Akad Nikah', eventDate: '2027-03-20', startTime: '08:00', endTime: '10:00',
      venueName: 'Pendopo Taman Asri', address: 'Jl. Contoh No. 12, Yogyakarta',
      mapUrl: 'https://www.google.com/maps/search/?api=1&query=Yogyakarta',
      startsAtUtc: '2027-03-20T01:00:00Z', endsAtUtc: '2027-03-20T03:00:00Z', sortOrder: 1,
    },
    {
      id: 2, title: 'Resepsi', eventDate: '2027-03-20', startTime: '11:00', endTime: '14:00',
      venueName: 'Pendopo Taman Asri', address: 'Jl. Contoh No. 12, Yogyakarta',
      mapUrl: 'https://www.google.com/maps/search/?api=1&query=Yogyakarta',
      startsAtUtc: '2027-03-20T04:00:00Z', endsAtUtc: '2027-03-20T07:00:00Z', sortOrder: 2,
    },
  ],
  story: [
    { id: 1, title: 'Pertemuan Pertama', dateLabel: '2019', body: 'Kami bertemu di sebuah acara kampus. Obrolan singkat tentang kopi dan buku berubah menjadi percakapan yang tidak ingin kami akhiri.', sortOrder: 1 },
    { id: 2, title: 'Bertumbuh Bersama', dateLabel: '2022', body: 'Jarak dan kesibukan menguji kami. Dari situ kami belajar bahwa pulang bukan soal tempat, melainkan siapa yang menunggu.', sortOrder: 2 },
    { id: 3, title: 'Lamaran', dateLabel: '2026', body: 'Dengan restu keluarga, kami memutuskan untuk melangkah lebih jauh dan mengikat janji dalam pernikahan.', sortOrder: 3 },
  ],
  photos: [
    { id: 1, url: placeholder('1', 12, 800, 1000), caption: 'Senja pertama', sortOrder: 1 },
    { id: 2, url: placeholder('2', 40, 800, 600), caption: 'Kopi sore', sortOrder: 2 },
    { id: 3, url: placeholder('3', 340, 800, 800), caption: 'Taman kota', sortOrder: 3 },
    { id: 4, url: placeholder('4', 160, 800, 1100), caption: 'Perjalanan', sortOrder: 4 },
    { id: 5, url: placeholder('5', 20, 800, 700), caption: 'Lamaran', sortOrder: 5 },
    { id: 6, url: placeholder('6', 300, 800, 950), caption: 'Kami', sortOrder: 6 },
  ],
  gifts: [
    { id: 1, bank: 'Bank Contoh A', accountNumber: '1234567890', accountHolder: 'Laras Ayu Pramesti', sortOrder: 1 },
    { id: 2, bank: 'Bank Contoh B', accountNumber: '0987654321', accountHolder: 'Bima Satria Nugraha', sortOrder: 2 },
  ],
  guest: null,
};

export const sampleWishes = [
  { id: 101, name: 'Sahabat Lama', message: 'Selamat menempuh hidup baru! Semoga selalu bahagia dan saling menguatkan.', createdAt: '2026-12-10T08:00:00Z' },
  { id: 102, name: 'Keluarga Besar', message: 'Barakallah untuk kalian berdua. Ditunggu kabar bahagianya setiap hari.', createdAt: '2026-12-09T08:00:00Z' },
];
