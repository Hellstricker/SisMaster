import { test, expect, type APIRequestContext } from '@playwright/test';
import { responderDialogo } from './dialogo';
import { readFile } from 'node:fs/promises';

/**
 * Cobrança do sistema (só o Administrador): custos, valor base com margem, cobrança com valor ajustado, pagamento parcial e quitação,
 * tudo pela interface. Os dados de partida (associação, período, um associado) são montados pela API.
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

test('Cobrança do sistema: do custo ao pagamento pela interface', async ({ page, request }) => {
  const hoje = new Date();
  const ano = hoje.getFullYear();
  const semente = Date.now() % 1_000_000;
  const token = await tokenDoAdministrador(request);
  const nomeAssoc = `Associação Cobr ${sufixo}`;
  let periodoId = '';

  await test.step('monta um período com um associado (anuidade paga)', async () => {
    await chamar(request, token, 'POST', '/api/associacoes', { nome: nomeAssoc, sigla: 'CB', uf: 'BA' });
    const assoc = (dados(await chamar(request, token, 'GET', '/api/associacoes')) as any[]).find(a => a.nome === nomeAssoc).id;
    await chamar(request, token, 'POST', `/api/associacoes/${assoc}/categorias`, {
      nome: 'Master 40+', idadeMinima: 40, sexo: 'Masculino', aceitaAbaixoIdadeMinima: false, minimoPeriodosEmQuadra: 1, minimoPeriodosForaQuadra: 1,
    });
    const categoriaId = (dados(await chamar(request, token, 'GET', `/api/associacoes/${assoc}/categorias`)) as any[])[0].id;
    periodoId = dados(await chamar(request, token, 'POST', `/api/associacoes/${assoc}/periodos`, { nome: String(ano), inicio: `${ano}-01-01`, fim: `${ano}-12-31`, anuidade: 10 })).id;
    await chamar(request, token, 'POST', `/api/associacoes/${assoc}/campeonatos`, { nome: 'Campeonato Cobr' });
    const campeonato = dados(await chamar(request, token, 'GET', `/api/associacoes/${assoc}`)).campeonatos[0].id;
    await chamar(request, token, 'POST', `/api/campeonatos/${campeonato}/temporadas`, {
      ano, periodoId, dataInicioInscricoes: new Date(hoje.getTime() - 86_400_000).toISOString(), dataFimInscricoes: new Date(hoje.getTime() + 30 * 86_400_000).toISOString(),
    });
    const temporadaId = dados(await chamar(request, token, 'GET', `/api/campeonatos/${campeonato}`)).temporadas[0].id;
    await chamar(request, token, 'POST', `/api/temporadas/${temporadaId}/categorias`, { categoriaId });
    const tc = dados(await chamar(request, token, 'GET', `/api/temporadas/${temporadaId}`)).categorias[0].id;
    await chamar(request, token, 'POST', '/api/inscricoes', {
      temporadaId, nome: `Associado Cobr ${sufixo}`, cpf: cpfValido(semente), nascimento: '1975-05-10', sexo: 'Masculino', email: `cobr.${sufixo}@teste.com`, telefone: '71999990000',
      alturaCm: 178, pesoKg: 80, posicao: 'Ala', consentimentoLgpd: true, temporadaCategoriaIds: [tc],
    });
    const ficha = (dados(await chamar(request, token, 'GET', `/api/temporadas/${temporadaId}/inscricoes`)) as any[])[0];
    await chamar(request, token, 'PATCH', `/api/inscricoes-categorias/${ficha.categorias[0].id}/aprovar`, {});
    await chamar(request, token, 'POST', `/api/inscricoes/${ficha.id}/pagamentos/taxa`, { dataPagamento: `${ano}-06-15` });
  });

  await test.step('entra como Administrador e abre a cobrança pelo menu', async () => {
    await page.goto('/admin/entrar');
    await page.getByLabel('E-mail').fill(EMAIL);
    await page.getByLabel('Senha', { exact: true }).fill(SENHA_NOVA);
    await page.getByRole('button', { name: 'Entrar' }).click();
    await expect(page.getByRole('button', { name: '+ Nova associação' })).toBeVisible();
    await page.goto('/admin/cobranca-sistema');
    await expect(page.getByRole('heading', { name: 'Cobrança do sistema' })).toBeVisible();
  });

  await test.step('cadastra um custo mensal', async () => {
    await page.getByRole('button', { name: 'Custos do sistema' }).click();
    await page.getByRole('button', { name: '+ Novo custo' }).click();
    await page.getByLabel('Descrição').fill(`Hospedagem ${sufixo}`);
    await page.getByLabel('Valor (R$)').fill('100,00');
    await page.locator('#cu-pago').fill(`20/12/${ano - 1}`);   // pago no ano anterior, mas a competência é a do período
    await page.locator('#cu-ini').fill(`01/01/${ano}`);
    await page.getByRole('button', { name: 'Salvar custo' }).click();
    await expect(page.getByText('Custo cadastrado.')).toBeVisible();
    await expect(page.getByRole('row').filter({ hasText: `Hospedagem ${sufixo}` })).toContainText('Mensal');
  });

  await test.step('no período: define a margem, vê o valor base e gera a cobrança com valor ajustado', async () => {
    await page.goto(`/admin/cobranca-sistema/periodos/${periodoId}`);
    await expect(page.getByTestId('apurados')).toHaveText('1');
    await page.getByLabel(/Margem de lucro/).fill('20');
    await page.getByRole('button', { name: 'Salvar parâmetros' }).click();
    await expect(page.getByText('Parâmetros salvos.')).toBeVisible();
    await expect(page.getByTestId('valor-base')).not.toHaveText('—');
    await page.getByLabel(/Valor cobrado por associado/).fill('50,00');
    await page.getByRole('button', { name: 'Gerar cobrança do período' }).click();
    await responderDialogo(page, 'Gerar cobrança');
    await expect(page.getByText('Cobrança gerada.')).toBeVisible();
    await expect(page.getByTestId('cobrado')).toContainText('50,00');
    await expect(page.getByTestId('situacao')).toHaveText('Cobrada');
    await expect(page.getByTestId('a-cobrar')).toContainText('0');
  });

  await test.step('registra pagamento parcial, estorna e quita', async () => {
    await page.getByLabel('Valor (R$)', { exact: true }).fill('20,00');
    await page.getByRole('button', { name: 'Registrar pagamento' }).click();
    await expect(page.getByText('Pagamento registrado.')).toBeVisible();
    await expect(page.getByTestId('situacao')).toHaveText('Paga parcialmente');
    await page.getByRole('button', { name: 'Estornar' }).click();
    await responderDialogo(page, 'Estornar', 'lançado errado');
    await expect(page.getByText('Pagamento estornado.')).toBeVisible();
    await expect(page.getByTestId('situacao')).toHaveText('Cobrada');
    await page.getByLabel('Valor (R$)', { exact: true }).fill('50,00');
    await page.getByRole('button', { name: 'Registrar pagamento' }).click();
    await expect(page.getByTestId('situacao')).toHaveText('Paga');
    await expect(page.getByTestId('saldo')).toContainText('0,00');
  });

  await test.step('a visão geral mostra o período', async () => {
    await page.goto('/admin/cobranca-sistema');
    await expect(page.getByTestId(`linha-${periodoId}`)).toContainText('Paga');
  });
});
