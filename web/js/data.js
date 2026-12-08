// Data access. Paths are relative so the site works under /repo-name/ on GitHub Pages.

const memory = new Map();
export const status = { offline: false, fromCache: false };

export class DataError extends Error {
  constructor(message, { notFound = false, offline = false } = {}) {
    super(message);
    this.notFound = notFound;
    this.offline = offline;
  }
}

export async function getJson(path, { fresh = false } = {}) {
  if (!fresh && memory.has(path)) return memory.get(path);
  let response;
  try {
    response = await fetch(path, { cache: 'no-cache' });
  } catch {
    status.offline = true;
    throw new DataError('No hay conexión y este contenido no está guardado en el dispositivo.', { offline: true });
  }
  if (response.headers.get('x-devradar-cache') === 'hit') {
    status.fromCache = true;
    status.offline = true;
  }
  if (response.status === 404) throw new DataError('No se encontró el archivo de datos.', { notFound: true });
  if (response.status === 503 && response.headers.get('x-devradar-cache') === 'miss') {
    status.offline = true;
    throw new DataError('No hay conexión y este contenido no está guardado en el dispositivo.', { offline: true });
  }
  if (!response.ok) throw new DataError(`El servidor respondió ${response.status}.`);
  let data;
  try {
    data = await response.json();
  } catch {
    throw new DataError('Los datos llegaron dañados (JSON inválido).');
  }
  memory.set(path, data);
  return data;
}

const optional = (promise, fallback) => promise.catch((e) => (e.notFound ? fallback : Promise.reject(e)));

export const loadIndex = () => getJson('data/index.json');
export const loadDaily = (date) => getJson(`data/daily/${encodeURIComponent(date)}.json`);
export const loadWeekly = (week) => getJson(`data/weekly/${encodeURIComponent(week)}.json`);
export const loadSearch = () => optional(getJson('data/search-index.json'), { items: [] });
export const loadProfile = () => getJson('data/profile.json');
export const loadSources = () => optional(getJson('data/sources.json'), { sources: [] });
export const loadHealth = () => optional(getJson('data/state/source-health.json'), { sources: {} });
export const loadUsage = () => optional(getJson('data/state/ai-usage.json'), { days: [] });

/** Loads up to `count` of the most recent daily editions, skipping ones that fail. */
export async function loadRecentDaily(count) {
  const index = await loadIndex();
  const dates = (index.daily ?? []).slice(0, count).map((d) => d.date);
  const results = await Promise.allSettled(dates.map(loadDaily));
  return results.filter((r) => r.status === 'fulfilled').map((r) => r.value);
}
