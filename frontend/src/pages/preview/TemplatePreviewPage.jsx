import { useMemo } from 'react';
import { Link, useParams, useSearchParams } from 'react-router-dom';
import { publicApi } from '../../lib/api.js';
import { defaultOptions } from '../../lib/designConstants.js';
import { sampleInvitation } from '../../lib/sample.js';
import { useAsync } from '../../hooks/hooks.js';
import InvitationView from '../../components/invitation/InvitationView.jsx';

/** Pratinjau katalog: template + tema dengan data contoh (fiktif). Publik, tanpa login, tanpa data customer. */
export default function TemplatePreviewPage() {
  const { key } = useParams();
  const [params, setParams] = useSearchParams();
  const { data: catalog, error, loading, reload } = useAsync((s) => publicApi.catalog(s), []);

  const tpl = catalog?.templates.find((t) => t.key === key);
  const themeKey = params.get('theme') || tpl?.defaultThemeKey;
  const theme = catalog?.themes.find((t) => t.key === themeKey) || catalog?.themes[0];

  const data = useMemo(() => {
    if (!tpl || !theme) return null;
    return {
      ...sampleInvitation,
      guest: null,
      design: {
        template: { key: tpl.key, name: tpl.name, version: tpl.version },
        theme: { key: theme.key, name: theme.name, tokens: theme.tokens },
        sections: tpl.sections.filter((s) => s.defaultEnabled)
          .map((s) => ({ type: s.type, variant: s.variant, title: null, options: defaultOptions(s.type) })),
      },
    };
  }, [tpl, theme]);

  if (loading) return <main className="state-screen" aria-busy="true"><p className="script big">Memuat pratinjau…</p></main>;
  if (error) {
    return (
      <main className="state-screen" role="alert">
        <h1 className="script">Pratinjau belum dapat dimuat</h1>
        <p>{error.message}</p>
        <button type="button" className="btn" onClick={reload}>Coba lagi</button>
      </main>
    );
  }
  if (!tpl || !data) {
    return (
      <main className="state-screen" role="alert">
        <h1 className="script">Template tidak ditemukan</h1>
        <p>Template ini mungkin sudah diarsipkan.</p>
        <Link className="btn" to="/">Kembali</Link>
      </main>
    );
  }

  return (
    <>
      <div className="tpl-bar" role="toolbar" aria-label="Pilih tema pratinjau">
        <strong>{tpl.name} · v{tpl.version}</strong>
        <span aria-hidden="true">|</span>
        {catalog.themes.map((t) => (
          <button key={t.key} type="button" aria-pressed={t.key === theme.key} onClick={() => setParams({ theme: t.key })}>{t.name}</button>
        ))}
      </div>
      <InvitationView key={`${tpl.key}-${theme.key}`} data={data} preview />
    </>
  );
}
