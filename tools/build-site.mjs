// Assembles the static site: web/ plus the public data files, into _site/ (or the folder given as argument).
// Usage: node tools/build-site.mjs [outDir]
import { cpSync, mkdirSync, rmSync, existsSync, readdirSync } from 'node:fs';
import { join, resolve, dirname } from 'node:path';
import { fileURLToPath } from 'node:url';

const root = resolve(dirname(fileURLToPath(import.meta.url)), '..');
const out = resolve(process.argv[2] ?? join(root, '_site'));

rmSync(out, { recursive: true, force: true });
mkdirSync(out, { recursive: true });
cpSync(join(root, 'web'), out, { recursive: true });

const data = join(out, 'data');
mkdirSync(join(data, 'state'), { recursive: true });
for (const file of ['index.json', 'search-index.json']) {
  if (existsSync(join(root, 'data', file))) cpSync(join(root, 'data', file), join(data, file));
}
for (const dir of ['daily', 'weekly']) {
  const src = join(root, 'data', dir);
  mkdirSync(join(data, dir), { recursive: true });
  if (existsSync(src)) for (const f of readdirSync(src)) if (f.endsWith('.json')) cpSync(join(src, f), join(data, dir, f));
}
// Only the state the status page needs. seen.json and raw job postings stay out of the site.
for (const file of ['source-health.json', 'ai-usage.json']) {
  if (existsSync(join(root, 'data', 'state', file))) cpSync(join(root, 'data', 'state', file), join(data, 'state', file));
}
cpSync(join(root, 'config', 'profile.json'), join(data, 'profile.json'));
cpSync(join(root, 'config', 'sources.json'), join(data, 'sources.json'));
console.log(`Sitio armado en ${out}`);
