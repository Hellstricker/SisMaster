import { test, expect, type APIRequestContext } from '@playwright/test';
import { responderDialogo } from './dialogo';

/**
 * Melhorias de usabilidade do admin: título da aba e trilha de navegação, atalho "Pular para o conteúdo", menu do usuário com teclado,
 * confirmação própria (Esc cancela) ao mudar a situação da temporada, Esc fechando janelas, e o estado dos campeonatos na associação.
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

test('ADMIN-UX: título, trilha, teclado, confirmação própria e estado dos campeonatos', async ({ page, request }) => {
  const hoje = new Date();
  const ano = hoje.getFullYear();
  const dia = 86_400_000;
  const token = await tokenDoAdministrador(request);
  const nomeAssoc = `Associação UX ${sufixo}`, nomeCamp = `Camp UX ${sufixo}`;
  let assocId = '', campId = '', temporadaId = '';

  await test.step('monta associação, campeonato e temporada pela API', async () => {
    await chamar(request, token, 'POST', '/api/associacoes', { nome: nomeAssoc, sigla: 'UX', uf: 'BA' });
    assocId = (dados(await chamar(request, token, 'GET', '/api/associacoes')) as any[]).find(a => a.nome === nomeAssoc).id;
    await chamar(request, token, 'POST', `/api/associacoes/${assocId}/categorias`, { nome: 'Cat UX', idadeMinima: 30, sexo: 'Masculino', aceitaAbaixoIdadeMinima: true, minimoPeriodosEmQuadra: 1, minimoPeriodosForaQuadra: 1 });
    const cat = (dados(await chamar(request, token, 'GET', `/api/associacoes/${assocId}/categorias`)) as any[])[0].id;
    await chamar(request, token, 'POST', `/api/associacoes/${assocId}/campeonatos`, { nome: nomeCamp });
    campId = dados(await chamar(request, token, 'GET', `/api/associacoes/${assocId}`)).campeonatos[0].id;
    await chamar(request, token, 'POST', `/api/campeonatos/${campId}/temporadas`, { ano, dataInicioInscricoes: new Date(hoje.getTime() - dia).toISOString(), dataFimInscricoes: new Date(hoje.getTime() + 30 * dia).toISOString() });
    temporadaId = dados(await chamar(request, token, 'GET', `/api/campeonatos/${campId}`)).temporadas[0].id;
    await chamar(request, token, 'POST', `/api/temporadas/${temporadaId}/categorias`, { categoriaId: cat });
  });

  await test.step('entra; o título da aba e o atalho de teclado funcionam', async () => {
    await page.goto('/admin/entrar');
    await page.getByLabel('E-mail').fill(EMAIL);
    await page.getByLabel('Senha', { exact: true }).fill(SENHA_NOVA);
    await page.getByRole('button', { name: 'Entrar' }).click();
    await expect(page.getByRole('button', { name: '+ Nova associação' })).toBeVisible();
    await expect(page).toHaveTitle(/Associações · SisMaster/);
    await page.keyboard.press('Tab');
    const pular = page.getByRole('link', { name: 'Pular para o conteúdo' });
    await expect(pular).toBeFocused();
    await pular.press('Enter');
    await expect(page.locator('#conteudo')).toBeFocused();
  });

  await test.step('menu do usuário: itens, setas e Esc', async () => {
    const botao = page.getByRole('button', { name: 'Menu do usuário' });
    await botao.click();
    await expect(page.getByRole('menuitem').first()).toBeFocused();
    await page.keyboard.press('ArrowDown');
    await expect(page.getByRole('menuitem').nth(1)).toBeFocused();
    await page.keyboard.press('Escape');
    await expect(page.getByRole('menu')).toHaveCount(0);
    await expect(botao).toBeFocused();
  });

  await test.step('associação: título da aba, estado do campeonato e janela que fecha com Esc', async () => {
    await page.goto(`/admin/associacoes/${assocId}`);
    await expect(page).toHaveTitle(new RegExp(`${nomeAssoc} · SisMaster`));
    const cartao = page.locator('div', { hasText: nomeCamp }).filter({ has: page.getByRole('button', { name: 'Detalhes' }) }).last();
    await expect(cartao).toContainText('Inscrições abertas');
    await page.getByRole('button', { name: '+ Novo campeonato' }).click();
    await expect(page.getByRole('dialog')).toBeVisible();
    await page.keyboard.press('Escape');
    await expect(page.getByRole('dialog')).toHaveCount(0);
  });

  await test.step('temporada: título da aba e trilha de navegação', async () => {
    await page.goto(`/admin/temporadas/${temporadaId}`);
    await expect(page).toHaveTitle(new RegExp(`${nomeCamp} · Temporada ${ano} · SisMaster`));
    const trilha = page.getByRole('navigation', { name: 'Você está em' });
    await expect(trilha.getByRole('link', { name: nomeCamp })).toBeVisible();
    await expect(trilha.locator('[aria-current="page"]')).toHaveText('Configuração');
    await page.goto(`/admin/temporadas/${temporadaId}/inscricoes`);
    await expect(page.getByRole('navigation', { name: 'Você está em' }).locator('[aria-current="page"]')).toHaveText('Inscrições');
    await expect(page).toHaveTitle(/Inscrições · /);
  });

  await test.step('campeonato: encerrar inscrições pede confirmação; Esc cancela e confirmar muda a situação', async () => {
    await page.goto(`/admin/campeonatos/${campId}`);
    await page.getByRole('button', { name: 'Encerrar inscrições' }).click();
    await expect(page.getByRole('dialog')).toContainText('Encerrar as inscrições');
    await page.keyboard.press('Escape');
    await expect(page.getByRole('dialog')).toHaveCount(0);
    await expect(page.getByText('Inscrições abertas').first()).toBeVisible();   // nada mudou
    await page.getByRole('button', { name: 'Encerrar inscrições' }).click();
    await responderDialogo(page, 'Encerrar inscrições');
    await expect(page.getByText('Inscrições encerradas').first()).toBeVisible();
  });

  await test.step('campeonato oculto aparece como oculto na associação', async () => {
    await page.getByRole('button', { name: 'Ocultar do site' }).click();
    await expect(page.getByTestId('oculto-no-site')).toBeVisible();
    await page.goto(`/admin/associacoes/${assocId}`);
    await expect(page.getByText('Oculto no site')).toBeVisible();
    await expect(page.getByText('Inscrições encerradas').first()).toBeVisible();
  });
});

function cpfValido(n: number): string {
  const base = String(100000000 + n).slice(0, 9).split('').map(Number);
  const dv = (a: number[]) => { const s = a.reduce((t, x, i) => t + x * (a.length + 1 - i), 0); const r = (s * 10) % 11; return r === 10 ? 0 : r; };
  const d1 = dv(base);
  return [...base, d1, dv([...base, d1])].join('');
}

test('ADMIN-UX: aprovação em lote só inclui pedidos sem alerta', async ({ page, request }) => {
  const hoje = new Date();
  const dia = 86_400_000;
  const token = await tokenDoAdministrador(request);
  const nomeAssoc = `Associação Lote ${sufixo}`;
  let temporadaId = '';

  await test.step('monta temporada com 3 pedidos: dois normais e um fora da idade esperada', async () => {
    await chamar(request, token, 'POST', '/api/associacoes', { nome: nomeAssoc, sigla: 'LT', uf: 'BA' });
    const assoc = (dados(await chamar(request, token, 'GET', '/api/associacoes')) as any[]).find(a => a.nome === nomeAssoc).id;
    await chamar(request, token, 'POST', `/api/associacoes/${assoc}/categorias`, { nome: 'Master 55+', idadeMinima: 55, sexo: 'Masculino', aceitaAbaixoIdadeMinima: false, minimoPeriodosEmQuadra: 1, minimoPeriodosForaQuadra: 1 });
    const cat = (dados(await chamar(request, token, 'GET', `/api/associacoes/${assoc}/categorias`)) as any[])[0].id;
    await chamar(request, token, 'POST', `/api/associacoes/${assoc}/campeonatos`, { nome: 'Camp Lote' });
    const campId = dados(await chamar(request, token, 'GET', `/api/associacoes/${assoc}`)).campeonatos[0].id;
    await chamar(request, token, 'POST', `/api/campeonatos/${campId}/temporadas`, { ano: hoje.getFullYear(), dataInicioInscricoes: new Date(hoje.getTime() - dia).toISOString(), dataFimInscricoes: new Date(hoje.getTime() + 30 * dia).toISOString() });
    temporadaId = dados(await chamar(request, token, 'GET', `/api/campeonatos/${campId}`)).temporadas[0].id;
    await chamar(request, token, 'POST', `/api/temporadas/${temporadaId}/categorias`, { categoriaId: cat });
    const tc = dados(await chamar(request, token, 'GET', `/api/temporadas/${temporadaId}`)).categorias[0].id;
    const base = Date.now() % 80_000_000;
    for (const [i, [nome, nasc]] of ([['Ana Lote', '1965-03-10'], ['Bia Lote', '1966-04-11'], ['Caio Lote', '1990-05-12']] as const).entries()) {
      await chamar(request, token, 'POST', '/api/inscricoes', {
        temporadaId, nome: `${nome} ${sufixo}`, cpf: cpfValido(base + i * 7), nascimento: nasc, sexo: 'Masculino',
        email: `lote${i}.${sufixo}@teste.com`, telefone: '71999990000', consentimentoLgpd: true, temporadaCategoriaIds: [tc],
      });
    }
  });

  await test.step('na lista: só os dois sem alerta podem ser escolhidos', async () => {
    await page.goto('/admin/entrar');
    await page.getByLabel('E-mail').fill(EMAIL);
    await page.getByLabel('Senha', { exact: true }).fill(SENHA_NOVA);
    await page.getByRole('button', { name: 'Entrar' }).click();
    await expect(page.getByRole('button', { name: '+ Nova associação' })).toBeVisible();
    await page.goto(`/admin/temporadas/${temporadaId}/inscricoes`);
    const barra = page.getByRole('region', { name: 'Aprovação em lote' });
    await expect(barra).toBeVisible();
    await expect(page.getByRole('checkbox', { name: /na aprovação em lote/ })).toHaveCount(2);
    await expect(page.getByRole('checkbox', { name: /Caio Lote/ })).toHaveCount(0);   // o do alerta (fora da idade) fica de fora
    await expect(barra).not.toContainText('selecionado');   // sem seleção, a barra fica discreta
    await barra.getByRole('button', { name: /Selecionar todos sem alerta \(2\)/ }).click();
    await expect(barra).toContainText('2 selecionados');
  });

  await test.step('aprova os escolhidos com confirmação; o do alerta continua pendente', async () => {
    await page.getByRole('region', { name: 'Aprovação em lote' }).getByRole('button', { name: 'Aprovar 2 selecionados' }).click();
    await expect(page.getByRole('alertdialog').or(page.getByRole('dialog'))).toContainText('Aprovar 2 pedidos?');
    await responderDialogo(page, 'Aprovar 2 pedidos');
    await expect(page.getByText('2 pedidos aprovados.')).toBeVisible();
    await expect(page.locator('[role=row]', { hasText: `Ana Lote ${sufixo}` })).toContainText('Aguardando pagamento');
    await expect(page.locator('[role=row]', { hasText: `Caio Lote ${sufixo}` })).toContainText('Pendente');
    await expect(page.getByRole('checkbox', { name: /na aprovação em lote/ })).toHaveCount(0);
  });
});

test('ADMIN-UX: usuário criado pela gestão define a própria senha por link (a senha nunca vai no e-mail)', async ({ page, request }) => {
  const token = await tokenDoAdministrador(request);
  const email = `operador.${sufixo}@teste.local`;
  const senha = 'MinhaSenha#2026';

  await test.step('a gestão cria o usuário e o e-mail traz só o link', async () => {
    await chamar(request, token, 'POST', '/api/identidade/usuarios', {
      nome: 'Operador Teste', email, perfil: 'Arbitro', associacoes: [crypto.randomUUID()],
    });
  });

  let link = '';
  await test.step('lê o e-mail: link de primeiro acesso, sem senha e sem o e-mail na URL', async () => {
    const lista = (await (await request.get(`/api/identidade/teste/emails?para=${encodeURIComponent(email)}`)).json()) as { assunto: string; corpo: string }[];
    const corpo = lista.at(-1)!.corpo;
    expect(corpo.toLowerCase()).not.toContain('senha temporária');
    link = corpo.split('\n').map(l => l.trim()).find(l => l.includes('/admin/redefinir-senha?'))!.replace(/^https?:\/\/[^/]+/, '');
    expect(link).toContain('primeiro=1');
    expect(link).not.toContain('email=');
  });

  await test.step('abre o link, define a senha e entra', async () => {
    await page.goto(link);
    await expect(page.getByRole('heading', { name: 'Defina a sua senha' })).toBeVisible();
    await page.getByLabel('Nova senha', { exact: true }).fill(senha);
    await page.getByLabel('Repita a nova senha').fill(senha);
    await page.getByRole('button', { name: 'Salvar nova senha' }).click();
    await expect(page.getByText('Senha definida. Entre com o seu e-mail e a nova senha.')).toBeVisible();

    const login = await request.post('/api/identidade/autenticar', { data: { email, password: senha } });
    expect(login.ok()).toBe(true);
    expect((await login.json()).userToken.trocarSenha).toBe(false);
  });
});
