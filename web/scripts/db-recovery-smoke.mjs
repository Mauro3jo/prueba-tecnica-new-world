import { readFile } from 'node:fs/promises';
import { chromium, expect } from '@playwright/test';
if (!process.env.DEMO_CREDENTIALS_FILE) throw new Error('Set the private generated credential file.');
const accounts = JSON.parse(await readFile(process.env.DEMO_CREDENTIALS_FILE, 'utf8'));
const browser = await chromium.launch({ executablePath: process.env.BROWSER_EXECUTABLE_PATH || undefined, args: process.env.BROWSER_NO_SANDBOX === 'true' ? ['--no-sandbox', '--disable-dev-shm-usage'] : [] });
try {
  for (const account of accounts) {
    const page = await browser.newPage(); await page.goto(process.env.BASE_URL ?? 'http://localhost:8080'); await page.getByRole('link', { name: 'Acceso de usuario' }).click();
    await expect(page.getByRole('button', { name: 'Entrar' })).toBeEnabled(); const attempts = [];
    async function enter() {
      await page.getByLabel('Correo de sesión').fill(account.Email); await page.getByLabel('Contraseña de sesión').fill(account.Password);
      const response = page.waitForResponse(r => r.url().endsWith('/api/session/login') && r.request().method() === 'POST');
      await page.getByRole('button', { name: 'Entrar' }).click(); const result = await response; attempts.push(result.status()); return result;
    }
    let result = await enter();
    if (result.status() === 503) {
      expect(result.headers()['content-type']).toContain('application/problem+json'); await expect(page.getByRole('alert')).toContainText('temporalmente no disponible');
      await expect(page.getByLabel('Contraseña de sesión')).toHaveValue('');
      // Explicit user re-entry after a transient error; the application never retries writes.
      result = await enter();
    }
    expect(result.status()).toBe(204); await expect(page.getByText('Rol: ' + account.Role, { exact: true })).toBeVisible();
    await page.getByRole('button', { name: 'Ver historial de inspecciones' }).click(); await expect(page.getByRole('button', { name: 'Aplicar filtros' })).toBeEnabled();
    expect(await page.getByRole('region', { name: 'Historial de inspecciones' }).getByRole('listitem').count()).toBeGreaterThan(0);
    console.log(JSON.stringify({ recoveryRole: account.Role, loginStatuses: attempts, historyRecovered: true, automaticMutationRetries: false }));
  }
} finally { await browser.close(); }
