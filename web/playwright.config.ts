import { defineConfig, devices } from '@playwright/test';

/**
 * Os testes de ponta a ponta usam o ambiente de verdade (API, IA, banco, fila e armazenamento), que
 * precisa estar no ar: `docker compose up -d --build --wait`. Eles criam a própria conta e o próprio
 * evento, então partem do zero e podem rodar de novo.
 */
export default defineConfig({
  testDir: './e2e',
  // os fluxos se encadeiam: o convidado busca no evento que o fotógrafo publicou
  workers: 1,
  timeout: 90_000,
  expect: { timeout: 45_000 },
  forbidOnly: !!process.env['CI'],
  // repetir esconderia falhas e ainda esbarraria no limite de requisições
  retries: 0,
  reporter: process.env['CI'] ? [['list'], ['html', { open: 'never' }]] : 'list',
  use: {
    baseURL: process.env['E2E_URL'] ?? 'http://localhost:8088',
    locale: 'pt-BR',
    timezoneId: 'America/Sao_Paulo',
    trace: 'retain-on-failure',
    screenshot: 'only-on-failure',
  },
  projects: [{ name: 'chromium', use: { ...devices['Desktop Chrome'] } }],
});
