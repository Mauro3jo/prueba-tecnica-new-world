import { chromium, expect } from '@playwright/test';
const browser = await chromium.launch({ executablePath: process.env.BROWSER_EXECUTABLE_PATH || undefined,
  args: process.env.BROWSER_NO_SANDBOX === 'true' ? ['--no-sandbox', '--disable-dev-shm-usage'] : [] });
try {
  const page = await browser.newPage({ viewport: { width: 1100, height: 800 } });
  await page.goto(process.env.BASE_URL ?? 'http://localhost:8080');
  await expect(page).toHaveTitle('Inspecciones VIN · New World');
  await expect(page.getByRole('heading', { name: 'Inspecciones VIN', exact: true })).toBeVisible();
  await page.locator('summary').click(); await expect(page.getByRole('button', { name: 'Volver a comprobar' })).toBeEnabled();
  const apiState = page.locator('dl > div').filter({ hasText: 'API' }).locator('dd');
  const databaseState = page.locator('dl > div').filter({ hasText: 'PostgreSQL' }).locator('dd');
  await expect(apiState).toHaveText('Disponible');
  await expect(databaseState).toHaveText(process.env.EXPECT_DB_UNAVAILABLE === 'true' ? 'No disponible' : 'Disponible');
  await expect(page.getByRole('alert')).toHaveCount(0);
  await page.setViewportSize({ width: 390, height: 844 });
  expect(await page.evaluate(() => document.documentElement.scrollWidth <= window.innerWidth)).toBe(true);
  if (process.env.SCREENSHOT_PATH) await page.screenshot({ path: process.env.SCREENSHOT_PATH, fullPage: true });
  console.log('Browser smoke passed: ' + (process.env.EXPECT_DB_UNAVAILABLE === 'true' ? 'API available, PostgreSQL unavailable' : 'API and PostgreSQL available'));
  if (process.env.BROWSER_FAULT_CASES === 'true') {
    for (const fault of ['network', 'timeout']) {
      await page.route('**/health/ready', async route => {
        if (fault === 'network') await route.abort('failed');
        else {
          await new Promise(resolve => setTimeout(resolve, 4000));
          try { await route.fulfill({ status: 503, body: 'Unhealthy' }); } catch { /* The client already aborted. */ }
        }
      });
      await page.reload(); await page.locator('summary').click();
      // API must be visible before the readiness timeout, rather than waiting for both.
      await expect(apiState).toHaveText('Disponible');
      await expect(page.getByRole('button', { name: 'Volver a comprobar' })).toBeEnabled();
      await expect(databaseState).toHaveText('No disponible');
      await expect(page.getByRole('alert')).toHaveCount(0);
      await page.unroute('**/health/ready');
      console.log('Browser readiness regression passed: ' + fault + '; API stays available.');
    }
  }
} finally { await browser.close(); }
