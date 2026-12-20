# Platform Undangan Pernikahan Online — multi-tenant (React 19 + .NET Web API)

Aplikasi undangan pernikahan digital lengkap: halaman undangan untuk tamu (cover, nama tamu personal, mempelai, cerita, acara + hitung mundur, galeri, hadiah, RSVP, ucapan & doa, musik latar) dan CMS. **Fase 1 (fondasi multi-tenant) + Fase 2 (katalog template/tema, versi terbit)**: banyak customer, masing-masing dengan banyak undangan di `/i/{slug}`, plus panel Super Admin; data antar-tenant dipisahkan di backend dan diuji.

Desain dan teks orisinal. Alur pengalaman mengikuti referensi (cover → hero → mempelai → acara → galeri → hadiah → RSVP/ucapan → penutup), tanpa menyalin kode, teks, atau aset situs referensi. Semua nama, foto, rekening, dan teks di data contoh bersifat fiktif.

> **Status verifikasi.** Lingkungan tempat kode ini ditulis tidak memiliki .NET SDK dan tidak bisa mengunduh paket, jadi **kode backend Fase 1–2 dan seluruh tes C# belum pernah dikompilasi/dijalankan di sini**, dan frontend belum di-build. Yang sudah diperiksa: sintaks seluruh JS/JSX (0 galat), impor relatif dan ekspor, JSON konfigurasi, dan 8 tes `format.js`. Pemeriksaan pertama yang sebenarnya adalah `dotnet test` dan `npm run build` (bagian 5). Bila ada galat kompilasi kecil, kirimkan pesan galatnya.

## 0. Fase 1 dan 2: apa yang ada

- **Peran**: `SuperAdmin` (pengelola platform) dan `CustomerAdmin` (pemilik tenant). Pendaftaran mandiri di `/register`.
- **Multi-undangan**: satu tenant punya banyak undangan; alamat publik `/i/{slug}` (+ `?to=Nama` atau `?g=token`).
- **Siklus hidup**: Draft → Published → Disabled → Archived (restore ke Draft). Halaman publik hanya melayani `Published` milik tenant aktif.
- **Isolasi tenant berlapis** (bagian 1a), diuji di `TenantScopeTests` (level EF) dan `TenantIsolationTests` (level HTTP).
- **Panel Super Admin** `/platform`: ringkasan, daftar tenant (tangguhkan/aktifkan), log audit.
- **Belum ada**: penyedia pembayaran asli, domain khusus (sisa Fase 3).

### Fase 3a: paket, batas, transaksi (penyedia tiruan)
- **Paket** (`free`, `basic`, `premium` sebagai contoh; harga dan batas bebas diubah Super Admin di panel Platform > Paket). Batas undangan, tamu per undangan, foto per undangan, dan akses template/tema premium **diperiksa di backend** (`409` + `code: plan_limit`), bukan hanya disembunyikan di UI.
- **Langganan**: paket efektif = langganan aktif yang belum berakhir, selain itu `free`. Berakhir = batas turun ke paket gratis untuk penambahan baru; data dan undangan yang sudah terbit tidak dihapus.
- **Checkout dan transaksi**: harga selalu dari server. Status pesanan berubah **hanya** lewat notifikasi penyedia yang lolos verifikasi tanda tangan, nominal cocok, dan belum pernah diproses (idempotent). Pesanan lunas tidak bisa dibuka kembali notifikasi susulan.
- **Penyedia tiruan** (`Payments__Provider=mock`) untuk pengembangan: halaman `/app/bayar/{id}` memiliki tombol "Simulasikan bayar berhasil", yang membuat backend memproses notifikasi bertanda tangan lewat jalur yang sama dengan webhook asli. Backend menolak start dengan penyedia tiruan di luar Development kecuali `Payments__AllowMockInProduction=true`. Penyedia asli cukup mengimplementasikan `IPaymentProvider` (`Services/Payments.cs`) dan mendaftarkannya di `Program.cs`; logika langganan tidak berubah.
- **Panel Platform**: Paket (CRUD), Transaksi (filter, cari, unduh CSV), Laporan (pendapatan total, per paket, per bulan).
- Template/tema bawaan `jawa`, `zine`, dan tema soga-gold, gunungan-mono, newsprint-pop, riso-duo ditandai premium (hanya untuk database baru; di database lama atur lewat panel katalog).
- **Skema berubah**: database dari Fase 2 perlu di-reset sekali (`docker compose down -v && docker compose up -d`).

