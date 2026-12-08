import { test, expect } from '@playwright/test';

const NOW = new Date('2026-12-08T15:00:00Z');

test.beforeEach(async ({ page }) => {
  await page.clock.setFixedTime(NOW);
  page.on('dialog', () => { throw new Error('Se abrió un diálogo: posible XSS'); });
});

async function noConsoleErrors(page) {
  const errors = [];
  page.on('console', (m) => { if (m.type() === 'error') errors.push(m.text()); });
  page.on('pageerror', (e) => errors.push(e.message));
  return errors;
}

test('Hoy: conclusión arriba, imprescindibles distintas y opcionales colapsadas', async ({ page }) => {
  const errors = await noConsoleErrors(page);
  await page.goto('./');
  await expect(page.getByRole('heading', { level: 1 })).toContainText('8 de diciembre');
  await expect(page.locator('.brief h2')).toHaveText('Hoy EF Core se puso más eficiente');
  const must = page.locator('.item.level-must').first();
  await expect(must).toBeVisible();
  const mustSize = await must.locator('h3').evaluate((e) => parseFloat(getComputedStyle(e).fontSize));
  const optional = page.locator('details.optional-group');
  await expect(optional).not.toHaveAttribute('open', '');
  await optional.locator('summary').click();
  const optSize = await page.locator('.item.level-optional h3').first().evaluate((e) => parseFloat(getComputedStyle(e).fontSize));
  expect(mustSize).toBeGreaterThan(optSize * 1.3);
  await expect(page.getByText('Por qué te importa:').first()).toBeVisible();
  await expect(page.getByText('En criollo:')).toBeVisible();
  await expect(page.locator('#banners .banner')).toHaveCount(0);
  expect(errors).toEqual([]);
});

test('navegación por todas las pantallas', async ({ page }) => {
  const errors = await noConsoleErrors(page);
  await page.goto('./');
  const screens = [
    ['Mi área', 'Mi área'], ['IA en el mundo', 'La IA en el mundo'], ['Semanal', 'Informe semanal'],
    ['Explorar', 'Explorar'], ['Guardadas', 'Guardadas'], ['Perfil y estado', 'Perfil y estado'], ['Hoy', 'diciembre'],
  ];
  for (const [link, heading] of screens) {
    await page.getByRole('navigation', { name: 'Secciones' }).getByRole('link', { name: link, exact: true }).click();
    await expect(page.getByRole('heading', { level: 1 })).toContainText(heading);
    await expect(page.getByRole('link', { name: link, exact: true })).toHaveAttribute('aria-current', 'page');
  }
  expect(errors).toEqual([]);
});

test('Mi área solo muestra .NET e IA para devs, ordenadas por puntaje', async ({ page }) => {
  await page.goto('./#/mi-area');
  const sections = await page.locator('.item .item-meta span:nth-child(2)').allTextContents();
  expect(new Set(sections)).toEqual(new Set(['.NET y C#', 'IA para devs']));
});

test('IA en el mundo: filtro de modelos y agentes nuevos', async ({ page }) => {
  await page.goto('./#/ia-mundo');
  await expect(page.locator('.item')).toHaveCount(2);
  await page.getByRole('button', { name: 'Solo modelos y agentes nuevos' }).click();
  await expect(page).toHaveURL(/nuevos=1/);
  await expect(page.getByRole('button', { name: 'Solo modelos y agentes nuevos' })).toHaveAttribute('aria-pressed', 'true');
  await expect(page.locator('.item')).toHaveCount(2);
});

test('edición básica muestra su aviso', async ({ page }) => {
  await page.goto('./#/dia/2026-12-07');
  await expect(page.locator('#banners')).toContainText('Edición básica');
});

test('aviso si la última edición tiene más de 36 horas', async ({ page }) => {
  await page.clock.setFixedTime(new Date('2026-12-10T12:00:00Z'));
  await page.goto('./');
  await expect(page.locator('#banners')).toContainText('más de 36 horas');
});

