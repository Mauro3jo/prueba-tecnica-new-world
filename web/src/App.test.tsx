import { fireEvent, render, screen, waitFor } from '@testing-library/react';
import { describe, expect, it, vi } from 'vitest';
import App from './App';

const json = (status: unknown, ok = true) => ({ ok, json: async () => status });
const ready = (ok = true) => ({ ok, text: async () => ok ? 'Healthy' : 'Unhealthy' });
describe('service status', () => {
  it('shows loading until requests complete', () => {
    vi.stubGlobal('fetch', vi.fn(() => new Promise(() => {})));
    render(<App />);
    expect(screen.getByRole('status')).toHaveTextContent('Comprobando');
    expect(screen.getByRole('button')).toBeDisabled();
  });
  it('shows both available only for successful responses', async () => {
    vi.stubGlobal('fetch', vi.fn().mockResolvedValueOnce(json({ status: 'ok' })).mockResolvedValueOnce(ready()));
    render(<App />);
    expect(await screen.findAllByText('Disponible')).toHaveLength(2);
  });
  it('distinguishes database unavailability from a healthy API', async () => {
    vi.stubGlobal('fetch', vi.fn().mockResolvedValueOnce(json({ status: 'ok' })).mockResolvedValueOnce(ready(false)));
    render(<App />);
    expect(await screen.findByText('No disponible')).toBeVisible();
    expect(screen.getByText('Disponible')).toBeVisible();
  });
  it.each([json({ status: 'wrong' }), json({}, false)])('rejects invalid API contract or HTTP failure', async response => {
    vi.stubGlobal('fetch', vi.fn().mockResolvedValueOnce(response).mockResolvedValueOnce(ready()));
    render(<App />);
    expect(await screen.findByRole('alert')).toHaveTextContent('No se pudo comprobar');
    expect(screen.queryByText('Disponible')).not.toBeInTheDocument();
  });
  it('recovers after a network failure when the user retries', async () => {
    vi.stubGlobal('fetch', vi.fn().mockRejectedValueOnce(new TypeError('network')).mockResolvedValueOnce(ready())
      .mockResolvedValueOnce(json({ status: 'ok' })).mockResolvedValueOnce(ready()));
    render(<App />);
    await screen.findByRole('alert');
    await waitFor(() => expect(screen.getByRole('button')).toBeEnabled());
    fireEvent.click(screen.getByRole('button'));
    expect(await screen.findAllByText('Disponible')).toHaveLength(2);
  });
});
