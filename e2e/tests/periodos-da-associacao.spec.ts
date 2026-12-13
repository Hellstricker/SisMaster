import { test, expect, type APIRequestContext } from '@playwright/test';
import { responderDialogo } from './dialogo';

/**
 * Períodos da associação pela interface da diretoria: cria e edita o período (anuidade), vê o quadro de associados depois de um pagamento,
 * monta a diretoria do mandato e fecha o balanço com uma despesa.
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

test('períodos: anuidade, quadro de associados, mandato e diretoria e balanço', async ({ page, request }) => {
  const hoje = new Date();
  const ano = hoje.getFullYear();
  const token = await tokenDoAdministrador(request);
  const nome = `Associada Periodo ${sufixo}`;
  let assoc = '';

  await test.step('monta a associação com um campeonato (a temporada cria o período do ano)', async () => {
    await chamar(request, token, 'POST', '/api/associacoes', { nome: `Associação Periodo ${sufixo}`, sigla: 'PERI', uf: 'BA' });
    assoc = (dados(await chamar(request, token, 'GET', '/api/associacoes')) as any[]).find(a => a.nome === `Associação Periodo ${sufixo}`).id;
    await chamar(request, token, 'POST', `/api/associacoes/${assoc}/categorias`, {
      nome: 'Master 40+', idadeMinima: 40, sexo: 'Masculino', aceitaAbaixoIdadeMinima: true, minimoPeriodosEmQuadra: 1, minimoPeriodosForaQuadra: 1,
    });
    await chamar(request, token, 'POST', `/api/associacoes/${assoc}/campeonatos`, { nome: 'Campeonato Periodo' });
    const campeonato = dados(await chamar(request, token, 'GET', `/api/associacoes/${assoc}`)).campeonatos[0].id;
    await chamar(request, token, 'POST', `/api/campeonatos/${campeonato}/temporadas`, {
      ano, dataInicioInscricoes: new Date(hoje.getTime() - 86_400_000).toISOString(), dataFimInscricoes: new Date(hoje.getTime() + 30 * 86_400_000).toISOString(),
    });
  });

  await test.step('entra e define a anuidade do período do ano', async () => {
    await page.goto('/admin/entrar');
    await page.getByLabel('E-mail').fill(EMAIL);
    await page.getByLabel('Senha', { exact: true }).fill(SENHA_NOVA);
    await page.getByRole('button', { name: 'Entrar' }).click();
    await expect(page.getByRole('button', { name: '+ Nova associação' })).toBeVisible();
    await page.goto(`/admin/associacoes/${assoc}/periodos`);
    const cartao = page.locator(`[data-periodo="${ano}"]`);
    await expect(cartao).toContainText('1 temporada');
    await expect(cartao).toContainText('não definida');
    await cartao.getByRole('button', { name: 'Editar' }).click();
    await page.locator('#per-anuidade').fill('300,00');
    await page.getByRole('button', { name: 'Salvar', exact: true }).click();
    await expect(page.getByRole('status')).toContainText('Período salvo');
    await expect(cartao).toContainText(/R\$\s*300,00/);
  });

  await test.step('um novo período já vem com o ano seguinte e a mesma anuidade', async () => {
    await page.getByRole('button', { name: '+ Novo período' }).click();
    await expect(page.locator('#per-nome')).toHaveValue(String(ano + 1));
    await expect(page.locator('#per-inicio')).toHaveValue(`01/01/${ano + 1}`);
    await expect(page.locator('#per-fim')).toHaveValue(`31/12/${ano + 1}`);
    await expect(page.locator('#per-anuidade')).toHaveValue('300');
    await page.getByRole('button', { name: 'Salvar', exact: true }).click();
    await expect(page.locator(`[data-periodo="${ano + 1}"]`)).toBeVisible();
  });

  await test.step('quem paga a anuidade entra no quadro de associados do período', async () => {
    const temporadaId = dados(await chamar(request, token, 'GET', `/api/campeonatos/${dados(await chamar(request, token, 'GET', `/api/associacoes/${assoc}`)).campeonatos[0].id}`)).temporadas[0].id;
    await chamar(request, token, 'POST', `/api/temporadas/${temporadaId}/categorias`, {
      categoriaId: (dados(await chamar(request, token, 'GET', `/api/associacoes/${assoc}/categorias`)) as any[])[0].id,
    });
    const tcId = dados(await chamar(request, token, 'GET', `/api/temporadas/${temporadaId}`)).categorias[0].id;
    await chamar(request, token, 'POST', '/api/inscricoes', {
      temporadaId, nome, cpf: cpfValido(Date.now() % 1_000_000 + 21), nascimento: '1975-05-10', sexo: 'Masculino', email: `periodo.${sufixo}@teste.com`,
      telefone: '(71) 99999-0000', consentimentoLgpd: true, temporadaCategoriaIds: [tcId], soAssociacao: false,
    });
    const ficha = (dados(await chamar(request, token, 'GET', `/api/temporadas/${temporadaId}/inscricoes`)) as any[]).find(f => f.pessoa.nome === nome);
    await chamar(request, token, 'PATCH', `/api/inscricoes-categorias/${ficha.categorias[0].id}/aprovar`, {});
    await chamar(request, token, 'POST', `/api/inscricoes/${ficha.id}/pagamentos/taxa`, { dataPagamento: `${ano}-06-15` });

    await page.goto(`/admin/associacoes/${assoc}/periodos`);
    await page.locator(`[data-periodo="${ano}"]`).getByRole('button', { name: 'Associados (1)' }).click();
    const linha = page.getByRole('row').filter({ hasText: nome });
    await expect(linha).toContainText('Campeonato Periodo');
    await expect(linha).toContainText(/R\$\s*300,00/);
  });

  await test.step('cria o mandato, liga o período a ele e monta a diretoria do mandato', async () => {
    await page.goto(`/admin/associacoes/${assoc}/periodos`);
    await page.getByRole('button', { name: '+ Novo mandato' }).click();
    await page.getByLabel('Nome', { exact: true }).fill('Gestão E2E');
    await page.getByLabel('Início', { exact: true }).fill(`01/01/${ano}`);
    await page.getByLabel('Fim', { exact: true }).fill(`31/12/${ano + 1}`);
    await page.getByRole('button', { name: 'Salvar', exact: true }).click();
    await expect(page.getByRole('status')).toContainText('Mandato criado');

    // o período ainda está com a gestão não definida; ao editar, escolhe o mandato
    await expect(page.locator(`[data-periodo="${ano}"]`)).toContainText('Gestão não definida');
    await page.locator(`[data-periodo="${ano}"]`).getByRole('button', { name: 'Editar' }).click();
    await page.getByLabel(/^Mandato/).selectOption({ label: `Gestão E2E (01/01/${ano} a 31/12/${ano + 1})` });
    await page.getByRole('button', { name: 'Salvar', exact: true }).click();
    await expect(page.getByRole('status')).toContainText('Período salvo');
    await expect(page.locator(`[data-periodo="${ano}"]`)).toContainText('Gestão E2E');

    await page.locator('[data-mandato="Gestão E2E"]').getByRole('button', { name: /^Diretoria/ }).click();
    await page.getByRole('button', { name: '+ Novo cargo' }).click();
    await page.getByLabel('Cargo', { exact: true }).fill('Presidente');
    await page.getByLabel(/^Nome de/).fill('Maria Silva');
    await page.getByRole('button', { name: 'Salvar diretoria' }).click();
    await expect(page.getByRole('status')).toContainText('Diretoria salva');
    await page.reload();
    await expect(page.getByLabel('Cargo', { exact: true })).toHaveValue('Presidente');
    await expect(page.getByLabel(/^Nome de/)).toHaveValue('Maria Silva');
  });

  await test.step('o balanço soma a receita e a despesa lançada', async () => {
    await page.goto(`/admin/associacoes/${assoc}/periodos`);
    await page.locator(`[data-periodo="${ano}"]`).getByRole('button', { name: 'Balanço' }).click();
    await expect(page.getByText(/Receitas\s*R\$\s*300,00/)).toBeVisible();
    await page.getByRole('button', { name: '+ Lançar despesa' }).click();
    await page.locator('#dp-data').fill(`15/06/${ano}`);
    await page.locator('#dp-desc').fill('Aluguel da quadra');
    await page.locator('#dp-valor').fill('100,00');
    const png = Buffer.from([0x89, 0x50, 0x4e, 0x47, 0x0d, 0x0a, 0x1a, 0x0a, 1, 2, 3, 4]);
    await page.locator('#dp-arq').setInputFiles({ name: 'nota.png', mimeType: 'image/png', buffer: png });
    await page.getByRole('button', { name: 'Salvar', exact: true }).click();
    await expect(page.getByRole('status')).toContainText('Despesa lançada');
    await expect(page.getByText(/Despesas\s*R\$\s*100,00/)).toBeVisible();
    await expect(page.getByText(/Resultado\s*R\$\s*200,00/)).toBeVisible();
    await expect(page.getByRole('row').filter({ hasText: 'Aluguel da quadra' })).toContainText('Quadra / ginásio');
    const linha = page.getByRole('row').filter({ hasText: 'Aluguel da quadra' });
    await expect(linha).toContainText('nota.png');
    await linha.getByRole('button', { name: 'Remover comprovante nota.png' }).click();
    await responderDialogo(page, 'Remover');
    await expect(linha).not.toContainText('nota.png');
  });

  await test.step('fecha as contas: nada de despesa nova; reabrir pede o motivo', async () => {
    await page.getByRole('button', { name: 'Fechar contas' }).click();
    await responderDialogo(page, 'Fechar as contas');
    await expect(page.getByTestId('contas-fechadas')).toContainText('Contas fechadas');
    await expect(page.getByRole('button', { name: '+ Lançar despesa' })).toHaveCount(0);
    await expect(page.getByRole('button', { name: 'Editar' })).toHaveCount(0);
    await page.goto(`/admin/associacoes/${assoc}/periodos`);
    const cartao = page.locator(`[data-periodo="${ano}"]`);
    await expect(cartao).toContainText('Contas fechadas');
    await expect(cartao.getByRole('button', { name: 'Editar' })).toBeDisabled();
    await cartao.getByRole('button', { name: 'Balanço' }).click();
    await page.getByRole('button', { name: 'Reabrir contas' }).click();
    await responderDialogo(page, 'Reabrir', 'conferência da nota fiscal');
    await expect(page.getByRole('button', { name: '+ Lançar despesa' })).toBeVisible();
    await expect(page.getByTestId('contas-fechadas')).toHaveCount(0);
  });
});
