# Dokumentasi Endpoint API

Basis URL lokal: `http://localhost:5080`. Semua respons berupa JSON (camelCase). Galat validasi memakai format `ProblemDetails`:

```json
{ "title": "One or more validation errors occurred.", "status": 400,
  "errors": { "Name": ["Nama minimal 2 karakter."] } }
```

Galat umum: `400` validasi, `401` belum login / token kedaluwarsa, `403` peran tidak sesuai / organisasi ditangguhkan, `404` tidak ditemukan (juga dipakai untuk data milik tenant lain, agar keberadaan ID tidak bocor), `409` konflik aturan bisnis (batas, transisi status), `429` kena rate limit (header `Retry-After`), `500` galat server (`{ "title": "…" }`).

Dokumentasi interaktif (OpenAPI + UI Scalar) aktif bila `Docs__Enabled=true`: `/scalar` dan `/openapi/v1.json`.

Autentikasi: header `Authorization: Bearer <token>` dari `POST /api/auth/login`. Token berlaku `Jwt__ExpiresMinutes` (default 120).

## Model akses

| Area | Prefix | Siapa | Isolasi |
|---|---|---|---|
| Publik | `/api/public/i/{slug}` | siapa saja | Hanya undangan `Published` milik tenant `Active`; selain itu `404`. |
| Customer | `/api/app/**` | `CustomerAdmin` (claim `tid`) | Tenant diambil dari **token + DB** (bukan dari request). Keanggotaan dan status tenant diperiksa ulang di DB pada setiap request. `{invitationId}` di rute wajib milik tenant tersebut, kalau tidak `404`. |
| Platform | `/api/platform/**` | `SuperAdmin` | Melihat lintas tenant; tidak punya akses `/api/app/**`. |

Token JWT berisi `sub`, `email`, `role` (`SuperAdmin` \| `CustomerAdmin`), dan `tid` (hanya customer).

## Kesehatan
| Metode | Path | Keterangan |
|---|---|---|
| GET | `/health` | `{ "status": "ok" }` |

## Publik (tanpa autentikasi)

| Metode | Path | Rate limit | Keterangan |
|---|---|---|---|
| GET | `/api/public/i/{slug}?g={token}` | global | Isi undangan dari **snapshot terbit terakhir** + `design`. `g` opsional; hanya dikenali bila tamu milik undangan ini. |
| GET | `/api/public/catalog` | global | Template aktif (versi terbit terbaru) dan tema aktif. Tanpa data customer; dipakai pratinjau katalog dan pemilih desain. |
| GET | `/api/public/i/{slug}/wishes?page=1&pageSize=10` | global | Ucapan `Approved`, terbaru dulu (1–30). |
| POST | `/api/public/i/{slug}/rsvp` | 8 / 10 menit / IP | RSVP + ucapan opsional. |

Bentuk respons dan body RSVP sama seperti sebelumnya (`settings`, `events`, `story`, `photos`, `gifts`, `guest`; RSVP `{ name, attending, guestCount, message?, guestToken?, website }` → `{ ok, wishStatus }`). Tidak ada `tenantId`, data tamu lain, atau nomor telepon di respons publik. Ucapan baru mengikuti `autoApproveWishes` milik undangan itu.

`design` pada respons undangan (hanya bagian aktif, berurutan; token tema sudah digabung dengan penimpaan warna):
```json
"design": {
  "template": { "key": "classic", "name": "Classic", "version": 1 },
  "theme": { "key": "classic-gold", "name": "Klasik Emas",
             "tokens": { "colors": { "ivory": "#faf6f0", "paper": "#fffdf9", "soft": "#f4e6e2", "ink": "#3b2f2f", "muted": "#7d6e69",
                                     "accent": "#b76e79", "accentDeep": "#8e4a55", "ornament": "#b8955a" },
                         "fonts": { "heading": "cormorant", "script": "pinyon", "body": "jost" },
                         "radius": 18, "buttonShape": "pill", "ornament": "floral" } },
  "sections": [ { "type": "hero", "variant": "overlay", "title": null, "options": {} },
                { "type": "events", "variant": "cards", "title": "Jadwal Acara", "options": { "showMap": true, "showCountdown": true } } ]
}
```

Frontend: `/i/{slug}?to=Deni+Uty` (nama bebas) atau `/i/{slug}?g={token}` (tautan personal).

## Auth

| Metode | Path | Auth | Keterangan |
|---|---|---|---|
| POST | `/api/auth/login` | – (5/menit/IP) | `{ email, password }` → `{ token, expiresAt, email, role, tenantId?, tenantName? }`. `401` bila salah (pesan sama untuk email/sandi), `403` bila organisasi ditangguhkan. |
| POST | `/api/auth/register` | – (5/10 menit/IP) | `{ tenantName, email, password(≥10) }` → seperti login. Membuat tenant + pemilik. `403` bila `Registration__Enabled=false`; `400` bila email sudah dipakai. |
| GET | `/api/auth/me` | Login | `{ email, role, tenantId?, tenantName? }` |
| POST | `/api/auth/change-password` | Login | `{ currentPassword, newPassword }` → `204` |