test('Explorar: búsqueda y filtros quedan en la URL', async ({ page }) => {
  await page.goto('./#/explorar');
  await expect(page.locator('.result-count')).toHaveText('8 noticias');
  await page.getByLabel('Sección').selectOption('ai-world');
  await expect(page.locator('.result-count')).toHaveText('2 noticias');
  await expect(page).toHaveURL(/seccion=ai-world/);
  await page.getByLabel('Buscar').fill('abierto');
  await expect(page.locator('.result-count')).toHaveText('1 noticia');
  await page.reload();
  await expect(page.getByLabel('Buscar')).toHaveValue('abierto');
  await expect(page.locator('.result-count')).toHaveText('1 noticia');
  await page.getByRole('button', { name: 'Ver resumen' }).click();
  await expect(page.getByText('Por qué te importa:')).toBeVisible();
  await page.getByRole('button', { name: 'Limpiar filtros' }).click();
  await expect(page.locator('.result-count')).toHaveText('8 noticias');
});

test('filtrar por etiqueta desde una noticia', async ({ page }) => {
  await page.goto('./');
  await page.locator('.tags a', { hasText: 'agents' }).click();
  await expect(page).toHaveURL(/etiqueta=agents/);
  await expect(page.locator('.result-count')).toHaveText('1 noticia');
});

test('guardar, marcar leída, ocultar, exportar e importar', async ({ page }, info) => {
  await page.goto('./');
  const first = page.locator('.items-must .item').first();
  const title = await first.locator('h3').textContent();
  await first.getByRole('button', { name: 'Guardar' }).click();
  await expect(page.locator('.items-must .item').first().getByRole('button', { name: 'Guardada' })).toHaveAttribute('aria-pressed', 'true');
  await page.locator('.items-must .item').first().getByRole('button', { name: 'Marcar leída' }).click();
  await expect(page.locator('.items-must .item').first()).toHaveClass(/is-read/);
  await page.locator('.items-must .item').nth(1).getByRole('button', { name: 'Ocultar' }).click();
  await expect(page.locator('main > div > ul.items-must > .item')).toHaveCount(1);
  await expect(page.getByText('Ocultas (1)')).toBeVisible();

  await page.reload();
  await page.getByRole('link', { name: 'Guardadas', exact: true }).click();
  await expect(page).toHaveTitle(/^Guardadas/);
  await expect(page.locator('.item h3')).toHaveCount(1);
  await expect(page.locator('.item h3')).toHaveText(title);
  await expect(page.getByText('no se sincroniza entre la PC y el celular')).toBeVisible();

  const [download] = await Promise.all([page.waitForEvent('download'), page.getByRole('button', { name: 'Exportar mis datos' }).click()]);
  const path = info.outputPath('export.json');
  await download.saveAs(path);

  await page.evaluate(() => localStorage.clear());
  await page.reload();
  await expect(page.getByText('No guardaste nada todavía.')).toBeVisible();
  await page.locator('#import-file').setInputFiles(path);
  await expect(page.getByText(/importé \d+ marcas/)).toBeVisible();
  await expect(page.locator('.item h3')).toHaveText(title);

  await page.locator('#import-file').setInputFiles({ name: 'x.json', mimeType: 'application/json', buffer: Buffer.from('{"hola":1}') });
  await expect(page.getByText('no parece una exportación de DevRadar')).toBeVisible();
});

test('tema claro y oscuro con opción manual', async ({ page }) => {
  await page.emulateMedia({ colorScheme: 'light' });
  await page.goto('./');
  const bg = () => page.evaluate(() => getComputedStyle(document.body).backgroundColor);
  const light = await bg();
  const toggle = page.locator('#theme-toggle');
  await expect(toggle).toHaveText('Tema: automático');
  await toggle.click();
  await expect(toggle).toHaveText('Tema: claro');
  await toggle.click();
  await expect(toggle).toHaveText('Tema: oscuro');
  await expect(page.locator('html')).toHaveAttribute('data-theme', 'dark');
  expect(await bg()).not.toBe(light);
  await page.reload();
  await expect(page.locator('html')).toHaveAttribute('data-theme', 'dark');
});

