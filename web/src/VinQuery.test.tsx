import { fireEvent, render, screen, waitFor } from '@testing-library/react';
import { describe, expect, it, vi } from 'vitest';
import VinQuery from './VinQuery';
import type { VinReport } from './vin-client';
function prepare(body: unknown, status = 200) {
  const response = (value: unknown, code: number) => ({ ok: code < 400, status: code, json: async () => value });
  const fetcher = vi.fn().mockResolvedValueOnce(response({ requestToken: crypto.randomUUID() }, 200)).mockResolvedValueOnce(response(body, status));
  vi.stubGlobal('fetch', fetcher); return fetcher;
}
const report: VinReport = {
  vin: '1HGZZZAA8TZ000001', wasNormalized: false, structureValid: true, profile: 'unspecified',
  manufacturer: { identifier: '1HG', status: 'Referenced', name: 'AMERICAN HONDA MOTOR CO., INC.', reportedCountry: 'UNITED STATES (USA)', sourceUrl: 'https://vpic.nhtsa.dot.gov/api/', retrievedOn: '2026-12-22' },
  modelYear: { status: 'NotEvaluated', code: 'T', year: null, candidates: [], referenceWindow: 'Sin contexto confirmado', sources: [] },
  checkDigit: { status: 'UnknownApplicability', actual: '8', expected: null, basis: null },
  findings: [], authenticityNotice: 'Un VIN con estructura válida no certifica autenticidad física. Cotejá vehículo y documentación.',
};
function enter(vin = report.vin) { fireEvent.change(screen.getByLabelText('VIN de 17 caracteres'), { target: { value: vin } }); }
function submit() { fireEvent.click(screen.getByRole('button', { name: 'Consultar VIN' })); }
describe('VIN query without persistence', () => {
  it('defaults to unknown context and shows reference limits', async () => {
    const fetcher = prepare(report); render(<VinQuery />); enter(); submit();
    await screen.findByRole('region', { name: 'Resultado VIN' });
    expect(JSON.parse(fetcher.mock.calls[1][1].body)).toEqual({ vin: report.vin, profile: 'unspecified' });
    expect(screen.getByText(/Aplicabilidad desconocida/)).toBeVisible();
    expect(screen.getByText(/no verifica ensamblaje/)).toBeVisible();
    expect(screen.getByText(report.authenticityNotice)).toBeVisible();
    expect(screen.queryByRole('button', { name: /Guardar/ })).not.toBeInTheDocument();
  });
  it('preserves field errors without displaying a partial report', async () => {
    prepare({ title: 'Solicitud inválida.', errors: { vin: ['Ingresá un VIN de 17 caracteres.'] } }, 400);
    render(<VinQuery />); enter('short'); submit();
    expect(await screen.findByRole('alert')).toHaveTextContent('VIN: Ingresá un VIN de 17 caracteres.');
    expect(screen.queryByRole('region', { name: 'Resultado VIN' })).not.toBeInTheDocument();
  });
  it('requires and forwards a declared non-requirement basis', async () => {
    const fetcher = prepare({ ...report, checkDigit: { ...report.checkDigit, status: 'NotRequiredDeclared', basis: 'Documento sintético de prueba.' } });
    render(<VinQuery />); enter();
    fireEvent.change(screen.getByLabelText('Contexto documentado'), { target: { value: 'declared-not-required' } });
    expect(screen.getByLabelText('Fundamento de no exigencia')).toBeRequired();
    fireEvent.change(screen.getByLabelText('Fundamento de no exigencia'), { target: { value: 'Documento sintético de prueba.' } });
    submit();
    expect(await screen.findByText(/No exigido según declaración/)).toBeVisible();
    expect(JSON.parse(fetcher.mock.calls[1][1].body)).toEqual({ vin: report.vin, profile: 'declared-not-required', nonApplicabilityBasis: 'Documento sintético de prueba.' });
  });
  it('shows both year candidates and clears the old result after input changes', async () => {
    prepare({ ...report, modelYear: { ...report.modelYear, candidates: [1996, 2026], referenceWindow: '1980–2039' } });
    render(<VinQuery />); enter(); submit();
    expect(await screen.findByText(/Candidatos: 1996 \/ 2026/)).toBeVisible();
    await waitFor(() => expect(screen.getByRole('button')).toBeEnabled());
    enter('ZZZAAAAA1AA000001');
    expect(screen.queryByRole('region', { name: 'Resultado VIN' })).not.toBeInTheDocument();
  });
});
