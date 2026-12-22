import { chromium, expect } from '@playwright/test';
const browser = await chromium.launch({ executablePath: process.env.BROWSER_EXECUTABLE_PATH || undefined,
  args: process.env.BROWSER_NO_SANDBOX === 'true' ? ['--no-sandbox', '--disable-dev-shm-usage'] : [] });
try {
  const page = await browser.newPage({ viewport: { width: 1100, height: 800 } });
  await page.goto(process.env.BASE_URL ?? 'http://localhost:8080');
  await expect(page).toHaveTitle('New World · base técnica');
  await expect(page.getByRole('heading', { name: 'Base técnica', exact: true })).toBeVisible();
  await expect(page.getByRole('button', { name: 'Volver a comprobar' })).toBeEnabled();
  if (process.env.EXPECT_DB_UNAVAILABLE === 'true') {
    await expect(page.getByText('No disponible', { exact: true })).toBeVisible();
    await expect(page.getByText('Disponible', { exact: true })).toHaveCount(1);
  } else await expect(page.getByText('Disponible', { exact: true })).toHaveCount(2);
  await page.setViewportSize({ width: 390, height: 844 });
  expect(await page.evaluate(() => document.documentElement.scrollWidth <= window.innerWidth)).toBe(true);
  if (process.env.SCREENSHOT_PATH) await page.screenshot({ path: process.env.SCREENSHOT_PATH, fullPage: true });
  console.log('Browser smoke passed: ' + (process.env.EXPECT_DB_UNAVAILABLE === 'true' ? 'API available, PostgreSQL unavailable' : 'API and PostgreSQL available'));
} finally { await browser.close(); }
