import { useEffect, useId, useRef, useState, type FormEvent } from 'react';
import { createInspection, loadInspection, decideInspection, InspectionError, type Detail } from './inspection-client';
import type { VinInput } from './vin-client';
const stateLabel: Record<string, string> = { Pending: 'Pendiente', Approved: 'Aprobada', Rejected: 'Rechazada' };
const kindLabel: Record<string, string> = { Created: 'Registro', Approved: 'Aprobación', Rejected: 'Rechazo' };
const fieldNames: Record<string, string> = { vin: 'VIN', profile: 'Contexto', nonApplicabilityBasis: 'Fundamento', documentManufacturer: 'Fabricante documental', documentCountry: 'Procedencia documental', documentYear: 'Año documental', observations: 'Observaciones', differences: 'Diferencias', reason: 'Motivo', version: 'Versión', decision: 'Decisión', id: 'ID', csrf: 'Sesión', body: 'Solicitud' };
function errorText(error: unknown) {
  if (error instanceof InspectionError) return error.status === 401 ? 'La sesión terminó. Volvé a ingresar.' : [error.message, ...Object.entries(error.errors).map(([field, messages]) => `${fieldNames[field] ?? field}: ${messages.join(' ')}`)].join(' ');
  return 'No se pudo confirmar la operación. Antes de repetir un envío, consultá su resultado por ID si lo tenés.';
}
export function CreateInspectionForm({ input, onCreated }: { input: VinInput; onCreated: (id: string) => void }) {
  const fieldId = useId(); const [fields, setFields] = useState<Record<string, string[]>>({});
  const intent = useRef({ payload: '', key: '' });
  const [manufacturer, setManufacturer] = useState(''); const [country, setCountry] = useState(''); const [year, setYear] = useState('');
  const [observations, setObservations] = useState(''); const [differences, setDifferences] = useState('');
  const [busy, setBusy] = useState(false); const [error, setError] = useState(''); const [saved, setSaved] = useState(false);
  async function submit(event: FormEvent) {
    event.preventDefault(); setBusy(true); setError(''); setFields({});
    try {
      const payload = { ...input, documentManufacturer: manufacturer, documentCountry: country, documentYear: year ? Number(year) : undefined, observations, differences };
      const serialized = JSON.stringify(payload);
      if (intent.current.payload !== serialized) intent.current = { payload: serialized, key: crypto.randomUUID() };
      const result = await createInspection(payload, intent.current.key);
      setSaved(true); onCreated(result.id);
    } catch (e) { setError(errorText(e)); if (e instanceof InspectionError) setFields(e.errors); } finally { setBusy(false); }
  }
  return <section aria-label="Registrar inspección"><h3>2 · Registrar inspección pendiente</h3><p>Transcribí datos documentales y el cotejo realizado. El país WMI no acredita país de fabricación. Un VIN válido no certifica autenticidad.</p>
    {error && <div role="alert"><p>{error}</p>{Object.entries(fields).map(([field, messages]) => <p id={fieldId + field} key={field}>{messages.join(' ')}</p>)}</div>}
    {saved ? <p role="status">Inspección registrada. Conservá el ID del detalle.</p> : <form onSubmit={submit}>
      <label>Fabricante documental (opcional)<input aria-invalid={!!fields.documentManufacturer} aria-describedby={fields.documentManufacturer ? fieldId + 'documentManufacturer' : undefined} value={manufacturer} disabled={busy} maxLength={160} onChange={e => setManufacturer(e.target.value)} /></label>
      <label>Procedencia documental (opcional)<input aria-invalid={!!fields.documentCountry} aria-describedby={fields.documentCountry ? fieldId + 'documentCountry' : undefined} value={country} disabled={busy} maxLength={100} onChange={e => setCountry(e.target.value)} /></label>
      <label>Año documental (opcional)<input type="number" min={1000} max={9999} aria-invalid={!!fields.documentYear} aria-describedby={fields.documentYear ? fieldId + 'documentYear' : undefined} value={year} disabled={busy} onChange={e => setYear(e.target.value)} /></label>
      <label>Observaciones<textarea required maxLength={2000} aria-invalid={!!fields.observations} aria-describedby={fields.observations ? fieldId + 'observations' : undefined} value={observations} disabled={busy} onChange={e => setObservations(e.target.value)} /></label>
      <label>Diferencias o ausencia explícita<textarea required maxLength={2000} aria-invalid={!!fields.differences} aria-describedby={fields.differences ? fieldId + 'differences' : undefined} value={differences} disabled={busy} onChange={e => setDifferences(e.target.value)} /></label>
      <button disabled={busy || !observations.trim() || !differences.trim()}>Guardar inspección pendiente</button>
    </form>}
  </section>;
}
export function InspectionById({ supervisor, createdId, selectedId = '', onResolved }: { supervisor: boolean; createdId: string; selectedId?: string; onResolved?: () => void }) {
  const detailRegion = useRef<HTMLElement>(null); const decisionTrigger = useRef<HTMLButtonElement | null>(null);
  const [id, setId] = useState(selectedId || createdId); const [detail, setDetail] = useState<Detail | null>(null);
  const [confirmation, setConfirmation] = useState<'approve' | 'reject' | null>(null);
  const [copyStatus, setCopyStatus] = useState('');
  const [reason, setReason] = useState(''); const [busy, setBusy] = useState(false); const [error, setError] = useState(''); const [conflict, setConflict] = useState(false);
  useEffect(() => {
    if (!selectedId) return;
    let active = true; setBusy(true); setError('');
    loadInspection(selectedId).then(value => { if (active) setDetail(value); }).catch(e => { if (active) setError(errorText(e)); }).finally(() => { if (active) setBusy(false); });
    return () => { active = false; };
  }, [selectedId]);
  useEffect(() => { if (selectedId && detail) detailRegion.current?.focus(); }, [selectedId, detail]);
  async function open(event?: FormEvent) {
    event?.preventDefault(); setConfirmation(null); setBusy(true); setError(''); setDetail(null); setConflict(false); setReason('');
    try { setDetail(await loadInspection(id.trim())); } catch (e) { setError(errorText(e)); } finally { setBusy(false); }
  }
  async function decide(decision: 'approve' | 'reject') {
    if (!detail) return; setConfirmation(null); setBusy(true); setError('');
    try { await decideInspection(detail.id, detail.version, decision, reason); onResolved?.(); setDetail(await loadInspection(detail.id)); setReason(''); }
    catch (e) { setError(errorText(e)); if (e instanceof InspectionError && e.status === 409) setConflict(true); }
    finally { setBusy(false); }
  }
  return <section aria-label="Inspección por ID"><h3>Abrir inspección por ID</h3><p>Compartí el ID con un supervisor para su revisión.</p>
    <form onSubmit={open}><label>ID de inspección<input required value={id} disabled={busy} onChange={e => { setId(e.target.value); setDetail(null); setConflict(false); setError(''); }} /></label><button disabled={busy || !id.trim()}>Abrir / actualizar detalle</button></form>
    {createdId && <p role="status">ID registrado: <code>{createdId}</code>. Abrí el detalle para consultar el historial.</p>}
    {error && <p role="alert">{error}{conflict && ' Conflicto de versión: actualizá el detalle. No se reenvía automáticamente.'}</p>}
    {detail && <section aria-label="Detalle de inspección" ref={detailRegion} tabIndex={-1}><h3>{detail.vin}</h3><p>Estado: {stateLabel[detail.state] ?? detail.state} · Versión: {detail.version}</p>
      <div className="detail-id"><p>ID: <code>{detail.id}</code></p><button className="secondary" onClick={async () => { try { await navigator.clipboard.writeText(detail.id); setCopyStatus('ID copiado.'); } catch { setCopyStatus('Seleccioná y copiá el ID visible.'); } }}>Copiar ID</button><span role="status">{copyStatus}</span></div><p>Registró: {detail.createdByEmail} · {new Date(detail.createdAt).toLocaleString('es-AR', { timeZone: 'UTC', hourCycle: 'h23' }) + ' UTC'}</p>
      <table className="comparison"><caption>Cotejo documental y referencia VIN</caption><thead><tr><th scope="col">Dato</th><th scope="col">Documento declarado</th><th scope="col">Referencia VIN y límites</th></tr></thead><tbody><tr><th scope="row">Fabricante</th><td>{detail.documentManufacturer || 'Sin informar'}</td><td>{detail.report?.manufacturer.name ?? 'Sin referencia'} · registro WMI</td></tr><tr><th scope="row">Año</th><td>{detail.documentYear ?? 'Sin informar'}</td><td>{detail.report?.modelYear.year ?? 'Sin resolver'} · condicionado al contexto</td></tr><tr><th scope="row">Procedencia</th><td>{detail.documentCountry || 'Sin informar'}</td><td>País WMI: {detail.report?.manufacturer.reportedCountry ?? 'Desconocido'}; no verifica fabricación.</td></tr></tbody></table>
      <div className="detail-facts">
      <p>Observaciones: {detail.observations}</p><p className="document-differences"><strong>Diferencias declaradas:</strong> {detail.differences}</p>
      </div><p>Contexto declarado: {({ unspecified: 'Sin contexto normativo confirmado', us: 'US confirmado, ciclo de año sin resolver', 'us-light-1980-2039': 'US ligero, período 1980–2039 confirmado', 'declared-not-required': 'No exigencia declarada con fundamento' } as Record<string, string>)[detail.decodeProfile] ?? detail.decodeProfile}</p>
      {detail.nonApplicabilityBasis && <p>Fundamento de no exigencia: {detail.nonApplicabilityBasis}</p>}
      {detail.report && <><p>Fabricante de referencia WMI: {detail.report.manufacturer.name ?? 'Sin referencia en el catálogo'}</p><p>País del registro WMI: {detail.report.manufacturer.reportedCountry ?? 'Desconocido'}; no verifica ensamblaje.</p>
      <p>Dígito verificador: {({ UnknownApplicability: 'Aplicabilidad desconocida; no evaluado', NotRequiredDeclared: 'No exigido según declaración; no evaluado', Matches: 'Coincide bajo el perfil US declarado', Mismatch: 'No coincide: requiere cotejo' } as Record<string, string>)[detail.report.checkDigit.status] ?? detail.report.checkDigit.status}</p>
      <p>Año VIN condicional al contexto: {detail.report.modelYear.year ?? 'Sin determinar'}</p><ul>{detail.report.findings.map(f => <li key={f.code}>{f.message}</li>)}</ul><p className="notice">{detail.report.authenticityNotice}</p></>}
      <h4>Historial</h4><ol className="audit-timeline">{detail.events.map(event => <li className={event.kind === 'Created' ? 'created' : 'decision'} key={event.id}>{kindLabel[event.kind] ?? event.kind}: {event.note} · {event.actorEmail} · {new Date(event.occurredAt).toLocaleString('es-AR', { timeZone: 'UTC', hourCycle: 'h23' }) + ' UTC'}</li>)}</ol>
      {supervisor && detail.state === 'Pending' && <fieldset disabled={busy || conflict}><legend>Decisión del supervisor</legend><label>Motivo de decisión<textarea required maxLength={2000} value={reason} onChange={e => setReason(e.target.value)} /></label><button disabled={!reason.trim()} className="approve" onClick={e => { decisionTrigger.current = e.currentTarget; setConfirmation('approve'); }}>Aprobar inspección</button><button disabled={!reason.trim()} className="reject" onClick={e => { decisionTrigger.current = e.currentTarget; setConfirmation('reject'); }}>Rechazar inspección</button></fieldset>}
      {confirmation && <section role="alertdialog" aria-labelledby="decision-confirm-title" aria-describedby="decision-confirm-effect" className="confirmation"><h4 id="decision-confirm-title">Confirmar {confirmation === 'approve' ? 'aprobación' : 'rechazo'}</h4><p id="decision-confirm-effect">La decisión y el motivo quedarán en el historial. No se puede editar ni resolver otra vez. No certifica autenticidad física.</p><p>Motivo: {reason}</p><button autoFocus onClick={() => { setConfirmation(null); decisionTrigger.current?.focus(); }}>Volver sin resolver</button><button className={confirmation === 'approve' ? 'approve' : 'reject'} onClick={() => decide(confirmation)}>Confirmar decisión</button></section>}
      {!supervisor && <p>La resolución corresponde al perfil Supervisor.</p>}
    </section>}
  </section>;
}
