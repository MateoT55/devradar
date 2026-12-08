import { h, link, formatDate } from './dom.js';
import { SECTIONS, LEVELS, ACTIONS, CONTENT_TYPES, label } from './labels.js';
import { store } from './store.js';

/** One news item. `date` is the edition date (for saving). */
export function renderItem(item, date, { onChange, showDate = false } = {}) {
  const li = h('li', {
    class: `item level-${item.level}${store.isRead(item.id) ? ' is-read' : ''}`,
    dataset: { id: item.id },
  });
  const headingId = `t-${item.id}`;
  li.setAttribute('aria-labelledby', headingId);

  const meta = h('p', { class: 'item-meta' },
    h('span', { class: 'level' }, label(LEVELS, item.level)),
    h('span', {}, label(SECTIONS, item.section)),
    item.contentType && item.contentType !== 'news' ? h('span', {}, label(CONTENT_TYPES, item.contentType)) : null,
    item.isUpdate ? h('span', { class: 'badge' }, 'Actualización') : null,
    showDate ? h('span', {}, formatDate(date, { day: 'numeric', month: 'short' })) : null,
  );

  const title = h('h3', { id: headingId }, link(item.url, item.title));
  const original = item.originalTitle && item.originalTitle !== item.title
    ? h('p', { class: 'original', lang: 'en' }, 'Original: ', item.originalTitle)
    : null;

  const body = [];
  if (item.whatHappened) body.push(h('p', { class: 'what' }, item.whatHappened));
  if (item.plainAnalogy) body.push(h('p', { class: 'analogy' }, h('span', { class: 'label' }, 'En criollo: '), item.plainAnalogy));
  if (item.glossary?.length) {
    body.push(h('dl', { class: 'glossary', 'aria-label': 'Glosario' },
      item.glossary.flatMap((g) => [h('dt', {}, g.term), h('dd', {}, g.meaning)])));
  }
  if (item.whyItMatters) body.push(h('p', { class: 'why' }, h('span', { class: 'label' }, 'Por qué te importa: '), item.whyItMatters));
  if (item.action) {
    body.push(h('p', { class: 'action' }, h('span', { class: 'label' }, `${label(ACTIONS, item.action.type)}: `), item.action.text));
  }

  const source = [
    item.source?.name ?? item.sourceName,
    item.author ? `por ${item.author}` : null,
    item.publishedAt ? formatDate(item.publishedAt, { day: 'numeric', month: 'short' }) : null,
    item.readingMinutes ? `${item.readingMinutes} min de lectura` : null,
    item.basis === 'excerpt' ? 'resumen hecho con un fragmento' : null,
  ].filter(Boolean).join(' · ');

  const related = item.related?.length
    ? h('p', { class: 'related' }, 'También en: ',
        item.related.flatMap((r, i) => [i > 0 ? ', ' : null, link(r.url, r.sourceName)]))
    : null;

  const tags = item.tags?.length
    ? h('ul', { class: 'tags', 'aria-label': 'Etiquetas' },
        item.tags.map((t) => h('li', {}, h('a', { href: `#/explorar?etiqueta=${encodeURIComponent(t)}` }, t))))
    : null;

  const saved = store.isSaved(item.id);
  const read = store.isRead(item.id);
  const hidden = store.isHidden(item.id);
  const actions = h('div', { class: 'item-actions' },
    h('button', {
      type: 'button', 'aria-pressed': String(read), 'aria-describedby': headingId,
      onclick: () => { store.toggleRead(item.id); onChange?.(); },
    }, read ? 'Leída' : 'Marcar leída'),
    h('button', {
      type: 'button', 'aria-pressed': String(saved), 'aria-describedby': headingId,
      onclick: () => { store.toggleSaved(item, date); onChange?.(); },
    }, saved ? 'Guardada' : 'Guardar'),
    h('button', {
      type: 'button', 'aria-pressed': String(hidden), 'aria-describedby': headingId,
      onclick: () => { store.toggleHidden(item.id); onChange?.(); },
    }, hidden ? 'Mostrar' : 'Ocultar'),
  );

  li.append(meta, title);
  if (original) li.append(original);
  li.append(...body, h('p', { class: 'item-meta' }, source));
  if (related) li.append(related);
  if (tags) li.append(tags);
  li.append(actions);
  return li;
}

/** Renders a list of items, leaving hidden ones out with a toggle to show them. */
export function renderList(items, date, { onChange, className = 'items', showDate = false, dateOf } = {}) {
  const visible = items.filter((i) => !store.isHidden(i.id));
  const hiddenItems = items.filter((i) => store.isHidden(i.id));
  const wrap = h('div', {});
  const ul = h('ul', { class: className });
  for (const item of visible) ul.append(renderItem(item, dateOf ? dateOf(item) : date, { onChange, showDate }));
  if (visible.length) wrap.append(ul);
  if (hiddenItems.length) {
    const details = h('details', { class: 'optional-group' },
      h('summary', {}, `Ocultas (${hiddenItems.length})`),
      h('ul', { class: className }, hiddenItems.map((i) => renderItem(i, dateOf ? dateOf(i) : date, { onChange, showDate }))));
    wrap.append(details);
  }
  return wrap;
}
