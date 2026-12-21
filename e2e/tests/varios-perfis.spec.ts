import { test, expect, type APIRequestContext, type Page } from '@playwright/test';

/**
 * Vários perfis na mesma conta (um e-mail): a porta de entrada decide com quais perfis a pessoa pode entrar.
 * Site: sempre Jogador (conta da equipe pode somar esse perfil). Gestão e árbitros: escolhe quando há mais de um.
 */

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

async function preencherEEntrar(page: Page, email: string, senha: string) {
  await page.getByLabel('E-mail').fill(email);
  await page.getByLabel('Senha', { exact: true }).fill(senha);
  await page.getByRole('button', { name: 'Entrar', exact: true }).click();
}

async function limparSessoes(page: Page) {
  await page.evaluate(() => { localStorage.clear(); sessionStorage.clear(); });
}

test('PERFIS: uma conta de gestão, árbitro e jogador entra por cada porta com o perfil certo', async ({ page, request }) => {
  const token = await tokenDoAdministrador(request);
  const email = `varios.${sufixo}@teste.local`;
  const senha = 'MinhaSenha#2026';

  await test.step('a gestão cria a conta com dois perfis e a pessoa define a senha pelo link', async () => {
    const criada = await request.post('/api/identidade/usuarios', {
      headers: { Authorization: `Bearer ${token}` },
      data: { nome: 'Carla Varios', email, perfis: ['AdministradorDeAssociacao', 'Arbitro'], associacoes: [crypto.randomUUID()] },
    });
    expect(criada.ok(), await criada.text()).toBe(true);
    const lista = (await (await request.get(`/api/identidade/teste/emails?para=${encodeURIComponent(email)}`)).json()) as { corpo: string }[];
    const linha = lista.at(-1)!.corpo.split('\n').map(l => l.trim()).find(l => l.includes('/admin/redefinir-senha?'))!;
    const url = new URL(linha);
    const definir = await request.post('/api/identidade/redefinir-senha', {
      data: { usuario: url.searchParams.get('u'), token: url.searchParams.get('token'), novaSenha: senha, primeiro: true },
    });
    expect(definir.ok(), await definir.text()).toBe(true);
  });

  await test.step('lista de usuários mostra os dois perfis da conta', async () => {
    const r = await request.get('/api/identidade/usuarios', { headers: { Authorization: `Bearer ${token}` } });
    const conta = ((await r.json()) as { email: string; perfis: string[]; jogador: boolean }[]).find(u => u.email === email)!;
    expect(conta.perfis).toEqual(['AdministradorDeAssociacao', 'Arbitro']);
    expect(conta.jogador).toBe(false);
  });

  await test.step('área de árbitros: escolhe com qual perfil entrar', async () => {
    await page.goto('/arbitros/entrar');
    await preencherEEntrar(page, email, senha);
    await expect(page.getByText('Entrar como…')).toBeVisible();
    await expect(page.getByRole('button', { name: /Administrador de associação/ })).toBeVisible();
    await page.getByRole('button', { name: /^Árbitro/ }).click();
    await expect(page).toHaveURL(/\/arbitros\/?$/);
    await page.getByRole('button', { name: 'Menu do usuário' }).click();
    await expect(page.getByRole('menu')).toContainText('Árbitro');
  });

  await test.step('trocar perfil, sem senha, leva ao outro perfil da mesma área', async () => {
    await page.getByRole('menuitem', { name: 'Administrador de associação' }).click();
    await expect(page).toHaveURL(/\/arbitros\/?$/);
    // a troca recarrega a página: reabre o menu até ele aparecer já com o perfil novo
    await expect(async () => {
      await page.getByRole('button', { name: 'Menu do usuário' }).click();
      await expect(page.getByRole('menu').locator('div').first()).toContainText('Administrador de associação', { timeout: 2000 });
    }).toPass({ timeout: 15000 });
    await expect(page.getByRole('menuitem', { name: 'Árbitro' })).toBeVisible();
  });

  await test.step('gestão: só um perfil serve, então entra direto, sem escolha', async () => {
    await limparSessoes(page);
    await page.goto('/admin/entrar');
    await preencherEEntrar(page, email, senha);
    await expect(page).toHaveURL(/\/admin\/?$/);
    await expect(page.getByText('Entrar como…')).toHaveCount(0);
    await page.getByRole('button', { name: 'Menu do usuário' }).click();
    await expect(page.getByRole('menuitem', { name: 'Árbitro' })).toHaveCount(0);   // o outro perfil não é da gestão
  });

  await test.step('site: conta da equipe recebe a oferta de somar o perfil de Jogador', async () => {
    await limparSessoes(page);
    await page.goto('/entrar?aba=entrar');
    await preencherEEntrar(page, email, senha);
    await expect(page.getByText('ative o perfil de Jogador')).toBeVisible();
    await page.getByRole('button', { name: 'Ativar perfil de Jogador' }).click();
    await expect(page).toHaveURL(/\/$/);
    await expect(page.locator('.conta-topo')).toContainText('Carla');
  });

  await test.step('depois da ativação a conta aparece como Jogador e continua entrando nas outras áreas', async () => {
    const r = await request.get('/api/identidade/usuarios', { headers: { Authorization: `Bearer ${token}` } });
    const conta = ((await r.json()) as { email: string; perfis: string[]; jogador: boolean }[]).find(u => u.email === email)!;
    expect(conta.jogador).toBe(true);
    expect(conta.perfis).toEqual(['AdministradorDeAssociacao', 'Arbitro']);   // a equipe não perdeu nada

    const arbitros = await request.post('/api/identidade/autenticar', { data: { email, password: senha, area: 'arbitros' } });
    expect((await arbitros.json()).escolherPerfil).toBe(true);
  });
});

