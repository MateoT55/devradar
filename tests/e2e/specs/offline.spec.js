import { test, expect } from '@playwright/test';

test.use({ serviceWorkers: 'allow' });

test('la última edición abierta se lee sin conexión', async ({ page, context }) => {
  await page.clock.setFixedTime(new Date('2026-12-08T15:00:00Z'));
  await page.goto('./');
  await expect(page.locator('.brief h2')).toBeVisible();
  await page.evaluate(async () => {
    await navigator.serviceWorker.ready;
    if (!navigator.serviceWorker.controller) await new Promise((r) => navigator.serviceWorker.addEventListener('controllerchange', r, { once: true }));
  });
  // A second visit while online goes through the service worker and caches the data.
  await page.reload();
  await expect(page.locator('.brief h2')).toBeVisible();

  await context.setOffline(true);
  await page.reload();
  await expect(page.locator('.brief h2')).toHaveText('Hoy EF Core se puso más eficiente');
  await expect(page.locator('#banners')).toContainText('Sin conexión');

  await page.goto('./#/semanal');
  await expect(page.getByRole('heading', { level: 1 })).toHaveText('Sin conexión');
  await context.setOffline(false);
});
