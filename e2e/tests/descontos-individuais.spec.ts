import { test, expect, type APIRequestContext } from '@playwright/test';

/**
 * Apelido e descontos individuais (ABABAS CAMP) pela interface: o apelido aparece e entra na busca; a temporada ganha um tipo de
 * desconto (25%, teto R$ 200,00); a ficha recebe o desconto pelo menu Ações; ao gerar as cobranças o valor final já vem descontado.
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

function cpfValido(n: number): string {
  const base = String(100000000 + (n * 7919) % 800000000).slice(0, 9).split('').map(Number);
  const dv = (a: number[]) => { const s = a.reduce((t, x, i) => t + x * (a.length + 1 - i), 0); const r = (s * 10) % 11; return r === 10 ? 0 : r; };
  const d1 = dv(base);
  return [...base, d1, dv([...base, d1])].join('');
}

test('apelido e desconto ABABAS CAMP pela interface', async ({ page, request }) => {
  const hoje = new Date();
  const token = await tokenDoAdministrador(request);
  const nome = `Atleta Camp ${sufixo}`;
  let temporadaId = '', campeonatoId = '';

  await test.step('monta a temporada (categoria de R$ 1.000,00) e uma ficha com apelido', async () => {
    await chamar(request, token, 'POST', '/api/associacoes', { nome: `Associação Camp ${sufixo}`, sigla: 'CAMP', uf: 'BA' });
    const assoc = (dados(await chamar(request, token, 'GET', '/api/associacoes')) as any[]).find(a => a.nome === `Associação Camp ${sufixo}`).id;
    await chamar(request, token, 'POST', `/api/associacoes/${assoc}/categorias`, {
      nome: 'Master 40+', idadeMinima: 40, sexo: 'Masculino', aceitaAbaixoIdadeMinima: false, minimoPeriodosEmQuadra: 1, minimoPeriodosForaQuadra: 1,
    });
    const categoriaId = (dados(await chamar(request, token, 'GET', `/api/associacoes/${assoc}/categorias`)) as any[])[0].id;
    await chamar(request, token, 'POST', `/api/associacoes/${assoc}/campeonatos`, { nome: 'Campeonato Camp' });
    const campeonato = dados(await chamar(request, token, 'GET', `/api/associacoes/${assoc}`)).campeonatos[0].id;
    await chamar(request, token, 'POST', `/api/campeonatos/${campeonato}/temporadas`, {
      ano: hoje.getFullYear(), dataInicioInscricoes: new Date(hoje.getTime() - 86_400_000).toISOString(), dataFimInscricoes: new Date(hoje.getTime() + 30 * 86_400_000).toISOString(),
    });
    campeonatoId = campeonato;
    temporadaId = dados(await chamar(request, token, 'GET', `/api/campeonatos/${campeonato}`)).temporadas[0].id;
    await chamar(request, token, 'POST', `/api/temporadas/${temporadaId}/categorias`, { categoriaId });
    const tc = dados(await chamar(request, token, 'GET', `/api/temporadas/${temporadaId}`)).categorias[0].id;
    await chamar(request, token, 'PATCH', `/api/temporadas/${temporadaId}/taxa-inscricao`, { taxa: 100 });
    await chamar(request, token, 'PATCH', `/api/temporadas/${temporadaId}/categorias/${categoriaId}/valor`, { valor: 1000 });
    await chamar(request, token, 'POST', '/api/inscricoes', {
      temporadaId, nome, cpf: cpfValido(Date.now() % 1_000_000), nascimento: '1975-05-10', sexo: 'Masculino', email: `camp.${sufixo}@teste.com`,
      telefone: '71999990000', apelido: 'Dudu', consentimentoLgpd: true, temporadaCategoriaIds: [tc],
    });
    const ficha = (dados(await chamar(request, token, 'GET', `/api/temporadas/${temporadaId}/inscricoes`)) as any[]).find(f => f.pessoa.nome === nome);
    await chamar(request, token, 'PATCH', `/api/inscricoes-categorias/${ficha.categorias[0].id}/aprovar`, {});
  });

  const linha = page.getByRole('row').filter({ hasText: nome });

  await test.step('entra; o apelido aparece e a busca o encontra', async () => {
    await page.goto('/admin/entrar');
    await page.getByLabel('E-mail').fill(EMAIL);
    await page.getByLabel('Senha', { exact: true }).fill(SENHA_NOVA);
    await page.getByRole('button', { name: 'Entrar' }).click();
    await expect(page.getByRole('button', { name: '+ Nova associação' })).toBeVisible();
    await page.goto(`/admin/temporadas/${temporadaId}/inscricoes`);
    await expect(linha).toContainText('“Dudu”');
    await page.getByPlaceholder(/Buscar por nome, apelido ou CPF/).fill('dudu');
    await expect(linha).toBeVisible();
    await page.getByPlaceholder(/Buscar por nome, apelido ou CPF/).fill('');
  });

  await test.step('cadastra o tipo ABABAS CAMP (25%, teto R$ 200,00) em "Taxa e descontos"', async () => {
    await page.getByRole('button', { name: /Ações da temporada/ }).click();
    await page.getByRole('menuitem', { name: 'Taxa e descontos' }).click();
    await page.getByLabel('Nome', { exact: true }).fill('ABABAS CAMP');
    await page.getByLabel('Percentual', { exact: true }).fill('25');
    await page.getByLabel('Teto (R$)').fill('200');
    await page.getByRole('button', { name: 'Adicionar' }).click();
    await expect(page.getByText('25% (teto R$', { exact: false })).toBeVisible();
    await page.getByRole('button', { name: 'Concluir' }).click();
  });

  await test.step('aplica o desconto na ficha pelo menu Ações', async () => {
    await linha.getByRole('button', { name: /Ações/ }).click();
    await page.getByRole('menuitem', { name: /Descontos…/ }).click();
    await page.getByRole('button', { name: 'Aplicar desconto' }).click();
    await expect(page.getByText('Descontos da ficha')).toBeVisible();
    await expect(page.locator('li', { hasText: 'ABABAS CAMP' })).toBeVisible();
    await page.getByRole('button', { name: 'Concluir' }).click();
  });

  await test.step('ao gerar as cobranças, o valor final já vem com o teto de R$ 200,00', async () => {
    await chamar(request, token, 'PATCH', `/api/campeonatos/${campeonatoId}/temporadas/${temporadaId}/inscricoes-habilitadas`, { habilitadas: false });
    await chamar(request, token, 'POST', `/api/temporadas/${temporadaId}/gerar-cobrancas`);
    await page.reload();
    await expect(linha).toContainText(/Final R\$\s*800,00/);
    await expect(linha).toContainText('ABABAS CAMP');
  });

  await test.step('corrige o apelido pela ficha', async () => {
    await linha.getByRole('button', { name: /Ações/ }).click();
    await page.getByRole('menuitem', { name: /Corrigir dados da ficha/ }).click();
    await page.getByLabel('Apelido').fill('Carlão');
    await page.getByRole('button', { name: 'Salvar' }).click();
    await expect(linha).toContainText('“Carlão”');
  });
});
