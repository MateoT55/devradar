// One-off helper: renders web/icons/icon.svg into the PNG sizes the manifest needs.
// Usage (from tests/e2e): node make-icons.mjs
import { chromium } from '@playwright/test';
import { readFileSync } from 'node:fs';

const svg = readFileSync('../../web/icons/icon.svg', 'utf8');
const browser = await chromium.launch();
const page = await browser.newPage();
const targets = [
  { file: 'icon-192.png', size: 192, pad: 0, round: true },
  { file: 'icon-512.png', size: 512, pad: 0, round: true },
  // Maskable: full-bleed background, symbol inside the safe zone.
  { file: 'icon-maskable-512.png', size: 512, pad: 0.12, round: false },
];
for (const t of targets) {
  const inner = svg.replace('rx="96"', t.round ? 'rx="96"' : 'rx="0"');
  const scale = 1 - t.pad * 2;
  await page.setViewportSize({ width: t.size, height: t.size });
  await page.setContent(`<html><body style="margin:0;background:#b3361f">
    <div style="width:${t.size}px;height:${t.size}px;display:grid;place-items:center">
      <div style="width:${t.size * scale}px;height:${t.size * scale}px">${inner.replace('<svg ', '<svg width="100%" height="100%" ')}</div>
    </div></body></html>`);
  await page.screenshot({ path: `../../web/icons/${t.file}`, omitBackground: t.round, clip: { x: 0, y: 0, width: t.size, height: t.size } });
}
await browser.close();
console.log('Íconos generados.');
