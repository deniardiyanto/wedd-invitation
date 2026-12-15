import { useCallback, useEffect, useRef, useState } from 'react';
import { countdownParts } from '../lib/format.js';

/** Memuat data async dengan status loading/error + reload + pembatalan saat unmount. */
export function useAsync(fn, deps) {
  const [state, setState] = useState({ data: null, error: null, loading: true });
  const [tick, setTick] = useState(0);

  useEffect(() => {
    const ctrl = new AbortController();
    setState((s) => ({ ...s, loading: true, error: null }));
    fn(ctrl.signal)
      .then((data) => setState({ data, error: null, loading: false }))
      .catch((error) => {
        if (error?.name === 'AbortError') return;
        setState({ data: null, error, loading: false });
      });
    return () => ctrl.abort();
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [...deps, tick]);

  const reload = useCallback(() => setTick((t) => t + 1), []);
  const setData = useCallback((updater) => setState((s) => ({ ...s, data: typeof updater === 'function' ? updater(s.data) : updater })), []);
  return { ...state, reload, setData };
}

/** Hitung mundur yang diperbarui tiap detik. */
export function useCountdown(targetIso) {
  const target = targetIso ? new Date(targetIso).getTime() : NaN;
  const [now, setNow] = useState(() => Date.now());
  useEffect(() => {
    if (!Number.isFinite(target)) return undefined;
    const id = setInterval(() => setNow(Date.now()), 1000);
    return () => clearInterval(id);
  }, [target]);
  return Number.isFinite(target) ? countdownParts(target, now) : null;
}

/**
 * Musik latar. Browser memblokir autoplay sebelum ada interaksi pengguna, jadi:
 *  - audio TIDAK diputar otomatis saat halaman dimuat;
 *  - start() dipanggil dari klik "Buka Undangan" (gestur pengguna => diizinkan);
 *  - bila tetap diblokir, tombol musik tetap tersedia untuk memutar manual;
 *  - musik dijeda saat tab disembunyikan dan dilanjutkan bila sebelumnya menyala.
 */
export function useMusic(src) {
  const audioRef = useRef(null);
  const resumeRef = useRef(false);
  const [playing, setPlaying] = useState(false);

  useEffect(() => {
    if (!src) return undefined;
    const audio = new Audio(src);
    audio.loop = true;
    audio.preload = 'none';
    const onPlay = () => setPlaying(true);
    const onPause = () => setPlaying(false);
    audio.addEventListener('play', onPlay);
    audio.addEventListener('pause', onPause);
    audioRef.current = audio;

    const onVisibility = () => {
      if (document.hidden) {
        resumeRef.current = !audio.paused;
        audio.pause();
      } else if (resumeRef.current) {
        audio.play().catch(() => {});
        resumeRef.current = false;
      }
    };
    document.addEventListener('visibilitychange', onVisibility);

    return () => {
      document.removeEventListener('visibilitychange', onVisibility);
      audio.removeEventListener('play', onPlay);
      audio.removeEventListener('pause', onPause);
      audio.pause();
      audioRef.current = null;
      setPlaying(false);
    };
  }, [src]);

  const start = useCallback(async () => {
    try { await audioRef.current?.play(); } catch { setPlaying(false); }
  }, []);
  const toggle = useCallback(() => {
    const a = audioRef.current;
    if (!a) return;
    if (a.paused) a.play().catch(() => setPlaying(false));
    else a.pause();
  }, []);

  return { available: Boolean(src), playing, start, toggle };
}

/** Animasi muncul saat di-scroll. Hormati prefers-reduced-motion (CSS menonaktifkan transisi). */
export function useReveal(enabled, dep) {
  useEffect(() => {
    if (!enabled) return undefined;
    const els = document.querySelectorAll('[data-reveal]:not(.in)');
    if (!('IntersectionObserver' in window)) {
      els.forEach((el) => el.classList.add('in'));
      return undefined;
    }
    const io = new IntersectionObserver(
      (entries) => entries.forEach((e) => {
        if (e.isIntersecting) { e.target.classList.add('in'); io.unobserve(e.target); }
      }),
      { threshold: 0.12 },
    );
    els.forEach((el) => io.observe(el));
    return () => io.disconnect();
  }, [enabled, dep]);
}

/** Section yang sedang terlihat (untuk menu bawah). */
export function useActiveSection(ids, enabled) {
  const [active, setActive] = useState(ids[0]);
  useEffect(() => {
    if (!enabled || !('IntersectionObserver' in window)) return undefined;
    const io = new IntersectionObserver(
      (entries) => entries.forEach((e) => e.isIntersecting && setActive(e.target.id)),
      { rootMargin: '-45% 0px -50% 0px' },
    );
    ids.forEach((id) => { const el = document.getElementById(id); if (el) io.observe(el); });
    return () => io.disconnect();
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [enabled, ids.join('|')]);
  return active;
}
