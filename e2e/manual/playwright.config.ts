import { defineConfig } from '@playwright/test';

// Capturas de tela do manual da diretoria. Roda só pelo `scripts/verificar.ps1 -SoManual`, contra o ambiente descartável (porta 3300).
// Fica fora de tests/ para não entrar no `npm test` comum.
export default defineConfig({
  testDir: '.',
  testMatch: /(capturar-telas|layout-mesario)\.spec\.ts/,
  timeout: 600_000,
  workers: 1,
  retries: 0,
  reporter: [['list']],
  use: {
    baseURL: process.env.E2E_BASE_URL ?? 'http://localhost:3300',
    locale: 'pt-BR',
    timezoneId: 'America/Bahia',
    viewport: { width: 1280, height: 800 },
  },
  projects: [{ name: 'chromium', use: { browserName: 'chromium' } }],
});
