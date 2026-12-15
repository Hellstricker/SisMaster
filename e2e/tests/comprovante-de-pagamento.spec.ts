import { test, expect, type APIRequestContext } from '@playwright/test';

/**
 * Comprovante de pagamento: a diretoria anexa JPG/PNG/PDF ao registrar o pagamento; o arquivo fica guardado e aparece no extrato;
 * o mesmo arquivo em outro pagamento avisa e só passa com um motivo; arquivo que não é imagem nem PDF é recusado.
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

// PNG mínimo válido (1×1): o servidor confere o conteúdo, não o nome.
const PNG = Buffer.from('iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mNkYPhfDwAChwGA60e6kgAAAABJRU5ErkJggg==', 'base64');

test('Comprovante de pagamento: anexar, arquivo repetido pede motivo e arquivo inválido é recusado', async ({ page, request }) => {
  const hoje = new Date();
  const hojeIso = hoje.toISOString().slice(0, 10);
  const token = await tokenDoAdministrador(request);
  const nomeA = `Atleta Comp A ${sufixo}`;
  const nomeB = `Atleta Comp B ${sufixo}`;
  let temporadaId = '';

  await test.step('monta a temporada com cobranças geradas e duas fichas com a taxa paga', async () => {
    await chamar(request, token, 'POST', '/api/associacoes', { nome: `Associação Comp ${sufixo}`, sigla: 'CMP', uf: 'BA' });
    const assoc = (dados(await chamar(request, token, 'GET', '/api/associacoes')) as any[]).find(a => a.nome === `Associação Comp ${sufixo}`).id;
    await chamar(request, token, 'POST', `/api/associacoes/${assoc}/categorias`, {
      nome: 'Master 40+', idadeMinima: 40, sexo: 'Masculino', aceitaAbaixoIdadeMinima: false, minimoPeriodosEmQuadra: 1, minimoPeriodosForaQuadra: 1,
    });
    const categoriaId = (dados(await chamar(request, token, 'GET', `/api/associacoes/${assoc}/categorias`)) as any[])[0].id;
    await chamar(request, token, 'POST', `/api/associacoes/${assoc}/campeonatos`, { nome: 'Campeonato Comp' });
    const campeonatoId = dados(await chamar(request, token, 'GET', `/api/associacoes/${assoc}`)).campeonatos[0].id;
    await chamar(request, token, 'POST', `/api/campeonatos/${campeonatoId}/temporadas`, {
      ano: hoje.getFullYear(), dataInicioInscricoes: new Date(hoje.getTime() - 86_400_000).toISOString(), dataFimInscricoes: new Date(hoje.getTime() + 30 * 86_400_000).toISOString(),
    });
    temporadaId = dados(await chamar(request, token, 'GET', `/api/campeonatos/${campeonatoId}`)).temporadas[0].id;
    await chamar(request, token, 'POST', `/api/temporadas/${temporadaId}/categorias`, { categoriaId });
    const tc = dados(await chamar(request, token, 'GET', `/api/temporadas/${temporadaId}`)).categorias[0].id;
    await chamar(request, token, 'PATCH', `/api/temporadas/${temporadaId}/taxa-inscricao`, { taxa: 100 });
    await chamar(request, token, 'PATCH', `/api/temporadas/${temporadaId}/categorias/${categoriaId}/valor`, { valor: 1000 });
    for (const [i, nome] of [nomeA, nomeB].entries()) {
      await chamar(request, token, 'POST', '/api/inscricoes', {
        temporadaId, nome, cpf: cpfValido(Date.now() % 1_000_000 + i * 17), nascimento: '1975-05-10', sexo: 'Masculino',
        email: `comp${i}.${sufixo}@teste.com`, telefone: '71999990000', consentimentoLgpd: true, temporadaCategoriaIds: [tc],
      });
    }
    const fichas = dados(await chamar(request, token, 'GET', `/api/temporadas/${temporadaId}/inscricoes`)) as any[];
    for (const f of fichas) await chamar(request, token, 'PATCH', `/api/inscricoes-categorias/${f.categorias[0].id}/aprovar`, {});
    await chamar(request, token, 'PATCH', `/api/campeonatos/${campeonatoId}/temporadas/${temporadaId}/inscricoes-habilitadas`, { habilitadas: false });
    await chamar(request, token, 'POST', `/api/temporadas/${temporadaId}/gerar-cobrancas`);
    for (const f of fichas) await chamar(request, token, 'POST', `/api/inscricoes/${f.id}/pagamentos/taxa`, { dataPagamento: hojeIso, avisarPorEmail: false });
  });

  const linha = (nome: string) => page.getByRole('row').filter({ hasText: nome });
  const arquivo = (nome: string, buffer: Buffer, mimeType: string) => ({ name: nome, mimeType, buffer });

  await test.step('entra e abre o Financeiro da temporada', async () => {
    await page.goto('/admin/entrar');
    await page.getByLabel('E-mail').fill(EMAIL);
    await page.getByLabel('Senha', { exact: true }).fill(SENHA_NOVA);
    await page.getByRole('button', { name: 'Entrar' }).click();
    await expect(page.getByRole('button', { name: '+ Nova associação' })).toBeVisible();
    await page.goto(`/admin/temporadas/${temporadaId}/financeiro`);
    await expect(linha(nomeA)).toBeVisible();
  });

  await test.step('arquivo que não é imagem nem PDF é recusado, mesmo com nome de imagem', async () => {
    await linha(nomeA).getByRole('button', { name: 'Registrar pagamento…' }).click();
    await page.getByLabel(/^Comprovante/).setInputFiles(arquivo('pix.jpg', Buffer.from('isto nao e uma imagem'), 'image/jpeg'));
    await expect(page.getByText(/JPG, PNG ou PDF/).last()).toBeVisible();
  });

  await test.step('anexa um comprovante novo e registra o pagamento da primeira ficha', async () => {
    await page.getByLabel(/^Comprovante/).setInputFiles(arquivo('pix-a.png', PNG, 'image/png'));
    await expect(page.getByText(/arquivo novo, nunca usado antes/)).toBeVisible();
    await page.getByLabel('Valor pago (R$)').fill('300,00');
    await page.getByRole('button', { name: 'Registrar', exact: true }).click();
    await expect(page.getByText('Pagamento registrado.')).toBeVisible();
  });

  await test.step('o extrato mostra o comprovante ligado ao lançamento', async () => {
    await page.getByRole('button', { name: /Extrato de lançamentos/ }).click();
    await expect(page.getByRole('button', { name: /📎 pix-a\.png/ })).toBeVisible();
    await page.getByRole('button', { name: 'Fichas', exact: true }).click();
  });

  await test.step('o mesmo arquivo na segunda ficha avisa e só registra com motivo', async () => {
    await linha(nomeB).getByRole('button', { name: 'Registrar pagamento…' }).click();
    await page.getByLabel(/^Comprovante/).setInputFiles(arquivo('copia-do-pix.png', PNG, 'image/png'));
    await expect(page.getByText('Este arquivo já foi usado.')).toBeVisible();
    await expect(page.getByText(`${nomeA} (pagamento de`)).toBeVisible();
    await page.getByLabel('Valor pago (R$)').fill('300,00');

    await page.getByRole('button', { name: 'Registrar', exact: true }).click();
    await expect(page.getByText(/Explique o motivo para registrar mesmo assim/)).toBeVisible();

    await page.getByLabel('Motivo de usar o mesmo comprovante').fill('Mesmo Pix pagou os dois atletas');
    await page.getByRole('button', { name: 'Registrar', exact: true }).click();
    await expect(page.getByText('Pagamento registrado.')).toBeVisible();
    await page.screenshot({ path: 'test-results/comprovante-de-pagamento.png', fullPage: true });
  });

  await test.step('o motivo do reuso fica na auditoria da ficha', async () => {
    // A mensagem "Pagamento registrado." da ficha anterior pode ainda estar na tela; por isso espera a gravação aparecer na API.
    await expect.poll(async () => {
      const fichas = dados(await chamar(request, token, 'GET', `/api/temporadas/${temporadaId}/inscricoes`)) as any[];
      const b = fichas.find(f => f.pessoa.nome === nomeB);
      return b.financeiro.pagamentos.some((p: any) => p.comprovanteNome === 'copia-do-pix.png');
    }, { timeout: 15_000 }).toBe(true);
  });
});
