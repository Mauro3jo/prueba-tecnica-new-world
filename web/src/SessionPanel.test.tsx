import { fireEvent, render, screen, waitFor } from '@testing-library/react';
import { describe, expect, it, vi } from 'vitest';
import SessionPanel from './SessionPanel';
const response = (status: number, body?: unknown) => ({ status, ok: status < 400, json: async () => body });
const user = { id: 'synthetic', email: 'inspector@demo.invalid', roles: ['Inspector'] };
function fill() {
  fireEvent.change(screen.getByLabelText('Correo de sesión'), { target: { value: user.email } });
  fireEvent.change(screen.getByLabelText('Contraseña de sesión'), { target: { value: crypto.randomUUID() } });
}
describe('minimal session', () => {
  it('clears the password after an unavailable login and does not retry automatically', async () => {
    const fetcher = vi.fn().mockResolvedValueOnce(response(401, {})).mockResolvedValueOnce(response(200, { requestToken: crypto.randomUUID() }))
      .mockResolvedValueOnce(response(503, { title: 'Base de datos temporalmente no disponible.' }));
    vi.stubGlobal('fetch', fetcher); render(<SessionPanel />);
    await waitFor(() => expect(screen.getByRole('button', { name: 'Entrar' })).toBeEnabled());
    fill(); fireEvent.click(screen.getByRole('button', { name: 'Entrar' }));
    expect(await screen.findByRole('alert')).toHaveTextContent('temporalmente no disponible');
    await waitFor(() => expect(screen.getByLabelText('Contraseña de sesión')).toHaveValue(''));
    expect(fetcher).toHaveBeenCalledTimes(3);
  });

  it('offers login for anonymous users without showing an error', async () => {
    vi.stubGlobal('fetch', vi.fn().mockResolvedValue(response(401, { title: 'Unauthorized' })));
    render(<SessionPanel />);
    await waitFor(() => expect(screen.getByRole('button', { name: 'Entrar' })).toBeEnabled());
    expect(screen.queryByRole('alert')).not.toBeInTheDocument();
  });
  it('gets CSRF before login and shows only server roles', async () => {
    const fetcher = vi.fn().mockResolvedValueOnce(response(401, {})).mockResolvedValueOnce(response(200, { requestToken: 'token' }))
      .mockResolvedValueOnce(response(204)).mockResolvedValueOnce(response(200, user));
    vi.stubGlobal('fetch', fetcher); render(<SessionPanel />);
    await waitFor(() => expect(screen.getByRole('button', { name: 'Entrar' })).toBeEnabled());
    fill(); fireEvent.click(screen.getByRole('button', { name: 'Entrar' }));
    expect(await screen.findByText('Rol: Inspector')).toBeVisible();
    expect(fetcher.mock.calls[2][1].headers['X-CSRF-TOKEN']).toBe('token');
    expect(fetcher.mock.calls[2][1].credentials).toBe('same-origin');
    expect(fetcher.mock.calls[2][1].body).not.toContain('roles');
  });
  it('ends session only after obtaining a fresh CSRF token for logout', async () => {
    const fetcher = vi.fn().mockResolvedValueOnce(response(200, user)).mockResolvedValueOnce(response(200, { requestToken: 'fresh' }))
      .mockResolvedValueOnce(response(204));
    vi.stubGlobal('fetch', fetcher); render(<SessionPanel />);
    fireEvent.click(await screen.findByRole('button', { name: 'Salir' }));
    expect(await screen.findByRole('heading', { name: 'Iniciar sesión' })).toBeVisible();
    expect(fetcher.mock.calls[2][1].headers['X-CSRF-TOKEN']).toBe('fresh');
  });
  it('does not send credentials if CSRF retrieval fails', async () => {
    const fetcher = vi.fn().mockResolvedValueOnce(response(401, {})).mockRejectedValueOnce(new TypeError('offline'));
    vi.stubGlobal('fetch', fetcher); render(<SessionPanel />);
    await waitFor(() => expect(screen.getByRole('button', { name: 'Entrar' })).toBeEnabled());
    fill(); fireEvent.click(screen.getByRole('button', { name: 'Entrar' }));
    expect(await screen.findByRole('alert')).toHaveTextContent('No se pudo conectar');
    expect(fetcher).toHaveBeenCalledTimes(2);
  });
});
