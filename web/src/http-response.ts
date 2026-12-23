export function problemFields(value: unknown): Record<string, string[]> {
  if (!value || typeof value !== 'object') return {};
  return Object.fromEntries(Object.entries(value).filter((entry): entry is [string, string[]] => Array.isArray(entry[1]) && entry[1].every(x => typeof x === 'string')));
}
export async function readApi<T>(response: Response, failure: (status: number, errors: Record<string,string[]>, message: string) => Error): Promise<T> {
  let body: Record<string, unknown> | undefined;
  try { const value: unknown = await response.json(); if (value && typeof value === 'object') body = value as Record<string,unknown>; } catch { /* Proxy/empty/non-JSON replies are never rendered verbatim. */ }
  if (!response.ok) {
    if (response.status === 401) window.dispatchEvent(new Event('session-expired'));
    const message = [body?.title, body?.detail].filter(x => typeof x === 'string').join(' ') || `El servicio respondió ${response.status}. Volvé a intentar una consulta; verificá el historial antes de repetir un guardado.`;
    throw failure(response.status, problemFields(body?.errors), message);
  }
  if (!body) throw failure(502, {}, 'Respuesta inesperada del servicio. No se pudo confirmar el resultado.');
  return body as T;
}
