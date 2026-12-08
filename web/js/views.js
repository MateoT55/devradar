import { h, link, clear, formatDate, formatDateTime } from './dom.js';
import { SECTIONS, LEVELS, TREND, MODALITY, PERIOD, label } from './labels.js';
import { store } from './store.js';
import * as data from './data.js';
import { renderItem, renderList } from './item.js';

const STALE_HOURS = 36;

function pageHead(kicker, title, dateline) {
  return h('header', { class: 'page-head' },
    h('p', { class: 'kicker' }, kicker),
    h('h1', {}, title),
    dateline ? h('p', { class: 'dateline' }, dateline) : null);
}

const empty = (text) => h('p', { class: 'state state-empty' }, text);

export function isStale(generatedAt, now = Date.now()) {
  const t = Date.parse(generatedAt);
  return Number.isFinite(t) && now - t > STALE_HOURS * 3600 * 1000;
}

/* ---------- Hoy / un día ---------- */

export async function today(main, { date } = {}, ctx) {
  const index = await data.loadIndex();
  const dates = (index.daily ?? []).map((d) => d.date);
  if (!dates.length) {
    main.append(pageHead('Hoy', 'Todavía no hay ediciones'), empty('La primera edición aparece después de la próxima ejecución programada.'));
    return;
  }
  const current = date ?? dates[0];
  const edition = await data.loadDaily(current);
  const isLatest = current === dates[0];
  const pos = dates.indexOf(current);

  const words = edition.stats?.words;
  main.append(pageHead(
    isLatest ? 'Edición de hoy' : 'Edición anterior',
    formatDate(edition.date, { weekday: 'long', day: 'numeric', month: 'long' }),
    [`Actualizada ${formatDateTime(edition.generatedAt)}`, `${edition.items.length} noticias`,
      words ? `unos ${Math.max(1, Math.round(words / 200))} min de lectura` : null].filter(Boolean).join(' · ')));

  if (isLatest && isStale(edition.generatedAt)) {
    ctx.banner('La última edición tiene más de 36 horas.', 'Puede que la actualización automática se haya demorado o fallado. Mirá "Perfil y estado".');
  }
  if (edition.mode === 'fallback') {
    ctx.banner('Edición básica', edition.notice ?? 'La IA no estuvo disponible: ves los títulos originales ordenados por reglas.');
  }

  if (edition.brief?.headline) {
    main.append(h('section', { class: 'brief', 'aria-labelledby': 'brief-title' },
      h('p', { class: 'kicker' }, 'La idea del día'),
      h('h2', { id: 'brief-title' }, edition.brief.headline),
      edition.brief.conclusion ? h('p', {}, edition.brief.conclusion) : null));
  }

  if (!edition.items.length) {
    main.append(empty('Hoy no hubo noticias que valieran la pena. Es un resultado válido: mejor nada que relleno.'));
  } else {
    const rerender = () => ctx.rerender();
    const by = (level) => edition.items.filter((i) => i.level === level);
    const must = by('must');
    const important = by('important');
    const optional = by('optional');
    if (must.length) main.append(h('h2', { class: 'group-title' }, 'Imprescindibles'), renderList(must, edition.date, { className: 'items items-must', onChange: rerender }));
    if (important.length) main.append(h('h2', { class: 'group-title' }, 'Importantes'), renderList(important, edition.date, { onChange: rerender }));
    if (optional.length) {
      main.append(h('details', { class: 'optional-group' },
        h('summary', {}, `Opcionales (${optional.length})`),
        renderList(optional, edition.date, { onChange: rerender })));
    }
  }

  main.append(h('nav', { class: 'toolbar', 'aria-label': 'Otras ediciones' },
    pos < dates.length - 1 ? h('a', { class: 'button', href: `#/dia/${dates[pos + 1]}` }, '← Edición anterior') : null,
    pos > 0 ? h('a', { class: 'button', href: pos - 1 === 0 ? '#/hoy' : `#/dia/${dates[pos - 1]}` }, 'Edición siguiente →') : null,
    h('a', { class: 'button', href: '#/explorar' }, 'Todo el historial')));
  if (edition.stats) {
    main.append(h('p', { class: 'note' },
      `Fuentes consultadas: ${edition.stats.sourcesOk ?? '?'}${edition.stats.sourcesFailed ? ` (${edition.stats.sourcesFailed} con error)` : ''}. ` +
      `Noticias analizadas: ${edition.stats.collected ?? '?'}. ${edition.model ? `Resúmenes con ${edition.model}.` : ''}`));
  }
}

