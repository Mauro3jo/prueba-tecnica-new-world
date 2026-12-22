import { describe, expect, it, vi } from 'vitest';
import { decodeVin, VinRequestError } from './vin-client';
const response = (status: number, body: unknown) => ({ ok: status < 400, status, json: async () => body });
describe('authenticated VIN client', () => {
  it('does not post the VIN if CSRF retrieval fails', async () => {
    const fetcher = vi.fn().mockResolvedValue(response(401, { title: 'Unauthorized' }));
    vi.stubGlobal('fetch', fetcher);
    await expect(decodeVin({ vin: '1HGZZZAA8TZ000001', profile: 'unspecified' })).rejects.toBeInstanceOf(VinRequestError);
    expect(fetcher).toHaveBeenCalledTimes(1);
  });
  it('uses same-origin cookies and retains field errors', async () => {
    const fetcher = vi.fn().mockResolvedValueOnce(response(200, { requestToken: crypto.randomUUID() }))
      .mockResolvedValueOnce(response(400, { errors: { vin: ['17 caracteres'] } }));
    vi.stubGlobal('fetch', fetcher);
    await expect(decodeVin({ vin: 'short', profile: 'unspecified' })).rejects.toMatchObject({ status: 400, errors: { vin: ['17 caracteres'] } });
    expect(fetcher.mock.calls[1][1].credentials).toBe('same-origin');
    expect(fetcher.mock.calls[1][1].headers['X-CSRF-TOKEN']).toBeTruthy();
  });
});
