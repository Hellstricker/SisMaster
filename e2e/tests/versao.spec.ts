import { test, expect } from '@playwright/test';

/** A versão do sistema aparece em /api/versao (sem login) e no menu do usuário do admin. */

const EMAIL = process.env.E2E_ADMIN_EMAIL ?? 'admin@teste.local';
const SENHA_NOVA = 'Admin#E2E2026x';

test('versão do sistema: endpoint público e rodapé do menu do admin', async ({ page, request }) => {
  const r = await request.get('/api/versao');
  expect(r.status()).toBe(200);
  const corpo = await r.json();
  expect(typeof corpo.versao).toBe('string');
  expect(corpo.versao.length).toBeGreaterThan(0);
  expect(typeof corpo.commit).toBe('string');

  await page.goto('/admin/entrar');
  await page.getByLabel('E-mail').fill(EMAIL);
  await page.getByLabel('Senha', { exact: true }).fill(SENHA_NOVA);
  await page.getByRole('button', { name: 'Entrar' }).click();
  await expect(page.getByRole('button', { name: '+ Nova associação' })).toBeVisible();
  await page.getByRole('button', { name: 'Menu do usuário' }).click();
  await expect(page.getByTestId('versao')).toHaveText(`SisMaster v${corpo.versao} (${corpo.commit})`);
});
