import { CreateInspectionForm } from './InspectionForms';
import { useId, useState, type FormEvent } from 'react';
import { decodeVin, VinRequestError, type VinReport } from './vin-client';
const profiles = {
  unspecified: 'Sin contexto normativo confirmado',
  us: 'US confirmado · ciclo de año sin resolver',
  'us-light-1980-2039': 'US · automóvil/MPV/camión ≤ 4536 kg · 1980–2039 confirmados',
  'declared-not-required': 'No exigencia de dígito documentada por el usuario',
};
const fieldLabel: Record<string, string> = { vin: 'VIN', profile: 'Contexto', nonApplicabilityBasis: 'Fundamento', csrf: 'Sesión', body: 'Solicitud' };
const digitLabel: Record<string, string> = { UnknownApplicability: 'Aplicabilidad desconocida; no evaluado', NotRequiredDeclared: 'No exigido según declaración; no evaluado', Matches: 'Coincide bajo el perfil US declarado', Mismatch: 'No coincide: requiere cotejo' };
export default function VinQuery({ onCreated }: { onCreated?: (id: string) => void }) {
  const fieldId = useId();
  const [vin, setVin] = useState(''); const [profile, setProfile] = useState('unspecified'); const [basis, setBasis] = useState('');
  const [report, setReport] = useState<VinReport | null>(null); const [busy, setBusy] = useState(false); const [error, setError] = useState(''); const [fields, setFields] = useState<Record<string, string[]>>({});
  async function submit(event: FormEvent) {
    event.preventDefault(); setBusy(true); setError(''); setFields({}); setReport(null);
    try { setReport(await decodeVin({ vin, profile, nonApplicabilityBasis: profile === 'declared-not-required' ? basis : undefined })); }
    catch (e) {
      if (e instanceof VinRequestError) { setError(e.status === 401 ? 'La sesión terminó. Volvé a ingresar.' : e.message); setFields(e.errors); }
      else setError('No se pudo conectar con la consulta VIN. Intentá otra vez.');
    } finally { setBusy(false); }
  }
  return <section className="vin-query" aria-label="Consulta VIN">
    <h3>1 · Consultar VIN</h3><p>Consulta de referencia sin guardar una inspección.</p>
    <form onSubmit={submit}>
      <label>VIN de 17 caracteres<input disabled={busy} value={vin} aria-invalid={!!fields.vin} aria-describedby={fieldId + '-vin'} maxLength={64} autoComplete="off" spellCheck={false} onChange={e => { setVin(e.target.value); setReport(null); }} /></label>
      <p id={fieldId + '-vin'} className={fields.vin ? 'notice' : 'scope'}>{vin.trim().length} / 17 caracteres · {fields.vin?.join(' ') ?? 'Solo letras y números permitidos; sin I, O ni Q.'}</p>
      <label>Contexto documentado<select disabled={busy} value={profile} aria-invalid={!!fields.profile} aria-describedby={fields.profile ? fieldId + '-profile' : undefined} onChange={e => { setProfile(e.target.value); setReport(null); }}>{Object.entries(profiles).map(([key, text]) => <option key={key} value={key}>{text}</option>)}</select></label>
      <p className="scope">El país WMI no define mercado, clase ni año. Si no confirmaste esos datos, conservá el contexto desconocido.</p>
      {profile === 'declared-not-required' && <label>Fundamento de no exigencia<input required disabled={busy} value={basis} maxLength={300} onChange={e => { setBasis(e.target.value); setReport(null); }} /></label>}
      <button disabled={busy || !vin.trim()}>{busy ? 'Consultando…' : 'Consultar VIN'}</button>
    </form>
    {error && <div role="alert" className="notice"><p>{error}</p>{Object.entries(fields).map(([field, messages]) => <p id={fieldId + '-' + field} key={field}>{fieldLabel[field] ?? 'Campo'}: {messages.join(' ')}</p>)}</div>}
    {report && <section aria-label="Resultado VIN" className="vin-result">
      <h3>{report.vin}</h3><p>Estructura básica: 17 caracteres permitidos.{report.wasNormalized && ' Se normalizaron mayúsculas o espacios exteriores.'}</p>
      <p><strong>Fabricante reportado:</strong> {report.manufacturer.name ?? 'Sin referencia en el catálogo'}</p>
      <p><strong>País del registro WMI:</strong> {report.manufacturer.reportedCountry ?? 'Desconocido'} · no verifica ensamblaje.</p>
      {report.manufacturer.sourceUrl && <p><a href={report.manufacturer.sourceUrl} target="_blank" rel="noreferrer">Referencia oficial WMI</a> · referencia consultada el {report.manufacturer.retrievedOn}</p>}
      <p><strong>Año modelo:</strong> {report.modelYear.year ?? (report.modelYear.candidates.length ? 'Candidatos: ' + report.modelYear.candidates.join(' / ') : 'Sin determinar')}. {report.modelYear.referenceWindow}</p>
      <p><strong>Dígito verificador:</strong> {digitLabel[report.checkDigit.status] ?? report.checkDigit.status}{report.checkDigit.expected && ` · ingresado ${report.checkDigit.actual}, esperado ${report.checkDigit.expected}`}</p>
      {report.checkDigit.basis && <p>Fundamento declarado: {report.checkDigit.basis}</p>}
      <ul>{report.findings.map(f => <li key={f.code}>{f.message}</li>)}</ul>
      <p className="notice"><strong>{report.authenticityNotice}</strong></p>
      {onCreated && <CreateInspectionForm key={JSON.stringify([report.vin, report.profile, basis])} input={{ vin: report.vin, profile: report.profile, nonApplicabilityBasis: report.checkDigit.basis ?? undefined }} onCreated={onCreated} />}
    </section>}
  </section>;
}
