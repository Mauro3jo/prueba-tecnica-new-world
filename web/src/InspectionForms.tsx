import { useEffect, useRef, useState, type FormEvent } from 'react';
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
  const [manufacturer, setManufacturer] = useState(''); const [country, setCountry] = useState(''); const [year, setYear] = useState('');
  const [observations, setObservations] = useState(''); const [differences, setDifferences] = useState('');
  const [busy, setBusy] = useState(false); const [error, setError] = useState(''); const [saved, setSaved] = useState(false);
  async function submit(event: FormEvent) {
    event.preventDefault(); setBusy(true); setError('');
    try {
      const result = await createInspection({ ...input, documentManufacturer: manufacturer, documentCountry: country, documentYear: year ? Number(year) : undefined, observations, differences });
      setSaved(true); onCreated(result.id);
    } catch (e) { setError(errorText(e)); } finally { setBusy(false); }
  }
  return <section aria-label="Registrar inspección"><h3>Registrar inspección pendiente</h3><p>Transcribí datos documentales y el cotejo realizado. El país WMI no acredita país de fabricación. Un VIN válido no certifica autenticidad.</p>
    {error && <p role="alert">{error}</p>}
    {saved ? <p role="status">Inspección registrada. Conservá el ID del detalle.</p> : <form onSubmit={submit}>
      <label>Fabricante documental (opcional)<input value={manufacturer} disabled={busy} maxLength={160} onChange={e => setManufacturer(e.target.value)} /></label>
      <label>Procedencia documental (opcional)<input value={country} disabled={busy} maxLength={100} onChange={e => setCountry(e.target.value)} /></label>
      <label>Año documental (opcional)<input type="number" min={1000} max={9999} value={year} disabled={busy} onChange={e => setYear(e.target.value)} /></label>
      <label>Observaciones<textarea required maxLength={2000} value={observations} disabled={busy} onChange={e => setObservations(e.target.value)} /></label>
      <label>Diferencias o ausencia explícita<textarea required maxLength={2000} value={differences} disabled={busy} onChange={e => setDifferences(e.target.value)} /></label>
      <button disabled={busy || !observations.trim() || !differences.trim()}>Guardar inspección pendiente</button>
    </form>}
  </section>;
}
export function InspectionById({ supervisor, createdId, selectedId = '', onResolved }: { supervisor: boolean; createdId: string; selectedId?: string; onResolved?: () => void }) {
  const detailRegion = useRef<HTMLElement>(null);
  const [id, setId] = useState(selectedId || createdId); const [detail, setDetail] = useState<Detail | null>(null);
  const [reason, setReason] = useState(''); const [busy, setBusy] = useState(false); const [error, setError] = useState(''); const [conflict, setConflict] = useState(false);
  useEffect(() => {
    if (!selectedId) return;
    let active = true; setBusy(true); setError('');
    loadInspection(selectedId).then(value => { if (active) setDetail(value); }).catch(e => { if (active) setError(errorText(e)); }).finally(() => { if (active) setBusy(false); });
    return () => { active = false; };
  }, [selectedId]);
  useEffect(() => { if (selectedId && detail) detailRegion.current?.focus(); }, [selectedId, detail]);
  async function open(event?: FormEvent) {
    event?.preventDefault(); setBusy(true); setError(''); setDetail(null); setConflict(false); setReason('');
    try { setDetail(await loadInspection(id.trim())); } catch (e) { setError(errorText(e)); } finally { setBusy(false); }
  }
  async function decide(decision: 'approve' | 'reject') {
    if (!detail) return; setBusy(true); setError('');
    try { await decideInspection(detail.id, detail.version, decision, reason); onResolved?.(); setDetail(await loadInspection(detail.id)); setReason(''); }
    catch (e) { setError(errorText(e)); if (e instanceof InspectionError && e.status === 409) setConflict(true); }
    finally { setBusy(false); }
  }
  return <section aria-label="Inspección por ID"><h3>Abrir inspección por ID</h3><p>Compartí el ID con un supervisor para su revisión.</p>
    <form onSubmit={open}><label>ID de inspección<input required value={id} disabled={busy} onChange={e => { setId(e.target.value); setDetail(null); setConflict(false); setError(''); }} /></label><button disabled={busy || !id.trim()}>Abrir / actualizar detalle</button></form>
    {createdId && <p role="status">ID registrado: <code>{createdId}</code>. Abrí el detalle para consultar el historial.</p>}
    {error && <p role="alert">{error}{conflict && ' Conflicto de versión: actualizá el detalle. No se reenvía automáticamente.'}</p>}
    {detail && <section aria-label="Detalle de inspección" ref={detailRegion} tabIndex={-1}><h3>{detail.vin}</h3><p>Estado: {stateLabel[detail.state] ?? detail.state} · Versión: {detail.version}</p>
      <p>ID: <code>{detail.id}</code></p><p>Registró: {detail.createdByEmail} · {new Date(detail.createdAt).toLocaleString('es-AR', { timeZone: 'UTC', hourCycle: 'h23' }) + ' UTC'}</p>
      <p>Fabricante documental: {detail.documentManufacturer || 'Sin informar'}</p><p>Procedencia documental: {detail.documentCountry || 'Sin informar'}</p><p>Año documental: {detail.documentYear ?? 'Sin informar'}</p>
      <p>Observaciones: {detail.observations}</p><p>Diferencias declaradas: {detail.differences}</p>
      <p>Contexto declarado: {({ unspecified: 'Sin contexto normativo confirmado', us: 'US confirmado, ciclo de año sin resolver', 'us-light-1980-2039': 'US ligero, período 1980–2039 confirmado', 'declared-not-required': 'No exigencia declarada con fundamento' } as Record<string, string>)[detail.decodeProfile] ?? detail.decodeProfile}</p>
      {detail.nonApplicabilityBasis && <p>Fundamento de no exigencia: {detail.nonApplicabilityBasis}</p>}
      {detail.report && <><p>Fabricante de referencia WMI: {detail.report.manufacturer.name ?? 'Sin referencia en el catálogo'}</p><p>País del registro WMI: {detail.report.manufacturer.reportedCountry ?? 'Desconocido'}; no verifica ensamblaje.</p>
      <p>Dígito verificador: {({ UnknownApplicability: 'Aplicabilidad desconocida; no evaluado', NotRequiredDeclared: 'No exigido según declaración; no evaluado', Matches: 'Coincide bajo el perfil US declarado', Mismatch: 'No coincide: requiere cotejo' } as Record<string, string>)[detail.report.checkDigit.status] ?? detail.report.checkDigit.status}</p>
      <p>Año VIN condicional al contexto: {detail.report.modelYear.year ?? 'Sin determinar'}</p><ul>{detail.report.findings.map(f => <li key={f.code}>{f.message}</li>)}</ul><p className="notice">{detail.report.authenticityNotice}</p></>}
      <h4>Historial</h4><ol>{detail.events.map(event => <li key={event.id}>{kindLabel[event.kind] ?? event.kind}: {event.note} · {event.actorEmail} · {new Date(event.occurredAt).toLocaleString('es-AR', { timeZone: 'UTC', hourCycle: 'h23' }) + ' UTC'}</li>)}</ol>
      {supervisor && detail.state === 'Pending' && <fieldset disabled={busy || conflict}><legend>Decisión del supervisor</legend><label>Motivo de decisión<textarea required maxLength={2000} value={reason} onChange={e => setReason(e.target.value)} /></label><button disabled={!reason.trim()} onClick={() => decide('approve')}>Aprobar inspección</button><button disabled={!reason.trim()} onClick={() => decide('reject')}>Rechazar inspección</button></fieldset>}
      {!supervisor && <p>La resolución corresponde al perfil Supervisor.</p>}
    </section>}
  </section>;
}
