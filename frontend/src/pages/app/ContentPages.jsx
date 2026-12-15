import ResourceManager from '../../components/admin/ResourceManager.jsx';
import { formatEventDate, formatTimeRange } from '../../lib/format.js';
import { useInvBase } from '../../lib/invitationCtx.js';

export function EventsPage() {
  const base = useInvBase();
  return (
    <ResourceManager
      title="Acara" endpoint={`${base}/events`} addLabel="Tambah acara"
      emptyItem={{ title: '', eventDate: '', startTime: '08:00', endTime: '', venueName: '', address: '', mapUrl: '', sortOrder: 1 }}
      fields={[
        { name: 'title', label: 'Nama acara', required: true, max: 100, placeholder: 'Akad Nikah' },
        { name: 'eventDate', label: 'Tanggal', type: 'date', required: true },
        { name: 'startTime', label: 'Jam mulai', type: 'time', required: true, hint: 'Sesuai zona waktu di pengaturan (mis. WIB).' },
        { name: 'endTime', label: 'Jam selesai (opsional)', type: 'time' },
        { name: 'venueName', label: 'Nama tempat', required: true, max: 150 },
        { name: 'address', label: 'Alamat', type: 'textarea', required: true, max: 400 },
        { name: 'mapUrl', label: 'Tautan peta (Google Maps)', type: 'url', max: 500, placeholder: 'https://maps.app.goo.gl/…' },
        { name: 'sortOrder', label: 'Urutan', type: 'number', hint: 'Angka kecil tampil lebih dulu. Hitung mundur memakai acara paling awal.' },
      ]}
      columns={[
        { label: 'Acara', render: (e) => <strong>{e.title}</strong> },
        { label: 'Waktu', render: (e) => `${formatEventDate(e.eventDate)} · ${formatTimeRange(e.startTime, e.endTime, '')}`.trim() },
        { label: 'Tempat', render: (e) => e.venueName },
      ]}
    />
  );
}

export function StoryPage() {
  const base = useInvBase();
  return (
    <ResourceManager
      title="Cerita" endpoint={`${base}/story`} addLabel="Tambah cerita"
      emptyItem={{ title: '', dateLabel: '', body: '', sortOrder: 1 }}
      fields={[
        { name: 'title', label: 'Judul', required: true, max: 100 },
        { name: 'dateLabel', label: 'Waktu (teks bebas)', max: 60, placeholder: '2019' },
        { name: 'body', label: 'Isi cerita', type: 'textarea', required: true, max: 1200 },
        { name: 'sortOrder', label: 'Urutan', type: 'number' },
      ]}
      columns={[
        { label: 'Urutan', render: (s) => s.sortOrder },
        { label: 'Waktu', render: (s) => s.dateLabel },
        { label: 'Judul', render: (s) => <strong>{s.title}</strong> },
      ]}
    />
  );
}

export function GiftsPage() {
  const base = useInvBase();
  return (
    <ResourceManager
      title="Hadiah (Rekening)" endpoint={`${base}/gifts`} addLabel="Tambah rekening"
      emptyItem={{ bank: '', accountNumber: '', accountHolder: '', sortOrder: 1 }}
      fields={[
        { name: 'bank', label: 'Bank / e-wallet', required: true, max: 60 },
        { name: 'accountNumber', label: 'Nomor rekening', required: true, max: 40, hint: 'Hanya huruf, angka, spasi, dan tanda hubung.' },
        { name: 'accountHolder', label: 'Atas nama', required: true, max: 100 },
        { name: 'sortOrder', label: 'Urutan', type: 'number' },
      ]}
      columns={[
        { label: 'Bank', render: (g) => <strong>{g.bank}</strong> },
        { label: 'Nomor', render: (g) => g.accountNumber },
        { label: 'Atas nama', render: (g) => g.accountHolder },
      ]}
    />
  );
}
