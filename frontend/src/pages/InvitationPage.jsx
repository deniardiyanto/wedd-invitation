import { useMemo } from 'react';
import { useParams, useSearchParams } from 'react-router-dom';
import { publicApi } from '../lib/api.js';
import { sanitizeGuestName } from '../lib/format.js';
import { useAsync } from '../hooks/hooks.js';
import InvitationView from '../components/invitation/InvitationView.jsx';

export default function InvitationPage() {
  const { slug } = useParams();
  const [params] = useSearchParams();
  // /i/:slug adalah alamat undangan. ?g=<token> : tautan personal dari CMS (nama diambil dari server, tak bisa dipalsukan).
  // ?to=Nama+Tamu : nama bebas untuk tautan umum (disanitasi; React meng-escape saat render).
  const token = (params.get('g') || '').trim();
  const toName = useMemo(() => sanitizeGuestName(params.get('to')), [params]);

  const { data, error, loading, reload } = useAsync((signal) => publicApi.invitation(slug, token, signal), [slug, token]);

  if (loading) return <main className="state-screen" aria-busy="true"><p className="script big">Memuat undangan…</p></main>;
  if (error || !data) {
    return (
      <main className="state-screen" role="alert">
        <h1 className="script">Undangan belum dapat dimuat</h1>
        <p>{error?.message || 'Terjadi kesalahan.'}</p>
        <button type="button" className="btn" onClick={reload}>Coba lagi</button>
      </main>
    );
  }
  return <InvitationView data={data} slug={slug} token={token} toName={toName} />;
}
