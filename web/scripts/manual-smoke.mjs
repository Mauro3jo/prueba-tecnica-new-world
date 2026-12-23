import { readFile, mkdir, writeFile } from 'node:fs/promises';
import { chromium, expect } from '@playwright/test';
if (!process.env.DEMO_CREDENTIALS_FILE) throw new Error('Set the private generated DEMO_CREDENTIALS_FILE.');
const accounts = JSON.parse(await readFile(process.env.DEMO_CREDENTIALS_FILE, 'utf8'));
const origin = process.env.BASE_URL ?? 'http://localhost:8080'; const captures = process.env.MANUAL_CAPTURE_DIR;
if (captures) await mkdir(captures, { recursive: true });
const browser = await chromium.launch({ executablePath: process.env.BROWSER_EXECUTABLE_PATH || undefined, args: process.env.BROWSER_NO_SANDBOX === 'true' ? ['--no-sandbox', '--disable-dev-shm-usage'] : [] });
try {
  async function login(role, emptyCapture = false) {
    const page = await browser.newPage({ viewport: { width: 1100, height: 1000 } }); await page.goto(origin);
    await expect(page.getByRole('heading', { name: 'Inspecciones VIN', exact: true })).toBeVisible();
    await page.getByLabel('Correo de sesión').focus(); await expect(page.getByLabel('Correo de sesión')).toBeFocused();
    await expect(page.getByRole('button', { name: 'Entrar' })).toBeEnabled();
    if (captures && emptyCapture) await page.screenshot({ path: captures + '/01-inicio-sesion.png', fullPage: true });
    const account = accounts.find(x => x.Role === role);
    await page.getByLabel('Correo de sesión').fill(account.Email); await page.keyboard.press('Tab'); await expect(page.getByLabel('Contraseña de sesión')).toBeFocused();
    await page.getByLabel('Contraseña de sesión').fill(account.Password); await page.getByRole('button', { name: 'Entrar' }).click();
    await expect(page.getByText('Rol: ' + role, { exact: true })).toBeVisible(); return page;
  }
  async function capture(locator, name) { if (captures) await locator.screenshot({ path: captures + '/' + name }); }
  async function detail(page, id) {
    await page.getByRole('button', { name: 'Abrir por ID', exact: true }).click(); await page.getByLabel('ID de inspección').fill(id); await page.getByRole('button', { name: 'Abrir / actualizar detalle' }).click();
    const section = page.getByRole('region', { name: 'Detalle de inspección' }); await expect(section).toBeVisible(); return section;
  }
  async function decide(page, decision, reason, status = 200) {
    await page.getByLabel('Motivo de decisión').fill(reason); const awaited = page.waitForResponse(r => r.url().endsWith('/decision') && r.request().method() === 'POST');
    await page.getByRole('button', { name: decision === 'approve' ? 'Aprobar inspección' : 'Rechazar inspección' }).click(); await page.getByRole('button', { name: 'Confirmar decisión', exact: true }).click(); const response = await awaited; expect(response.status()).toBe(status); return response;
  }
  const inspector = await login('Inspector', true);
  const freshResponse = await inspector.request.get(origin + '/api/inspections?pageSize=50'); expect(freshResponse.status()).toBe(200); const fresh = await freshResponse.json();
  expect(fresh.total).toBe(6); expect(fresh.items.filter(x => x.state === 'Pending')).toHaveLength(4); expect(fresh.items.filter(x => x.state === 'Approved')).toHaveLength(1); expect(fresh.items.filter(x => x.state === 'Rejected')).toHaveLength(1);
  const discrepancy = fresh.items.find(x => x.vin === '1HGZZZAA8TZ000001'); const unknown = fresh.items.find(x => x.vin === 'ZZZAAAAA1AA000001');
  await inspector.getByRole('button', { name: 'Ver historial de inspecciones' }).click(); await expect(inspector.getByRole('button', { name: 'Aplicar filtros' })).toBeEnabled();
  await inspector.getByLabel('Inspecciones por página').selectOption('5'); await inspector.getByRole('button', { name: 'Aplicar filtros' }).click();
  const history = inspector.getByRole('region', { name: 'Historial de inspecciones' }); await expect(history.getByRole('status')).toHaveText('6 inspecciones · Página 1 de 2'); await capture(history, '02-historial-ejemplos.png');
  await inspector.getByRole('button', { name: 'Página siguiente' }).click(); await expect(history.getByRole('status')).toHaveText('6 inspecciones · Página 2 de 2'); expect(await history.locator('tbody tr').count()).toBe(1);
  const seededDetail = await detail(inspector, discrepancy.id); await expect(seededDetail.locator('.comparison')).toContainText('2020'); await expect(seededDetail.getByText(/Año VIN condicional al contexto: 2026/)).toBeVisible(); await capture(seededDetail, '03-cotejo-documental.png');
  expect(await inspector.getByRole('button', { name: 'Aprobar inspección' }).count()).toBe(0);
  await inspector.getByRole('button', { name: /^(Nueva inspección|Consultar referencia)$/ }).click(); await inspector.getByLabel('VIN de 17 caracteres').fill('1HGZZZAA8TZ000001'); await inspector.getByLabel('Contexto documentado').selectOption('us-light-1980-2039');
  await inspector.getByRole('button', { name: 'Consultar VIN', exact: true }).click(); await expect(inspector.getByRole('region', { name: 'Resultado VIN' })).toBeVisible();
  await inspector.getByLabel('Fabricante documental (opcional)').fill('AMERICAN HONDA MOTOR CO., INC.'); await inspector.getByLabel('Año documental (opcional)').fill('2020');
  await inspector.getByLabel('Observaciones', { exact: true }).fill('Ejercicio del manual: cotejo de documentación ficticia.'); await inspector.getByLabel('Diferencias o ausencia explícita').fill('Año declarado 2020 frente a año VIN condicional 2026. Requiere revisión; no prueba adulteración.');
  await capture(inspector.getByRole('region', { name: 'Registrar inspección' }), '04-registro-inspector.png');
  const createdResponse = inspector.waitForResponse(r => r.url().endsWith('/api/inspections') && r.request().method() === 'POST'); await inspector.getByRole('button', { name: 'Guardar inspección pendiente' }).click(); const created = await createdResponse; expect(created.status()).toBe(201); const { id } = await created.json();
  await detail(inspector, id);
  const csrf = await (await inspector.request.get(origin + '/api/session/csrf')).json(); const denied = await inspector.request.post(origin + '/api/inspections/' + id + '/decision', { headers: { 'X-CSRF-TOKEN': csrf.requestToken }, data: { version: 1, decision: 'approve', reason: 'Intento sintético sin perfil.' } }); expect(denied.status()).toBe(403);
  const supervisor = await login('Supervisor'); const otherSupervisor = await login('Supervisor');
  await supervisor.getByRole('button', { name: 'Ver historial de inspecciones' }).click(); await expect(supervisor.getByRole('button', { name: 'Aplicar filtros' })).toBeEnabled();
  await supervisor.getByLabel('Buscar VIN').fill('1hgzzzaa8tz000001'); await supervisor.getByLabel('Estado del historial').selectOption('Pending'); await supervisor.getByRole('button', { name: 'Aplicar filtros' }).click();
  await expect(supervisor.getByRole('region', { name: 'Historial de inspecciones' }).getByRole('status')).toHaveText('2 inspecciones · Página 1 de 1');
  await supervisor.getByRole('button', { name: new RegExp('Abrir detalle de .*' + id) }).click(); await expect(supervisor.getByRole('region', { name: 'Detalle de inspección' })).toBeFocused(); await detail(otherSupervisor, id);
  await supervisor.getByLabel('Motivo de decisión').fill('Revisión sintética aprobada conservando la diferencia documental. No certifica autenticidad física.'); await capture(supervisor.getByRole('region', { name: 'Detalle de inspección' }), '05-decision-supervisor.png');
  await supervisor.getByRole('button', { name: 'Aprobar inspección' }).click(); await capture(supervisor.getByRole('alertdialog'), '11-confirmacion-decision.png'); await supervisor.getByRole('button', { name: 'Volver sin resolver' }).click(); await expect(supervisor.getByRole('button', { name: 'Aprobar inspección' })).toBeFocused();
  await decide(supervisor, 'approve', 'Revisión sintética aprobada conservando la diferencia documental. No certifica autenticidad física.'); await expect(supervisor.getByText('Estado: Aprobada · Versión: 2')).toBeVisible(); await capture(supervisor.getByRole('region', { name: 'Detalle de inspección' }), '06-inspeccion-aprobada.png');
  await decide(otherSupervisor, 'reject', 'Decisión sintética sobre una versión anterior.', 409); await expect(otherSupervisor.getByRole('alert')).toContainText('Conflicto de versión'); await capture(otherSupervisor.getByRole('region', { name: 'Inspección por ID' }), '07-conflicto-version.png');
  await otherSupervisor.getByRole('button', { name: 'Abrir / actualizar detalle' }).click(); await expect(otherSupervisor.getByText('Estado: Aprobada · Versión: 2')).toBeVisible();
  await detail(supervisor, unknown.id); await decide(supervisor, 'reject', 'Ejercicio: falta documentación ficticia para completar el cotejo. WMI desconocido no demuestra adulteración.'); await expect(supervisor.getByText('Estado: Rechazada · Versión: 2')).toBeVisible(); await capture(supervisor.getByRole('region', { name: 'Detalle de inspección' }), '08-inspeccion-rechazada.png');
  await inspector.getByRole('button', { name: /^(Nueva inspección|Consultar referencia)$/ }).click(); await inspector.getByLabel('VIN de 17 caracteres').fill('123'); await inspector.getByRole('button', { name: 'Consultar VIN', exact: true }).click(); await expect(inspector.getByRole('region', { name: 'Consulta VIN' }).getByRole('alert')).toContainText('17 caracteres'); await capture(inspector.getByRole('region', { name: 'Consulta VIN' }), '09-error-vin.png');
  await inspector.getByRole('button', { name: 'Ver historial de inspecciones' }).click(); await inspector.getByRole('button', { name: 'Limpiar filtros' }).click(); await expect(history.getByRole('status')).toHaveText('7 inspecciones · Página 1 de 1'); await inspector.getByLabel('Inspecciones por página').selectOption('5'); await inspector.getByRole('button', { name: 'Aplicar filtros' }).click(); await expect(history.getByRole('status')).toHaveText('7 inspecciones · Página 1 de 2');
  await inspector.setViewportSize({ width: 390, height: 844 }); expect(await inspector.evaluate(() => document.documentElement.scrollWidth <= window.innerWidth)).toBe(true); await capture(history, '10-historial-movil.png');
  const final = await (await inspector.request.get(origin + '/api/inspections/' + id)).json(); expect(final.state).toBe('Approved'); expect(final.version).toBe(2); expect(final.events).toHaveLength(2);
  const result = { manualSmoke: 'passed', observedAtUtc: new Date().toISOString(), sourceHead: process.env.SOURCE_HEAD ?? null, trackedSourceDirty: process.env.SOURCE_TRACKED_DIRTY === 'true', cleanSeed: { total: 6, pending: 4, approved: 1, rejected: 1 }, createdId: id, inspectorDecision: 403, supervisorDecision: 200, staleDecision: 409, finalVersion: 2, finalEvents: 2, rejectionExercised: true, keyboardNavigation: true, mobileOverflow: false, noCredentialsInCaptures: true };
  if (captures) await writeFile(captures + '/ejecucion.json', JSON.stringify(result, null, 2) + '\n'); console.log(JSON.stringify(result));
} finally { await browser.close(); }
