# Dokumentasi Endpoint API

Basis URL lokal: `http://localhost:5080`. Semua respons berupa JSON (camelCase). Galat validasi memakai format `ProblemDetails`:

```json
{ "title": "One or more validation errors occurred.", "status": 400,
  "errors": { "Name": ["Nama minimal 2 karakter."] } }
```

Galat umum: `400` validasi, `401` belum login / token kedaluwarsa, `404` tidak ditemukan, `429` kena rate limit (header `Retry-After`), `500` galat server (`{ "title": "…" }`).

Dokumentasi interaktif (OpenAPI + UI Scalar) aktif bila `Docs__Enabled=true`: `/scalar` dan `/openapi/v1.json`.

Autentikasi admin: header `Authorization: Bearer <token>` dari `POST /api/auth/login`. Token berlaku `Jwt__ExpiresMinutes` (default 120).

## Kesehatan
| Metode | Path | Keterangan |
|---|---|---|
| GET | `/health` | `{ "status": "ok" }` |

## Publik (tanpa autentikasi)

| Metode | Path | Rate limit | Keterangan |
|---|---|---|---|
| GET | `/api/public/invitation?g={token}` | global | Seluruh isi undangan. `g` opsional; bila valid, `guest` terisi. |
| GET | `/api/public/wishes?page=1&pageSize=10` | global | Ucapan berstatus `Approved`, terbaru dulu. `pageSize` 1–30. |
| POST | `/api/public/rsvp` | 8 / 10 menit / IP | Konfirmasi kehadiran + ucapan opsional. |

`GET /api/public/invitation` →
```json
{
  "settings": { "brideName": "Laras", "groomName": "Bima", "coverPhotoUrl": "https://…", "musicUrl": null,
                "timeZoneLabel": "WIB", "utcOffsetMinutes": 420, "…": "…" },
  "events": [ { "id": 1, "title": "Akad Nikah", "eventDate": "2027-03-20", "startTime": "08:00", "endTime": "10:00",
                "venueName": "…", "address": "…", "mapUrl": "https://…",
                "startsAtUtc": "2027-03-20T01:00:00Z", "endsAtUtc": "2027-03-20T03:00:00Z", "sortOrder": 1 } ],
  "story":  [ { "id": 1, "title": "…", "dateLabel": "2019", "body": "…", "sortOrder": 1 } ],
  "photos": [ { "id": 1, "url": "https://…", "caption": null, "sortOrder": 1 } ],
  "gifts":  [ { "id": 1, "bank": "…", "accountNumber": "…", "accountHolder": "…", "sortOrder": 1 } ],
  "guest":  { "name": "Deni Uty", "maxGuests": 3, "responded": false, "attending": null, "guestCount": null }
}
```

`POST /api/public/rsvp`
```json
{ "name": "Deni Uty", "attending": true, "guestCount": 2, "message": "Selamat!", "guestToken": "abc123def456", "website": "" }
```
- `name` 2–80 karakter; `message` ≤ 500; `guestCount` 1..`maxGuests` (5 untuk tautan umum, kuota tamu untuk tautan personal) bila `attending=true`, diabaikan (0) bila tidak hadir.
- `website` adalah honeypot: harus kosong. Bila terisi, server membalas sukses palsu tanpa menyimpan.
- Dengan `guestToken` valid: satu RSVP per tamu (diperbarui bila dikirim ulang). Tanpa token: RSVP dicocokkan berdasarkan nama.
- Respons: `{ "ok": true, "wishStatus": "Approved" | "Pending" | null }`.

## Auth

| Metode | Path | Auth | Keterangan |
|---|---|---|---|
| POST | `/api/auth/login` | – (5/menit/IP) | Body `{ email, password }` → `{ token, expiresAt, email }`; `401` bila salah. |
| GET | `/api/auth/me` | Admin | `{ email }` — dipakai frontend untuk memvalidasi sesi. |
| POST | `/api/auth/change-password` | Admin | Body `{ currentPassword, newPassword }` (baru ≥ 10 karakter) → `204`. |

## Admin (semua memerlukan peran `Admin`)