/* ---------- Mi área ---------- */

export async function myArea(main, _params, ctx) {
  main.append(pageHead('Últimos 7 días', 'Mi área', '.NET, C# e IA para programar, ordenadas por importancia.'));
  const editions = await data.loadRecentDaily(7);
  const items = editions
    .flatMap((e) => e.items.filter((i) => i.section === 'dotnet' || i.section === 'ai').map((i) => ({ ...i, _date: e.date })))
    .sort((a, b) => b.score - a.score);
  if (!items.length) {
    main.append(empty('No hubo noticias de tu área en los últimos 7 días.'));
    return;
  }
  main.append(renderList(items, null, { showDate: true, dateOf: (i) => i._date, onChange: () => ctx.rerender() }));
}

/* ---------- IA en el mundo ---------- */

export async function aiWorld(main, params, ctx) {
  const onlyNew = params.nuevos === '1';
  main.append(pageHead('Últimas 2 semanas', 'La IA en el mundo', 'Modelos, agentes, empresas, investigación y regulación.'));
  main.append(h('div', { class: 'toolbar' }, h('button', {
    type: 'button',
    'aria-pressed': String(onlyNew),
    onclick: () => { location.hash = onlyNew ? '#/ia-mundo' : '#/ia-mundo?nuevos=1'; },
  }, 'Solo modelos y agentes nuevos')));
  const editions = await data.loadRecentDaily(14);
  let items = editions.flatMap((e) => e.items.filter((i) => i.section === 'ai-world').map((i) => ({ ...i, _date: e.date })));
  if (onlyNew) items = items.filter((i) => i.contentType === 'model-launch' || i.contentType === 'agent-launch');
  items.sort((a, b) => b._date.localeCompare(a._date) || b.score - a.score);
  if (!items.length) {
    main.append(empty(onlyNew ? 'No hubo modelos ni agentes nuevos en estas dos semanas.' : 'Todavía no hay noticias de esta sección.'));
    return;
  }
  main.append(renderList(items, null, { showDate: true, dateOf: (i) => i._date, onChange: () => ctx.rerender() }));
}

/* ---------- Semanal ---------- */

