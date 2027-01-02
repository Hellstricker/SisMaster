import { test, expect, type APIRequestContext } from '@playwright/test';
import { promises as fs } from 'node:fs';

/**
 * Quadro de associados com renovação: quem era associado no período anterior e ainda não está no período novo aparece em "A renovar"
 * (com contato para a diretoria cobrar) e sai da lista, passando a "Renovou", quando se associa de novo.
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

test('a renovar: aparece quem era associado no período anterior e some quando a pessoa se associa de novo', async ({ page, request }) => {
  const token = await tokenDoAdministrador(request);
  const ano = new Date().getFullYear();
  const semente = Date.now() % 1_000_000;
  const renova = { nome: `Renovadora ${sufixo}`, cpf: cpfValido(semente + 31), email: `renova.${sufixo}@teste.com` };
  const esquece = { nome: `Esquecida ${sufixo}`, cpf: cpfValido(semente + 32), email: `esquece.${sufixo}@teste.com` };
  let assoc = '';
  let periodoAnterior = '';
  let periodoNovo = '';
  let categoriaId = '';
  const temporadas: Record<string, { id: string; tc: string }> = {};

  async function novaTemporada(rotulo: string, periodoId: string) {
    await chamar(request, token, 'POST', `/api/associacoes/${assoc}/campeonatos`, { nome: `Campeonato ${rotulo} ${sufixo}` });
    const campeonato = (dados(await chamar(request, token, 'GET', `/api/associacoes/${assoc}`)).campeonatos as any[]).find(c => c.nome === `Campeonato ${rotulo} ${sufixo}`).id;
    const agora = Date.now();
    await chamar(request, token, 'POST', `/api/campeonatos/${campeonato}/temporadas`, {
      ano, periodoId, dataInicioInscricoes: new Date(agora - 86_400_000).toISOString(), dataFimInscricoes: new Date(agora + 30 * 86_400_000).toISOString(),
    });
    const id = dados(await chamar(request, token, 'GET', `/api/campeonatos/${campeonato}`)).temporadas[0].id as string;
    await chamar(request, token, 'POST', `/api/temporadas/${id}/categorias`, { categoriaId });
    const tc = dados(await chamar(request, token, 'GET', `/api/temporadas/${id}`)).categorias[0].id as string;
    temporadas[rotulo] = { id, tc };
  }

  async function associar(rotulo: string, p: { nome: string; cpf: string; email: string }) {
    const { id, tc } = temporadas[rotulo];
    await chamar(request, token, 'POST', '/api/inscricoes', {
      temporadaId: id, nome: p.nome, cpf: p.cpf, nascimento: '1975-05-10', sexo: 'Masculino', email: p.email,
      telefone: '(71) 99999-0000', consentimentoLgpd: true, temporadaCategoriaIds: [tc],
    });
    const ficha = (dados(await chamar(request, token, 'GET', `/api/temporadas/${id}/inscricoes`)) as any[]).find(f => f.pessoa.nome === p.nome);
    await chamar(request, token, 'PATCH', `/api/inscricoes-categorias/${ficha.categorias[0].id}/aprovar`, {});
    await chamar(request, token, 'POST', `/api/inscricoes/${ficha.id}/pagamentos/taxa`, { dataPagamento: `${ano}-06-15` });
  }

  await test.step('monta a associação com dois períodos seguidos, um campeonato em cada e duas pessoas associadas no primeiro', async () => {
    await chamar(request, token, 'POST', '/api/associacoes', { nome: `Associação Renovar ${sufixo}`, sigla: 'RENO', uf: 'BA' });
    assoc = (dados(await chamar(request, token, 'GET', '/api/associacoes')) as any[]).find(a => a.nome === `Associação Renovar ${sufixo}`).id;
    await chamar(request, token, 'POST', `/api/associacoes/${assoc}/categorias`, {
      nome: 'Master 40+', idadeMinima: 40, sexo: 'Masculino', aceitaAbaixoIdadeMinima: true, minimoPeriodosEmQuadra: 1, minimoPeriodosForaQuadra: 1,
    });
    categoriaId = (dados(await chamar(request, token, 'GET', `/api/associacoes/${assoc}/categorias`)) as any[])[0].id;
    periodoAnterior = dados(await chamar(request, token, 'POST', `/api/associacoes/${assoc}/periodos`, { nome: `Período ${ano}`, inicio: `${ano}-01-01`, fim: `${ano}-12-31`, anuidade: 300 })).id;
    periodoNovo = dados(await chamar(request, token, 'POST', `/api/associacoes/${assoc}/periodos`, { nome: `Período ${ano + 1}`, inicio: `${ano + 1}-01-01`, fim: `${ano + 1}-12-31`, anuidade: 300 })).id;
    await novaTemporada('Antigo', periodoAnterior);
    await novaTemporada('Novo', periodoNovo);
    await associar('Antigo', renova);
    await associar('Antigo', esquece);
  });

  await test.step('no período novo, as duas pessoas aparecem em "A renovar", com o contato, e ninguém é associado ainda', async () => {
    await page.goto('/admin/entrar');
    await page.getByLabel('E-mail').fill(EMAIL);
    await page.getByLabel('Senha', { exact: true }).fill(SENHA_NOVA);
    await page.getByRole('button', { name: 'Entrar' }).click();
    await expect(page.getByRole('button', { name: '+ Nova associação' })).toBeVisible();
    await page.goto(`/admin/associacoes/${assoc}/periodos/${periodoNovo}/associados`);

    await expect(page.getByText('Ninguém se associou neste período ainda.')).toBeVisible();
    const aRenovar = page.getByTestId('a-renovar');
    await expect(page.getByRole('heading', { name: 'A renovar' })).toBeVisible();
    await expect(page.getByText(`Eram associados em Período ${ano}`)).toBeVisible();
    await expect(aRenovar.getByRole('row').filter({ hasText: renova.nome })).toContainText(renova.email);
    await expect(aRenovar.getByRole('row').filter({ hasText: esquece.nome })).toContainText(esquece.email);
    await expect(aRenovar.getByRole('row')).toHaveCount(3);   // cabeçalho + as duas pessoas
  });

  await test.step('o primeiro período não tem de quem renovar: a lista não aparece', async () => {
    await page.goto(`/admin/associacoes/${assoc}/periodos/${periodoAnterior}/associados`);
    await expect(page.getByRole('row').filter({ hasText: renova.nome })).toContainText('Novo');
    await expect(page.getByTestId('a-renovar')).toHaveCount(0);
  });

  await test.step('exportar a lista: CSV só com o nome por padrão; CPF e contato só quando marcados', async () => {
    await page.goto(`/admin/associacoes/${assoc}/periodos/${periodoAnterior}/associados`);
    const baixar = async () => {
      const [download] = await Promise.all([page.waitForEvent('download'), page.getByRole('button', { name: /Exportar lista/ }).click()]);
      return (await fs.readFile((await download.path())!, 'utf8')).replace(/^\uFEFF/, '');
    };
    const simples = await baixar();
    expect(simples.split('\r\n')[0]).toBe('Nome;Situação;Associado desde;Primeiro período;Origem;Pago');
    expect(simples).toContain(renova.nome);
    expect(simples).not.toContain(renova.cpf);
    expect(simples).not.toContain(renova.email);

    await page.getByLabel('CPF', { exact: true }).check();
    await page.getByLabel('E-mail e telefone').check();
    const completo = await baixar();
    expect(completo.split('\r\n')[0]).toContain('CPF;E-mail;Telefone;Telefone é WhatsApp');
    expect(completo).toContain(renova.email);
    expect(completo.split('\r\n').filter(l => l.includes(renova.nome) || l.includes(esquece.nome))).toHaveLength(2);
  });

  await test.step('quando uma pessoa se associa de novo, sai de "A renovar" e entra no quadro como "Renovou"', async () => {
    await associar('Novo', renova);
    await page.goto(`/admin/associacoes/${assoc}/periodos/${periodoNovo}/associados`);

    const quadro = page.getByRole('row').filter({ hasText: renova.nome });
    await expect(quadro).toContainText('Renovou');
    await expect(quadro).toContainText(`Período ${ano}`);   // primeiro período dela
    const aRenovar = page.getByTestId('a-renovar');
    await expect(aRenovar.getByRole('row').filter({ hasText: renova.nome })).toHaveCount(0);
    await expect(aRenovar.getByRole('row').filter({ hasText: esquece.nome })).toHaveCount(1);
    await expect(aRenovar.getByRole('row')).toHaveCount(2);   // cabeçalho + quem ainda falta
  });
});
