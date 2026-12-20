import { sampleInvitation, sampleWishes } from './sample.js';

const API_URL = (import.meta.env.VITE_API_URL || '').replace(/\/$/, '');
export const USE_SAMPLE = import.meta.env.VITE_USE_SAMPLE === 'true';

/** URL relatif dari backend ("/uploads/…") dijadikan absolut; data:/http(s) dibiarkan. */
export const assetUrl = (u) => (!u ? '' : /^(https?:|data:|blob:)/.test(u) ? u : API_URL + u);

export class ApiError extends Error {
  constructor(status, message, fields = {}) {
    super(message);
    this.status = status;
    this.fields = fields; // { namaField: 'pesan' }
  }
}

const TOKEN_KEY = 'wedding_admin_token';
// sessionStorage: token hilang saat tab ditutup. Lihat README untuk trade-off vs cookie httpOnly.
export const tokenStore = {
  get: () => sessionStorage.getItem(TOKEN_KEY),
  set: (t) => sessionStorage.setItem(TOKEN_KEY, t),
  clear: () => sessionStorage.removeItem(TOKEN_KEY),
};

function parseProblem(status, body) {
  const fields = {};
  if (body?.errors && typeof body.errors === 'object') {
    for (const [k, v] of Object.entries(body.errors)) {
      const key = k.replace(/^\$\./, '');
      fields[key.charAt(0).toLowerCase() + key.slice(1)] = Array.isArray(v) ? v[0] : String(v);
    }
  }
  const first = Object.values(fields)[0];
  let message = body?.title || first || 'Terjadi kesalahan. Silakan coba lagi.';
  if (status === 429) message = body?.title || 'Terlalu banyak permintaan. Coba lagi sebentar lagi.';
  if (status >= 500) message = 'Server sedang bermasalah. Coba lagi nanti.';
  const err = new ApiError(status, message, fields);
  err.code = body?.code || null; // mis. "plan_limit"
  return err;
}

async function request(path, { method = 'GET', body, auth = false, form, signal, raw = false } = {}) {
  const headers = {};
  if (auth) {
    const t = tokenStore.get();
    if (t) headers.Authorization = `Bearer ${t}`;
  }
  let payload;
  if (form) payload = form;
  else if (body !== undefined) {
    headers['Content-Type'] = 'application/json';
    payload = JSON.stringify(body);
  }

  let res;
  try {
    res = await fetch(API_URL + path, { method, headers, body: payload, signal });
  } catch (e) {
    if (e.name === 'AbortError') throw e;
    throw new ApiError(0, 'Tidak dapat terhubung ke server. Periksa koneksi internet Anda.');
  }

  if (res.status === 401 && auth) {
    tokenStore.clear();
    window.dispatchEvent(new Event('auth:expired'));
  }
  if (!res.ok) {
    let data = null;
    try { data = await res.json(); } catch { /* bukan JSON */ }
    throw parseProblem(res.status, data);
  }
  if (raw) return res;
  if (res.status === 204) return null;
  return res.json();
}

// ---------- Publik ----------

const delay = (ms) => new Promise((r) => setTimeout(r, ms));
let sampleWishList = [...sampleWishes];

export const publicApi = {
  async invitation(slug, token, signal) {
    if (USE_SAMPLE) { await delay(250); return sampleInvitation; }
    const q = token ? `?g=${encodeURIComponent(token)}` : '';
    return request(`/api/public/i/${encodeURIComponent(slug)}${q}`, { signal });
  },
  catalog: (signal) => request('/api/public/catalog', { signal }),
  async wishes(slug, page = 1, pageSize = 10, signal) {
    if (USE_SAMPLE) {
      await delay(150);
      const items = sampleWishList.slice((page - 1) * pageSize, page * pageSize);
      return { items, total: sampleWishList.length, page, pageSize };
    }
    return request(`/api/public/i/${encodeURIComponent(slug)}/wishes?page=${page}&pageSize=${pageSize}`, { signal });
  },
  async rsvp(slug, payload) {
    if (USE_SAMPLE) {
      await delay(500);
      if (payload.message) {
        sampleWishList = [{ id: Date.now(), name: payload.name, message: payload.message, createdAt: new Date().toISOString() }, ...sampleWishList];
      }
      return { ok: true, wishStatus: payload.message ? 'Approved' : null };
    }
    return request(`/api/public/i/${encodeURIComponent(slug)}/rsvp`, { method: 'POST', body: payload });
  },
};

// ---------- Autentikasi & area login (customer / platform) ----------

export const authApi = {
  login: (email, password) => request('/api/auth/login', { method: 'POST', body: { email, password } }),
  register: (tenantName, email, password) =>
    request('/api/auth/register', { method: 'POST', body: { tenantName, email, password } }),
  me: () => request('/api/auth/me', { auth: true }),
  changePassword: (currentPassword, newPassword) =>
    request('/api/auth/change-password', { method: 'POST', auth: true, body: { currentPassword, newPassword } }),
};

export const admin = {
  get: (path, signal) => request(path, { auth: true, signal }),
  post: (path, body) => request(path, { method: 'POST', auth: true, body }),
  put: (path, body) => request(path, { method: 'PUT', auth: true, body }),
  patch: (path, body) => request(path, { method: 'PATCH', auth: true, body }),
  del: (path) => request(path, { method: 'DELETE', auth: true }),
  upload(path, file, extra = {}) {
    const form = new FormData();
    form.append('file', file);
    Object.entries(extra).forEach(([k, v]) => v != null && form.append(k, v));
    return request(path, { method: 'POST', auth: true, form });
  },
  async download(path, filename) {
    const res = await request(path, { auth: true, raw: true });
    const url = URL.createObjectURL(await res.blob());
    const a = Object.assign(document.createElement('a'), { href: url, download: filename });
    document.body.appendChild(a);
    a.click();
    a.remove();
    URL.revokeObjectURL(url);
  },
};
