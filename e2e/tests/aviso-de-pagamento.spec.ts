import { test, expect, type APIRequestContext } from '@playwright/test';

/**
 * Aviso de pagamento pela interface da diretoria: a associação cadastra a chave Pix; ao aprovar a inscrição a diretoria cola o link de
 * pagamento da ficha; "Avisar por WhatsApp" mostra a mensagem com Pix e link antes de abrir o wa.me.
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

test('aviso de pagamento: Pix da associação, link da ficha e mensagem do WhatsApp', async ({ page, request }) => {
  const hoje = new Date();
  const token = await tokenDoAdministrador(request);
  const nome = `Pagadora Aviso ${sufixo}`;
  const link = `https://pagamento.exemplo.com/${sufixo}`;
  let assoc = '';
  let temporadaId = '';

  await test.step('monta a temporada (taxa R$ 120,00) e um pedido pendente', async () => {
    await chamar(request, token, 'POST', '/api/associacoes', { nome: `Associação Aviso ${sufixo}`, sigla: 'AVIS', uf: 'BA' });
    assoc = (dados(await chamar(request, token, 'GET', '/api/associacoes')) as any[]).find(a => a.nome === `Associação Aviso ${sufixo}`).id;
    await chamar(request, token, 'POST', `/api/associacoes/${assoc}/categorias`, {
      nome: 'Master 40+', idadeMinima: 40, sexo: 'Masculino', aceitaAbaixoIdadeMinima: true, minimoPeriodosEmQuadra: 1, minimoPeriodosForaQuadra: 1,
    });
    const categoriaId = (dados(await chamar(request, token, 'GET', `/api/associacoes/${assoc}/categorias`)) as any[])[0].id;
    await chamar(request, token, 'POST', `/api/associacoes/${assoc}/campeonatos`, { nome: 'Campeonato Aviso' });
    const campeonato = dados(await chamar(request, token, 'GET', `/api/associacoes/${assoc}`)).campeonatos[0].id;
    await chamar(request, token, 'POST', `/api/campeonatos/${campeonato}/temporadas`, {
      ano: hoje.getFullYear(), dataInicioInscricoes: new Date(hoje.getTime() - 86_400_000).toISOString(), dataFimInscricoes: new Date(hoje.getTime() + 30 * 86_400_000).toISOString(),
    });
    temporadaId = dados(await chamar(request, token, 'GET', `/api/campeonatos/${campeonato}`)).temporadas[0].id;
    await chamar(request, token, 'POST', `/api/temporadas/${temporadaId}/categorias`, { categoriaId });
    await chamar(request, token, 'PATCH', `/api/temporadas/${temporadaId}/taxa-inscricao`, { taxa: 120 });
    const temporadaCategoriaId = dados(await chamar(request, token, 'GET', `/api/temporadas/${temporadaId}`)).categorias[0].id;
    await chamar(request, token, 'POST', '/api/inscricoes', {
      temporadaId, nome, cpf: cpfValido(Date.now() % 1_000_000 + 11), nascimento: '1975-05-10', sexo: 'Masculino', email: `aviso.${sufixo}@teste.com`,
      telefone: '(71) 99999-0000', telefoneWhatsapp: true, consentimentoLgpd: true, temporadaCategoriaIds: [temporadaCategoriaId], soAssociacao: false,
    });
  });

  await test.step('entra e cadastra a chave Pix da associação', async () => {
    await page.goto('/admin/entrar');
    await page.getByLabel('E-mail').fill(EMAIL);
    await page.getByLabel('Senha', { exact: true }).fill(SENHA_NOVA);
    await page.getByRole('button', { name: 'Entrar' }).click();
    await expect(page.getByRole('button', { name: '+ Nova associação' })).toBeVisible();
    await page.goto(`/admin/associacoes/${assoc}/pagamento`);
    await page.getByLabel('Tipo da chave').selectOption('Email');
    await page.getByLabel('Chave Pix').fill('diretoria@aviso.org');
    await page.getByLabel(/Favorecido/).fill('Associação Aviso');
    await page.getByLabel(/Banco/).fill('Banco Aviso');
    await page.getByRole('button', { name: 'Salvar', exact: true }).click();
    await expect(page.getByRole('status')).toContainText('Dados de pagamento salvos');
  });

  const linha = page.getByRole('row').filter({ hasText: nome });

  await test.step('aprova colando o link de pagamento da ficha', async () => {
    await page.goto(`/admin/temporadas/${temporadaId}/inscricoes`);
    // O ambiente de teste não tem provedor de pagamento: simula só a resposta "pagamento online disponível" para ver a janela como a associação a veria.
    // Com o pagamento online ligado o sistema gera o link sozinho: a janela não pede link manual.
    await page.route('**/api/inscricoes/*/links-de-pagamento', async rota => {
      const resposta = await rota.fetch();
      const corpo = await resposta.json();
      (corpo.data ?? corpo).config.disponivel = true;
      await rota.fulfill({ response: resposta, json: corpo });
    });
    await page.goto(`/admin/temporadas/${temporadaId}/inscricoes`);
    await linha.getByRole('button', { name: 'Aprovar' }).click();
    await expect(page.getByText('será gerado sozinho na mensagem de pagamento')).toBeVisible();
    await expect(page.getByLabel(/Link de pagamento/)).toHaveCount(0);
    await page.getByRole('button', { name: 'Cancelar' }).click();

    // Sem pagamento online (o caso real deste ambiente), volta o campo para colar o link de uma plataforma externa.
    await page.unroute('**/api/inscricoes/*/links-de-pagamento');
    await page.goto(`/admin/temporadas/${temporadaId}/inscricoes`);
    await linha.getByRole('button', { name: 'Aprovar' }).click();
    await page.getByLabel(/Link de pagamento/).fill('http://inseguro.com');
    await page.getByRole('button', { name: 'Aprovar', exact: true }).last().click();
    await expect(page.getByText('Informe um link completo que comece com https://')).toBeVisible();
    await page.getByLabel(/Link de pagamento/).fill(link);
    await page.getByRole('button', { name: 'Aprovar', exact: true }).last().click();
    await expect(linha).toContainText('Aguardando pagamento');
  });

  await test.step('"Avisar por WhatsApp" mostra a mensagem com Pix e link', async () => {
    await linha.getByRole('button', { name: /Ações/ }).click();
    await page.getByRole('menuitem', { name: /Avisar por WhatsApp/ }).click();
    const texto = page.getByTestId('aviso-texto');
    await expect(texto).toContainText('Pix (e-mail): diretoria@aviso.org');
    await expect(texto).toContainText('Favorecido: Associação Aviso');
    await expect(texto).toContainText('Banco: Banco Aviso');
    await expect(texto).toContainText(link);
    await expect(texto).toContainText('envie o comprovante para a diretoria');
    await page.getByRole('button', { name: 'Cancelar' }).click();
  });

  await test.step('desmarcar "Este telefone é WhatsApp" bloqueia o aviso por WhatsApp', async () => {
    await linha.getByRole('button', { name: /Ações/ }).click();
    await page.getByRole('menuitem', { name: 'Corrigir dados da ficha' }).click();
    await expect(page.getByLabel('Este telefone é WhatsApp')).toBeChecked();
    await page.getByLabel('Este telefone é WhatsApp').uncheck();
    await page.getByRole('button', { name: 'Salvar', exact: true }).click();
    await expect(page.getByText('Dados da ficha salvos.')).toBeVisible();
    await linha.getByRole('button', { name: /Ações/ }).click();
    const item = page.getByRole('menuitem', { name: /Avisar por WhatsApp/ });
    await expect(item).toBeDisabled();
    await expect(item).toContainText('não está marcado como WhatsApp');
    await linha.getByRole('button', { name: /Ações/ }).click();   // fecha o menu
  });

  await test.step('troca o link pela ficha', async () => {
    await linha.getByRole('button', { name: /Ações/ }).click();
    await page.getByRole('menuitem', { name: /Link de pagamento/ }).click();
    await page.getByLabel(/Link atual/).fill(`${link}/novo`);
    await page.getByRole('button', { name: 'Salvar', exact: true }).click();
    await linha.getByRole('button', { name: /Ações/ }).click();
    await expect(page.getByRole('menuitem', { name: /Link de pagamento/ })).toContainText(`${link}/novo`);
  });
});
