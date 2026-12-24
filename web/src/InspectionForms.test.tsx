import { fireEvent, render, screen, waitFor } from '@testing-library/react';
import { describe, expect, it, vi } from 'vitest';
import { CreateInspectionForm, InspectionById } from './InspectionForms';
const id = 'b1025d1b-ed5f-4521-af56-e412406753cd';
const detail = { id, vin: '1HGZZZAA8TZ000001', state: 'Pending', version: 1, createdAt: '2026-12-22T19:00:00Z', createdByEmail: 'inspector@demo.invalid', documentYear: 2020, observations: 'Cotejo sintético.', differences: 'Año declarado distinto.', report: null,
  events: [{ id: 'event-synthetic', kind: 'Created', note: 'Registro sintético.', actorEmail: 'inspector@demo.invalid', occurredAt: '2026-12-22T19:00:00Z' }] };
function response(body: unknown, status = 200) { return { ok: status < 400, status, json: async () => body }; }
function open() { fireEvent.click(screen.getByRole('button', { name: 'Abrir / actualizar detalle' })); }
describe('inspection workflow UI', () => {
  it('preserves uncertain-write guidance from a transient 503 and does not resubmit', async () => {
    const fetcher = vi.fn().mockResolvedValueOnce(response({ requestToken: crypto.randomUUID() })).mockResolvedValueOnce(response({ title: 'Base temporalmente no disponible.', detail: 'Consultá el historial antes de repetir el envío; no se pudo confirmar su resultado.' }, 503));
    vi.stubGlobal('fetch', fetcher); render(<CreateInspectionForm input={{ vin: detail.vin, profile: 'unspecified' }} onCreated={vi.fn()} />);
    fireEvent.change(screen.getByLabelText('Observaciones'), { target: { value: 'Cotejo sintético.' } }); fireEvent.change(screen.getByLabelText('Diferencias o ausencia explícita'), { target: { value: 'Sin diferencias declaradas.' } });
    fireEvent.click(screen.getByRole('button', { name: 'Guardar inspección pendiente' }));
    expect(await screen.findByRole('alert')).toHaveTextContent('Consultá el historial antes de repetir'); expect(fetcher).toHaveBeenCalledTimes(2);
  });

  it('opens a selected list ID automatically and focuses the existing read-only detail', async () => {
    const fetcher = vi.fn().mockResolvedValue(response(detail)); vi.stubGlobal('fetch', fetcher);
    render(<InspectionById supervisor={false} createdId="" selectedId={id} />);
    const region = await screen.findByRole('region', { name: 'Detalle de inspección' });
    expect(fetcher.mock.calls[0][0]).toBe('/api/inspections/' + id);
    await waitFor(() => expect(region).toHaveFocus()); expect(screen.getByLabelText('ID de inspección')).toHaveValue(id);
    expect(screen.queryByRole('button', { name: 'Aprobar inspección' })).not.toBeInTheDocument();
  });

  it('sends documentary data with a fresh CSRF token, without assigning actor, state or version', async () => {
    const token = crypto.randomUUID(); const created = vi.fn();
    const fetcher = vi.fn().mockResolvedValueOnce(response({ requestToken: token })).mockResolvedValueOnce(response({ id, state: 'Pending', version: 1 }, 201)); vi.stubGlobal('fetch', fetcher);
    render(<CreateInspectionForm input={{ vin: detail.vin, profile: 'unspecified' }} onCreated={created} />);
    fireEvent.change(screen.getByLabelText('Año documental (opcional)'), { target: { value: '2020' } });
    fireEvent.change(screen.getByLabelText('Observaciones'), { target: { value: detail.observations } });
    fireEvent.change(screen.getByLabelText('Diferencias o ausencia explícita'), { target: { value: detail.differences } });
    fireEvent.click(screen.getByRole('button', { name: 'Guardar inspección pendiente' }));
    await waitFor(() => expect(created).toHaveBeenCalledWith(id));
    expect(JSON.parse(fetcher.mock.calls[1][1].body)).toEqual({ vin: detail.vin, profile: 'unspecified', documentManufacturer: '', documentCountry: '', documentYear: 2020, observations: detail.observations, differences: detail.differences });
    expect(fetcher.mock.calls[1][1].headers['X-CSRF-TOKEN']).toBe(token);
    expect(screen.queryByRole('button', { name: 'Guardar inspección pendiente' })).not.toBeInTheDocument();
  });
  it('keeps server field errors and does not show success for rejected creation', async () => {
    vi.stubGlobal('fetch', vi.fn().mockResolvedValueOnce(response({ requestToken: crypto.randomUUID() })).mockResolvedValueOnce(response({ title: 'Revisá los datos.', errors: { observations: ['Observación requerida.'] } }, 400)));
    const created = vi.fn(); render(<CreateInspectionForm input={{ vin: detail.vin, profile: 'unspecified' }} onCreated={created} />);
    fireEvent.change(screen.getByLabelText('Observaciones'), { target: { value: 'Texto' } }); fireEvent.change(screen.getByLabelText('Diferencias o ausencia explícita'), { target: { value: 'Texto' } });
    fireEvent.click(screen.getByRole('button', { name: 'Guardar inspección pendiente' }));
    expect(await screen.findByRole('alert')).toHaveTextContent('Observaciones: Observación requerida.'); expect(created).not.toHaveBeenCalled();
  });
  it('does not submit a mutation when CSRF retrieval fails', async () => {
    const fetcher = vi.fn().mockRejectedValue(new Error('offline')); vi.stubGlobal('fetch', fetcher);
    render(<CreateInspectionForm input={{ vin: detail.vin, profile: 'unspecified' }} onCreated={vi.fn()} />);
    fireEvent.change(screen.getByLabelText('Observaciones'), { target: { value: 'Texto' } }); fireEvent.change(screen.getByLabelText('Diferencias o ausencia explícita'), { target: { value: 'Texto' } });
    fireEvent.click(screen.getByRole('button', { name: 'Guardar inspección pendiente' }));
    expect(await screen.findByRole('alert')).toHaveTextContent('No se pudo confirmar'); expect(fetcher).toHaveBeenCalledTimes(1);
  });
  it('shows Inspector read-only detail and clears it when another ID is entered', async () => {
    vi.stubGlobal('fetch', vi.fn().mockResolvedValue(response(detail)));
    render(<InspectionById supervisor={false} createdId={id} />); open();
    await screen.findByRole('region', { name: 'Detalle de inspección' });
    expect(screen.queryByRole('button', { name: 'Aprobar inspección' })).not.toBeInTheDocument();
    expect(screen.getByText(/Registro sintético/)).toBeVisible();
    fireEvent.change(screen.getByLabelText('ID de inspección'), { target: { value: 'other' } });
    expect(screen.queryByRole('region', { name: 'Detalle de inspección' })).not.toBeInTheDocument();
  });
  it('sends the opened version, blocks retry after 409 and requires explicit refresh', async () => {
    const fetcher = vi.fn().mockResolvedValueOnce(response(detail)).mockResolvedValueOnce(response({ requestToken: crypto.randomUUID() }))
      .mockResolvedValueOnce(response({ title: 'La inspección ya cambió o fue resuelta.' }, 409)).mockResolvedValueOnce(response({ ...detail, state: 'Approved', version: 2 })); vi.stubGlobal('fetch', fetcher);
    render(<InspectionById supervisor createdId={id} />); open(); await screen.findByRole('region', { name: 'Detalle de inspección' });
    fireEvent.change(screen.getByLabelText('Motivo de decisión'), { target: { value: 'Cotejo sintético completado.' } });
    fireEvent.click(screen.getByRole('button', { name: 'Aprobar inspección' }));
    expect(fetcher).toHaveBeenCalledTimes(1); fireEvent.click(screen.getByRole('button', { name: 'Volver sin resolver' })); expect(fetcher).toHaveBeenCalledTimes(1); fireEvent.click(screen.getByRole('button', { name: 'Aprobar inspección' })); fireEvent.click(screen.getByRole('button', { name: 'Confirmar decisión' }));
    expect(await screen.findByRole('alert')).toHaveTextContent('Conflicto de versión');
    expect(JSON.parse(fetcher.mock.calls[2][1].body)).toEqual({ version: 1, decision: 'approve', reason: 'Cotejo sintético completado.' });
    expect(screen.getByRole('button', { name: 'Rechazar inspección' })).toBeDisabled(); expect(fetcher).toHaveBeenCalledTimes(3);
    open(); await screen.findByText('Estado: Aprobada · Versión: 2'); expect(screen.queryByRole('button', { name: 'Aprobar inspección' })).not.toBeInTheDocument();
  });
  it('shows a successful rejection with the authoritative refreshed history', async () => {
    const fetcher = vi.fn().mockResolvedValueOnce(response(detail)).mockResolvedValueOnce(response({ requestToken: crypto.randomUUID() }))
      .mockResolvedValueOnce(response({ id, state: 'Rejected', version: 2 })).mockResolvedValueOnce(response({ ...detail, state: 'Rejected', version: 2, events: [...detail.events, { ...detail.events[0], id: 'decision-synthetic', kind: 'Rejected', note: 'Falta cotejo documental.', actorEmail: 'supervisor@demo.invalid' }] })); vi.stubGlobal('fetch', fetcher);
    render(<InspectionById supervisor createdId={id} />); open(); await screen.findByRole('region', { name: 'Detalle de inspección' });
    fireEvent.change(screen.getByLabelText('Motivo de decisión'), { target: { value: 'Falta cotejo documental.' } }); fireEvent.click(screen.getByRole('button', { name: 'Rechazar inspección' })); fireEvent.click(screen.getByRole('button', { name: 'Confirmar decisión' }));
    await screen.findByText('Estado: Rechazada · Versión: 2'); expect(screen.getByText(/Rechazo: Falta cotejo documental/)).toBeVisible();
    expect(screen.queryByLabelText('Motivo de decisión')).not.toBeInTheDocument();
  });
});
describe('creation intent', () => {
  it('reuses the same per-attempt key after a lost reply, but gives edited payload a new key', async () => {
    const fetcher = vi.fn().mockImplementation(async (path: string, _init?: RequestInit) => path.endsWith('/csrf') ? response({ requestToken: crypto.randomUUID() }) : response({ title: 'No confirmado.' }, 503));
    vi.stubGlobal('fetch', fetcher); render(<CreateInspectionForm input={{ vin: detail.vin, profile: 'unspecified' }} onCreated={vi.fn()} />);
    fireEvent.change(screen.getByLabelText('Observaciones'), { target: { value: 'Borrador sintético.' } }); fireEvent.change(screen.getByLabelText('Diferencias o ausencia explícita'), { target: { value: 'Sin diferencias declaradas.' } });
    const save = () => fireEvent.click(screen.getByRole('button', { name: 'Guardar inspección pendiente' }));
    save(); await screen.findByRole('alert'); await waitFor(() => expect(screen.getByRole('button', { name: 'Guardar inspección pendiente' })).toBeEnabled());
    const key = (fetcher.mock.calls[1][1]!.headers as Record<string,string>)['Idempotency-Key']; expect(key).toMatch(/^[a-f0-9-]{36}$/);
    save(); await waitFor(() => expect(fetcher).toHaveBeenCalledTimes(4)); expect((fetcher.mock.calls[3][1]!.headers as Record<string,string>)['Idempotency-Key']).toBe(key);
    await waitFor(() => expect(screen.getByRole('button', { name: 'Guardar inspección pendiente' })).toBeEnabled());
    fireEvent.change(screen.getByLabelText('Observaciones'), { target: { value: 'Borrador editado.' } }); save(); await waitFor(() => expect(fetcher).toHaveBeenCalledTimes(6)); expect((fetcher.mock.calls[5][1]!.headers as Record<string,string>)['Idempotency-Key']).not.toBe(key);
  });
});
