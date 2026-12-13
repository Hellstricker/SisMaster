import { test, expect, type APIRequestContext, type Page } from '@playwright/test';
import { irPeloMenu, sairPeloMenu } from './menu-da-conta';

/**
 * Melhorias de usabilidade do site público: menu da pessoa no cabeçalho (computador e celular), atalho "Pular para o conteúdo",
 * lista de campeonatos agrupada, campeonato oculto do site pela gestão (e visível na gestão) e nome da gestão vindo do mandato.
 */

const sufixo = Date.now().toString(36);
const EMAIL = process.env.E2E_ADMIN_EMAIL ?? 'admin@teste.local';
const SENHA_INICIAL = process.env.E2E_ADMIN_SENHA_INICIAL ?? 'Teste#Admin2026';
const SENHA_NOVA = 'Admin#E2E2026x';

async function tokenDoAdministrador(request: APIRequestContext): Promise<string> {
  for (const senha of [SENHA_NOVA, SENHA_INICIAL]) {
    const r = await request.post('/api/identidade/autenticar', { data: { email: EMAIL, password: senha } });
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

async function chamar(request: APIRequestContext, token: string, metodo: string, caminho: string, corpo?: unknown) {
  const r = await request.fetch(caminho, { method: metodo, data: corpo, headers: { Authorization: `Bearer ${token}` } });
  const texto = await r.text();
  expect(r.status(), `${metodo} ${caminho} -> ${r.status()}: ${texto}`).toBeLessThan(300);
  return texto ? JSON.parse(texto) : null;
}
const dados = (j: any) => (j && j.data !== undefined && Object.keys(j).length === 1 ? j.data : j);

async function contaConfirmada(request: APIRequestContext, email: string, nome: string) {
  const versao = (await (await request.get('/api/publico/associacoes/SITEE2E/legal')).json()).versao as string;
  await request.post('/api/identidade/cadastrar', { data: { nome, email, senha: 'basquete2027', aceiteTermos: true, versaoTermos: versao } });
  let corpo = '';
  for (let i = 0; i < 30 && !corpo; i++) {
    const lista = (await (await request.get(`/api/identidade/teste/emails?para=${encodeURIComponent(email)}`)).json()) as { assunto: string; corpo: string }[];
    corpo = lista.find(e => e.assunto.startsWith('Confirme'))?.corpo ?? '';
    if (!corpo) await new Promise(r => setTimeout(r, 400));
  }
  const link = new URL(corpo.split('\n').map(l => l.trim()).find(l => l.includes('/confirmar-email?'))!);
  const r = await request.post('/api/identidade/confirmar-email', { data: { email: link.searchParams.get('email'), token: link.searchParams.get('token') } });
  expect(r.status(), await r.text()).toBe(200);
  const j = await r.json();
  return { accessToken: j.accessToken as string, expiraEm: Date.now() + j.expiresIn * 1000, usuario: { id: j.userToken.id, email: j.userToken.email, nome: j.userToken.nome, perfil: j.userToken.perfil } };
}

async function conectar(page: Page, sessao: unknown) {
  await page.goto('/');
  await page.evaluate(s => localStorage.setItem('sismaster.site.sessao', JSON.stringify(s)), sessao);
}

test('UX: menu da pessoa, atalho de teclado, campeonatos agrupados e campeonato oculto', async ({ page, request }) => {
  const hoje = new Date();
  const ano = hoje.getFullYear();
  const token = await tokenDoAdministrador(request);
  const nomeAberto = `UX Aberto ${sufixo}`, nomeOculto = `UX Oculto ${sufixo}`;
  let ocultoId = '';

  await test.step('prepara um campeonato com inscrições abertas, um que será ocultado', async () => {
    const lista = dados(await chamar(request, token, 'GET', '/api/associacoes')) as any[];
    if (!lista.find(a => a.nome === 'Associação do Site E2E')) await chamar(request, token, 'POST', '/api/associacoes', { nome: 'Associação do Site E2E', sigla: 'SITEE2E', uf: 'BA' });
    const assoc = (dados(await chamar(request, token, 'GET', '/api/associacoes')) as any[]).find(a => a.nome === 'Associação do Site E2E').id;
    await chamar(request, token, 'POST', `/api/associacoes/${assoc}/categorias`, { nome: `Cat UX ${sufixo}`, idadeMinima: 30, sexo: 'Masculino', aceitaAbaixoIdadeMinima: true, minimoPeriodosEmQuadra: 1, minimoPeriodosForaQuadra: 1 });
    const cat = (dados(await chamar(request, token, 'GET', `/api/associacoes/${assoc}/categorias`)) as any[]).find(c => c.nome === `Cat UX ${sufixo}`).id;
    const dia = 86_400_000;
    for (const [nome, inicioIns, fimIns] of [
      [nomeAberto, new Date(hoje.getTime() - dia), new Date(hoje.getTime() + 20 * dia)],
      [nomeOculto, new Date(hoje.getTime() - dia), new Date(hoje.getTime() + 20 * dia)],
    ] as const) {
      await chamar(request, token, 'POST', `/api/associacoes/${assoc}/campeonatos`, { nome });
      const id = dados(await chamar(request, token, 'GET', `/api/associacoes/${assoc}`)).campeonatos.find((c: any) => c.nome === nome).id;
      await chamar(request, token, 'POST', `/api/campeonatos/${id}/temporadas`, { ano, dataInicioInscricoes: inicioIns.toISOString(), dataFimInscricoes: fimIns.toISOString() });
      const t = dados(await chamar(request, token, 'GET', `/api/campeonatos/${id}`)).temporadas[0].id;
      await chamar(request, token, 'POST', `/api/temporadas/${t}/categorias`, { categoriaId: cat });
      if (nome === nomeOculto) ocultoId = id;
    }
  });

  await test.step('lista de campeonatos: grupos, cartão com ação e histórico por ano', async () => {
    await page.goto('/campeonatos');
    await expect(page.getByRole('heading', { level: 1, name: 'Campeonatos' })).toBeVisible();
    const abertos = page.locator('h2.grp', { hasText: 'Inscrições abertas' });
    await expect(abertos).toBeVisible();
    const cartao = page.locator('.camp', { hasText: nomeAberto });
    await expect(cartao.getByRole('link', { name: 'Quero me inscrever' })).toBeVisible();
    await expect(cartao).toContainText('1 categoria');
    await expect(cartao).toContainText('inscrições até');
    await expect(page.locator('.camp', { hasText: nomeOculto })).toBeVisible();
  });

  await test.step('a gestão oculta o campeonato: some do site, segue na gestão, e dá para mostrar de novo', async () => {
    await chamar(request, token, 'PATCH', `/api/campeonatos/${ocultoId}/ativo`, { ativo: false });
    await page.goto('/campeonatos');
    await expect(page.locator('.camp', { hasText: nomeAberto })).toBeVisible();
    await expect(page.locator('.camp', { hasText: nomeOculto })).toHaveCount(0);
    const gestao = dados(await chamar(request, token, 'GET', `/api/campeonatos/${ocultoId}`));
    expect(gestao.ativo).toBe(false);
    expect(gestao.temporadas).toHaveLength(1);
    await chamar(request, token, 'PATCH', `/api/campeonatos/${ocultoId}/ativo`, { ativo: true });
    await page.goto('/campeonatos');
    await expect(page.locator('.camp', { hasText: nomeOculto })).toBeVisible();
  });

  const sessao = await contaConfirmada(request, `ux.${sufixo}@exemplo.com`, 'José Santana');

  await test.step('sem login: só o botão Entrar; o atalho "Pular para o conteúdo" leva ao conteúdo pelo teclado', async () => {
    await page.goto('/');
    await expect(page.getByRole('banner').getByRole('link', { name: 'Entrar' })).toBeVisible();
    await expect(page.getByRole('button', { name: /Olá,/ })).toHaveCount(0);
    await page.keyboard.press('Tab');
    const pular = page.getByRole('link', { name: 'Pular para o conteúdo' });
    await expect(pular).toBeFocused();
    await pular.press('Enter');
    await expect(page.locator('main')).toBeFocused();
  });

  await test.step('computador: "Olá, José" abre o menu com as quatro opções; Esc fecha; página atual marcada', async () => {
    await conectar(page, sessao);
    await page.goto('/campeonatos');
    await expect(page.locator('nav[aria-label="Principal"] a[aria-current="page"]')).toHaveText('Campeonatos');
    const botao = page.getByRole('button', { name: /Olá, José/ });
    await expect(botao).toHaveAttribute('aria-expanded', 'false');
    await botao.click();
    const menu = page.locator('#menu-da-pessoa');
    await expect(menu.getByRole('link', { name: 'Minhas inscrições' })).toBeVisible();
    await expect(menu.getByRole('link', { name: 'Parcelas e pagamentos' })).toBeVisible();
    await expect(menu.getByRole('link', { name: 'Minha conta' })).toBeVisible();
    await expect(menu.getByRole('button', { name: 'Sair da conta' })).toBeVisible();
    await expect(page.getByRole('link', { name: 'Minhas inscrições' })).toHaveCount(1);   // só dentro do menu, não solto no cabeçalho
    await page.keyboard.press('Escape');
    await expect(menu).toHaveCount(0);
    await irPeloMenu(page, 'José', 'Parcelas e pagamentos');
    await expect(page).toHaveURL(/\/minha-conta#parcelas$/);
    await expect(page.getByRole('tab', { name: /Parcelas/ })).toHaveAttribute('aria-selected', 'true');
    // já na página: os itens do menu trocam a aba (com e sem "#") e fecham o menu
    await expect(page.locator('#menu-da-pessoa')).toHaveCount(0);
    await irPeloMenu(page, 'José', 'Minha conta');
    await expect(page.getByRole('tab', { name: 'Dados pessoais' })).toHaveAttribute('aria-selected', 'true');
    await expect(page.locator('#menu-da-pessoa')).toHaveCount(0);
    await irPeloMenu(page, 'José', 'Parcelas e pagamentos');
    await expect(page.getByRole('tab', { name: /Parcelas/ })).toHaveAttribute('aria-selected', 'true');
  });

  await test.step('celular: um botão "Menu" reúne a área da pessoa e o site, com alvos de toque de 44px ou mais', async () => {
    await page.setViewportSize({ width: 393, height: 851 });
    await page.goto('/');
    await expect(page.locator('nav[aria-label="Principal"]')).toBeHidden();
    await page.getByRole('button', { name: /Menu/ }).click();
    const painel = page.locator('#painel-menu');
    for (const nome of ['Minhas inscrições', 'Parcelas e pagamentos', 'Minha conta', 'Início', 'Campeonatos', 'Notícias', 'A associação', 'Contato']) {
      const link = painel.getByRole('link', { name: nome });
      await expect(link).toBeVisible();
      expect((await link.boundingBox())!.height).toBeGreaterThanOrEqual(44);
    }
    const w = await page.evaluate(() => ({ doc: document.documentElement.scrollWidth, janela: window.innerWidth }));
    expect(w.doc).toBeLessThanOrEqual(w.janela);
    await painel.getByRole('link', { name: 'Contato' }).click();
    await expect(page).toHaveURL(/\/contato$/);
    await expect(page.locator('#painel-menu')).toHaveCount(0);   // fecha ao navegar
    await sairPeloMenu(page, 'José');
    await page.setViewportSize({ width: 1280, height: 800 });
  });

  await test.step('sair da conta numa página da conta leva ao início, sem deixar os dados na tela', async () => {
    await conectar(page, sessao);
    await page.goto('/minhas-inscricoes');
    await expect(page.getByRole('heading', { name: 'Minhas inscrições', exact: true })).toBeVisible();
    await sairPeloMenu(page, 'José');
    await expect(page).toHaveURL(/\/$/);
    await expect(page.getByRole('heading', { name: 'Minhas inscrições', exact: true })).toHaveCount(0);
    // numa página pública, sair não tira a pessoa de onde está
    await conectar(page, sessao);
    await page.goto('/campeonatos');
    await sairPeloMenu(page, 'José');
    await expect(page).toHaveURL(/\/campeonatos$/);
  });
});