export async function weekly(main, { week } = {}) {
  const index = await data.loadIndex();
  const weeks = index.weekly ?? [];
  if (!weeks.length) {
    main.append(pageHead('Informe semanal', 'Todavía no hay informes'), empty('El informe se arma los domingos con las ediciones de la semana.'));
    return;
  }
  const current = week ?? weeks[0].week;
  const report = await data.loadWeekly(current);
  const refs = new Map((report.items ?? []).map((i) => [i.id, i]));
  const cites = (ids) => (ids?.length
    ? h('span', { class: 'cites' }, ' Fuentes: ', ids.map((id, n) => {
      const ref = refs.get(id);
      return ref ? [link(ref.url, `[${n + 1}] ${ref.sourceName}`, { title: ref.title }), ' '] : null;
    }))
    : null);

  main.append(pageHead(`Semana ${report.week}`, 'Informe semanal',
    `Del ${formatDate(report.from, { day: 'numeric', month: 'long' })} al ${formatDate(report.to, { day: 'numeric', month: 'long' })} · ${report.editions?.length ?? 0} ediciones · ${report.words} palabras`));

  const picker = h('select', { id: 'week-picker' },
    weeks.map((w) => {
      const o = h('option', { value: w.week }, `${w.week}${w.partial ? ' (parcial)' : ''}`);
      if (w.week === current) o.selected = true;
      return o;
    }));
  picker.addEventListener('change', () => { location.hash = `#/semanal/${picker.value}`; });
  main.append(h('div', { class: 'toolbar' }, h('label', { for: 'week-picker' }, 'Otras semanas: '), picker));

  if (report.partial || report.notice) {
    main.append(h('p', { class: 'banner' }, report.partial ? h('strong', {}, 'Semana parcial') : null, report.notice ?? ''));
  }

  const article = h('article', { class: 'weekly' });
  const sections = [];
  const section = (id, title, ...content) => {
    const flat = content.flat(Infinity).filter(Boolean);
    if (!flat.length) return;
    sections.push({ id, title });
    article.append(h('section', { id, 'aria-labelledby': `${id}-h` }, h('h2', { id: `${id}-h`, tabindex: '-1' }, title), flat));
  };
  const claims = (list) => (list ?? []).map((c) => h('p', {}, c.text, cites(c.itemIds)));

  if (report.mode === 'fallback') {
    section('w-top', 'Lo mejor puntuado de la semana',
      h('ol', {}, (report.items ?? []).map((i) => h('li', {}, link(i.url, i.title), ' ', h('span', { class: 'cites' }, `${i.sourceName} · ${label(LEVELS, i.level)}`)))));
  } else {
    section('w-summary', 'La semana en 5 líneas', h('ul', {}, (report.summary ?? []).map((c) => h('li', {}, c.text, cites(c.itemIds)))));
    section('w-top', 'Lo más importante', (report.topTopics ?? []).map((t) => [h('h3', {}, t.title), h('p', {}, t.text, cites(t.itemIds))]));
    section('w-trends', 'Tendencias', (report.trends ?? []).map((t) => [
      h('h3', {}, t.topic, ' ', h('span', { class: 'trend-dir' }, label(TREND, t.direction))), h('p', {}, t.text, cites(t.itemIds))]));
    section('w-myarea', 'Mi área', claims(report.myArea?.claims));
    section('w-aiworld', 'La IA en el mundo', claims(report.aiWorld?.claims));
  }
  section('w-jobs', 'Mercado laboral junior', report.mode === 'fallback' ? [] : claims(report.jobMarket?.claims), jobMetrics(report.jobMetrics));
  if (report.mode !== 'fallback') {
    for (const o of report.others ?? []) section(`w-${o.key}`, o.title, claims(o.claims));
    const c = report.conclusion;
    if (c) {
      const advice = (a) => h('p', {}, h('strong', {}, a.what), ' ', a.why, cites(a.itemIds));
      section('w-conclusion', 'Conclusión',
        c.learn?.length ? [h('h3', {}, 'Qué aprender'), c.learn.map(advice)] : null,
        c.try ? [h('h3', {}, 'Qué probar (menos de 2 horas)'), advice(c.try)] : null,
        c.ignore?.length ? [h('h3', {}, 'Qué podés ignorar'), c.ignore.map(advice)] : null);
    }
  }

  const toc = h('nav', { class: 'toc', 'aria-label': 'Índice del informe' }, h('strong', {}, 'Índice'),
    h('ol', {}, sections.map((s) => h('li', {}, h('button', {
      type: 'button',
      onclick: () => {
        const target = document.getElementById(`${s.id}-h`);
        target?.scrollIntoView();
        target?.focus({ preventScroll: true });
      },
    }, s.title)))));
  main.append(toc, article);
}

