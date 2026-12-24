import { useEffect, useState, type FormEvent } from 'react';
import { InspectionError } from './inspection-client';
import { defaultListQuery, listInspections, type InspectionPage, type ListQuery } from './inspection-list-client';
const states: Record<string, string> = { Pending: 'Pendiente', Approved: 'Aprobada', Rejected: 'Rechazada' };
const fields: Record<string, string> = { vin: 'VIN', state: 'Estado', from: 'Desde', to: 'Hasta', sort: 'Orden', page: 'Página', pageSize: 'Tamaño de página', query: 'Filtros' };
export default function InspectionList({ onSelect, refreshKey = 0, initialState = '' }: { onSelect: (id: string) => void; refreshKey?: number; initialState?: string }) {
  const [draft, setDraft] = useState<ListQuery>({ ...defaultListQuery, state: initialState }); const [query, setQuery] = useState<ListQuery>({ ...defaultListQuery, state: initialState });
  const [result, setResult] = useState<InspectionPage | null>(null); const [busy, setBusy] = useState(true); const [error, setError] = useState(''); const [reload, setReload] = useState(0);
  useEffect(() => {
    const controller = new AbortController(); let active = true;
    setBusy(true); setError(''); setResult(null);
    listInspections(query, controller.signal).then(page => {
      if (!active) return;
      if (page.total > 0 && page.page > page.totalPages) setQuery(current => ({ ...current, page: page.totalPages }));
      else setResult(page);
    }).catch(e => {
      if (!active) return;
      if (e instanceof InspectionError) setError(e.status === 401 ? 'La sesión terminó. Volvé a ingresar.' : [e.message, ...Object.entries(e.errors).map(([field, messages]) => `${fields[field] ?? field}: ${messages.join(' ')}`)].join(' '));
      else setError('No se pudo cargar el historial. Volvé a intentar.');
    }).finally(() => { if (active) setBusy(false); });
    return () => { active = false; controller.abort(); };
  }, [query, reload, refreshKey]);
  function apply(event: FormEvent) { event.preventDefault(); setQuery({ ...draft, page: 1 }); }
  function clear() { setDraft({ ...defaultListQuery }); setQuery({ ...defaultListQuery }); }
  return <section aria-label="Historial de inspecciones" className="inspection-history"><h3>Historial de inspecciones</h3>
    <p>Buscá un VIN completo o parcial. Las fechas de registro y los filtros se muestran en UTC. Aplicá los filtros para actualizar los resultados.</p>
    <form onSubmit={apply}><fieldset disabled={busy}><legend>Filtros del historial</legend>
      <label>Buscar VIN<input maxLength={64} value={draft.vin} onChange={e => setDraft({ ...draft, vin: e.target.value })} autoComplete="off" spellCheck={false} /></label>
      <label>Estado del historial<select value={draft.state} onChange={e => setDraft({ ...draft, state: e.target.value })}><option value="">Todos los estados</option>{Object.entries(states).map(([value, label]) => <option key={value} value={value}>{label}</option>)}</select></label>
      <label>Desde (UTC)<input type="date" value={draft.from} onChange={e => setDraft({ ...draft, from: e.target.value })} /></label>
      <label>Hasta (UTC)<input type="date" value={draft.to} onChange={e => setDraft({ ...draft, to: e.target.value })} /></label>
      <label>Orden del historial<select value={draft.sort} onChange={e => setDraft({ ...draft, sort: e.target.value })}><option value="newest">Más recientes primero</option><option value="oldest">Más antiguas primero</option></select></label>
      <label>Inspecciones por página<select value={draft.pageSize} onChange={e => setDraft({ ...draft, pageSize: Number(e.target.value) })}>{[5, 20, 50].map(size => <option key={size} value={size}>{size}</option>)}</select></label>
      <button>Aplicar filtros</button><button type="button" onClick={clear}>Limpiar filtros</button>
    </fieldset></form>
    <button disabled={busy} onClick={() => setReload(value => value + 1)}>Actualizar historial</button>
    {busy && <p role="status">Cargando historial…</p>}{error && <p role="alert">{error}</p>}
    {result && <><p role="status">{result.total} inspecciones · Página {result.page} de {Math.max(1, result.totalPages)}</p>
      {result.items.length === 0 ? <p>No se encontraron inspecciones con estos filtros.</p> : <table className="inspection-table"><caption>Inspecciones encontradas</caption><thead><tr><th scope="col">VIN / ID</th><th scope="col">Estado</th><th scope="col">Registró / fecha UTC</th><th scope="col">Documento</th><th scope="col">Acción</th></tr></thead><tbody>{result.items.map(item => <tr key={item.id}>
        <th scope="row"><strong>{item.vin}</strong><small>ID: {item.id}</small></th><td data-label="Estado"><span className={'tag ' + item.state}>{states[item.state] ?? item.state}</span></td>
        <td data-label="Registro">{item.createdByEmail}<small><time dateTime={item.createdAt}>{new Date(item.createdAt).toLocaleString('es-AR', { timeZone: 'UTC', hourCycle: 'h23' })} UTC</time></small></td>
        <td data-label="Documento">Año: {item.documentYear ?? 'Sin informar'}<small>Versión: {item.version}</small></td>
        <td><button aria-label={`Abrir detalle de ${item.vin}, ID ${item.id}`} onClick={() => onSelect(item.id)}>Abrir detalle</button></td>
      </tr>)}</tbody></table>}
    </>}
    <nav aria-label="Páginas del historial"><button disabled={busy || !result || result.page <= 1} onClick={() => setQuery({ ...query, page: query.page - 1 })}>Página anterior</button><button disabled={busy || !result || result.page >= result.totalPages} onClick={() => setQuery({ ...query, page: query.page + 1 })}>Página siguiente</button></nav>
  </section>;
}