### Fase 2: template, tema, versi terbit

- **Template** menentukan *susunan dan jenis bagian* (hero, kutipan, mempelai, cerita, acara, galeri, hadiah, RSVP, penutup) beserta *varian* tiap bagian (mis. hero `overlay|split|minimal`). **Tema** menentukan *tampilan*: warna, huruf, sudut, bentuk tombol, ornamen. Seed awal (orisinal): template Classic, Floral, Modern Minimal, Traditional, **Javanese** dan 8 tema. Entri bawaan yang belum ada ditambahkan otomatis saat start (tanpa menimpa suntingan Super Admin).
- **Animasi dari tema**: token `motion` (`none|fade|rise|zoom|blur|stamp`, animasi muncul saat scroll) dan `coverEffect` (`slide|fade|split|wipe`, efek buka cover) hanya memilih dari daftar putih; implementasinya CSS bawaan dan menghormati `prefers-reduced-motion`. Ornamen `gunungan` dan hero `framed` (bingkai lengkung + monogram) adalah gambar orisinal, terinspirasi nuansa Jawa, bukan salinan situs mana pun.
- **Tamu dan WhatsApp**: halaman Tamu punya tombol **Teks WhatsApp** untuk mengedit pesan undangan. Penanda `{nama}`, `{kelompok}`, `{mempelai}`, `{tautan}` diganti otomatis per tamu, ada pratinjau langsung dan tombol kembali ke bawaan. Tombol WhatsApp di tiap baris membuka chat ke nomor tamu; tamu tanpa nomor memakai "Bagikan ke WA" (pilih kontak sendiri). Teks pesan disimpan di peramban admin (per undangan), bukan di server.
- **Template "Zine / Poster"** (`zine`, tema `newsprint-pop` dan `riso-duo`): gaya poster cetak anti-mainstream — hero huruf raksasa dengan pita teks berjalan, foto duotone dan stiker tanggal, kutipan besar bergaris stabilo, polaroid miring, cerita berbentuk tracklist, acara berbentuk tiket sobek, galeri kolase. Token tema baru `surface` (`soft|flat|brutal`) mengatur garis tebal dan bayangan keras. Pratinjau di `/preview/template/zine`; pilih lewat tab "Tampilan". Seed menambahkannya ke database lama otomatis (tanpa reset).
- **Tanpa kode bebas**: template dan tema hanyalah data (JSON) yang divalidasi dengan daftar putih (`Services/DesignRules.cs`): jenis bagian + varian, warna `#RRGGBB`, font dari daftar, enum. Frontend memetakan `type`+`variant` ke komponen bawaan dan token ke variabel CSS (`lib/theme.js`), dan mengabaikan nilai di luar daftar putih. Tidak ada HTML/CSS/JS dari data.
- **Versi template tidak bisa diubah**: perubahan = versi baru. Undangan tetap di versi yang dicatat sampai customer memilih *Pilih versi terbaru* lalu menerbitkan ulang. Menarik versi / mengarsipkan template hanya menyembunyikannya dari pilihan baru.
- **Draft vs terbit**: customer mengedit *draft*. Saat menerbitkan, backend membuat **snapshot beku** (isi + desain final + token tema) di `invitation_publications`; halaman publik hanya membaca snapshot terbaru. Mengedit draft, template, atau tema tidak mengubah undangan yang tayang sampai **Terbitkan perubahan**. Hash isi dipakai untuk menandai "ada perubahan yang belum diterbitkan". 20 terbitan terakhir disimpan.
- **Customer**: tab **Tampilan** (pilih template dengan pratinjau, tema, penimpaan warna, aktif/nonaktif + judul + opsi per bagian), **Pratinjau draft** (`/app/invitations/{id}/preview`), pratinjau katalog publik (`/preview/template/{key}`).
- **Super Admin**: menu **Template** (buat, ubah, arsipkan, versi baru, tarik versi) dan **Tema** (buat, ubah, arsipkan, pratinjau langsung).
- Yang tetap dibaca langsung (bukan snapshot): data tamu dan RSVP/ucapan, moderasi ucapan.
- Keterbatasan: foto yang dihapus dari galeri sebelum terbit ulang akan rusak di halaman tayang (file sudah terhapus); label premium pada template/tema dibatasi oleh paket (Fase 3a).