### Pengaturan
| Metode | Path | Keterangan |
|---|---|---|
| GET | `/api/admin/settings` | Objek pengaturan (bentuk sama dengan `settings` publik + `updatedAt`). |
| PUT | `/api/admin/settings` | Simpan seluruh pengaturan (upsert). Wajib: `brideName`, `brideFullName`, `groomName`, `groomFullName`, `timeZoneLabel`. URL harus `http(s)` atau `/…`. |

### Acara, cerita, hadiah (CRUD)
| Metode | Path | Body |
|---|---|---|
| GET/POST | `/api/admin/events` | `{ title, eventDate:"YYYY-MM-DD", startTime:"HH:mm", endTime?:"HH:mm", venueName, address, mapUrl?, sortOrder }` |
| PUT/DELETE | `/api/admin/events/{id}` | idem; jam selesai harus setelah jam mulai |
| GET/POST | `/api/admin/story` | `{ title, dateLabel, body, sortOrder }` |
| PUT/DELETE | `/api/admin/story/{id}` | idem |
| GET/POST | `/api/admin/gifts` | `{ bank, accountNumber, accountHolder, sortOrder }` |
| PUT/DELETE | `/api/admin/gifts/{id}` | idem |

`POST` → `201`, `PUT` → objek terbaru, `DELETE` → `204`.

### Media
| Metode | Path | Keterangan |
|---|---|---|
| GET | `/api/admin/photos` | Foto galeri berurutan. |
| POST | `/api/admin/photos` | `multipart/form-data`: `file` (JPG/PNG/WebP ≤ 8 MB), `caption?`. Ditambahkan di urutan terakhir. |
| PUT | `/api/admin/photos/{id}` | `{ caption }` |
| PUT | `/api/admin/photos/reorder` | `{ ids: [3,1,2] }` urutan baru → `204` |
| DELETE | `/api/admin/photos/{id}` | Hapus record dan file di storage. |
| POST | `/api/admin/uploads/image` | `file` → `{ url }` (foto mempelai/cover/penutup). |
| POST | `/api/admin/uploads/audio` | `file` MP3 ≤ 10 MB → `{ url }`. |

Unggahan: tipe diverifikasi dari isi file; format lain → `400` dengan `errors.file`. Rate limit 60/menit.

### Tamu
| Metode | Path | Keterangan |
|---|---|---|
| GET | `/api/admin/guests?search=&page=1&pageSize=20` | `{ items:[{ id,name,slug,phone,group,maxGuests,createdAt,attending,guestCount }], total, page, pageSize }` |
| POST | `/api/admin/guests` | `{ name, phone?, group?, maxGuests }` — `slug` dibuat acak otomatis. |
| POST | `/api/admin/guests/bulk` | `{ guests:[…GuestInput] }` (maks 500) → `{ created }` |
| PUT/DELETE | `/api/admin/guests/{id}` | Hapus tamu ikut menghapus RSVP-nya; ucapan tetap ada. |
| POST | `/api/admin/guests/{id}/regenerate-link` | Buat `slug` baru; tautan lama berhenti berlaku. |

Tautan personal = `https://<frontend>/?g={slug}`.

### RSVP, ucapan, ringkasan
| Metode | Path | Keterangan |
|---|---|---|
| GET | `/api/admin/dashboard` | `{ guests, guestsResponded, rsvpYes, rsvpNo, attendees, wishesApproved, wishesPending, wishesHidden, photos }` |
| GET | `/api/admin/rsvps?attending=true&page=1&pageSize=20` | Daftar RSVP terbaru. |
| DELETE | `/api/admin/rsvps/{id}` | |
| GET | `/api/admin/rsvps/export` | CSV UTF-8 (dengan BOM, aman untuk Excel). |
| GET | `/api/admin/wishes?status=Pending&page=1` | `status`: `Pending` \| `Approved` \| `Hidden`. |
| PATCH | `/api/admin/wishes/{id}/status` | `{ "status": "Approved" }` |
| DELETE | `/api/admin/wishes/{id}` | |

## File statis (provider Local)
`GET /uploads/{folder}/{file}` — hanya aktif bila `Storage__Provider=Local`. Dengan `S3`, URL file mengarah ke `Storage__S3__PublicBaseUrl`.
