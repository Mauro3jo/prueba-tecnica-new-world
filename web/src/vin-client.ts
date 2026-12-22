export type VinInput = { vin: string; profile: string; nonApplicabilityBasis?: string };
export type VinReport = {
  vin: string; wasNormalized: boolean; structureValid: boolean; profile: string;
  manufacturer: { identifier: string; status: string; name: string | null; reportedCountry: string | null; sourceUrl: string | null; retrievedOn: string | null };
  modelYear: { status: string; code: string; year: number | null; candidates: number[]; referenceWindow: string; sources: string[] };
  checkDigit: { status: string; actual: string; expected: string | null; basis: string | null };
  findings: { code: string; message: string; sourceUrl: string | null }[]; authenticityNotice: string;
};
export class VinRequestError extends Error {
  constructor(public status: number, public errors: Record<string, string[]> = {}, message = 'No se pudo completar la consulta.') { super(message); }
}
async function request<T>(path: string, init?: RequestInit): Promise<T> {
  const controller = new AbortController(); const timeout = window.setTimeout(() => controller.abort(), 5000);
  try {
    const response = await fetch(path, { ...init, credentials: 'same-origin', signal: controller.signal });
    const body = await response.json();
    if (!response.ok) throw new VinRequestError(response.status, body.errors, body.title);
    return body as T;
  } finally { window.clearTimeout(timeout); }
}
export async function decodeVin(input: VinInput): Promise<VinReport> {
  const csrf = await request<{ requestToken: string }>('/api/session/csrf');
  return request<VinReport>('/api/vin/decode', { method: 'POST', headers: { 'Content-Type': 'application/json', 'X-CSRF-TOKEN': csrf.requestToken }, body: JSON.stringify(input) });
}