> **Database lama tidak kompatibel.** Skema berubah (Fase 2 menambah tabel katalog/desain/terbitan, dan `EnsureCreated` tidak menambah tabel ke database yang sudah ada). Bila Anda sudah menjalankan versi sebelumnya: `docker compose down -v && docker compose up -d` lalu jalankan ulang backend (backend akan berhenti dengan pesan jelas jika menemukan skema lama).

---

## 1. Arsitektur dan keputusan teknis

```
Tamu / Admin (browser)
        │  HTTPS
        ▼
 Vercel ── React 19 + Vite (SPA)  ──── fetch JSON ────►  .NET 10 Web API  ──► PostgreSQL (Neon/Supabase/lokal)
                                                              │
                                                              └──► Object storage S3-compatible (Cloudflare R2)
```

| Keputusan | Pilihan | Alasan |
|---|---|---|
| Database | **PostgreSQL** (EF Core + Npgsql) | Relasional cocok untuk tamu↔RSVP↔ucapan, ada tier gratis terkelola (Neon, Supabase), mudah dijalankan lokal lewat Docker. |
| Penyimpanan foto/musik | **Cloudflare R2** (S3-compatible) lewat `IPhotoStorage` | Tanpa biaya egress, CDN bawaan, gratis untuk skala undangan. Disk PaaS bersifat sementara, jadi foto tidak boleh disimpan di sana. Provider `Local` disediakan untuk pengembangan. Bisa diganti ke AWS S3/Backblaze/MinIO tanpa ubah kode (hanya konfigurasi). |
| Auth | JWT Bearer, kebijakan `Customer`/`SuperAdmin`, hash sandi BCrypt | Sederhana untuk SPA + API terpisah domain. Token disimpan di `sessionStorage` (hilang saat tab ditutup). |
| Personalisasi tamu | `?g=<token>` (tautan personal dari CMS) dan `?to=Nama+Tamu` (tautan umum) | `g` diambil dari server sehingga nama dan kuota tamu tidak bisa dipalsukan; `to` untuk tautan massal. |
| Skema database | `EnsureCreated` untuk memulai cepat, `Migrate` untuk produksi | Lihat bagian 6. |
| Styling | CSS biasa dengan design token | Tanpa dependensi UI tambahan; ganti warna/font di `:root`. |

### 1a. Isolasi tenant (backend, bukan hanya UI)

1. **Identitas dari server**: tenant berasal dari claim `tid` di token, lalu `TenantScopeFilter` memeriksa ulang keanggotaan dan status tenant di DB pada setiap request (tenant ditangguhkan → `403` seketika, walau token belum kedaluwarsa). Request tidak pernah membawa TenantId.
2. **Filter rute**: `InvitationScopeFilter` memastikan `{invitationId}` milik tenant; selain itu `404`.
3. **EF global query filter** pada semua entitas milik tenant (`TenantId == scope`), *fail-closed*: tanpa scope hasilnya kosong. Id tebakan tidak menemukan apa pun.
4. **Guard `SaveChanges`**: mengisi TenantId otomatis, menolak mengubah TenantId, dan menolak tulis lintas tenant (`TenantViolationException`).
5. **Database**: tabel anak punya foreign key komposit `(InvitationId, TenantId)` → `invitations(Id, TenantId)`, jadi baris yang menunjuk undangan tenant lain ditolak oleh PostgreSQL sendiri.
6. **Publik**: DTO publik tidak memuat data internal; token tamu hanya berlaku di undangannya.

Kompromi: slug bersifat unik se-platform sehingga pemeriksaan unik sengaja melewati filter (hanya mengembalikan boolean). Super Admin tidak punya akses `/api/app/**` (hanya `/api/platform/**`).

