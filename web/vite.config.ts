import { defineConfig } from 'vitest/config';

const proxy = { '/api': 'http://127.0.0.1:8080', '/health': 'http://127.0.0.1:8080' };
export default defineConfig({
  server: { proxy },
  preview: { proxy },
  test: { environment: 'jsdom', setupFiles: ['./src/test-setup.ts'], include: ['src/**/*.test.tsx'] },
});
