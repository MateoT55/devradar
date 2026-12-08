// Tiny static server for the e2e tests. Serves the site under /DevRadar/ like GitHub Pages does.
// SITE_DIR=path serves a built site (node tools/build-site.mjs); otherwise web/ + fixtures/data.
import { createServer } from 'node:http';
import { readFile, stat } from 'node:fs/promises';
import { join, extname, normalize, resolve, dirname } from 'node:path';
import { fileURLToPath } from 'node:url';

const here = dirname(fileURLToPath(import.meta.url));
const site = process.env.SITE_DIR ? resolve(process.env.SITE_DIR) : null;
const web = resolve(here, '../../web');
const data = resolve(here, 'fixtures/data');
const port = Number(process.env.PORT ?? 4173);
const prefix = '/DevRadar/';
const types = {
  '.html': 'text/html; charset=utf-8', '.js': 'text/javascript; charset=utf-8', '.css': 'text/css; charset=utf-8',
  '.json': 'application/json; charset=utf-8', '.webmanifest': 'application/manifest+json', '.svg': 'image/svg+xml', '.png': 'image/png',
};

createServer(async (req, res) => {
  const url = new URL(req.url, 'http://localhost');
  if (url.pathname === '/' || url.pathname === '/DevRadar') {
    res.writeHead(302, { location: prefix });
    return res.end();
  }
  if (!url.pathname.startsWith(prefix)) { res.writeHead(404); return res.end('not found'); }
  let rel = decodeURIComponent(url.pathname.slice(prefix.length)) || 'index.html';
  if (rel.endsWith('/')) rel += 'index.html';
  const rootDir = site ?? (rel.startsWith('data/') ? data : web);
  const file = normalize(join(rootDir, site ? rel : rel.startsWith('data/') ? rel.slice(5) : rel));
  if (!file.startsWith(rootDir)) { res.writeHead(403); return res.end(); }
  try {
    await stat(file);
    const body = await readFile(file);
    res.writeHead(200, { 'content-type': types[extname(file)] ?? 'application/octet-stream', 'cache-control': 'no-cache' });
    res.end(body);
  } catch {
    res.writeHead(404, { 'content-type': 'text/plain' });
    res.end('not found');
  }
}).listen(port, () => console.log(`DevRadar e2e en http://localhost:${port}${prefix}`));
