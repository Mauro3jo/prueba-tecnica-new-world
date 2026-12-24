import { InspectionById } from './InspectionForms';
import VinQuery from './VinQuery';
import { useEffect, useState, type FormEvent } from 'react';
type Session = { id: string; email: string; roles: string[] };
class RequestError extends Error { constructor(public status: number, message: string) { super(message); } }
async function request<T>(path: string, init?: RequestInit): Promise<T> {
  const controller = new AbortController();
  const timer = window.setTimeout(() => controller.abort(), 5000);
  try {
    const response = await fetch('/api/session/' + path, { ...init, credentials: 'same-origin', signal: controller.signal });
    const body = response.status === 204 ? undefined : await response.json();
    if (!response.ok) throw new RequestError(response.status, body?.title ?? 'No se pudo completar la solicitud.');
    return body as T;
  } finally { window.clearTimeout(timer); }
}
async function write(path: string, body?: unknown) {
  const token = await request<{ requestToken: string }>('csrf');
  return request(path, { method: 'POST', headers: { 'Content-Type': 'application/json', 'X-CSRF-TOKEN': token.requestToken },
    body: body === undefined ? undefined : JSON.stringify(body) });
}
export default function SessionPanel() {
  const [createdId, setCreatedId] = useState('');
  const [session, setSession] = useState<Session | null>(null);
  const [email, setEmail] = useState(''); const [password, setPassword] = useState('');
  const [busy, setBusy] = useState(true); const [error, setError] = useState('');
  useEffect(() => {
    let active = true;
    request<Session>('me').then(user => { if (active) setSession(user); }).catch(e => {
      if (active && !(e instanceof RequestError && e.status === 401)) setError('Servicio de sesión no disponible.');
    }).finally(() => { if (active) setBusy(false); });
    return () => { active = false; };
  }, []);
  async function login(event: FormEvent) {
    event.preventDefault(); setBusy(true); setError('');
    try { await write('login', { email, password }); setPassword(''); setCreatedId(''); setSession(await request<Session>('me')); }
    catch (e) { setError(e instanceof RequestError ? e.message : 'No se pudo conectar con el servicio de sesión.'); }
    finally { setBusy(false); }
  }
  async function logout() {
    setBusy(true); setError('');
    try { await write('logout'); setSession(null); setPassword(''); setCreatedId(''); }
    catch (e) { if (e instanceof RequestError && e.status === 401) setSession(null); else setError('No se pudo cerrar la sesión. Intentá otra vez.'); }
    finally { setBusy(false); }
  }
  return <section className="panel session-panel" aria-label="Sesión de usuario">
    <h2>{session ? 'Sesión iniciada' : 'Iniciar sesión'}</h2>
    {error && <p role="alert" className="notice">{error}</p>}
    {busy && <p role="status">Comprobando sesión…</p>}
    {session ? <><p>{session.email}</p><p>Rol: {session.roles.join(', ')}</p><button disabled={busy} onClick={logout}>Salir</button><VinQuery onCreated={session.roles.includes('Inspector') ? setCreatedId : undefined} /><InspectionById key={createdId} supervisor={session.roles.includes('Supervisor')} createdId={createdId} /></> :
      <form onSubmit={login}><label>Correo de sesión<input type="email" required autoComplete="username" value={email} onChange={e => setEmail(e.target.value)} /></label>
        <label>Contraseña de sesión<input type="password" required autoComplete="current-password" value={password} onChange={e => setPassword(e.target.value)} /></label>
        <button disabled={busy}>Entrar</button></form>}
  </section>;
}