function jobMetrics(m) {
  if (!m) return null;
  const pct = (x) => (x?.percent != null ? `${x.count} (${x.percent}%)` : String(x?.count ?? 0));
  const parts = [
    h('p', { class: 'note' },
      `Muestra: ${m.analyzed} avisos (${m.dotNetPostings} piden C# o .NET), del ${formatDate(m.from, { day: 'numeric', month: 'short' })} al ${formatDate(m.to, { day: 'numeric', month: 'short' })}. ` +
      `Fuentes: ${(m.sources ?? []).join(', ') || 'ninguna'}. ${m.disclaimer ?? ''}` +
      (m.usesPercentages ? '' : ' Con menos de 20 avisos se muestran cantidades, no porcentajes.')),
  ];
  if (!m.analyzed) return parts;
  const rows = [
    ['Avisos junior', pct(m.junior)],
    ['Piden inglés explícitamente', pct(m.englishRequired)],
    ...(m.modality ?? []).map((x) => [`Modalidad: ${label(MODALITY, x.label)}`, pct(x)]),
  ];
  parts.push(h('div', { class: 'table-wrap' }, h('table', {}, h('caption', { class: 'visually-hidden' }, 'Datos del mercado laboral'),
    h('tbody', {}, rows.map(([k, v]) => h('tr', {}, h('th', { scope: 'row' }, k), h('td', {}, v)))))));
  if (m.topTechnologiesWithDotNet?.length) {
    parts.push(h('h3', {}, 'Lo que más piden junto a C#/.NET'),
      h('div', { class: 'table-wrap' }, h('table', {},
        h('thead', {}, h('tr', {}, h('th', { scope: 'col' }, 'Tecnología'), h('th', { scope: 'col' }, 'Avisos'))),
        h('tbody', {}, m.topTechnologiesWithDotNet.map((t) => h('tr', {}, h('td', {}, t.label), h('td', {}, pct(t))))))));
  }
  if (m.salaries?.length) {
    const money = (n, c) => `${new Intl.NumberFormat('es-AR', { maximumFractionDigits: 0 }).format(n)} ${c}`;
    parts.push(h('h3', {}, 'Sueldos publicados'),
      h('div', { class: 'table-wrap' }, h('table', {},
        h('thead', {}, h('tr', {}, ['Moneda y período', 'Avisos', 'Mínimo', 'Mediana', 'Máximo'].map((c) => h('th', { scope: 'col' }, c)))),
        h('tbody', {}, m.salaries.map((s) => h('tr', {},
          h('td', {}, `${s.currency} ${label(PERIOD, s.period)}`), h('td', {}, String(s.count)),
          h('td', {}, money(s.min, s.currency)), h('td', {}, money(s.median, s.currency)), h('td', {}, money(s.max, s.currency))))))),
      h('p', { class: 'note' }, 'Cada fila es una moneda y un período: nunca se mezclan.'));
  }
  return parts;
}

/* ---------- Explorar ---------- */

const FILTERS = ['q', 'seccion', 'nivel', 'etiqueta', 'fuente', 'desde', 'hasta'];

export function filterEntries(items, f) {
  const q = (f.q ?? '').trim().toLowerCase();
  return items.filter((i) =>
    (!q || [i.title, i.sourceName, ...(i.tags ?? [])].join(' ').toLowerCase().includes(q)) &&
    (!f.seccion || i.section === f.seccion) &&
    (!f.nivel || i.level === f.nivel) &&
    (!f.etiqueta || (i.tags ?? []).includes(f.etiqueta)) &&
    (!f.fuente || i.sourceId === f.fuente) &&
    (!f.desde || i.date >= f.desde) &&
    (!f.hasta || i.date <= f.hasta));
}

