import { h, clear } from './dom.js';
import { store } from './store.js';
import { status } from './data.js';
import * as views from './views.js';

const routes = {
  hoy: (main, p, ctx) => views.today(main, {}, ctx),
  dia: (main, p, ctx) => views.today(main, { date: p.arg }, ctx),
  'mi-area': views.myArea,
  'ia-mundo': views.aiWorld,
  semanal: (main, p, ctx) => views.weekly(main, { week: p.arg }, ctx),
  explorar: views.explore,
  guardadas: views.saved,
  estado: views.statusPage,
};

const TITLES = {
  hoy: 'Hoy', dia: 'Edición', 'mi-area': 'Mi área', 'ia-mundo': 'IA en el mundo', semanal: 'Semanal',
  explorar: 'Explorar', guardadas: 'Guardadas', estado: 'Perfil y estado',
};

export function parseHash(hash) {
  const raw = (hash || '').replace(/^#\/?/, '');
  const [path, query = ''] = raw.split('?');
  const [name, arg] = path.split('/');
  const params = Object.fromEntries(new URLSearchParams(query));
  const route = routes[name] ? name : 'hoy';
  return { route, params: { ...params, arg: arg ? decodeURIComponent(arg) : undefined } };
}

const main = document.getElementById('main');
const banners = document.getElementById('banners');
let renderToken = 0;

function banner(title, text) {
  banners.append(h('div', { class: 'banner', role: 'status' }, h('strong', {}, title), text));
}

async function render({ focus = true, message } = {}) {
  const token = ++renderToken;
  const { route, params } = parseHash(location.hash);
  document.querySelectorAll('.sitenav a').forEach((a) => {
    const active = a.dataset.route === route || (route === 'dia' && a.dataset.route === 'hoy');
    if (active) a.setAttribute('aria-current', 'page'); else a.removeAttribute('aria-current');
  });
  document.title = `${TITLES[route]} · DevRadar`;
  const scrollY = window.scrollY;
  const next = document.createElement('div');
  const pending = [];
  const ctx = {
    banner: (t, x) => pending.push([t, x]),
    rerender: (msg) => render({ focus: false, message: msg }),
    message,
  };
  status.fromCache = false;
  try {
    await routes[route](next, params, ctx);
  } catch (error) {
    clear(next);
    const offline = error.offline || !navigator.onLine;
    next.append(h('div', { class: 'state state-error', role: 'alert' },
      h('h1', {}, offline ? 'Sin conexión' : 'No se pudo cargar'),
      h('p', {}, offline
        ? 'No hay conexión y esta pantalla no está guardada en el dispositivo. La última edición que abriste sí se puede leer sin conexión.'
        : `Algo falló al traer los datos: ${error.message}`),
      h('button', { type: 'button', onclick: () => render() }, 'Reintentar')));
  }
  if (token !== renderToken) return;
  clear(banners);
  if (status.fromCache || !navigator.onLine) {
    banner('Sin conexión', 'Estás viendo la copia guardada en este dispositivo. Puede no ser la última edición.');
  }
  for (const [t, x] of pending) banner(t, x);
  clear(main).append(...next.childNodes);
  if (focus) {
    window.scrollTo(0, 0);
    (main.querySelector('h1') ?? main).setAttribute('tabindex', '-1');
    (main.querySelector('h1') ?? main).focus({ preventScroll: true });
  } else {
    window.scrollTo(0, scrollY);
  }
}

/* Theme: system by default, manual override stored per device. */
const THEMES = ['auto', 'light', 'dark'];
const THEME_LABELS = { auto: 'Tema: automático', light: 'Tema: claro', dark: 'Tema: oscuro' };
function applyTheme(theme) {
  if (theme === 'auto') document.documentElement.removeAttribute('data-theme');
  else document.documentElement.setAttribute('data-theme', theme);
  const button = document.getElementById('theme-toggle');
  button.textContent = THEME_LABELS[theme];
  button.setAttribute('aria-label', `${THEME_LABELS[theme]}. Cambiar tema`);
}
document.getElementById('theme-toggle').addEventListener('click', () => {
  const next = THEMES[(THEMES.indexOf(store.theme()) + 1) % THEMES.length];
  store.setTheme(next);
  applyTheme(next);
});
applyTheme(store.theme());

window.addEventListener('hashchange', () => render());
window.addEventListener('online', () => render({ focus: false }));
window.addEventListener('offline', () => render({ focus: false }));

if ('serviceWorker' in navigator && window.isSecureContext) {
  navigator.serviceWorker.register('sw.js').catch(() => { /* the site works without it */ });
}

render({ focus: false });
