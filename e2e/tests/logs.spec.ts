import { test, expect, type APIRequestContext } from '@playwright/test';

/** Tela de logs (só leitura): o Administrador abre pelo menu da conta e vê as duas abas, Erros do sistema e Auditoria. */

const EMAIL = process.env.E2E_ADMIN_EMAIL ?? 'admin@teste.local';
const SENHA_INICIAL = process.env.E2E_ADMIN_SENHA_INICIAL ?? 'Teste#Admin2026';
const SENHA_NOVA = 'Admin#E2E2026x';

/** Garante que a senha do administrador de teste já foi trocada (o primeiro acesso exige a troca). */
async function garantirSenhaTrocada(request: APIRequestContext) {
  for (const senha of [SENHA_NOVA, SENHA_INICIAL]) {
    const r = await request.post('/api/identidade/autenticar', { data: { email: EMAIL, password: senha } });
    if (!r.ok()) continue;
    const corpo = await r.json();
    if (!corpo.userToken.trocarSenha) return;
    const troca = await request.post('/api/identidade/trocar-senha', {
      data: { senhaAtual: senha, novaSenha: SENHA_NOVA }, headers: { Authorization: `Bearer ${corpo.accessToken}` },
    });
    expect(troca.ok(), `troca de senha: ${await troca.text()}`).toBe(true);
    return;
  }
  throw new Error('Não consegui entrar como administrador de teste.');
}

test('o Administrador abre os logs pelo menu e navega entre erros e auditoria', async ({ page, request }) => {
  await garantirSenhaTrocada(request);

  await page.goto('/admin/entrar');
  await page.getByLabel('E-mail').fill(EMAIL);
  await page.getByLabel('Senha', { exact: true }).fill(SENHA_NOVA);
  await page.getByRole('button', { name: 'Entrar' }).click();
  await expect(page.getByRole('button', { name: '+ Nova associação' })).toBeVisible();

  await page.getByRole('button', { name: 'Menu do usuário' }).click();
  await page.getByRole('menuitem', { name: 'Logs' }).click();
  await expect(page.getByRole('heading', { name: 'Logs' })).toBeVisible();

  // Erros do sistema: carrega sem erro (lista ou "nenhum erro"), com os filtros à vista.
  await expect(page.getByRole('tab', { name: /Erros do sistema/ })).toHaveAttribute('aria-selected', 'true');
  await expect(page.getByTestId('tabela-erros').or(page.getByTestId('sem-erros'))).toBeVisible();
  await expect(page.getByLabel('Gravidade')).toBeVisible();
  await expect(page.getByRole('alert')).toHaveCount(0);

  // Chamadas de pagamento: carrega sem erro (lista ou "nenhuma chamada"), com os filtros de provedor e resultado à vista.
  await page.getByRole('tab', { name: 'Chamadas de pagamento' }).click();
  await expect(page.getByLabel('Provedor')).toBeVisible();
  await expect(page.getByLabel('Resultado')).toBeVisible();
  await expect(page.getByTestId('tabela-chamadas').or(page.getByTestId('sem-chamadas'))).toBeVisible();
  await expect(page.getByRole('alert')).toHaveCount(0);

  // Auditoria: o Administrador vê; a tela só lê (sem botões de alterar ou apagar).
  await page.getByRole('tab', { name: 'Auditoria' }).click();
  await expect(page.getByLabel('Quem fez')).toBeVisible();
  await expect(page.getByTestId('tabela-auditoria').or(page.getByText('Nenhum registro com esses filtros.'))).toBeVisible();
  await expect(page.getByRole('button', { name: /excluir|apagar|remover/i })).toHaveCount(0);
  await expect(page.getByRole('alert')).toHaveCount(0);
});
