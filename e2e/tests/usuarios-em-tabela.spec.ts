import { test, expect, type APIRequestContext } from '@playwright/test';

/** Usuários e perfis em tabela (2.17.0): colunas, ação à mostra (Editar) e o resto no menu "⋯". */
const sufixo = Date.now().toString(36);
const EMAIL = process.env.E2E_ADMIN_EMAIL ?? 'admin@teste.local';
const SENHA_INICIAL = process.env.E2E_ADMIN_SENHA_INICIAL ?? 'Teste#Admin2026';
const SENHA_NOVA = 'Admin#E2E2026x';

async function tokenDoAdministrador(request: APIRequestContext): Promise<string> {
  for (const senha of [SENHA_NOVA, SENHA_INICIAL]) {
    const r = await request.post('/api/identidade/autenticar', { data: { email: EMAIL, password: senha, area: 'gestao' } });
    if (!r.ok()) continue;
    const corpo = await r.json();
    if (!corpo.userToken.trocarSenha) return corpo.accessToken as string;
    const troca = await request.post('/api/identidade/trocar-senha', {
      data: { senhaAtual: senha, novaSenha: SENHA_NOVA }, headers: { Authorization: `Bearer ${corpo.accessToken}` },
    });
    expect(troca.ok(), `troca de senha: ${await troca.text()}`).toBe(true);
    return (await troca.json()).accessToken as string;
  }
  throw new Error('Não consegui entrar como administrador de teste.');
}

test('usuários em tabela: colunas, Editar à mostra e Redefinir senha/Desativar no menu', async ({ page, request }) => {
  const token = await tokenDoAdministrador(request);
  const nome = `Tabela ${sufixo}`;
  const criada = await request.post('/api/identidade/usuarios', {
    headers: { Authorization: `Bearer ${token}` },
    data: { nome, email: `tabela.${sufixo}@teste.local`, perfis: ['Arbitro'], associacoes: [crypto.randomUUID()] },
  });
  expect(criada.ok(), await criada.text()).toBe(true);

  await page.goto('/admin/entrar');
  await page.getByLabel('E-mail').fill(EMAIL);
  await page.getByLabel('Senha', { exact: true }).fill(SENHA_NOVA);
  await page.getByRole('button', { name: 'Entrar', exact: true }).click();
  await expect(page.getByRole('navigation', { name: 'Menu principal' })).toBeVisible();
  await page.getByRole('navigation', { name: 'Menu principal' }).getByRole('link', { name: 'Usuários e perfis' }).click();

  const tabela = page.getByRole('table');
  for (const col of ['Nome', 'E-mail', 'Perfis', 'Associações', 'Último acesso', 'Situação', 'Ação']) {
    await expect(tabela.getByRole('columnheader', { name: new RegExp(col) })).toBeVisible();
  }
  const linha = tabela.getByRole('row').filter({ hasText: nome });
  await expect(linha).toBeVisible();
  await expect(linha).toContainText('aguardando 1º acesso');
  await expect(linha.getByRole('button', { name: 'Editar' })).toBeVisible();
  await expect(linha.getByRole('button', { name: 'Redefinir senha' })).toHaveCount(0);   // fica no menu

  await linha.getByRole('button', { name: /Mais ações de/ }).click();
  await expect(page.getByRole('menuitem', { name: 'Redefinir senha' })).toBeVisible();
  await page.getByRole('menuitem', { name: 'Desativar' }).click();
  await expect(page.getByRole('heading', { name: /Desativar/ }).or(page.getByText(/Desativar .*\?/).first())).toBeVisible();
});