## Customer: undangan (`/api/app/invitations`, peran `CustomerAdmin`)

| Metode | Path | Keterangan |
|---|---|---|
| GET | `/api/app/invitations` | Daftar undangan tenant (ringkas + status + jumlah tamu). |
| POST | `/api/app/invitations` | `{ title, slug? }` → `201`. Slug otomatis dari judul bila kosong. `409` bila batas undangan tercapai; `400` bila slug tidak valid/dipakai. |
| GET | `/api/app/invitations/{id}` | Detail. |
| PUT | `/api/app/invitations/{id}` | `{ title, slug, autoApproveWishes }`. Slug tidak bisa diubah saat `Published` (`409`). |
| POST | `/api/app/invitations/{id}/status` | `{ status }`: `Published`, `Disabled`, `Archived`, `Draft`. Menjadi `Published` membuat **snapshot** baru. |
| POST | `/api/app/invitations/{id}/publish` | Terbitkan ulang (snapshot baru dari draft). Hanya saat `Published`, selain itu `409`. |

Respons detail memuat `publishedNumber` (nomor terbitan yang tayang) dan `hasUnpublishedChanges` (draft isi/desain/tema berbeda dari yang tayang).

Slug: 3–50 karakter, huruf kecil/angka/strip, unik se-platform, kata cadangan (`admin`, `api`, `app`, `login`, …) ditolak.

Transisi status: `Draft→{Published,Archived}`, `Published→{Disabled,Archived}`, `Disabled→{Published,Archived}`, `Archived→{Draft}`; lainnya `409`. Menerbitkan butuh nama kedua mempelai dan minimal satu acara (`400`).

Batas sementara dari konfigurasi (akan diganti batas per paket pada Fase 3): `Limits__MaxInvitationsPerTenant` (undangan non-arsip), `Limits__MaxGuestsPerInvitation`, `Limits__MaxPhotosPerInvitation`; melampaui → `409`.

## Customer: tampilan, pratinjau, terbit (`/api/app/invitations/{invitationId}/…`)

| Metode | Path | Keterangan |
|---|---|---|
| GET | `…/design` | Desain draft: template + versi, `latestVersion`/`updateAvailable`, `themeKey`, `colorOverrides`, `sections[{type,variant,required,enabled,title,options}]`. Dibuat otomatis dengan template/tema bawaan bila belum ada. |
| PUT | `…/design` | `{ templateVersionId?, themeKey, colorOverrides:{accent:"#rrggbb"}, sections:[{type,enabled,title?,options}] }`. `400` bila versi/tema tidak tersedia, warna bukan `#RRGGBB`, bagian tidak ada di template, bagian wajib dimatikan, atau opsi tidak dikenal. |
| GET | `…/preview` | Draft saat ini dalam bentuk yang sama dengan halaman publik (tanpa data tamu). |
| GET | `…/publications` | Riwayat terbitan (20 terakhir): nomor, waktu, template+versi, tema. |

Memilih versi template hanya boleh untuk versi `Published` milik template `Active`. Template/versi yang sudah diarsipkan/ditarik tetap berlaku untuk undangan yang memakainya.

## Customer: isi undangan (`/api/app/invitations/{invitationId}/…`)

Semua rute di bawah ini mengembalikan `404` bila `invitationId` bukan milik tenant pemanggil.

### Pengaturan, acara, cerita, hadiah
| Metode | Path | Keterangan |
|---|---|---|
| GET / PUT | `…/settings` | Objek pengaturan (dibuat otomatis dengan teks bawaan saat pertama dibuka). Wajib: `brideName`, `brideFullName`, `groomName`, `groomFullName`, `timeZoneLabel`. |
| GET / POST | `…/events` | `{ title, eventDate:"YYYY-MM-DD", startTime:"HH:mm", endTime?, venueName, address, mapUrl?, sortOrder }` |
| PUT / DELETE | `…/events/{id}` | |
| GET / POST | `…/story` , PUT/DELETE `…/story/{id}` | `{ title, dateLabel, body, sortOrder }` |
| GET / POST | `…/gifts` , PUT/DELETE `…/gifts/{id}` | `{ bank, accountNumber, accountHolder, sortOrder }` |

`POST` → `201`, `PUT` → objek terbaru, `DELETE` → `204`.

### Media
| Metode | Path | Keterangan |
|---|---|---|
| GET | `…/photos` | Galeri berurutan. |
| POST | `…/photos` | `multipart/form-data`: `file` (JPG/PNG/WebP ≤ 8 MB), `caption?`. `409` bila melewati batas foto. |
| PUT | `…/photos/{id}` | `{ caption }` |
| PUT | `…/photos/reorder` | `{ ids:[…] }` → `204` |
| DELETE | `…/photos/{id}` | Hapus record dan file. |
| POST | `…/uploads/image` · `…/uploads/audio` | `file` → `{ url }` |