export async function explore(main, params) {
  main.append(pageHead('Historial', 'Explorar', 'Buscá en todas las ediciones. Los filtros quedan en la dirección, así podés guardarla.'));
  const search = await data.loadSearch();
  const all = search.items ?? [];
  const f = Object.fromEntries(FILTERS.map((k) => [k, params[k] ?? '']));

  const sources = [...new Map(all.map((i) => [i.sourceId, i.sourceName])).entries()].sort((a, b) => a[1].localeCompare(b[1]));
  const tags = [...new Set(all.flatMap((i) => i.tags ?? []))].sort();
  const select = (name, text, options) => {
    const s = h('select', { name, id: `f-${name}` }, h('option', { value: '' }, 'Todas'),
      options.map(([v, t]) => {
        const o = h('option', { value: v }, t);
        if (f[name] === v) o.selected = true;
        return o;
      }));
    return h('label', { for: `f-${name}` }, text, s);
  };
  const input = (name, text, type = 'text', extra = {}) => {
    const el = h('input', { name, id: `f-${name}`, type, ...extra });
    el.value = f[name];
    return h('label', { for: `f-${name}` }, text, el);
  };
  const form = h('form', { class: 'filters', role: 'search', 'aria-label': 'Filtros' },
    input('q', 'Buscar', 'search', { placeholder: 'Título, fuente o etiqueta', autocomplete: 'off' }),
    h('div', { class: 'row' },
      select('seccion', 'Sección', Object.entries(SECTIONS)),
      select('nivel', 'Nivel', Object.entries(LEVELS)),
      select('fuente', 'Fuente', sources)),
    h('div', { class: 'row' },
      input('etiqueta', 'Etiqueta', 'text', { list: 'tag-list', autocomplete: 'off' }),
      input('desde', 'Desde', 'date'),
      input('hasta', 'Hasta', 'date')),
    h('datalist', { id: 'tag-list' }, tags.map((t) => h('option', { value: t }))),
    h('div', {}, h('button', { type: 'reset' }, 'Limpiar filtros')));
  form.addEventListener('submit', (e) => e.preventDefault());
  const count = h('p', { class: 'result-count', role: 'status', 'aria-live': 'polite' });
  const results = h('ul', { class: 'items compact' });
  let limit = 50;
  const more = h('button', { type: 'button', onclick: () => { limit += 50; update(); } }, 'Mostrar más');

  function update() {
    for (const k of FILTERS) f[k] = form.elements[k].value.trim();
    const qs = new URLSearchParams(Object.entries(f).filter(([, v]) => v)).toString();
    history.replaceState(null, '', `#/explorar${qs ? `?${qs}` : ''}`);
    const found = filterEntries(all, f);
    count.textContent = !all.length ? 'Todavía no hay noticias en el historial.' : found.length === 1 ? '1 noticia' : `${found.length} noticias`;
    clear(results);
    for (const entry of found.slice(0, limit)) results.append(exploreEntry(entry));
    more.hidden = found.length <= limit;
  }
  form.addEventListener('input', () => { limit = 50; update(); });
  form.addEventListener('reset', () => setTimeout(() => { limit = 50; update(); }));
  main.append(form, count, results, more);
  update();
}

function exploreEntry(entry) {
  const li = h('li', { class: `item level-${entry.level}`, dataset: { id: entry.id } },
    h('p', { class: 'item-meta' },
      h('span', { class: 'level' }, label(LEVELS, entry.level)),
      h('span', {}, label(SECTIONS, entry.section)),
      h('span', {}, formatDate(entry.date, { day: 'numeric', month: 'short', year: 'numeric' })),
      h('span', {}, entry.sourceName)),
    h('h3', {}, link(entry.url, entry.title)));
  const button = h('button', { type: 'button', 'aria-expanded': 'false' }, 'Ver resumen');
  button.addEventListener('click', async () => {
    if (button.getAttribute('aria-expanded') === 'true') {
      li.querySelector('.expanded')?.remove();
      button.setAttribute('aria-expanded', 'false');
      button.textContent = 'Ver resumen';
      return;
    }
    button.disabled = true;
    try {
      const day = await data.loadDaily(entry.date);
      const item = day.items.find((i) => i.id === entry.id);
      const box = h('div', { class: 'expanded' });
      if (item) box.append(...[...renderItem(item, entry.date, {}).children].slice(2));
      else box.append(h('p', {}, 'No encontré esta noticia en su edición.'));
      li.insertBefore(box, button.parentElement);
      button.setAttribute('aria-expanded', 'true');
      button.textContent = 'Ocultar resumen';
    } catch (e) {
      li.insertBefore(h('p', { class: 'state-error expanded' }, e.message), button.parentElement);
    } finally {
      button.disabled = false;
    }
  });
  li.append(h('div', { class: 'item-actions' }, button));
  return li;
}