test('PERFIS: criar usuário com o e-mail de uma conta do site soma os perfis, sem senha nova', async ({ page, request }) => {
  const token = await tokenDoAdministrador(request);   // garante a senha de teste do Administrador
  const nomeAssoc = `Associação Somar ${sufixo}`;
  const criada = await request.post('/api/associacoes', { headers: { Authorization: `Bearer ${token}` }, data: { nome: nomeAssoc, sigla: 'SOMA', uf: 'BA' } });
  expect(criada.ok(), await criada.text()).toBe(true);
  const email = `somar.${sufixo}@teste.local`;
  const senha = 'basquete2027';

  await test.step('conta do site criada e com o e-mail confirmado', async () => {
    const c = await request.post('/api/identidade/cadastrar', { data: { nome: 'Dora Somar', email, senha, aceiteTermos: true, versaoTermos: 'e2e' } });
    expect(c.ok(), await c.text()).toBe(true);
    let corpo = '';
    for (let i = 0; i < 30 && !corpo; i++) {
      const lista = (await (await request.get(`/api/identidade/teste/emails?para=${encodeURIComponent(email)}`)).json()) as { assunto: string; corpo: string }[];
      corpo = lista.find(e => e.assunto.startsWith('Confirme'))?.corpo ?? '';
      if (!corpo) await new Promise(r => setTimeout(r, 400));
    }
    const link = new URL(corpo.split('\n').map(l => l.trim()).find(l => l.includes('/confirmar-email?'))!);
    const ok = await request.post('/api/identidade/confirmar-email', { data: { usuario: link.searchParams.get('u'), token: link.searchParams.get('token') } });
    expect(ok.status(), await ok.text()).toBe(200);
  });

  await test.step('o Administrador cria o usuário com esse e-mail: a tela pergunta e soma os perfis', async () => {
    await page.goto('/admin/entrar');
    await preencherEEntrar(page, EMAIL, SENHA_NOVA);
    await expect(page).toHaveURL(/\/admin\/?$/);
    await page.goto('/admin/usuarios');
    await page.getByRole('button', { name: /Novo usu/ }).click();
    await page.getByLabel('Nome', { exact: true }).fill('Dora Somar');
    await page.getByLabel('E-mail (é o login)').fill(email);
    await page.getByLabel(/^Administrador de associação/).check();
    await page.getByLabel(/^Árbitro/).check();
    await page.getByLabel(/^Transmissão/).uncheck();
    await page.getByLabel(`${nomeAssoc} (SOMA)`).check();
    await page.getByRole('button', { name: 'Salvar' }).click();
    await expect(page.getByRole('heading', { name: 'Já existe uma conta com este e-mail' })).toBeVisible();
    await expect(page.getByText('perfil Jogador')).toBeVisible();
    await page.getByRole('button', { name: 'Somar perfis a esta conta' }).click();
    await expect(page.getByText(`Perfis somados à conta ${email}`)).toBeVisible();
  });

  await test.step('a pessoa entra com a senha que já tinha e escolhe o perfil', async () => {
    const r = await request.post('/api/identidade/autenticar', { data: { email, password: senha, area: 'arbitros' } });
    expect(r.ok(), await r.text()).toBe(true);
    expect((await r.json()).escolherPerfil).toBe(true);
    const site = await request.post('/api/identidade/autenticar', { data: { email, password: senha, area: 'site' } });
    expect((await site.json()).userToken.perfil).toBe('Participante');
  });
});