Tipe file diverifikasi dari isi (magic bytes). Kunci storage berawalan `t{tenantId}/i{invitationId}/…`.

### Tamu
| Metode | Path | Keterangan |
|---|---|---|
| GET | `…/guests?search=&page=1&pageSize=20` | `{ items:[{ id,name,slug,phone,group,maxGuests,createdAt,attending,guestCount }], total, page, pageSize }` |
| POST | `…/guests` | `{ name, phone?, group?, maxGuests }`; `409` bila batas tamu tercapai. |
| POST | `…/guests/bulk` | `{ guests:[…] }` (maks 500) → `{ created }` |
| PUT / DELETE | `…/guests/{id}` | Id tamu hanya berlaku di undangan pada rute. |
| POST | `…/guests/{id}/regenerate-link` | Token baru; tautan lama mati. |

Tautan personal = `https://<frontend>/i/{slug-undangan}?g={guest.slug}`.

### RSVP, ucapan, ringkasan
| Metode | Path | Keterangan |
|---|---|---|
| GET | `…/dashboard` | Statistik undangan. |
| GET | `…/rsvps?attending=&page=&pageSize=` · DELETE `…/rsvps/{id}` · GET `…/rsvps/export` | Daftar, hapus, CSV (aman dari formula injection). |
| GET | `…/wishes?status=Pending&page=1` | `Pending` \| `Approved` \| `Hidden`. |
| PATCH | `…/wishes/{id}/status` | `{ "status": "Approved" }` → `204` |
| DELETE | `…/wishes/{id}` | |

## Platform (`/api/platform`, peran `SuperAdmin`)

| Metode | Path | Keterangan |
|---|---|---|
| GET | `/api/platform/overview` | Jumlah tenant, undangan per status, tamu, RSVP. |
| GET | `/api/platform/tenants` | Daftar tenant + jumlah undangan/pengguna. |
| PATCH | `/api/platform/tenants/{id}/status` | `{ "status": "Active" \| "Suspended" }` → `204`. Ditangguhkan: customer langsung `403` (token lama pun), login `403`, halaman publik `404`. |
| GET | `/api/platform/audit?tenantId=&page=&pageSize=` | Log aktivitas (login, register, perubahan undangan/status/pengaturan, hapus tamu/foto, status tenant, IP). |

### Katalog (Super Admin)

| Metode | Path | Keterangan |
|---|---|---|
| GET | `/api/platform/templates` | Semua template + versi (`inUseBy` = jumlah undangan yang memakai versi itu). |
| POST | `/api/platform/templates` | `{ key, name, description, isPremium, sortOrder, defaultThemeKey, status, sections:[{type,variant,required,defaultEnabled}] }` → membuat v1. |
| PUT | `/api/platform/templates/{id}` | Ubah metadata/status (arsipkan tidak mengganggu undangan yang sudah memakainya). |
| POST | `/api/platform/templates/{id}/versions` | `{ changeNotes?, sections }` → versi baru (nomor berikutnya). Versi lama tidak pernah diubah. |
| PATCH | `/api/platform/templates/{id}/versions/{versionId}/status` | `{ status: "Published" \| "Retired" }`; `409` bila menarik satu-satunya versi aktif. |
| GET/POST | `/api/platform/themes` | Daftar / buat tema `{ key, name, description, isPremium, sortOrder, status, tokens }`. |
| PUT | `/api/platform/themes/{id}` | Ubah tema. Memengaruhi draft; undangan terbit baru berubah setelah diterbitkan ulang. |

Validasi katalog (daftar putih di `DesignRules`): jenis bagian `hero, quote, couple, story, events, gallery, gift, rsvp, closing` dengan varian tertentu (hero wajib dan paling atas); warna `#RRGGBB`; font dari daftar (`cormorant, playfair, lora, baskerville, inter` / `pinyon, greatvibes, dancing, none` / `jost, inter, montserrat, lora`); `buttonShape` `pill|rounded|square`; `ornament` `floral|line|dots|gunungan|none`; `motion` `none|fade|rise|zoom|blur` dan `coverEffect` `slide|fade|split` (opsional); radius 0–32. Font judul juga `cinzel` dan `anton`; font isi juga `spacemono`; hero juga varian `framed` dan `poster`; `quote` varian `centered|pull`; `couple` `cards|inline|polaroid`; `story` juga `tracklist`; `events` juga `ticket`; `gallery` juga `collage`; `closing` `photo|plain|poster`; `ornament` juga `burst`; `motion` juga `stamp`; `coverEffect` juga `wipe`; token `surface` `soft|flat|brutal` (opsional). Tidak ada CSS, HTML, atau kode dari data.

## File statis (provider Local)
`GET /uploads/…` hanya aktif bila `Storage__Provider=Local`. Dengan `S3`, URL mengarah ke `Storage__S3__PublicBaseUrl`.

## Belum ada (fase berikutnya)
Paket, batas per paket, pembayaran, transaksi, laporan, domain khusus (Fase 3).
