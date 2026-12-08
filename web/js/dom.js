// Safe DOM helpers: text always goes through textContent, links only accept http(s).

export function safeUrl(value) {
  try {
    const url = new URL(String(value));
    return url.protocol === 'https:' || url.protocol === 'http:' ? url.href : null;
  } catch {
    return null;
  }
}

/**
 * h('p', { class: 'x', onclick: fn }, 'text', child)
 * Strings become text nodes; null/false children are skipped. There is no way to pass HTML.
 */
export function h(tag, attrs = {}, ...children) {
  const el = document.createElement(tag);
  for (const [key, value] of Object.entries(attrs ?? {})) {
    if (value === null || value === undefined || value === false) continue;
    if (key.startsWith('on') && typeof value === 'function') el.addEventListener(key.slice(2), value);
    else if (key === 'class') el.className = value;
    else if (key === 'dataset') Object.assign(el.dataset, value);
    else if (key === 'href') {
      if (String(value).startsWith('#')) el.setAttribute('href', value);
      else throw new Error('Use link() for external URLs');
    } else if (value === true) el.setAttribute(key, '');
    else el.setAttribute(key, String(value));
  }
  append(el, children);
  return el;
}

function append(el, children) {
  for (const child of children.flat(Infinity)) {
    if (child === null || child === undefined || child === false) continue;
    el.append(child instanceof Node ? child : document.createTextNode(String(child)));
  }
}

/** External link: only http/https, always opens safely. Falls back to plain text. */
export function link(url, text, attrs = {}) {
  const safe = safeUrl(url);
  if (!safe) return h('span', attrs, text);
  const a = h('a', attrs, text);
  a.setAttribute('href', safe);
  a.setAttribute('target', '_blank');
  a.setAttribute('rel', 'noopener noreferrer');
  return a;
}

export function clear(el) {
  while (el.firstChild) el.firstChild.remove();
  return el;
}

export function formatDate(iso, opts = { day: 'numeric', month: 'long', year: 'numeric' }) {
  const date = /^\d{4}-\d{2}-\d{2}$/.test(iso) ? new Date(iso + 'T12:00:00-03:00') : new Date(iso);
  if (Number.isNaN(date.getTime())) return String(iso);
  return new Intl.DateTimeFormat('es-AR', { timeZone: 'America/Argentina/Buenos_Aires', ...opts }).format(date);
}

export function formatDateTime(iso) {
  return formatDate(iso, { day: 'numeric', month: 'short', hour: '2-digit', minute: '2-digit' });
}
