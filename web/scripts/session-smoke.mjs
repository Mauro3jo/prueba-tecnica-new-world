import { readFile } from 'node:fs/promises';
import { chromium, expect } from '@playwright/test';
const browser = await chromium.launch({ executablePath: process.env.BROWSER_EXECUTABLE_PATH || undefined,
  args: process.env.BROWSER_NO_SANDBOX === 'true' ? ['--no-sandbox', '--disable-dev-shm-usage'] : [] });
try {
  const page = await browser.newPage({ viewport: { width: 1100, height: 900 } });
  const origin = process.env.BASE_URL ?? 'http://localhost:8080';
  await page.goto(origin);
  await page.getByRole('link', { name: 'Acceso de usuario' }).click();
  await expect(page.getByRole('button', { name: 'Entrar' })).toBeEnabled();
  if (!process.env.DEMO_CREDENTIALS_FILE) throw new Error('Set DEMO_CREDENTIALS_FILE to the private local generated credential file.');
  const credentials = JSON.parse(await readFile(process.env.DEMO_CREDENTIALS_FILE, 'utf8'));
  for (const { Role: role, Email: email, Password: password } of credentials) {
    const expected = role === 'Supervisor' ? 200 : 403;
    await page.getByLabel('Correo de sesión').fill(email);
    await page.getByLabel('Contraseña de sesión').fill(password);
    await page.getByRole('button', { name: 'Entrar' }).click();
    await expect(page.getByText('Rol: ' + role, { exact: true })).toBeVisible();
    const probe = await page.request.get(origin + '/api/session/supervisor-check');
    expect(probe.status()).toBe(expected);
    if (expected === 403) expect(probe.headers()['content-type']).toContain('application/problem+json');
    if (process.env.SESSION_SCREENSHOT_PATH) await page.screenshot({ path: process.env.SESSION_SCREENSHOT_PATH.replace('.png', '-' + role.toLowerCase() + '.png'), fullPage: true });
    await page.getByRole('button', { name: 'Salir' }).click();
    await expect(page.getByRole('heading', { name: 'Iniciar sesión', exact: true })).toBeVisible();
    expect((await page.request.get(origin + '/api/session/me')).status()).toBe(401);
    console.log('Session browser passed: ' + role + ', role probe ' + expected + ', logout 401.');
  }
} finally { await browser.close(); }