/* ---------- Guardadas ---------- */

export async function saved(main, _params, ctx) {
  main.append(pageHead('Para leer después', 'Guardadas'));
  main.append(h('p', { class: 'banner' },
    h('strong', {}, 'Se guardan solo en este dispositivo.'),
    'Lo que marcás (leídas, guardadas, ocultas) vive en este navegador y no se sincroniza entre la PC y el celular. Podés exportarlo y abrirlo en el otro.'));
  const status = h('p', { role: 'status', 'aria-live': 'polite', class: 'note' });
  const fileInput = h('input', { type: 'file', accept: 'application/json,.json', id: 'import-file', class: 'visually-hidden' });
  fileInput.addEventListener('change', async () => {
    const file = fileInput.files?.[0];
    if (!file) return;
    try {
      const n = store.importJson(await file.text());
      ctx.rerender(`Listo: importé ${n} marcas.`);
    } catch (e) {
      status.textContent = e.message;
    }
  });
  main.append(h('div', { class: 'toolbar' },
    h('button', { type: 'button', onclick: () => download(store.exportJson()) }, 'Exportar mis datos'),
    h('label', { for: 'import-file', class: 'button' }, 'Importar'), fileInput), status);
  if (ctx.message) status.textContent = ctx.message;

  const list = store.saved();
  if (!list.length) {
    main.append(empty('No guardaste nada todavía. Usá "Guardar" en cualquier noticia.'));
    return;
  }
  main.append(h('ul', { class: 'items compact' }, list.map((s) => h('li', { class: 'item', dataset: { id: s.id } },
    h('p', { class: 'item-meta' }, h('span', {}, label(SECTIONS, s.section)), h('span', {}, formatDate(s.date, { day: 'numeric', month: 'short' })), h('span', {}, s.sourceName)),
    h('h3', {}, link(s.url, s.title)),
    s.whatHappened ? h('p', {}, s.whatHappened) : null,
    h('div', { class: 'item-actions' }, h('button', { type: 'button', onclick: () => { store.toggleSaved(s, s.date); ctx.rerender(); } }, 'Quitar de guardadas'))))));
}

function download(text) {
  const blob = new Blob([text], { type: 'application/json' });
  const url = URL.createObjectURL(blob);
  const a = document.createElement('a');
  a.href = url;
  a.download = `devradar-${new Date().toISOString().slice(0, 10)}.json`;
  document.body.append(a);
  a.click();
  a.remove();
  setTimeout(() => URL.revokeObjectURL(url), 1000);
}

/* ---------- Perfil y estado ---------- */

export function repoFromLocation(loc = location) {
  if (!loc.hostname.endsWith('.github.io')) return null;
  const owner = loc.hostname.split('.')[0];
  const repo = loc.pathname.split('/').filter(Boolean)[0];
  return repo ? { owner, repo } : null;
}

