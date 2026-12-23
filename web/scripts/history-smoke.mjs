import { readFile, mkdir } from 'node:fs/promises';
import { chromium, expect } from '@playwright/test';
if (!process.env.DEMO_CREDENTIALS_FILE) throw new Error('Set DEMO_CREDENTIALS_FILE to the private generated file.');
const accounts = JSON.parse(await readFile(process.env.DEMO_CREDENTIALS_FILE, 'utf8'));
const origin = process.env.BASE_URL ?? 'http://localhost:8080'; const evidence = process.env.HISTORY_EVIDENCE_DIR;
if (evidence) await mkdir(evidence, { recursive: true });
const browser = await chromium.launch({ executablePath: process.env.BROWSER_EXECUTABLE_PATH || undefined, args: process.env.BROWSER_NO_SANDBOX === 'true' ? ['--no-sandbox', '--disable-dev-shm-usage'] : [] });
try {
  async function login(role) {
    const context = await browser.newContext({ viewport: { width: 1100, height: 1000 } }); const page = await context.newPage();
    expect((await page.request.get(origin + '/api/inspections')).status()).toBe(401);
    await page.goto(origin);  const account = accounts.find(x => x.Role === role);
    await page.getByLabel('Correo de sesión').fill(account.Email); await page.getByLabel('Contraseña de sesión').fill(account.Password); await page.getByRole('button', { name: 'Entrar' }).click();
    await expect(page.getByText('Rol: ' + role, { exact: true })).toBeVisible(); return page;
  }
  async function write(page, path, data, status) {
    const csrf = await (await page.request.get(origin + '/api/session/csrf')).json();
    const response = await page.request.post(origin + path, { headers: { 'X-CSRF-TOKEN': csrf.requestToken }, data });
    expect(response.status()).toBe(status); return response.json();
  }
  async function apply(page, status = 200) {
    const awaited = page.waitForResponse(r => r.url().includes('/api/inspections?') && r.request().method() === 'GET');
    await page.getByRole('button', { name: 'Aplicar filtros' }).click(); const response = await awaited; expect(response.status()).toBe(status);
    await expect(page.getByRole('button', { name: 'Actualizar historial' })).toBeEnabled(); return response.json();
  }
  async function pageChange(page, name) {
    const awaited = page.waitForResponse(r => r.url().includes('/api/inspections?') && r.request().method() === 'GET');
    await page.getByRole('button', { name }).click(); const response = await awaited; expect(response.status()).toBe(200); const result = await response.json();
    await expect(page.getByRole('region', { name: 'Historial de inspecciones' }).getByRole('status')).toHaveText(`${result.total} inspecciones · Página ${result.page} de ${Math.max(1, result.totalPages)}`); return result;
  }
  const inspector = await login('Inspector'); const prefix = 'ZZZBBBBB1A'; const suffix = String(Date.now()).slice(-6); const records = [];
  for (let n = 0; n < 7; n++) records.push(await write(inspector, '/api/inspections', { vin: prefix + suffix + n, profile: 'unspecified', documentYear: 2020, observations: 'Preparación sintética del smoke de historial.', differences: 'Referencia limitada, sin conclusión de autenticidad.' }, 201));
  const day = (await (await inspector.request.get(origin + '/api/inspections/' + records[0].id)).json()).createdAt.slice(0, 10);
  const supervisor = await login('Supervisor');
  await write(supervisor, '/api/inspections/' + records[0].id + '/decision', { version: 1, decision: 'approve', reason: 'Revisión sintética inicial del historial.' }, 200);
  await write(supervisor, '/api/inspections/' + records[1].id + '/decision', { version: 1, decision: 'reject', reason: 'Cotejo sintético adicional requerido.' }, 200);
  async function showAndFilter(page, state = '') {
    await page.getByRole('button', { name: 'Ver historial de inspecciones' }).click(); await expect(page.getByRole('button', { name: 'Aplicar filtros' })).toBeEnabled();
    await page.getByLabel('Buscar VIN').fill(' ' + (prefix + suffix).toLowerCase() + ' '); await page.getByLabel('Estado del historial').selectOption(state);
    await page.getByLabel('Desde (UTC)').fill(day); await page.getByLabel('Hasta (UTC)').fill(day);
    await page.getByLabel('Orden del historial').selectOption('oldest'); await page.getByLabel('Inspecciones por página').selectOption('5'); return apply(page);
  }
  const first = await showAndFilter(inspector); expect(first.total).toBe(7); expect(first.items.map(x => x.id)).toEqual(records.slice(0, 5).map(x => x.id));
  const second = await pageChange(inspector, 'Página siguiente'); expect(second.items.map(x => x.id)).toEqual(records.slice(5).map(x => x.id));
  expect(new Set([...first.items, ...second.items].map(x => x.id)).size).toBe(7); await pageChange(inspector, 'Página anterior');
  const history = inspector.getByRole('region', { name: 'Historial de inspecciones' });
  if (evidence) await history.screenshot({ path: evidence + '/01-historial-escritorio.png' });
  await inspector.setViewportSize({ width: 390, height: 844 }); expect(await inspector.evaluate(() => document.documentElement.scrollWidth <= window.innerWidth)).toBe(true);
  if (evidence) await history.screenshot({ path: evidence + '/02-historial-movil.png' }); await inspector.setViewportSize({ width: 1100, height: 1000 });
  await inspector.getByLabel('Estado del historial').selectOption('Approved'); const approved = await apply(inspector); expect(approved.total).toBe(1);
  await history.getByRole('button', { name: /Abrir detalle de/ }).click(); await expect(inspector.getByRole('region', { name: 'Detalle de inspección' })).toBeFocused();
  await expect(inspector.getByText('Estado: Aprobada · Versión: 2')).toBeVisible(); expect(await inspector.getByRole('button', { name: 'Aprobar inspección' }).count()).toBe(0);
  const pending = await showAndFilter(supervisor, 'Pending'); expect(pending.total).toBe(5); expect(pending.items[0].id).toBe(records[2].id);
  await supervisor.getByRole('region', { name: 'Historial de inspecciones' }).getByRole('button', { name: /Abrir detalle de/ }).first().click();
  await expect(supervisor.getByText('Estado: Pendiente · Versión: 1')).toBeVisible(); await supervisor.getByLabel('Motivo de decisión').fill('Revisión sintética abierta desde el historial.');
  const resolved = supervisor.waitForResponse(r => r.url().endsWith('/decision') && r.request().method() === 'POST');
  await supervisor.getByRole('button', { name: 'Aprobar inspección' }).click(); await supervisor.getByRole('button', { name: 'Confirmar decisión', exact: true }).click(); expect((await resolved).status()).toBe(200);
  await expect(supervisor.getByText('Estado: Aprobada · Versión: 2')).toBeVisible(); await supervisor.getByRole('button', { name: 'Ver historial de inspecciones' }).click(); await expect(supervisor.getByRole('region', { name: 'Historial de inspecciones' }).getByRole('status')).toHaveText('4 inspecciones · Página 1 de 1');
  await expect(supervisor.getByRole('region', { name: 'Historial de inspecciones' }).getByText(records[2].id, { exact: true })).toHaveCount(0);
  await supervisor.getByRole('button', { name: 'Abrir por ID', exact: true }).click(); if (evidence) await supervisor.getByRole('region', { name: 'Detalle de inspección' }).screenshot({ path: evidence + '/03-resolucion-desde-historial.png' });
  await inspector.getByRole('button', { name: 'Ver historial de inspecciones' }).click(); await inspector.getByLabel('Buscar VIN').fill('I'); const invalid = await apply(inspector, 400); expect(invalid.errors.vin).toBeTruthy(); await expect(history.getByRole('alert')).toContainText('VIN:'); await expect(history.locator('tbody tr')).toHaveCount(0);
  await inspector.getByLabel('Buscar VIN').fill('YYYYYYYYYYYYYYYYY'); await apply(inspector); await expect(history.getByText('No se encontraron inspecciones con estos filtros.')).toBeVisible();
  console.log(JSON.stringify({ historySmoke: 'passed', syntheticRowsCreatedByAPI: 7, pageLengths: [first.items.length, second.items.length], uniqueRowsAcrossPages: 7, roles: ['Inspector', 'Supervisor'], filters: ['normalizedPartialVIN', 'state', 'UTCfromTo'], sort: 'oldest', anonymous: 401, invalidFilter: 400, emptyResult: true, inspectorDetailReadOnly: true, supervisorDecision: 200, pendingAfterDecision: 4, mobileOverflow: false }));
} finally { await browser.close(); }
