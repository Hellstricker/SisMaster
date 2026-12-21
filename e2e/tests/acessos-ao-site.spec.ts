import { test, expect, type APIRequestContext } from '@playwright/test';

/**
 * Contagem anônima de acessos ao site público e o painel "Acessos ao site" (só Administrador).
 * O navegador de teste se apresenta como "HeadlessChrome", que a contagem descarta como robô: aqui ele usa um navegador comum.
 */
test.use({ userAgent: 'Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/124.0 Safari/537.36' });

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

test('ACESSOS: o site conta a visita sem cookie e o Administrador vê o painel', async ({ page, request }) => {
  const token = await tokenDoAdministrador(request);
  const auth = { Authorization: `Bearer ${token}` };

  await test.step('a associação do site existe', async () => {
    const lista = (await (await request.get('/api/associacoes', { headers: auth })).json()) as { nome: string }[];
    if (!lista.find(a => a.nome === 'Associação do Site E2E')) {
      const c = await request.post('/api/associacoes', { headers: auth, data: { nome: 'Associação do Site E2E', sigla: 'SITEE2E', uf: 'BA' } });
      expect(c.ok(), await c.text()).toBe(true);
    }
  });

  const antes = async () => {
    const r = await request.get('/api/acessos-ao-site?dias=7', { headers: auth });
    expect(r.ok(), await r.text()).toBe(true);
    return (await r.json()) as { visitas: number };
  };
  const inicio = (await antes()).visitas;

  await test.step('abrir páginas públicas conta visitas; a área logada não', async () => {
    await page.goto('/');
    await expect(page.locator('footer.rodape')).toBeVisible();
    await page.goto('/campeonatos');
    await page.goto('/contato');
    await page.goto('/minha-conta');   // área logada: não conta
    await expect.poll(async () => (await antes()).visitas - inicio, { timeout: 20000 }).toBe(3);
    const cookies = await page.context().cookies();
    expect(cookies.filter(c => /visit|analytic|track/i.test(c.name))).toEqual([]);
  });

  await test.step('quem pede para não ser rastreado (DNT) não é contado', async () => {
    const r = await request.post('/api/publico/visitas', { headers: { DNT: '1', 'User-Agent': 'Mozilla/5.0 Chrome/124.0 Safari/537.36' }, data: { sigla: 'SITEE2E', caminho: '/' } });
    expect(r.status()).toBe(204);
    await page.waitForTimeout(3500);
    expect((await antes()).visitas - inicio).toBe(3);
  });

  await test.step('o painel da Gestão mostra os números', async () => {
    await page.goto('/admin/entrar');
    await page.getByLabel('E-mail').fill(EMAIL);
    await page.getByLabel('Senha', { exact: true }).fill(SENHA_NOVA);
    await page.getByRole('button', { name: 'Entrar', exact: true }).click();
    await expect(page).toHaveURL(/\/admin\/?$/);
    await page.getByRole('button', { name: 'Menu do usuário' }).click();
    await page.getByRole('menuitem', { name: 'Acessos ao site' }).click();
    await expect(page.getByRole('heading', { name: 'Acessos ao site' })).toBeVisible();
    await expect(page.getByText('Visitas (páginas abertas)')).toBeVisible();
    await expect(page.getByRole('cell', { name: 'Contato' })).toBeVisible();
    await page.getByRole('button', { name: '90 dias' }).click();
    await expect(page.getByRole('button', { name: '90 dias' })).toHaveAttribute('aria-pressed', 'true');
    await expect(page.getByRole('cell', { name: 'SITEE2E' })).toBeVisible();
  });
});
