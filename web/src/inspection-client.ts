import type { VinInput, VinReport } from './vin-client';
export type CreateInput = VinInput & { documentManufacturer: string; documentCountry: string; documentYear?: number; observations: string; differences: string };
export type Mutation = { id: string; state: string; version: number };
export type Detail = Mutation & Omit<CreateInput, 'profile'> & { decodeProfile: string; createdAt: string; createdById: string; createdByEmail: string; report: VinReport | null; events: { id: string; kind: string; note: string; occurredAt: string; actorId: string; actorEmail: string }[] };
export class InspectionError extends Error {
  constructor(public status: number, public errors: Record<string, string[]> = {}, message = 'No se pudo completar la solicitud.') { super(message); }
}
async function request<T>(path: string, init?: RequestInit): Promise<T> {
  const controller = new AbortController(); const timer = window.setTimeout(() => controller.abort(), 5000);
  try {
    const response = await fetch(path, { ...init, credentials: 'same-origin', signal: controller.signal });
    const body = await response.json();
    if (!response.ok) throw new InspectionError(response.status, body.errors, [body.title, body.detail].filter(value => typeof value === 'string').join(' ') || undefined);
    return body as T;
  } finally { window.clearTimeout(timer); }
}
async function write<T>(path: string, body: unknown): Promise<T> {
  const csrf = await request<{ requestToken: string }>('/api/session/csrf');
  return request<T>(path, { method: 'POST', headers: { 'Content-Type': 'application/json', 'X-CSRF-TOKEN': csrf.requestToken }, body: JSON.stringify(body) });
}
export const createInspection = (input: CreateInput) => write<Mutation>('/api/inspections', input);
export const loadInspection = (id: string) => request<Detail>('/api/inspections/' + encodeURIComponent(id));
export const decideInspection = (id: string, version: number, decision: 'approve' | 'reject', reason: string) => write<Mutation>('/api/inspections/' + encodeURIComponent(id) + '/decision', { version, decision, reason });