### Perlindungan spam dan penyalahgunaan
- Rate limiting bawaan ASP.NET: login 5/menit/IP, kirim RSVP 8 per 10 menit/IP, unggah 60/menit, global 240/menit.
- Honeypot pada form RSVP (field `website` tersembunyi), validasi panjang dan format di server, RSVP di-upsert (tidak menumpuk duplikat), ucapan identik dari nama yang sama diabaikan.
- Moderasi ucapan: tampil langsung (default) atau menunggu persetujuan (`Moderation__AutoApproveWishes=false`). Admin dapat menyembunyikan/menghapus.
- Unggahan diverifikasi lewat magic bytes (bukan ekstensi/Content-Type), ukuran dibatasi (8 MB gambar, 10 MB MP3), nama file diacak, SVG ditolak.
- URL dari admin divalidasi hanya `http(s)` (atau path `/uploads/…`), mencegah `javascript:` pada tautan; frontend menyaring ulang sebelum merender `href`.
- CSV ekspor dilindungi dari formula injection. Header keamanan dasar dan HSTS di produksi. Pesan login sama untuk email salah maupun sandi salah.

---

## 2. Struktur folder

```
wedding-invitation/
├─ README.md
├─ docker-compose.yml              # PostgreSQL untuk lokal
├─ docs/API.md                     # Dokumentasi endpoint
├─ backend/
│  ├─ .env.example                 # Contoh environment (tanpa rahasia)
│  ├─ Dockerfile
│  ├─ schema.sql                   # Skema PostgreSQL referensi
│  ├─ WeddingApi/
│  │  ├─ Program.cs                # DI, JWT, CORS, rate limit, pipeline
│  │  ├─ appsettings*.json
│  │  ├─ Models/Entities.cs
│  │  ├─ Data/{AppDbContext,SeedData}.cs
│  │  ├─ Dtos/Dtos.cs              # Kontrak API + validasi
│  │  ├─ Services/{Helpers,TokenService,PhotoStorage}.cs
│  │  └─ Controllers/              # Public, Auth, AppInvitations, AppContent, AppMedia, AppGuests(+Responses), Platform
│  └─ WeddingApi.Tests/            # xUnit
└─ frontend/
   ├─ package.json  vite.config.js  vercel.json  .env.example  index.html
   └─ src/
      ├─ main.jsx  App.jsx
      ├─ lib/{api,auth,format,image,sample}.js(x)  (+ format.test.js)
      ├─ hooks/hooks.js            # useAsync, useCountdown, useMusic, useReveal
      ├─ components/invitation/    # Cover, Sections, RsvpSection, Chrome
      ├─ components/admin/         # Shell, ui, ResourceManager
      ├─ pages/InvitationPage.jsx
      ├─ pages/{auth,app,platform}/ # Login/Register; CustomerApp (undangan + isi); PlatformApp (Super Admin)
      └─ styles/{invitation,admin}.css
```

---

## 3. Skema database

Ringkasan relasi (DDL lengkap di `backend/schema.sql`):

```
admin_users(Id, Email*, PasswordHash)
wedding_settings(Id=1, nama/foto/teks mempelai, musik, zona waktu)
events(Id, Title, EventDate, StartTime, EndTime?, VenueName, Address, MapUrl?, SortOrder)
story_items(Id, Title, DateLabel, Body, SortOrder)
photos(Id, Url, StorageKey, Caption?, SortOrder)
gift_accounts(Id, Bank, AccountNumber, AccountHolder, SortOrder)
guests(Id, Name, Slug*, Phone?, Group?, MaxGuests)
rsvps(Id, GuestId? → guests [unik, CASCADE], Name, Attending, GuestCount)
wishes(Id, GuestId? → guests [SET NULL], Name, Message, Status[Pending|Approved|Hidden])
```

Tanggal acara disimpan sebagai tanggal + jam lokal, ditambah `UtcOffsetMinutes` pada pengaturan (WIB = 420). API menghitung `startsAtUtc` untuk hitung mundur dan tautan kalender, sehingga tampilan jam tidak bergantung zona waktu perangkat tamu.

---

## 4. Menjalankan secara lokal

Prasyarat: **.NET SDK 10**, **Node.js 20+** (disarankan 22), **Docker** (untuk PostgreSQL).

### Opsi cepat: lihat tampilan tanpa backend
```bash
cd frontend
npm install
echo "VITE_USE_SAMPLE=true" > .env.local
npm run dev          # http://localhost:5173/?to=Deni+Uty
```
Mode ini memakai data contoh bawaan (`src/lib/sample.js`); RSVP/ucapan hanya tersimpan di memori. Halaman admin memerlukan backend.

