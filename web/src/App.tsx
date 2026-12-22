import { useEffect, useState } from 'react';

type Health = { api: boolean; database: boolean };
export default function App() {
  const [attempt, setAttempt] = useState(0);
  const [health, setHealth] = useState<Health | null>(null);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState('');
  useEffect(() => {
    const controller = new AbortController();
    let active = true;
    const timeout = window.setTimeout(() => controller.abort(), 5000);
    setLoading(true); setError(''); setHealth(null);
    (async () => {
      try {
        const [api, database] = await Promise.all([
          fetch('/api/status', { signal: controller.signal }),
          fetch('/health/ready', { signal: controller.signal }),
        ]);
        if (!api.ok) throw new Error('API status failed');
        const status: unknown = await api.json();
        if (!status || typeof status !== 'object' || !('status' in status) || status.status !== 'ok')
          throw new Error('Unexpected API contract');
        const databaseReady = database.ok && await database.text() === 'Healthy';
        if (active) setHealth({ api: true, database: databaseReady });
      } catch {
        if (active) setError('No se pudo comprobar la conexión. Revisá los servicios y volvé a intentar.');
      } finally {
        window.clearTimeout(timeout);
        if (active) setLoading(false);
      }
    })();
    return () => { active = false; window.clearTimeout(timeout); controller.abort(); };
  }, [attempt]);
  return <main>
    <p className="eyebrow">NEW WORLD · ETAPA 1</p>
    <h1>Base técnica</h1>
    <p className="intro">Conexión entre la interfaz, la API y PostgreSQL.</p>
    <section aria-label="Estado de servicios" className="panel">
      <h2>Estado de servicios</h2>
      {loading && <p role="status">Comprobando conexión…</p>}
      {error && <p role="alert" className="notice">{error}</p>}
      {health && <dl>
        <div><dt>API</dt><dd className="good">Disponible</dd></div>
        <div><dt>PostgreSQL</dt><dd className={health.database ? 'good' : 'notice'}>{health.database ? 'Disponible' : 'No disponible'}</dd></div>
      </dl>}
      <button disabled={loading} onClick={() => setAttempt(value => value + 1)}>Volver a comprobar</button>
    </section>
    <p className="scope">Preparación del entorno. La funcionalidad de inspecciones se incorporará en etapas posteriores.</p>
  </main>;
}
