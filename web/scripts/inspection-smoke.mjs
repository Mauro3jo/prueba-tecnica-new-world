import { readFile, mkdir } from 'node:fs/promises';
import { chromium, expect } from '@playwright/test';
if (!process.env.DEMO_CREDENTIALS_FILE) throw new Error('Set DEMO_CREDENTIALS_FILE to the private generated file.');
const credentials = JSON.parse(await readFile(process.env.DEMO_CREDENTIALS_FILE, 'utf8'));
const origin = process.env.BASE_URL ?? 'http://localhost:8080';
const browser = await chromium.launch({ executablePath: process.env.BROWSER_EXECUTABLE_PATH || undefined,
  args: process.env.BROWSER_NO_SANDBOX === 'true' ? ['--no-sandbox', '--disable-dev-shm-usage'] : [] });
const evidence = process.env.INSPECTION_EVIDENCE_DIR;
if (evidence) await mkdir(evidence, { recursive: true });
try {
  async function login(role) {
    const context = await browser.newContext({ viewport: { width: 1100, height: 1000 } }); const page = await context.newPage();
    await page.route('https://vpic.nhtsa.dot.gov/**', route => route.abort());
    await page.goto(origin);
    const account = credentials.find(c => c.Role === role);
    await page.getByLabel('Correo de sesión').fill(account.Email); await page.getByLabel('Contraseña de sesión').fill(account.Password);
    await page.getByRole('button', { name: 'Entrar' }).click(); await expect(page.getByText('Rol: ' + role, { exact: true })).toBeVisible(); return page;
  }
  async function open(page, id) {
    await page.getByRole('button', { name: 'Abrir por ID', exact: true }).click(); await page.getByLabel('ID de inspección').fill(id); await page.getByRole('button', { name: 'Abrir / actualizar detalle' }).click();
    await expect(page.getByRole('region', { name: 'Detalle de inspección' })).toBeVisible();
  }
  const inspector = await login('Inspector');
  await inspector.getByRole('button', { name: /^(Nueva inspección|Consultar referencia)$/ }).click(); await inspector.getByLabel('VIN de 17 caracteres').fill('1HGZZZAA8TZ000001');
  await inspector.getByLabel('Contexto documentado').selectOption('us-light-1980-2039');
  await inspector.getByRole('button', { name: 'Consultar VIN', exact: true }).click();
  await expect(inspector.getByRole('region', { name: 'Resultado VIN' })).toBeVisible();
  await inspector.getByLabel('Fabricante documental (opcional)').fill('Fabricante documental sintético');
  await inspector.getByLabel('Procedencia documental (opcional)').fill('Procedencia documental ficticia');
  await inspector.getByLabel('Año documental (opcional)').fill('2020');
  await inspector.getByLabel('Observaciones', { exact: true }).fill('Cotejo de documentación ficticia para el ejercicio.');
  await inspector.getByLabel('Diferencias o ausencia explícita').fill('Año declarado 2020 frente a año VIN condicional 2026: requiere revisión.');
  const createResponse = inspector.waitForResponse(r => r.url().endsWith('/api/inspections') && r.request().method() === 'POST');
  await inspector.getByRole('button', { name: 'Guardar inspección pendiente' }).click();
  const created = await createResponse; expect(created.status()).toBe(201); const { id } = await created.json();
  await open(inspector, id); const initial = await (await inspector.request.get(origin + '/api/inspections/' + id)).json();
  expect(initial.state).toBe('Pending'); expect(initial.version).toBe(1); expect(initial.events).toHaveLength(1);
  expect(initial.documentYear).toBe(2020); expect(initial.report.modelYear.year).toBe(2026);
  expect(initial.report.findings.some(f => f.code === 'DOCUMENT_YEAR_DIFFERENCE')).toBe(true);
  expect(initial.createdById).toBe(initial.events[0].actorId);
  await expect(inspector.getByRole('button', { name: 'Aprobar inspección' })).toHaveCount(0);
  const token = await (await inspector.request.get(origin + '/api/session/csrf')).json();
  const forbidden = await inspector.request.post(origin + '/api/inspections/' + id + '/decision', { headers: { 'X-CSRF-TOKEN': token.requestToken }, data: { version: 1, decision: 'approve', reason: 'Intento sintético no autorizado.' } });
  expect(forbidden.status()).toBe(403); expect(forbidden.headers()['content-type']).toContain('application/problem+json');
  const after403 = await (await inspector.request.get(origin + '/api/inspections/' + id)).json(); expect(after403).toEqual(initial);
  if (evidence) await inspector.screenshot({ path: evidence + '/01-inspector-pendiente.png', fullPage: true });
  const a = await login('Supervisor'); const b = await login('Supervisor');
  await open(a, id); await open(b, id); await expect(a.getByText('Estado: Pendiente · Versión: 1')).toBeVisible(); await expect(b.getByText('Estado: Pendiente · Versión: 1')).toBeVisible();
  await a.getByLabel('Motivo de decisión').fill('Cotejo sintético revisado: se conserva constancia de la diferencia documental.');
  const approvedResponse = a.waitForResponse(r => r.url().endsWith('/decision') && r.request().method() === 'POST');
  await a.getByRole('button', { name: 'Aprobar inspección' }).click(); await a.getByRole('button', { name: 'Confirmar decisión', exact: true }).click(); expect((await approvedResponse).status()).toBe(200);
  await expect(a.getByText('Estado: Aprobada · Versión: 2')).toBeVisible();
  await b.getByLabel('Motivo de decisión').fill('Decisión sintética sobre una versión anterior.');
  const conflictResponse = b.waitForResponse(r => r.url().endsWith('/decision') && r.request().method() === 'POST');
  await b.getByRole('button', { name: 'Rechazar inspección' }).click(); await b.getByRole('button', { name: 'Confirmar decisión', exact: true }).click(); const conflict = await conflictResponse; expect(conflict.status()).toBe(409); expect(conflict.headers()['content-type']).toContain('application/problem+json');
  await expect(b.getByRole('alert')).toContainText('Conflicto de versión'); await expect(b.getByRole('button', { name: 'Aprobar inspección' })).toBeDisabled();
  if (evidence) await b.screenshot({ path: evidence + '/02-supervisor-conflicto.png', fullPage: true });
  await b.getByRole('button', { name: 'Abrir / actualizar detalle' }).click(); await expect(b.getByText('Estado: Aprobada · Versión: 2')).toBeVisible();
  const final = await (await b.request.get(origin + '/api/inspections/' + id)).json();
  expect(final.version).toBe(2); expect(final.state).toBe('Approved'); expect(final.events).toHaveLength(2); expect(final.events.filter(e => e.kind === 'Approved' || e.kind === 'Rejected')).toHaveLength(1);
  await inspector.getByRole('button', { name: 'Abrir / actualizar detalle' }).click(); await expect(inspector.getByText('Estado: Aprobada · Versión: 2')).toBeVisible();
  if (evidence) await a.screenshot({ path: evidence + '/03-supervisor-resuelta.png', fullPage: true });
  await b.setViewportSize({ width: 390, height: 844 }); expect(await b.evaluate(() => document.documentElement.scrollWidth <= window.innerWidth)).toBe(true);
  if (evidence) await b.screenshot({ path: evidence + '/04-detalle-movil.png', fullPage: true });
  console.log(JSON.stringify({ inspectionId: id, create: 201, inspectorDecision: 403, supervisorDecision: 200, staleDecision: 409, state: final.state, version: final.version, events: final.events.length, documentaryYear: 2020, conditionalVinYear: 2026, mobileOverflow: false }));
} finally { await browser.close(); }
