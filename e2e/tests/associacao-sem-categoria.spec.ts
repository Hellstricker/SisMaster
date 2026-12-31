import { test, expect, type APIRequestContext } from '@playwright/test';

/**
 * Associado que não joga (ficha só de associação) pela interface da diretoria: o pedido aparece como "Só associação", é aprovado,
 * a taxa é registrada e a associação fica efetivada; depois a diretoria inclui a pessoa em uma categoria (a taxa paga é aproveitada).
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

test('associado sem categoria: aprova, registra a taxa e depois a diretoria inclui em categoria', async ({ page, request }) => {
  const hoje = new Date();
  const token = await tokenDoAdministrador(request);
  const nome = `Associada Só ${sufixo}`;
  let temporadaId = '';

  await test.step('monta a temporada (anuidade do período R$ 120,00) e o pedido só de associação', async () => {
    await chamar(request, token, 'POST', '/api/associacoes', { nome: `Associação Só ${sufixo}`, sigla: 'SOAS', uf: 'BA' });
    const assoc = (dados(await chamar(request, token, 'GET', '/api/associacoes')) as any[]).find(a => a.nome === `Associação Só ${sufixo}`).id;
    await chamar(request, token, 'POST', `/api/associacoes/${assoc}/categorias`, {
      nome: 'Master 40+', idadeMinima: 40, sexo: 'Masculino', aceitaAbaixoIdadeMinima: true, minimoPeriodosEmQuadra: 1, minimoPeriodosForaQuadra: 1,
    });
    const categoriaId = (dados(await chamar(request, token, 'GET', `/api/associacoes/${assoc}/categorias`)) as any[])[0].id;
    await chamar(request, token, 'POST', `/api/associacoes/${assoc}/campeonatos`, { nome: 'Campeonato Só' });
    const campeonato = dados(await chamar(request, token, 'GET', `/api/associacoes/${assoc}`)).campeonatos[0].id;
    await chamar(request, token, 'POST', `/api/campeonatos/${campeonato}/temporadas`, {
      ano: hoje.getFullYear(), dataInicioInscricoes: new Date(hoje.getTime() - 86_400_000).toISOString(), dataFimInscricoes: new Date(hoje.getTime() + 30 * 86_400_000).toISOString(),
    });
    temporadaId = dados(await chamar(request, token, 'GET', `/api/campeonatos/${campeonato}`)).temporadas[0].id;
    await chamar(request, token, 'POST', `/api/temporadas/${temporadaId}/categorias`, { categoriaId });
    // quem só se associa deve a anuidade do período (a taxa do torneio é de quem participa do campeonato)
    const periodos = dados(await chamar(request, token, 'GET', `/api/associacoes/${assoc}/periodos`)) as any[];
    await chamar(request, token, 'PUT', `/api/associacoes/${assoc}/periodos/${periodos[0].id}`, {
      nome: periodos[0].nome, inicio: periodos[0].inicio, fim: periodos[0].fim, anuidade: 120,
    });
    await chamar(request, token, 'POST', '/api/inscricoes', {
      temporadaId, nome, cpf: cpfValido(Date.now() % 1_000_000), nascimento: '1975-05-10', sexo: 'Masculino', email: `so.${sufixo}@teste.com`,
      telefone: '71999990000', consentimentoLgpd: true, temporadaCategoriaIds: [], soAssociacao: true,
    });
  });

  const linha = page.getByRole('row').filter({ hasText: nome });

  await test.step('entra; o pedido aparece como "Só associação", pendente', async () => {
    await page.goto('/admin/entrar');
    await page.getByLabel('E-mail').fill(EMAIL);
    await page.getByLabel('Senha', { exact: true }).fill(SENHA_NOVA);
    await page.getByRole('button', { name: 'Entrar' }).click();
    await expect(page.getByRole('button', { name: '+ Nova associação' })).toBeVisible();
    await page.goto(`/admin/temporadas/${temporadaId}/inscricoes`);
    await expect(linha).toContainText('Só associação');
    await expect(linha).toContainText('Pendente');
  });

  await test.step('"Nova inscrição" não oferece mais "Só associação": aponta para Pedidos de associação', async () => {
    await page.getByRole('button', { name: /Nova inscrição/ }).first().click();
    await expect(page.getByText('Categorias pretendidas')).toBeVisible();
    await expect(page.getByLabel(/Só associação/)).toHaveCount(0);
    await expect(page.getByText(/use Pedidos de associação/)).toBeVisible();
    await page.getByRole('button', { name: 'Cancelar' }).click();
  });

  await test.step('aprova a associação e registra a taxa: fica efetivada', async () => {
    await linha.getByRole('button', { name: 'Aprovar' }).click();
    await page.getByRole('button', { name: 'Aprovar', exact: true }).last().click();
    await expect(linha).toContainText('Aguardando pagamento');
    await linha.getByRole('button', { name: /Registrar taxa/ }).click();
    await page.getByRole('button', { name: 'Registrar', exact: true }).click();
    await expect(linha).toContainText('Taxa paga');
    await expect(linha).toContainText('Efetivada');
    await expect(linha).toContainText(/Associado em /);
  });

  await test.step('a diretoria inclui a pessoa em uma categoria; o pedido novo fica pendente', async () => {
    await linha.getByRole('button', { name: /Ações/ }).click();
    await page.getByRole('menuitem', { name: /Incluir em categoria/ }).click();
    await page.getByLabel('Categoria', { exact: true }).selectOption({ label: 'Master 40+' });
    await page.getByRole('button', { name: 'Incluir', exact: true }).click();
    await expect(linha).toContainText('Master 40+');
    await expect(linha).not.toContainText('Só associação');
    await linha.getByRole('button', { name: 'Aprovar' }).click();
    await page.getByRole('button', { name: 'Aprovar', exact: true }).last().click();
    // a taxa já estava paga: o pedido aprovado já fica efetivado
    await expect(linha.getByText('Efetivada').first()).toBeVisible();
  });
});
