import { useRef, useState } from 'react';
import { admin, assetUrl } from '../../lib/api.js';
import { useAsync } from '../../hooks/hooks.js';
import { resizeImage } from '../../lib/image.js';
import { ErrorBox, Loading, Notice, PageHeader } from '../../components/admin/ui.jsx';
import { useInvBase } from '../../lib/invitationCtx.js';

export default function GalleryPage() {
  const base = useInvBase();
  const { data, error, loading, reload, setData } = useAsync((s) => admin.get(`${base}/photos`, s), [base]);
  const [uploads, setUploads] = useState([]); // { name, status: 'uploading'|'done'|'error', message }
  const [flash, setFlash] = useState({ kind: 'ok', text: '' });
  const inputRef = useRef(null);

  const onFiles = async (e) => {
    const files = [...(e.target.files || [])];
    e.target.value = '';
    if (!files.length) return;
    setUploads(files.map((f) => ({ name: f.name, status: 'uploading' })));
    // Berurutan agar urutan galeri mengikuti urutan pilihan & server tidak kewalahan.
    for (let i = 0; i < files.length; i += 1) {
      const patch = (p) => setUploads((u) => u.map((x, idx) => (idx === i ? { ...x, ...p } : x)));
      try {
        const small = await resizeImage(files[i]);
        await admin.upload(`${base}/photos`, small);
        patch({ status: 'done' });
      } catch (err) { patch({ status: 'error', message: err.message }); }
    }
    reload();
  };

  const move = async (index, dir) => {
    const next = [...data];
    const j = index + dir;
    if (j < 0 || j >= next.length) return;
    [next[index], next[j]] = [next[j], next[index]];
    setData(next); // optimistis
    try { await admin.put(`${base}/photos/reorder`, { ids: next.map((p) => p.id) }); }
    catch (err) { setFlash({ kind: 'error', text: err.message }); reload(); }
  };

  const saveCaption = async (photo, caption) => {
    if ((photo.caption || '') === caption.trim()) return;
    try { await admin.put(`${base}/photos/${photo.id}`, { caption }); setFlash({ kind: 'ok', text: 'Keterangan tersimpan.' }); }
    catch (err) { setFlash({ kind: 'error', text: err.message }); }
  };

  const remove = async (photo) => {
    if (!window.confirm('Hapus foto ini dari galeri?')) return;
    try { await admin.del(`${base}/photos/${photo.id}`); reload(); }
    catch (err) { setFlash({ kind: 'error', text: err.message }); }
  };

  return (
    <>
      <PageHeader title="Galeri">
        <button type="button" className="adm-btn primary" onClick={() => inputRef.current?.click()}>Unggah foto</button>
        <input ref={inputRef} type="file" multiple accept="image/jpeg,image/png,image/webp" hidden onChange={onFiles} />
      </PageHeader>
      <p className="adm-muted">Foto diperkecil otomatis (maks 1920 px) sebelum diunggah. Gunakan tombol panah untuk mengatur urutan.</p>
      <Notice kind={flash.kind}>{flash.text}</Notice>

      {uploads.length > 0 && (
        <ul className="adm-upload-list" aria-live="polite">
          {uploads.map((u, i) => (
            <li key={i} className={u.status}>
              {u.name} — {u.status === 'uploading' ? 'mengunggah…' : u.status === 'done' ? 'selesai' : `gagal: ${u.message}`}
            </li>
          ))}
        </ul>
      )}

      {loading && <Loading />}
      {error && <ErrorBox error={error} onRetry={reload} />}
      {data && data.length === 0 && <p className="adm-muted">Belum ada foto.</p>}
      <div className="adm-photo-grid">
        {data?.map((p, i) => (
          <figure key={p.id} className="adm-photo">
            <img src={assetUrl(p.url)} alt={p.caption || `Foto ${i + 1}`} loading="lazy" />
            <input type="text" defaultValue={p.caption || ''} maxLength={200} placeholder="Keterangan (opsional)"
              aria-label={`Keterangan foto ${i + 1}`} onBlur={(e) => saveCaption(p, e.target.value)} />
            <div className="row">
              <button type="button" className="adm-btn sm" onClick={() => move(i, -1)} disabled={i === 0} aria-label="Geser ke awal">&uarr;</button>
              <button type="button" className="adm-btn sm" onClick={() => move(i, 1)} disabled={i === data.length - 1} aria-label="Geser ke akhir">&darr;</button>
              <button type="button" className="adm-btn sm danger" onClick={() => remove(p)}>Hapus</button>
            </div>
          </figure>
        ))}
      </div>
    </>
  );
}
