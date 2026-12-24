import { useEffect, useState } from 'react';
import SessionPanel from './SessionPanel';

type Availability = 'checking' | 'available' | 'unavailable';
const label = (value: Availability) => value === 'checking' ? 'Comprobando…' : value === 'available' ? 'Disponible' : 'No disponible';
export default function App() {
  const [attempt, setAttempt] = useState(0);
  const [sessionVisible, setSessionVisible] = useState(false);
  const [api, setApi] = useState<Availability>('checking');
  const [database, setDatabase] = useState<Availability>('checking');
  const loading = api === 'checking' || database === 'checking';
  useEffect(() => {
    let active = true;
    const controllers = [new AbortController(), new AbortController()];
    setApi('checking'); setDatabase('checking');
    async function probe(path: string, controller: AbortController,
      read: (response: Response) => Promise<boolean>, update: (value: Availability) => void) {
      const timeout = window.setTimeout(() => controller.abort(), 3000);
      try {
        const response = await fetch(path, { signal: controller.signal });
        const available = response.ok && await read(response);
        if (active) update(available ? 'available' : 'unavailable');
      } catch {
        if (active) update('unavailable');
      } finally { window.clearTimeout(timeout); }
    }
    void probe('/api/status', controllers[0], async response => {
      const status: unknown = await response.json();
      return !!status && typeof status === 'object' && 'status' in status && status.status === 'ok';
    }, setApi);
    void probe('/health/ready', controllers[1], async response => await response.text() === 'Healthy', setDatabase);
    return () => { active = false; controllers.forEach(controller => controller.abort()); };
  }, [attempt]);
  return <main>
    <p className="eyebrow">NEW WORLD</p>
    <h1>Inspecciones VIN</h1>
    <p className="intro">Consulta de referencia y revisión documentada. Un VIN válido no certifica autenticidad física.</p>
    <section aria-label="Estado de servicios" className="panel">
      <h2>Estado de servicios</h2>
      {loading && <p role="status">Comprobando conexión…</p>}
      {api === 'unavailable' && <p role="alert" className="notice">No se pudo comprobar la API. Revisá el servicio y volvé a intentar.</p>}
      <dl>
        <div><dt>API</dt><dd className={api === 'available' ? 'good' : api === 'unavailable' ? 'notice' : ''}>{label(api)}</dd></div>
        <div><dt>PostgreSQL</dt><dd className={database === 'available' ? 'good' : database === 'unavailable' ? 'notice' : ''}>{label(database)}</dd></div>
      </dl>
      <button disabled={loading} onClick={() => setAttempt(value => value + 1)}>Volver a comprobar</button>
    </section>
    {sessionVisible ? <SessionPanel /> : <a href="#session" onClick={event => { event.preventDefault(); setSessionVisible(true); }}>Acceso de usuario</a>}
    <p className="scope">Consulta VIN, registro de inspecciones y revisión por Supervisor. Conservá el ID para volver al detalle. La validación VIN no certifica autenticidad física.</p>
  </main>;
}