### Penuh: frontend + backend
```bash
# 1. Database
docker compose up -d

# 2. Backend (terminal 1)
cd backend/WeddingApi
dotnet run --urls http://localhost:5080
#   Akun lokal (appsettings.Development.json, khusus dev):
#     Super Admin : superadmin@example.com / ganti-password-super-123
#     Customer    : demo@example.com / demo-password-123   (undangan contoh: /i/laras-bima)
#   Dokumentasi interaktif: http://localhost:5080/scalar

# 3. Frontend (terminal 2)
cd frontend
npm install
cp .env.example .env.local        # VITE_API_URL=http://localhost:5080
npm run dev
```
- Beranda: `http://localhost:5173/` · Undangan contoh: `http://localhost:5173/i/laras-bima?to=Deni+Uty`
- Tautan personal tamu contoh: lihat log backend ("Tautan tamu contoh: /?g=…") atau menu **Tamu & Tautan** di CMS.
- CMS customer: `http://localhost:5173/app` (atau daftar di `/register`) · Super Admin: login lalu otomatis ke `/platform`

Saat pertama dijalankan, backend membuat tabel, katalog awal (4 template, 6 tema), Super Admin, tenant demo, dan undangan contoh yang sudah diterbitkan (`Seed__SampleData=true`).

---

## 5. Pengujian

```bash
# Backend (xUnit): slug acak, deteksi tipe file, konversi zona waktu acara, validasi URL, konversi connection string
cd backend && dotnet test

# Frontend (Vitest): format tanggal/jam, sanitasi nama tamu, URL aman, hitung mundur, tautan kalender/WhatsApp
cd frontend && npm test
```
Belum ada tes integrasi API maupun e2e. Kandidat berikutnya: `WebApplicationFactory<Program>` dengan PostgreSQL via Testcontainers (kelas `Program` sudah dibuat `partial` untuk itu) dan Playwright untuk alur RSVP.

Checklist uji manual yang disarankan: buka `/?to=…` dan `/?g=…`; tombol Buka Undangan menyalakan musik; kirim RSVP hadir/tidak hadir; kirim >8 RSVP dalam 10 menit (harus kena 429); ucapan muncul/tersembunyi sesuai moderasi; unggah JPG, PNG, dan file `.exe` yang diganti nama `.jpg` (harus ditolak); login salah 6 kali (429); tampilan di lebar 360 px dan ≥1280 px.

---

## 6. Database: EnsureCreated vs Migrasi

Default `Database__Mode=EnsureCreated` membuat tabel otomatis bila belum ada, praktis untuk memulai. Untuk produksi jangka panjang gunakan migrasi EF agar perubahan skema terlacak:

```bash
dotnet tool install --global dotnet-ef
cd backend/WeddingApi
dotnet ef migrations add Initial
# set Database__Mode=Migrate pada environment
```
Bila database sudah dibuat oleh `EnsureCreated`, kosongkan dulu (atau buat database baru) sebelum beralih ke `Migrate`, karena keduanya tidak boleh dipakai bergantian pada database yang sama.

---

## 7. Deployment

Urutan yang disarankan: database → penyimpanan foto → backend → frontend → perbarui CORS.

### a. PostgreSQL (contoh: Neon)
Buat project, salin connection string `postgres://…`. Backend menerima format URL ini langsung (`ConnectionStrings__Default`).

### b. Cloudflare R2
1. Buat bucket, aktifkan akses publik (domain `r2.dev` atau domain kustom) → itu `Storage__S3__PublicBaseUrl`.
2. Buat API token (Object Read & Write) → `AccessKey` dan `SecretKey`.
3. `Storage__S3__ServiceUrl` = `https://<ACCOUNT_ID>.r2.cloudflarestorage.com`.

### c. Backend .NET (Docker)
`backend/Dockerfile` siap dipakai di Render, Railway, Fly.io, Azure Container Apps/App Service, dll. Contoh di Render: Web Service → *Docker*, root directory `backend`, port otomatis dari `PORT`.

Isi environment variable sesuai `backend/.env.example`. Minimum:
```
ASPNETCORE_ENVIRONMENT=Production
ConnectionStrings__Default=postgres://…
Jwt__Key=<openssl rand -base64 48>
Cors__AllowedOrigins__0=https://<domain-frontend>
Seed__AdminEmail=<email Super Admin>
Seed__AdminPassword=<sandi kuat ≥10 karakter>
Storage__Provider=S3  (+ Storage__S3__*)
```
Cek `https://<api>/health`. Setelah login pertama, ganti sandi di menu **Akun** lalu kosongkan `Seed__AdminPassword`; set `Seed__SampleData=false`. Backend menolak start di Production bila `Jwt__Key` masih kunci contoh atau kurang dari 32 karakter.