export async function statusPage(main) {
  main.append(pageHead('Configuración y salud', 'Perfil y estado'));
  const [profile, index, health, usage, sourcesFile] = await Promise.all([
    data.loadProfile(), data.loadIndex(), data.loadHealth(), data.loadUsage(), data.loadSources(),
  ]);

  const repo = repoFromLocation();
  const list = (xs) => (xs ?? []).join(', ');
  main.append(h('section', { 'aria-labelledby': 'profile-h' },
    h('h2', { id: 'profile-h', class: 'group-title' }, 'Mi perfil'),
    h('dl', { class: 'profile' },
      [['Rol', `${profile.role} (${profile.level}), ${profile.region}`], ['Conozco', list(profile.knows)], ['Estoy aprendiendo', list(profile.learning)],
        ['Objetivos', list(profile.goals)], ['Secciones prioritarias', (profile.prioritySections ?? []).map((s) => label(SECTIONS, s)).join(', ')],
        ['Me interesa especialmente', list(profile.boost)], ['Ignorar', list(profile.ignore)]]
        .flatMap(([k, v]) => [h('dt', {}, k), h('dd', {}, v)])),
    repo
      ? link(`https://github.com/${repo.owner}/${repo.repo}/edit/main/config/profile.json`, 'Editar mi perfil en GitHub', { class: 'button button-primary' })
      : h('p', { class: 'note' }, 'Para editar el perfil, cambiá config/profile.json en el repositorio.'),
    h('p', { class: 'note' }, 'Los cambios se aplican desde la siguiente edición.')));

  const latest = index.daily?.[0];
  main.append(h('section', { 'aria-labelledby': 'update-h' },
    h('h2', { id: 'update-h', class: 'group-title' }, 'Última actualización'),
    latest
      ? h('p', {}, `Edición del ${formatDate(latest.date)}, generada ${formatDateTime(latest.generatedAt)} (${latest.mode === 'ai' ? 'completa' : 'básica'}, ${latest.published} noticias).`,
        isStale(latest.generatedAt) ? h('strong', {}, ' Tiene más de 36 horas.') : null)
      : h('p', {}, 'Todavía no hay ediciones.')));

  const days = (usage.days ?? []).slice(0, 7);
  main.append(h('section', { 'aria-labelledby': 'ai-h' },
    h('h2', { id: 'ai-h', class: 'group-title' }, 'Uso de IA (día de cuota de Google)'),
    days.length
      ? h('div', { class: 'table-wrap' }, h('table', {},
        h('thead', {}, h('tr', {}, ['Día', 'Llamadas', 'Por modelo', 'Rechazos 429'].map((c) => h('th', { scope: 'col' }, c)))),
        h('tbody', {}, days.map((d) => h('tr', {}, h('td', {}, d.quotaDay), h('td', {}, String(d.calls)),
          h('td', {}, Object.entries(d.byModel ?? {}).map(([m, n]) => `${m}: ${n}`).join(', ')), h('td', {}, String(d.rateLimited ?? 0)))))))
      : h('p', {}, 'Todavía no se usó la IA.')));

  const names = new Map((sourcesFile.sources ?? []).map((s) => [s.id, s]));
  const entries = Object.entries(health.sources ?? {})
    .filter(([id]) => names.get(id)?.enabled !== false)
    .sort(([a], [b]) => a.localeCompare(b));
  const problems = entries.filter(([, s]) => s.status === 'problem').length;
  const enabled = (sourcesFile.sources ?? []).filter((s) => s.enabled);
  main.append(h('section', { 'aria-labelledby': 'health-h' },
    h('h2', { id: 'health-h', class: 'group-title' }, 'Salud de las fuentes'),
    h('p', {}, `${enabled.length} fuentes activas. ${problems ? `${problems} con problemas (5 fallos seguidos o más).` : 'Ninguna con problemas.'}`),
    h('div', { class: 'table-wrap' }, h('table', {},
      h('thead', {}, h('tr', {}, ['Fuente', 'Sección', 'Estado', 'Último éxito', 'Detalle'].map((c) => h('th', { scope: 'col' }, c)))),
      h('tbody', {}, entries.map(([id, s]) => h('tr', {},
        h('td', {}, names.get(id)?.name ?? id),
        h('td', {}, label(SECTIONS, names.get(id)?.defaultSection ?? '')),
        h('td', { class: s.status === 'problem' ? 'status-problem' : 'status-ok' },
          s.status === 'problem' ? 'Con problemas' : s.consecutiveFailures === 1 ? 'Falló la última vez' : s.consecutiveFailures ? `Falló ${s.consecutiveFailures} veces seguidas` : 'Bien'),
        h('td', {}, s.lastSuccess ? formatDateTime(s.lastSuccess) : '—'),
        h('td', {}, s.lastError ?? `${s.lastItemCount ?? 0} ítems`))))))));
}