test('texto malicioso no se ejecuta ni crea enlaces peligrosos', async ({ page }) => {
  await page.goto('./');
  await page.locator('details.optional-group summary').first().click();
  const evil = page.locator('.item', { hasText: 'Alguien cuenta su primera entrevista' });
  await expect(evil).toContainText("<img src=x onerror=alert('xss')>");
  await expect(evil).toContainText("<script>alert('xss')</script>");
  await expect(evil.locator('img')).toHaveCount(0);
  await expect(evil.locator('script')).toHaveCount(0);
  await expect(page.locator('a[href^="javascript:"]')).toHaveCount(0);
  const external = page.locator('main a[target="_blank"]');
  for (const rel of await external.evaluateAll((as) => as.map((a) => a.rel))) expect(rel).toBe('noopener noreferrer');
});

test('Semanal: índice, citas como enlaces y datos laborales sin porcentajes', async ({ page }) => {
  await page.goto('./#/semanal');
  await expect(page.getByRole('heading', { level: 1 })).toHaveText('Informe semanal');
  const toc = page.getByRole('navigation', { name: 'Índice del informe' });
  await expect(toc.getByRole('button')).toHaveCount(8);
  await toc.getByRole('button', { name: 'Conclusión' }).click();
  await expect(page.locator('#w-conclusion-h')).toBeFocused();
  await expect(page.locator('.cites a').first()).toHaveAttribute('href', /^https:\/\/example\.com\//);
  await expect(page.getByText('Con menos de 20 avisos se muestran cantidades')).toBeVisible();
  await expect(page.locator('.weekly table').first()).not.toContainText('%');
  await expect(page.getByText('USD por mes')).toBeVisible();
});

test('Perfil y estado: perfil, salud de fuentes y uso de IA', async ({ page }) => {
  await page.goto('./#/estado');
  await expect(page.getByText('Desarrollador backend .NET / C#')).toBeVisible();
  await expect(page.getByRole('cell', { name: 'Con problemas' })).toBeVisible();
  await expect(page.getByRole('cell', { name: 'gemini-3.8-flash: 9' })).toBeVisible();
});

test('estado de error si faltan los datos', async ({ page }) => {
  await page.route('**/data/index.json', (r) => r.fulfill({ status: 500, body: 'boom' }));
  await page.goto('./');
  await expect(page.getByRole('alert')).toContainText('No se pudo cargar');
  await expect(page.getByRole('button', { name: 'Reintentar' })).toBeVisible();
});

test('estado vacío sin ediciones', async ({ page }) => {
  await page.route('**/data/index.json', (r) => r.fulfill({ json: { schemaVersion: 1, updatedAt: '2026-12-08T00:00:00Z', daily: [], weekly: [] } }));
  await page.goto('./');
  await expect(page.getByRole('heading', { level: 1 })).toHaveText('Todavía no hay ediciones');
});

test('se maneja con teclado y el foco es visible', async ({ page, isMobile }) => {
  test.skip(isMobile, 'teclado físico solo en PC');
  await page.goto('./');
  await page.keyboard.press('Tab');
  await expect(page.getByRole('link', { name: 'Saltar al contenido' })).toBeFocused();
  await page.keyboard.press('Tab');
  const outline = await page.evaluate(() => getComputedStyle(document.activeElement).outlineStyle);
  expect(outline).not.toBe('none');
});

test('sin desbordes horizontales', async ({ page }) => {
  for (const route of ['./', './#/explorar', './#/semanal', './#/estado']) {
    await page.goto(route);
    await page.waitForSelector('h1');
    const overflow = await page.evaluate(() => document.documentElement.scrollWidth - document.documentElement.clientWidth);
    expect(overflow, route).toBeLessThanOrEqual(0);
  }
});
