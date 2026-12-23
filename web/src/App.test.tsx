import { act, fireEvent, render, screen, waitFor, within } from '@testing-library/react';
import { describe, expect, it, vi } from 'vitest';
import App from './App';

const json = (status: unknown, ok = true) => ({ ok, json: async () => status });
const ready = (ok = true) => ({ ok, text: async () => ok ? 'Healthy' : 'Unhealthy' });
const stubGlobal = vi.stubGlobal.bind(vi);
function mockHealth(fetcher: (...args: never[]) => unknown) { stubGlobal('fetch', (path: RequestInfo | URL, init?: RequestInit) => path === '/api/session/me' ? Promise.resolve({ ok: false, status: 401, json: async () => ({}) }) : fetcher(path as never, init as never)); }
describe('service status', () => {
  it('shows loading until requests complete', () => {
    mockHealth(vi.fn(() => new Promise(() => {})));
    render(<App />); fireEvent.click(screen.getByText('Estado de servicios', { selector: 'summary' }));
    expect(within(screen.getByRole('region', { name: 'Estado de servicios' })).getByRole('status')).toHaveTextContent('Comprobando');
    expect(screen.getByRole('button', { name: 'Volver a comprobar' })).toBeDisabled();
  });
  it('shows both available only for successful responses', async () => {
    mockHealth(vi.fn().mockResolvedValueOnce(json({ status: 'ok' })).mockResolvedValueOnce(ready()));
    render(<App />); fireEvent.click(screen.getByText('Estado de servicios', { selector: 'summary' }));
    expect(await screen.findAllByText('Disponible')).toHaveLength(2);
  });
  it('distinguishes database unavailability from a healthy API', async () => {
    mockHealth(vi.fn().mockResolvedValueOnce(json({ status: 'ok' })).mockResolvedValueOnce(ready(false)));
    render(<App />); fireEvent.click(screen.getByText('Estado de servicios', { selector: 'summary' }));
    expect(await screen.findByText('No disponible')).toBeVisible();
    expect(screen.getByText('Disponible')).toBeVisible();
  });
  it.each([json({ status: 'wrong' }), json({}, false)])('rejects invalid API contract or HTTP failure', async response => {
    mockHealth(vi.fn().mockResolvedValueOnce(response).mockResolvedValueOnce(ready()));
    render(<App />); fireEvent.click(screen.getByText('Estado de servicios', { selector: 'summary' }));
    expect(await screen.findByRole('alert')).toHaveTextContent('No se pudo comprobar');
    expect(screen.getByText('Disponible')).toBeVisible();
    expect(screen.getByText('No disponible')).toBeVisible();
  });
  it('recovers after a network failure when the user retries', async () => {
    mockHealth(vi.fn().mockRejectedValueOnce(new TypeError('network')).mockResolvedValueOnce(ready())
      .mockResolvedValueOnce(json({ status: 'ok' })).mockResolvedValueOnce(ready()));
    render(<App />); fireEvent.click(screen.getByText('Estado de servicios', { selector: 'summary' }));
    await screen.findByRole('alert');
    await waitFor(() => expect(screen.getByRole('button', { name: 'Volver a comprobar' })).toBeEnabled());
    fireEvent.click(screen.getByRole('button', { name: 'Volver a comprobar' }));
    expect(await screen.findAllByText('Disponible')).toHaveLength(2);
  });
  it('keeps API available when only readiness has a network error', async () => {
    mockHealth(vi.fn().mockResolvedValueOnce(json({ status: 'ok' }))
      .mockRejectedValueOnce(new TypeError('readiness unavailable')));
    render(<App />); fireEvent.click(screen.getByText('Estado de servicios', { selector: 'summary' }));
    expect(await screen.findByText('Disponible')).toBeVisible();
    expect(await screen.findByText('No disponible')).toBeVisible();
    expect(screen.queryByRole('alert')).not.toBeInTheDocument();
    expect(screen.getByRole('button', { name: 'Volver a comprobar' })).toBeEnabled();
  });
  it.each(['/health/ready', '/api/status'])('bounds a stalled %s independently of the other service', async stalled => {
    vi.useFakeTimers();
    try {
      mockHealth(vi.fn((path: string, options: RequestInit) => {
        if (path === stalled) return new Promise((_resolve, reject) => {
          options.signal!.addEventListener('abort', () => reject(new DOMException('aborted', 'AbortError')), { once: true });
        });
        return Promise.resolve(path === '/api/status' ? json({ status: 'ok' }) : ready());
      }));
      await act(async () => { render(<App />); }); fireEvent.click(screen.getByText('Estado de servicios', { selector: 'summary' }));
      // A completed probe is visible immediately, while its peer is still pending.
      expect(screen.getByText('Disponible')).toBeVisible();
      expect(screen.getByRole('button', { name: 'Volver a comprobar' })).toBeDisabled();
      await act(async () => { await vi.advanceTimersByTimeAsync(3000); });
      const apiRow = screen.getByText('API', { selector: 'dt' }).parentElement!;
      const dbRow = screen.getByText('PostgreSQL', { selector: 'dt' }).parentElement!;
      expect(within(apiRow).getByText(stalled === '/api/status' ? 'No disponible' : 'Disponible')).toBeVisible();
      expect(within(dbRow).getByText(stalled === '/health/ready' ? 'No disponible' : 'Disponible')).toBeVisible();
      expect(screen.getByRole('button', { name: 'Volver a comprobar' })).toBeEnabled();
      if (stalled === '/health/ready') expect(screen.queryByRole('alert')).not.toBeInTheDocument();
      else expect(screen.getByRole('alert')).toHaveTextContent('API');
    } finally { vi.useRealTimers(); }
  });

});
