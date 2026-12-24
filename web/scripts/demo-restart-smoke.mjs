import { readFile, writeFile } from 'node:fs/promises';
import { createHash } from 'node:crypto';
import { request, expect } from '@playwright/test';
if (!process.env.DEMO_CREDENTIALS_FILE || !process.env.DEMO_SNAPSHOT_FILE) throw new Error('Set private credentials and DEMO_SNAPSHOT_FILE.');
const bytes = await readFile(process.env.DEMO_CREDENTIALS_FILE); const account = JSON.parse(bytes).find(x => x.Role === 'Inspector');
const client = await request.newContext({ baseURL: process.env.BASE_URL ?? 'http://localhost:8080' });
try {
  const csrf = await (await client.get('/api/session/csrf')).json(); expect((await client.post('/api/session/login', { headers: { 'X-CSRF-TOKEN': csrf.requestToken }, data: { email: account.Email, password: account.Password } })).status()).toBe(204);
  const response = await client.get('/api/inspections?pageSize=50'); expect(response.status()).toBe(200); const page = await response.json(); expect(page.total).toBeGreaterThanOrEqual(7);
  const details = []; for (const item of page.items) details.push(await (await client.get('/api/inspections/' + item.id)).json()); details.sort((a,b) => a.id.localeCompare(b.id));
  const snapshot = { credentialsDigest: createHash('sha256').update(bytes).digest('hex'), details };
  if (process.env.DEMO_RESTART_PHASE === 'before') await writeFile(process.env.DEMO_SNAPSHOT_FILE, JSON.stringify(snapshot));
  else { const original = JSON.parse(await readFile(process.env.DEMO_SNAPSHOT_FILE, 'utf8')); expect(snapshot).toEqual(original); }
  console.log(JSON.stringify({ restartPhase: process.env.DEMO_RESTART_PHASE, inspections: details.length, events: details.reduce((n,x) => n+x.events.length,0), identicalAfterRestart: process.env.DEMO_RESTART_PHASE !== 'before' }));
} finally { await client.dispose(); }
