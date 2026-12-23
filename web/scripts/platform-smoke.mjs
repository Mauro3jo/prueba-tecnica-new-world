import { request, expect } from '@playwright/test';
const client = await request.newContext({ baseURL: process.env.BASE_URL ?? 'http://localhost:8080' });
try {
  for (const path of ['/', '/healthz', '/api/session/me', '/does-not-exist']) {
    const response = await client.get(path); const h = response.headers();
    expect(h['x-content-type-options']).toBe('nosniff'); expect(h['x-frame-options']).toBe('DENY'); expect(h['referrer-policy']).toBe('no-referrer');
    expect(h['content-security-policy']).toContain("frame-ancestors 'none'"); expect(h['content-security-policy']).toContain("connect-src 'self'");
    if (path.startsWith('/api/')) expect(h['cache-control']).toBe('no-store');
  }
  const index = await client.get('/index.html'); expect(index.headers()['cache-control']).toContain('no-cache');
  const html = await index.text(); const asset = html.match(/src="([^"]+\/assets\/[^" ]+)"/)?.[1] ?? html.match(/src="(\/assets\/[^" ]+)"/)?.[1]; expect(asset).toBeTruthy();
  const first = await client.get(asset); const h = first.headers(); expect(h['cache-control']).toContain('max-age=31536000'); expect(h.etag).toBeTruthy();
  const cached = await client.get(asset, { headers: { 'If-None-Match': h.etag } }); expect(cached.status()).toBe(304);
  const miss = await client.get('/assets/absent-stage7.js'); expect(miss.status()).toBe(404); expect(miss.headers()['cache-control']).toBeUndefined();
  console.log(JSON.stringify({ platformSmoke: 'passed', defensiveHeaders: true, indexRevalidated: true, hashedAssetTTLSeconds: 31536000, conditionalHit: 304, missingAsset: 404, mutableAPINoStore: true }));
} finally { await client.dispose(); }
