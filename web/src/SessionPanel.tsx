import InspectionList from './InspectionList';
import { InspectionById } from './InspectionForms';
import { readApi } from './http-response';
import VinQuery from './VinQuery';
import { useEffect, useState, type FormEvent } from 'react';
type Session = { id: string; email: string; roles: string[] };
class RequestError extends Error { constructor(public status: number, message: string) { super(message); } }
async function request<T>(path: string, init?: RequestInit): Promise<T> {
  const controller = new AbortController();
  const timer = window.setTimeout(() => controller.abort(), 5000);
  try {
    const response = await fetch('/api/session/' + path, { ...init, credentials: 'same-origin', signal: controller.signal });
    if (response.status === 204) return undefined as T;
    return readApi<T>(response, (status, _fields, message) => new RequestError(status, message));
  } finally { window.clearTimeout(timer); }
}
async function write(path: string, body?: unknown) {
  const token = await request<{ requestToken: string }>('csrf');
  return request(path, { method: 'POST', headers: { 'Content-Type': 'application/json', 'X-CSRF-TOKEN': token.requestToken },
    body: body === undefined ? undefined : JSON.stringify(body) });
}
export default function SessionPanel() {
  const [retained, setRetained] = useState<Session | null>(null);
  const [session, setSession] = useState<Session | null>(null);
  const [email, setEmail] = useState(''); const [password, setPassword] = useState('');
  const [busy, setBusy] = useState(true); const [error, setError] = useState('');
  useEffect(() => {
    let active = true;
    request<Session>('me').then(user => { if (active) { setSession(user); setRetained(user); } }).catch(e => {
      if (active && !(e instanceof RequestError && e.status === 401)) setError('Servicio de sesión no disponible.');
    }).finally(() => { if (active) setBusy(false); });
    return () => { active = false; };
  }, []);
  useEffect(() => { const expire = () => { if (!retained) return; setSession(null); setError('La sesión terminó. Tu borrador sigue en esta pestaña; ingresá con la misma cuenta para continuar.'); }; window.addEventListener('session-expired', expire); return () => window.removeEventListener('session-expired', expire); }, [retained]);
  async function login(event: FormEvent) {
    event.preventDefault(); setBusy(true); setError('');
    try { await write('login', { email, password }); setPassword(''); const user = await request<Session>('me'); setSession(user); setRetained(user); }
    catch (e) { setError(e instanceof RequestError ? e.message : 'No se pudo conectar con el servicio de sesión.'); }
    finally { setPassword(''); setBusy(false); }
  }
  async function logout() {
    setBusy(true); setError('');
    try { await write('logout'); setSession(null); setPassword(''); setRetained(null); }
    catch (e) { if (e instanceof RequestError && e.status === 401) setSession(null); else setError('No se pudo cerrar la sesión. Intentá otra vez.'); }
    finally { setBusy(false); }
  }
  return <section className="panel session-panel" aria-label="Sesión de usuario">
    <h2>{session ? 'Sesión iniciada' : 'Iniciar sesión'}</h2>
    {error && <p role="alert" className="notice">{error}</p>}
    {busy && <p role="status">Comprobando sesión…</p>}
    {session ? <header className="session-bar"><div><p>{session.email}</p><p>Rol: {session.roles.join(', ')}</p></div><button className="secondary" disabled={busy} onClick={logout}>Salir</button></header> :
      <form onSubmit={login}><label>Correo de sesión<input type="email" required autoComplete="username" value={email} onChange={e => setEmail(e.target.value)} /></label>
        <label>Contraseña de sesión<input type="password" required autoComplete="current-password" value={password} onChange={e => setPassword(e.target.value)} /></label>
        <button disabled={busy}>Entrar</button></form>}
    {retained && <div hidden={!session}><Workspace key={retained.id} user={retained} /></div>}
  </section>;
}

function Workspace({ user }: { user: Session }) {
  const supervisor = user.roles.includes('Supervisor');
  const [tab, setTab] = useState(supervisor ? 'history' : 'vin');
  const [historyOpened, setHistoryOpened] = useState(supervisor);
  const [revision, setRevision] = useState(0);
  const [selection, setSelection] = useState({ id: '', revision: 0 });
  const select = (id: string) => { setSelection(current => ({ id, revision: current.revision + 1 })); setTab('detail'); };
  return <><nav className="workspace-nav" aria-label="Trabajo de inspección">
    <button aria-current={tab === 'vin' ? 'page' : undefined} onClick={() => setTab('vin')}>{supervisor ? 'Consultar referencia' : 'Nueva inspección'}</button>
    <button aria-current={tab === 'history' ? 'page' : undefined} onClick={() => { setHistoryOpened(true); setTab('history'); }}>Ver historial de inspecciones</button>
    <button aria-current={tab === 'detail' ? 'page' : undefined} onClick={() => setTab('detail')}>Abrir por ID</button>
  </nav>
  <div hidden={tab !== 'vin'}><VinQuery onCreated={user.roles.includes('Inspector') ? id => { setRevision(v => v + 1); select(id); } : undefined} /></div>
  {historyOpened && <div hidden={tab !== 'history'}>{supervisor && <p className="inbox-note">Bandeja de revisión: inicialmente muestra pendientes. Cambiá el filtro para consultar todas las decisiones.</p>}<InspectionList initialState={supervisor ? 'Pending' : ''} refreshKey={revision} onSelect={select} /></div>}
  <div hidden={tab !== 'detail'}><InspectionById key={selection.id + selection.revision} supervisor={supervisor} createdId="" selectedId={selection.id} onResolved={() => setRevision(v => v + 1)} /></div>
  </>;
}
