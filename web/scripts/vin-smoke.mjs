import { readFile } from 'node:fs/promises';
import { chromium, expect } from '@playwright/test';
if (!process.env.DEMO_CREDENTIALS_FILE) throw new Error('Set DEMO_CREDENTIALS_FILE to the private local generated file.');
const credentials = JSON.parse(await readFile(process.env.DEMO_CREDENTIALS_FILE, 'utf8'));
const browser = await chromium.launch({ executablePath: process.env.BROWSER_EXECUTABLE_PATH || undefined,
  args: process.env.BROWSER_NO_SANDBOX === 'true' ? ['--no-sandbox', '--disable-dev-shm-usage'] : [] });
try {
  const page = await browser.newPage({ viewport: { width: 1100, height: 1000 } });
  const origin = process.env.BASE_URL ?? 'http://localhost:8080';
  // The report must remain usable without outbound vPIC requests.
  await page.route('https://vpic.nhtsa.dot.gov/**', route => route.abort());
  await page.goto(origin);

  async function query(status = 200) {
    const response = page.waitForResponse(r => r.url().endsWith('/api/vin/decode') && r.request().method() === 'POST');
    await page.getByRole('button', { name: 'Consultar VIN', exact: true }).click();
    expect((await response).status()).toBe(status);
    await expect(page.getByRole('button', { name: 'Consultar VIN', exact: true })).toBeEnabled();
  }
  for (const { Role: role, Email: email, Password: password } of credentials) {
    await expect(page.getByRole('button', { name: 'Entrar' })).toBeEnabled();
    await page.getByLabel('Correo de sesión').fill(email);
    await page.getByLabel('Contraseña de sesión').fill(password);
    await page.getByRole('button', { name: 'Entrar' }).click();
    await expect(page.getByText('Rol: ' + role, { exact: true })).toBeVisible();
    await page.getByRole('button', { name: /^(Nueva inspección|Consultar referencia)$/ }).click(); await page.getByLabel('VIN de 17 caracteres').fill('1HGZZZAA8TZ000001');
    await query();
    await expect(page.getByText(/Aplicabilidad desconocida/)).toBeVisible();
    await expect(page.getByText(/no verifica ensamblaje/)).toBeVisible();
    await page.getByLabel('Contexto documentado').selectOption('us'); await query();
    await expect(page.getByText(/Candidatos: 1996 \/ 2026/)).toBeVisible();
    await page.getByLabel('Contexto documentado').selectOption('us-light-1980-2039'); await query();
    await expect(page.getByText(/Año modelo: 2026/)).toBeVisible();
    await expect(page.getByText(/Coincide bajo el perfil US declarado/)).toBeVisible();
    await page.getByRole('button', { name: /^(Nueva inspección|Consultar referencia)$/ }).click(); await page.getByLabel('VIN de 17 caracteres').fill('short'); await query(400);
    await expect(page.getByRole('alert')).toContainText('17 caracteres');
    await page.getByRole('button', { name: /^(Nueva inspección|Consultar referencia)$/ }).click(); await page.getByLabel('VIN de 17 caracteres').fill('ZZZAAAAA1AA000001');
    await page.getByLabel('Contexto documentado').selectOption('unspecified'); await query();
    await expect(page.getByText(/Sin referencia en el catálogo/)).toBeVisible();
    await page.getByLabel('Contexto documentado').selectOption('declared-not-required');
    await page.getByLabel('Fundamento de no exigencia').fill('Fundamento sintético para ejercicio de no exigencia.'); await query();
    await expect(page.getByText(/No exigido según declaración/)).toBeVisible();
    await page.getByRole('button', { name: /^(Nueva inspección|Consultar referencia)$/ }).click(); await page.getByLabel('VIN de 17 caracteres').fill('1HGZZZAA0TZ000001');
    await page.getByLabel('Contexto documentado').selectOption('us-light-1980-2039'); await query();
    await expect(page.getByText(/No coincide: requiere cotejo/)).toBeVisible();
    await expect(page.getByText(/Un VIN con estructura válida no certifica autenticidad física/)).toBeVisible();
    if (process.env.VIN_SCREENSHOT_PATH) await page.screenshot({ path: process.env.VIN_SCREENSHOT_PATH.replace('.png', '-' + role.toLowerCase() + '.png'), fullPage: true });
    await page.setViewportSize({ width: 390, height: 844 });
    expect(await page.evaluate(() => document.documentElement.scrollWidth <= window.innerWidth)).toBe(true);
    await page.setViewportSize({ width: 1100, height: 1000 });
    await page.getByRole('button', { name: 'Salir' }).click();
    console.log('VIN browser passed: ' + role + '; unknown, ambiguous, explicit US, invalid, unknown WMI, declared non-requirement and mismatch.');
  }
} finally { await browser.close(); }
