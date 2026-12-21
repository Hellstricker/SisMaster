import { expect, test, type APIRequestContext } from '@playwright/test';

/**
 * Menu lateral da Gestão (2.15.0): atalhos de Administração fora do menu do avatar, API dos contadores (pedidos esperando análise
 * no Início; erros das últimas 24 h em Logs só para o Administrador) e a página da associação com os atalhos em blocos.
 */
const EMAIL = process.env.E2E_ADMIN_EMAIL ?? 'admin@teste.local';
const SENHA_INICIAL = process.env.E2E_ADMIN_SENHA_INICIAL ?? 'Teste#Admin2026';
const SENHA_NOVA = 'Admin#E2E2026x';

/** Garante que a senha do administrador de teste já foi trocada e devolve o token. */
async function garantirSenhaTrocada(request: APIRequestContext): Promise<string> {
  for (const senha of [SENHA_NOVA, SENHA_INICIAL]) {
    const r = await request.post('/api/identidade/autenticar', { data: { email: EMAIL, password: senha } });
    if (!r.ok()) continue;
    const corpo = await r.json();
    if (!corpo.userToken.trocarSenha) return corpo.accessToken as string;
    const troca = await request.post('/api/identidade/trocar-senha', {
      data: { senhaAtual: senha, novaSenha: SENHA_NOVA }, headers: { Authorization: `Bearer ${corpo.accessToken}` },
    });
    expect(troca.ok(), `troca de senha: ${await troca.text()}`).toBe(true);
    const de_novo = await request.post('/api/identidade/autenticar', { data: { email: EMAIL, password: SENHA_NOVA } });
    return (await de_novo.json()).accessToken as string;
  }
  throw new Error('Não consegui entrar como administrador de teste.');
}

test('menu lateral: atalhos de administração, contadores e blocos da associação', async ({ page, request }) => {
  const token = await garantirSenhaTrocada(request);

  await page.goto('/admin/entrar');
  await page.getByLabel('E-mail').fill(EMAIL);
  await page.getByLabel('Senha', { exact: true }).fill(SENHA_NOVA);
  await page.getByRole('button', { name: 'Entrar', exact: true }).click();
  const menu = page.getByRole('navigation', { name: 'Menu principal' });
  await expect(menu).toBeVisible();

  await test.step('o menu lateral tem os atalhos e o menu do avatar ficou só com a conta', async () => {
    for (const nome of ['Início', 'Usuários e perfis', 'Acessos ao site', 'Logs', 'Cobrança do sistema']) {
      await expect(menu.getByRole('link', { name: new RegExp(`^${nome}`) })).toBeVisible();
    }
    await page.getByRole('button', { name: 'Menu do usuário' }).click();
    await expect(page.getByRole('menuitem', { name: 'Minha conta e senha' })).toBeVisible();
    await expect(page.getByRole('menuitem', { name: 'Logs' })).toHaveCount(0);
    await page.keyboard.press('Escape');
  });

  await test.step('a API de contadores responde com os dois números', async () => {
    const r = await request.get('/api/gestao/contadores', { headers: { Authorization: `Bearer ${token}` } });
    expect(r.ok()).toBeTruthy();
    const c = await r.json();
    expect(typeof c.inicio).toBe('number');
    expect(typeof c.logs).toBe('number');   // o administrador de teste vê o contador de erros
  });

  await test.step('a página da associação agrupa os atalhos em blocos', async () => {
    const assocs = await (await request.get('/api/associacoes', { headers: { Authorization: `Bearer ${token}` } })).json();
    const lista = (assocs.data ?? assocs) as { id: string }[];
    test.skip(lista.length === 0, 'sem associação no ambiente');
    await page.goto(`/admin/associacoes/${lista[0].id}`);
    for (const bloco of ['Competição', 'Comunicação', 'Financeiro e jurídico', 'Zona de cuidado']) {
      await expect(page.getByRole('region', { name: bloco })).toBeVisible();
    }
    await expect(page.getByRole('region', { name: 'Zona de cuidado' }).getByRole('button', { name: /Desativar|Ativar/ })).toBeVisible();
    await expect(page.getByRole('region', { name: 'Comunicação' }).getByRole('button', { name: 'Mailing' })).toBeVisible();
  });
});
