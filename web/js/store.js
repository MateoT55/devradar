// Per-device reading state in localStorage. Every access is guarded: private mode or a full disk must not break the site.

const KEY = 'devradar:v1';
const empty = () => ({ version: 1, read: {}, saved: {}, hidden: {}, theme: 'auto' });

let cache = null;

function load() {
  if (cache) return cache;
  try {
    const raw = localStorage.getItem(KEY);
    cache = raw ? sanitize(JSON.parse(raw)) : empty();
  } catch {
    cache = empty();
  }
  return cache;
}

function persist() {
  try {
    localStorage.setItem(KEY, JSON.stringify(cache));
    return true;
  } catch {
    return false;
  }
}

const isId = (id) => typeof id === 'string' && /^[0-9a-f]{12}$/.test(id);

function sanitize(data) {
  const out = empty();
  if (!data || typeof data !== 'object') return out;
  for (const bucket of ['read', 'hidden']) {
    for (const [id, ts] of Object.entries(data[bucket] ?? {})) if (isId(id)) out[bucket][id] = Number(ts) || Date.now();
  }
  for (const [id, item] of Object.entries(data.saved ?? {})) {
    if (!isId(id) || !item || typeof item !== 'object') continue;
    out.saved[id] = {
      id,
      date: String(item.date ?? ''),
      title: String(item.title ?? ''),
      url: String(item.url ?? ''),
      section: String(item.section ?? ''),
      level: String(item.level ?? ''),
      sourceName: String(item.sourceName ?? ''),
      whatHappened: item.whatHappened == null ? null : String(item.whatHappened),
      savedAt: Number(item.savedAt) || Date.now(),
    };
  }
  if (['auto', 'light', 'dark'].includes(data.theme)) out.theme = data.theme;
  return out;
}

export const store = {
  isRead: (id) => Boolean(load().read[id]),
  isSaved: (id) => Boolean(load().saved[id]),
  isHidden: (id) => Boolean(load().hidden[id]),
  toggleRead(id) {
    const s = load();
    if (s.read[id]) delete s.read[id]; else s.read[id] = Date.now();
    return persist();
  },
  toggleHidden(id) {
    const s = load();
    if (s.hidden[id]) delete s.hidden[id]; else s.hidden[id] = Date.now();
    return persist();
  },
  toggleSaved(item, date) {
    const s = load();
    if (s.saved[item.id]) delete s.saved[item.id];
    else s.saved[item.id] = {
      id: item.id, date, title: item.title, url: item.url, section: item.section, level: item.level,
      sourceName: item.source?.name ?? item.sourceName ?? '', whatHappened: item.whatHappened ?? null, savedAt: Date.now(),
    };
    return persist();
  },
  saved: () => Object.values(load().saved).sort((a, b) => b.savedAt - a.savedAt),
  theme: () => load().theme,
  setTheme(theme) {
    load().theme = theme;
    return persist();
  },
  exportJson: () => JSON.stringify({ app: 'devradar', exportedAt: new Date().toISOString(), ...load() }, null, 2),
  /** Merges an exported file. Returns the number of entries imported, or throws with a readable message. */
  importJson(text) {
    let parsed;
    try { parsed = JSON.parse(text); } catch { throw new Error('El archivo no es un JSON válido.'); }
    if (!parsed || parsed.app !== 'devradar') throw new Error('El archivo no parece una exportación de DevRadar.');
    const incoming = sanitize(parsed);
    const s = load();
    Object.assign(s.read, incoming.read);
    Object.assign(s.hidden, incoming.hidden);
    Object.assign(s.saved, incoming.saved);
    if (!persist()) throw new Error('No se pudo guardar en este navegador (¿modo privado o sin espacio?).');
    return Object.keys(incoming.read).length + Object.keys(incoming.hidden).length + Object.keys(incoming.saved).length;
  },
  _reset() { cache = null; },
};