Alternatif tanpa Docker: `dotnet publish -c Release` lalu jalankan `WeddingApi.dll` di host mana pun yang mendukung .NET 10 (Azure App Service, VPS + Nginx, dsb.).

### d. Frontend ke Vercel
1. Import repositori di Vercel, **Root Directory = `frontend`** (Framework: Vite terdeteksi otomatis; `vercel.json` sudah memuat rewrite SPA agar `/app`, `/platform`, `/i/…` dan `/?g=…` tidak 404 saat di-refresh).
2. Environment Variable: `VITE_API_URL=https://<url-backend>` (tanpa garis miring akhir). Jangan set `VITE_USE_SAMPLE`.
3. Deploy, lalu tambahkan URL Vercel ke `Cors__AllowedOrigins__0` di backend dan restart backend.
4. Opsional: domain kustom di Vercel; tambahkan juga ke daftar CORS.

---

## 8. Yang perlu dikonfigurasi sebelum dipakai

- [ ] Ganti `Jwt__Key`, sandi admin awal, dan kredensial database/R2 lewat environment (jangan commit).
- [ ] Isi data asli lewat CMS: mempelai, teks, acara (tanggal, jam, peta), cerita, foto, rekening, musik. Set `Seed__SampleData=false` bila ingin database kosong sejak awal.
- [ ] Ubah tag `og:title`/`og:description` di `frontend/index.html` agar pratinjau tautan WhatsApp memuat nama pasangan Anda.
- [ ] Pastikan Anda berhak memakai lagu yang diunggah sebagai musik latar.
- [ ] Putuskan moderasi ucapan (`Moderation__AutoApproveWishes`).
- [ ] Atur zona waktu acara (WIB/WITA/WIT) di **Mempelai & Teks**.
- [ ] Sebelum produksi, pertimbangkan beralih ke migrasi EF (bagian 6).

## 9. Asumsi dan keterbatasan

- Satu pengguna per tenant (peran Owner); belum ada undangan anggota tim atau pemulihan sandi via email.
- Draft dipratinjau di CMS (butuh login), bukan lewat tautan publik.
- Batas pemakaian masih konfigurasi global, belum per paket.
- Token admin di `sessionStorage` rentan jika ada celah XSS; alternatifnya cookie `httpOnly` + proteksi CSRF, yang butuh domain frontend/API satu situs. Frontend mengeluarkan konten pengguna hanya lewat React (otomatis di-escape) dan tidak memakai `dangerouslySetInnerHTML`.
- Pembatas laju bersifat per instans (memori). Bila backend dijalankan lebih dari satu instans, gunakan pembatas terdistribusi atau batasi di CDN/WAF.
- `ForwardedHeaders` mempercayai semua proxy agar IP klien benar di balik PaaS; persempit jika host Anda mendukungnya.
- Pratinjau tautan (Open Graph) bersifat statis karena frontend adalah SPA. Pratinjau dinamis per tamu butuh fungsi server di Vercel.
- Undangan bukan rahasia kriptografis: `?to=` hanya menampilkan nama di layar, dan siapa pun yang memegang tautan personal (`?g=`) dapat membukanya. Token `g` tidak bisa ditebak; gunakan **Tautan baru** di CMS bila sebuah tautan bocor.
- Versi paket NuGet memakai rentang mengambang (`10.*`, `4.*`, `2.*`) karena belum diverifikasi di sini; kunci versi setelah build pertama berhasil.
- Antarmuka berbahasa Indonesia; belum ada i18n.

## 10. Lanjutan yang bisa diminta

Sisa Fase 3 (penyedia pembayaran asli, domain khusus, pemberian paket manual). Selain itu:

Bagian yang sengaja belum dibuat agar isi tetap fokus: (1) migrasi EF awal + CI GitHub Actions, (2) tes integrasi API dan e2e Playwright, (3) pratinjau Open Graph dinamis per tamu lewat Vercel function, (4) multi-admin dengan peran, (5) tema warna yang bisa dipilih dari CMS.
