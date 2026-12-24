import { act, fireEvent, render, screen, waitFor } from '@testing-library/react';
import { describe, expect, it, vi } from 'vitest';
import InspectionList from './InspectionList';
const item = { id: '00000000-0000-4000-8000-000000000001', vin: 'ZZZAAAAA1A0000001', state: 'Pending', createdAt: '2026-12-10T23:59:59Z', createdByEmail: 'inspector@demo.invalid', documentYear: 2020, version: 1 };
function response(body: unknown, status = 200) { return { ok: status < 400, status, json: async () => body }; }
const page = (value = 1) => ({ items: [{ ...item, id: item.id.slice(0, -1) + value }], total: 41, page: value, pageSize: 20, totalPages: 3 });
const applied = () => screen.getByRole('button', { name: 'Aplicar filtros' });
describe('server inspection history', () => {
  it('loads only the server page and sends next-page/filter/sort parameters, resetting page on apply', async () => {
    const fetcher = vi.fn().mockResolvedValueOnce(response(page())).mockResolvedValueOnce(response(page(2))).mockResolvedValueOnce(response({ ...page(), pageSize: 50 })); vi.stubGlobal('fetch', fetcher);
    render(<InspectionList onSelect={vi.fn()} />);
    await screen.findByText('41 inspecciones · Página 1 de 3'); expect(screen.getAllByRole('listitem')).toHaveLength(1);
    expect(fetcher.mock.calls[0][1].credentials).toBe('same-origin');
    fireEvent.click(screen.getByRole('button', { name: 'Página siguiente' })); await screen.findByText('41 inspecciones · Página 2 de 3');
    expect(new URL(fetcher.mock.calls[1][0], 'http://local').searchParams.get('page')).toBe('2');
    fireEvent.change(screen.getByLabelText('Buscar VIN'), { target: { value: ' zzz ' } });
    fireEvent.change(screen.getByLabelText('Estado del historial'), { target: { value: 'Pending' } });
    fireEvent.change(screen.getByLabelText('Desde (UTC)'), { target: { value: '2026-12-10' } });
    fireEvent.change(screen.getByLabelText('Hasta (UTC)'), { target: { value: '2026-12-11' } });
    fireEvent.change(screen.getByLabelText('Orden del historial'), { target: { value: 'oldest' } });
    fireEvent.change(screen.getByLabelText('Inspecciones por página'), { target: { value: '50' } }); fireEvent.click(applied());
    await screen.findByText('41 inspecciones · Página 1 de 3');
    const parameters = Object.fromEntries(new URL(fetcher.mock.calls[2][0], 'http://local').searchParams);
    expect(parameters).toEqual({ vin: ' zzz ', state: 'Pending', from: '2026-12-10', to: '2026-12-11', sort: 'oldest', page: '1', pageSize: '50' });
  });
  it('selects the exact ID for existing detail instead of assigning an array index', async () => {
    vi.stubGlobal('fetch', vi.fn().mockResolvedValue(response(page()))); const select = vi.fn(); render(<InspectionList onSelect={select} />);
    fireEvent.click(await screen.findByRole('button', { name: /Abrir detalle de/ })); expect(select).toHaveBeenCalledWith(item.id);
    expect(screen.getByText(/23:59:59 UTC/, { selector: 'time' })).toBeVisible();
  });
  it('clears stale rows on errors, shows field messages and retries explicitly', async () => {
    vi.stubGlobal('fetch', vi.fn().mockResolvedValueOnce(response(page())).mockResolvedValueOnce(response({ title: 'Revisá filtros.', errors: { to: ['Hasta anterior a Desde.'] } }, 400)).mockResolvedValueOnce(response({ items: [], total: 0, page: 1, pageSize: 20, totalPages: 0 })));
    render(<InspectionList onSelect={vi.fn()} />); await screen.findByText('41 inspecciones · Página 1 de 3'); fireEvent.click(applied());
    expect(await screen.findByRole('alert')).toHaveTextContent('Hasta: Hasta anterior a Desde.'); expect(screen.queryByRole('listitem')).not.toBeInTheDocument(); expect(screen.getByRole('button', { name: 'Página siguiente' })).toBeDisabled();
    fireEvent.click(screen.getByRole('button', { name: 'Actualizar historial' }));
    await screen.findByText('No se encontraron inspecciones con estos filtros.'); expect(screen.queryByRole('alert')).not.toBeInTheDocument(); expect(screen.getByRole('button', { name: 'Página anterior' })).toBeDisabled();
  });
  it('aborts an obsolete request and ignores its late result after a refresh', async () => {
    let late!: (value: unknown) => void;
    const fetcher = vi.fn().mockImplementationOnce(() => new Promise(resolve => { late = resolve; })).mockResolvedValueOnce(response(page(2))); vi.stubGlobal('fetch', fetcher);
    const view = render(<InspectionList onSelect={vi.fn()} refreshKey={0} />); expect(applied()).toBeDisabled();
    view.rerender(<InspectionList onSelect={vi.fn()} refreshKey={1} />); await screen.findByText('41 inspecciones · Página 2 de 3');
    expect(fetcher.mock.calls[0][1].signal.aborted).toBe(true);
    await act(async () => { late(response(page())); }); expect(screen.getByText('41 inspecciones · Página 2 de 3')).toBeVisible();
  });
  it('returns to the last valid page if current filtered data shrinks', async () => {
    const fetcher = vi.fn().mockResolvedValueOnce(response(page())).mockResolvedValueOnce(response({ ...page(2), items: [], total: 1, totalPages: 1 })).mockResolvedValueOnce(response({ ...page(), total: 1, totalPages: 1 })); vi.stubGlobal('fetch', fetcher);
    render(<InspectionList onSelect={vi.fn()} />); await screen.findByText('41 inspecciones · Página 1 de 3'); fireEvent.click(screen.getByRole('button', { name: 'Página siguiente' }));
    await screen.findByText('1 inspecciones · Página 1 de 1'); expect(fetcher).toHaveBeenCalledTimes(3); expect(new URL(fetcher.mock.calls[2][0], 'http://local').searchParams.get('page')).toBe('1');
  });
  it('clears all applied filters and reports expired sessions without old results', async () => {
    const fetcher = vi.fn().mockResolvedValueOnce(response(page())).mockResolvedValueOnce(response(page())).mockResolvedValueOnce(response({}, 401)); vi.stubGlobal('fetch', fetcher);
    render(<InspectionList onSelect={vi.fn()} />); await screen.findByText('41 inspecciones · Página 1 de 3');
    fireEvent.change(screen.getByLabelText('Buscar VIN'), { target: { value: 'ZZZ' } }); fireEvent.click(screen.getByRole('button', { name: 'Limpiar filtros' })); await waitFor(() => expect(applied()).toBeEnabled());
    expect(screen.getByLabelText('Buscar VIN')).toHaveValue(''); expect(new URL(fetcher.mock.calls[1][0], 'http://local').searchParams.has('vin')).toBe(false);
    fireEvent.click(screen.getByRole('button', { name: 'Actualizar historial' })); expect(await screen.findByRole('alert')).toHaveTextContent('La sesión terminó.'); expect(screen.queryByRole('listitem')).not.toBeInTheDocument();
  });
});
