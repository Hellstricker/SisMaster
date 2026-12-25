import { test, expect, type APIRequestContext } from '@playwright/test';

/**
 * Financeiro da temporada: resumo (recebido, a receber, previsto), fichas com devido/pago/saldo, filtros, extrato de
 * lançamentos e estorno pela interface. Os dados são montados pela API; a tela é conferida no navegador.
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

test('Financeiro da temporada: resumo, fichas, extrato e estorno', async ({ page, request }) => {
  const hoje = new Date();
  const token = await tokenDoAdministrador(request);
  const nomePago = `Atleta Pago ${sufixo}`;
  const nomeAberto = `Atleta Aberto ${sufixo}`;
  let temporadaId = '', campeonatoId = '';
  const hojeIso = hoje.toISOString().slice(0, 10);

  await test.step('monta a temporada (taxa R$ 100, categoria R$ 1.000) e duas fichas', async () => {
    await chamar(request, token, 'POST', '/api/associacoes', { nome: `Associação Fin ${sufixo}`, sigla: 'FIN', uf: 'BA' });
    const assoc = (dados(await chamar(request, token, 'GET', '/api/associacoes')) as any[]).find(a => a.nome === `Associação Fin ${sufixo}`).id;
    await chamar(request, token, 'POST', `/api/associacoes/${assoc}/categorias`, {
      nome: 'Master 40+', idadeMinima: 40, sexo: 'Masculino', aceitaAbaixoIdadeMinima: false, minimoPeriodosEmQuadra: 1, minimoPeriodosForaQuadra: 1,
    });
    const categoriaId = (dados(await chamar(request, token, 'GET', `/api/associacoes/${assoc}/categorias`)) as any[])[0].id;
    await chamar(request, token, 'POST', `/api/associacoes/${assoc}/campeonatos`, { nome: 'Campeonato Fin' });
    campeonatoId = dados(await chamar(request, token, 'GET', `/api/associacoes/${assoc}`)).campeonatos[0].id;
    await chamar(request, token, 'POST', `/api/campeonatos/${campeonatoId}/temporadas`, {
      ano: hoje.getFullYear(), dataInicioInscricoes: new Date(hoje.getTime() - 86_400_000).toISOString(), dataFimInscricoes: new Date(hoje.getTime() + 30 * 86_400_000).toISOString(),
    });
    temporadaId = dados(await chamar(request, token, 'GET', `/api/campeonatos/${campeonatoId}`)).temporadas[0].id;
    await chamar(request, token, 'POST', `/api/temporadas/${temporadaId}/categorias`, { categoriaId });
    const tc = dados(await chamar(request, token, 'GET', `/api/temporadas/${temporadaId}`)).categorias[0].id;
    await chamar(request, token, 'PATCH', `/api/temporadas/${temporadaId}/taxa-inscricao`, { taxa: 100 });
    await chamar(request, token, 'PATCH', `/api/temporadas/${temporadaId}/categorias/${categoriaId}/valor`, { valor: 1000 });
    for (const [i, nome] of [nomePago, nomeAberto].entries()) {
      await chamar(request, token, 'POST', '/api/inscricoes', {
        temporadaId, nome, cpf: cpfValido(Date.now() % 1_000_000 + i * 13), nascimento: '1975-05-10', sexo: 'Masculino',
        email: `fin${i}.${sufixo}@teste.com`, telefone: '71999990000', consentimentoLgpd: true, temporadaCategoriaIds: [tc],
      });
    }
    const fichas = dados(await chamar(request, token, 'GET', `/api/temporadas/${temporadaId}/inscricoes`)) as any[];
    for (const f of fichas) await chamar(request, token, 'PATCH', `/api/inscricoes-categorias/${f.categorias[0].id}/aprovar`, {});
    await chamar(request, token, 'PATCH', `/api/campeonatos/${campeonatoId}/temporadas/${temporadaId}/inscricoes-habilitadas`, { habilitadas: false });
    await chamar(request, token, 'POST', `/api/temporadas/${temporadaId}/gerar-cobrancas`);
    const pago = fichas.find(f => f.pessoa.nome === nomePago);
    await chamar(request, token, 'POST', `/api/inscricoes/${pago.id}/pagamentos/taxa`, { dataPagamento: hojeIso, avisarPorEmail: false });
    await chamar(request, token, 'POST', `/api/inscricoes/${pago.id}/pagamentos/saldo`, { valor: 300, dataPagamento: hojeIso });
  });

  const linha = (nome: string) => page.getByRole('row').filter({ hasText: nome });

  // Parcelas/Pagamentos ficam no menu "Mais" da ficha (a ação à mostra é só Registrar pagamento).

  const abrirMais = async (nome: string) => { await linha(nome).getByRole('button', { name: /Mais/ }).click(); };

  const itemParcelas = (nome: string) => linha(nome).getByRole('menuitem', { name: /^Parcelas/ });

  await test.step('entra e abre o Financeiro pelo detalhe da temporada', async () => {
    await page.goto('/admin/entrar');
    await page.getByLabel('E-mail').fill(EMAIL);
    await page.getByLabel('Senha', { exact: true }).fill(SENHA_NOVA);
    await page.getByRole('button', { name: 'Entrar' }).click();
    await expect(page.getByRole('button', { name: '+ Nova associação' })).toBeVisible();
    await page.goto(`/admin/temporadas/${temporadaId}`);
    await page.getByRole('button', { name: /Financeiro/ }).first().click();
    await expect(page.getByRole('heading', { name: `Financeiro — Temporada ${hoje.getFullYear()}` })).toBeVisible();
  });

  await test.step('o resumo mostra o recebido (taxa + pagamento) e a cobrança final prevista', async () => {
    await expect(page.locator('div').filter({ hasText: /R\$\s*400,00\s*Recebido/ }).last()).toBeVisible();
    await expect(page.locator('div').filter({ hasText: /R\$\s*1\.600,00\s*A receber/ }).last()).toBeVisible();
    await expect(page.locator('div').filter({ hasText: /R\$\s*2\.000,00\s*Cobrança final prevista/ }).last()).toBeVisible();
  });

  await test.step('as fichas mostram o pago; filtros e busca funcionam', async () => {
    await expect(linha(nomePago)).toContainText(/R\$\s*400,00/);
    await expect(linha(nomeAberto)).toBeVisible();
    await page.getByRole('button', { name: 'Quitadas' }).click();
    await expect(linha(nomePago)).toHaveCount(0);
    await page.getByRole('button', { name: 'Em aberto' }).click();
    await expect(linha(nomePago)).toBeVisible();
    await page.getByRole('button', { name: 'Todas' }).click();
    await page.getByPlaceholder(/Buscar por nome, apelido ou CPF/).fill('Aberto');
    await expect(linha(nomeAberto)).toBeVisible();
    await expect(linha(nomePago)).toHaveCount(0);
    await page.getByPlaceholder(/Buscar por nome, apelido ou CPF/).fill('');
  });

  await test.step('recalcular a cobrança de uma ficha só: mostra a conta de hoje e não deixa gravar quando nada mudou', async () => {
    await linha(nomePago).getByRole('button', { name: /Mais/ }).click();
    // O menu usa posição fixa: precisa caber inteiro na janela, sem ser cortado pela tabela.
    const caixa = await page.getByRole('menu').boundingBox();
    const janela = page.viewportSize()!;
    expect(caixa).not.toBeNull();
    expect(caixa!.x).toBeGreaterThanOrEqual(0);
    expect(caixa!.y).toBeGreaterThanOrEqual(0);
    expect(caixa!.x + caixa!.width).toBeLessThanOrEqual(janela.width);
    expect(caixa!.y + caixa!.height).toBeLessThanOrEqual(janela.height);
    await page.getByRole('menuitem', { name: 'Recalcular cobrança…' }).click();
    const dialogo = page.getByRole('dialog', { name: 'Recalcular a cobrança da ficha' });
    await expect(dialogo.getByText('Recalculada hoje')).toBeVisible();
    await expect(dialogo.getByText(/mesmo valor/)).toBeVisible();
    await expect(dialogo.getByRole('button', { name: 'Recalcular cobrança' })).toBeDisabled();
    await dialogo.getByRole('button', { name: 'Cancelar' }).click();
  });

  await test.step('com plano de 3 parcelas a partir de 2 meses atrás, a ficha mostra parcela paga e atrasada', async () => {
    const inicio = new Date(hoje.getFullYear(), hoje.getMonth() - 2, 1);
    const mes = `${inicio.getFullYear()}-${String(inicio.getMonth() + 1).padStart(2, '0')}`;
    await chamar(request, token, 'PATCH', `/api/temporadas/${temporadaId}/plano-de-pagamento`, { primeiraParcela: mes, numeroParcelas: 3, diaVencimento: 10 });
    await chamar(request, token, 'PATCH', `/api/temporadas/${temporadaId}/regras-de-atraso`, { avisoDeAtrasoNosJogos: true, avisoDeAtrasoDias: 30 });
    await page.reload();
    // R$ 1.000 − taxa R$ 100 = R$ 900 em 3 parcelas de R$ 300; o pagamento de R$ 300 quita a primeira.
    await abrirMais(nomePago);
    await expect(linha(nomePago).getByRole('menuitem', { name: 'Parcelas (1/3)' })).toBeVisible();
    await abrirMais(nomePago);
    await expect(linha(nomePago)).toContainText(/Atrasada \d+ d/);
    await abrirMais(nomePago);
    await itemParcelas(nomePago).click();
    await expect(page.getByRole('heading', { name: new RegExp(`Parcelas — ${nomePago}`) })).toBeVisible();
    await expect(page.getByRole('cell', { name: 'Paga', exact: true })).toHaveCount(1);
    await expect(page.getByRole('cell', { name: /Atrasada há \d+ d/ }).first()).toBeVisible();
    await expect(page.getByRole('cell', { name: /^R\$\s*\d+,\d{2}$/ }).last()).toBeVisible();
    await page.getByRole('button', { name: 'Fechar' }).click();
    await page.getByRole('button', { name: 'Com parcela atrasada' }).click();
    await expect(linha(nomePago)).toBeVisible();
    await page.getByRole('button', { name: 'Todas' }).click();
  });

  await test.step('plano individual: a ficha ganha 6 parcelas a partir do mês que vem, sem mexer no pagamento, e depois volta ao plano da temporada', async () => {
    const prox = new Date(hoje.getFullYear(), hoje.getMonth() + 1, 1);
    const mesProx = `${prox.getFullYear()}-${String(prox.getMonth() + 1).padStart(2, '0')}`;
    await abrirMais(nomePago);
    await itemParcelas(nomePago).click();
    await page.getByRole('button', { name: 'Definir plano individual…' }).click();
    await page.getByLabel('Mês da 1ª parcela').selectOption(mesProx);
    await page.getByLabel('Nº de parcelas').selectOption('6');
    await page.getByLabel('Dia do vencimento').selectOption('20');
    // sem motivo não salva
    await expect(page.getByRole('button', { name: 'Salvar plano individual' })).toBeDisabled();
    await page.getByLabel(/Motivo/).fill('Acordo com a diretoria');
    // R$ 900 em 6 parcelas de R$ 150; o pagamento de R$ 300 quita as duas primeiras
    await expect(page.getByRole('cell', { name: '1/6' })).toBeVisible();
    await page.getByRole('button', { name: 'Salvar plano individual' }).click();
    await expect(page.getByText('Plano individual salvo.')).toBeVisible();
    await expect(page.getByText('Acordo com a diretoria', { exact: false })).toBeVisible();
    await page.getByRole('button', { name: 'Fechar' }).click();
    await abrirMais(nomePago);
    await expect(linha(nomePago).getByRole('menuitem', { name: 'Parcelas (2/6)' })).toBeVisible();
    await abrirMais(nomePago);
    await expect(linha(nomePago)).toContainText('Individual');
    await expect(linha(nomePago)).not.toContainText(/Atrasada \d+ d/);
    await abrirMais(nomePago);
    await itemParcelas(nomePago).click();
    await page.getByRole('button', { name: 'Voltar ao plano da temporada…' }).click();
    await page.getByRole('button', { name: 'Voltar ao plano da temporada', exact: true }).click();
    await expect(page.getByText('A ficha voltou ao plano da temporada.')).toBeVisible();
    await abrirMais(nomePago);
    await expect(linha(nomePago).getByRole('menuitem', { name: 'Parcelas (1/3)' })).toBeVisible();
    await abrirMais(nomePago);
    await expect(linha(nomePago)).toContainText('Da temporada');
  });

  await test.step('o extrato lista a taxa e o pagamento; estornar pela ficha marca o lançamento', async () => {
    await page.getByRole('button', { name: /Extrato de lançamentos/ }).click();
    await expect(page.getByRole('row').filter({ hasText: nomePago })).toHaveCount(2);
    await page.getByRole('button', { name: 'Fichas', exact: true }).click();
    await abrirMais(nomePago);
    await linha(nomePago).getByRole('menuitem', { name: /^Pagamentos/ }).click();
    await page.getByLabel(/Motivo do estorno/).fill('Lançado por engano');
    await page.getByRole('button', { name: 'Estornar' }).last().click();
    await expect(page.getByText('Pagamento estornado e registrado no histórico.')).toBeVisible();
    await page.getByRole('button', { name: /Extrato de lançamentos/ }).click();
    await expect(page.getByText(/Estornado.*Lançado por engano/)).toBeVisible();
    await page.screenshot({ path: 'test-results/financeiro-temporada.png', fullPage: true });
  });
});
