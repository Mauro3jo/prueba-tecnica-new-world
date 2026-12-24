import { InspectionError } from './inspection-client';
export type ListQuery = { vin: string; state: string; from: string; to: string; sort: string; page: number; pageSize: number };
export type ListItem = { id: string; vin: string; state: string; createdAt: string; createdByEmail: string; documentYear: number | null; version: number };
export type InspectionPage = { items: ListItem[]; total: number; page: number; pageSize: number; totalPages: number };
export const defaultListQuery: ListQuery = { vin: '', state: '', from: '', to: '', sort: 'newest', page: 1, pageSize: 20 };
export async function listInspections(query: ListQuery, signal?: AbortSignal): Promise<InspectionPage> {
  const parameters = new URLSearchParams();
  for (const [key, value] of Object.entries(query)) if (value !== '') parameters.set(key, String(value));
  const controller = new AbortController(); const abort = () => controller.abort();
  signal?.addEventListener('abort', abort, { once: true }); if (signal?.aborted) abort();
  const timer = window.setTimeout(abort, 5000);
  try {
    const response = await fetch('/api/inspections?' + parameters, { credentials: 'same-origin', signal: controller.signal });
    const body = await response.json();
    if (!response.ok) throw new InspectionError(response.status, body.errors, body.title);
    return body as InspectionPage;
  } finally { window.clearTimeout(timer); signal?.removeEventListener('abort', abort); }
}
