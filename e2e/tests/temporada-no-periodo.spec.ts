import { test, expect, type APIRequestContext } from '@playwright/test';

/**
 * Nova temporada: o período da associação é escolhido na criação.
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


test('nova temporada: o período é escolhido na criação, com aviso de que não muda depois', async ({ page, request }) => {
  const token = await tokenDoAdministrador(request);
  const ano = new Date().getFullYear() + 2;
  let assoc = '';
  let campeonato = '';

  await test.step('monta a associação com dois períodos e um campeonato', async () => {
    await chamar(request, token, 'POST', '/api/associacoes', { nome: `Associação Vinculo ${sufixo}`, sigla: 'VINC', uf: 'BA' });
    assoc = (dados(await chamar(request, token, 'GET', '/api/associacoes')) as any[]).find(a => a.nome === `Associação Vinculo ${sufixo}`).id;
    await chamar(request, token, 'POST', `/api/associacoes/${assoc}/periodos`, { nome: String(ano), inicio: `${ano}-01-01`, fim: `${ano}-12-31`, anuidade: 100 });
    await chamar(request, token, 'POST', `/api/associacoes/${assoc}/periodos`, { nome: `Gestão ${ano + 1}/${ano + 2}`, inicio: `${ano + 1}-08-01`, fim: `${ano + 2}-07-31`, anuidade: 200 });
    await chamar(request, token, 'POST', `/api/associacoes/${assoc}/campeonatos`, { nome: 'Campeonato Vinculo' });
    campeonato = dados(await chamar(request, token, 'GET', `/api/associacoes/${assoc}`)).campeonatos[0].id;
  });

  await test.step('entra e abre o formulário: o período do ano vem sugerido e o aviso está visível', async () => {
    await page.goto('/admin/entrar');
    await page.getByLabel('E-mail').fill(EMAIL);
    await page.getByLabel('Senha', { exact: true }).fill(SENHA_NOVA);
    await page.getByRole('button', { name: 'Entrar' }).click();
    await expect(page.getByRole('button', { name: '+ Nova associação' })).toBeVisible();
    await page.goto(`/admin/campeonatos/${campeonato}`);
    await page.getByRole('button', { name: '+ Nova temporada' }).click();
    await page.getByLabel('Ano').fill(String(ano));
    await expect(page.getByLabel('Período da associação')).toContainText(String(ano));
    await expect(page.getByTestId('aviso-periodo')).toContainText('não pode ser alterado depois que a temporada é criada');
    await expect(page.getByRole('button', { name: `Criar temporada no período ${ano}` })).toBeVisible();
  });

  await test.step('escolhe outro período: o botão mostra onde a temporada ficará e ela nasce lá', async () => {
    const opcao = page.getByLabel('Período da associação').locator('option', { hasText: `Gestão ${ano + 1}/${ano + 2}` });
    await page.getByLabel('Período da associação').selectOption((await opcao.getAttribute('value')) ?? '');
    await expect(page.getByRole('button', { name: `Criar temporada no período Gestão ${ano + 1}/${ano + 2}` })).toBeVisible();
    await page.getByLabel('Início das inscrições').fill(`01/06/${ano}`);
    await page.getByLabel('Fim das inscrições').fill(`30/06/${ano}`);
    await page.getByRole('button', { name: /Criar temporada no período/ }).click();
    await expect(page.getByRole('button', { name: /Criar temporada no período/ })).toHaveCount(0);
    // a tela fecha o formulário antes de a API terminar de gravar: espera a temporada aparecer
    await expect.poll(async () => dados(await chamar(request, token, 'GET', `/api/campeonatos/${campeonato}`)).temporadas.length, { timeout: 10_000 }).toBe(1);
    const temporada = dados(await chamar(request, token, 'GET', `/api/campeonatos/${campeonato}`)).temporadas[0];
    expect(temporada.id).toBeTruthy();
    const detalhe = dados(await chamar(request, token, 'GET', `/api/temporadas/${temporada.id}`));
    expect(detalhe.periodoNome).toBe(`Gestão ${ano + 1}/${ano + 2}`);
    await page.goto(`/admin/temporadas/${temporada.id}`);
    await expect(page.getByRole('heading', { level: 1 })).toContainText(`período Gestão ${ano + 1}/${ano + 2}`);
  });
});
