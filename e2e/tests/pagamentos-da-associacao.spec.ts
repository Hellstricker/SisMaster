import { test, expect } from '@playwright/test';
import { type APIRequestContext } from '@playwright/test';

/**
 * Provedor de pagamento por associação. O ambiente de teste não tem chave de proteção nem credenciais reais, então o que dá para provar de
 * ponta a ponta é: a tela da associação com a conta de cada provedor, e a API recusando o que não faz sentido (chave de teste em produção,
 * provedor sem credenciais salvas, provedor desconhecido) — sem nunca falar com a Rede ou a Stone de verdade.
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

const dados = (j: any) => (j && j.data !== undefined && Object.keys(j).length === 1 ? j.data : j);

test('pagamentos: tela com a conta de cada provedor e API recusando escolhas sem sentido', async ({ page, request }) => {
  const token = await tokenDoAdministrador(request);
  const auth = { Authorization: `Bearer ${token}` };
  let assoc = '';

  await test.step('cria uma associação', async () => {
    const criar = await request.post('/api/associacoes', { data: { nome: `Associação Pagamentos ${sufixo}`, sigla: 'PAGS', uf: 'BA' }, headers: auth });
    expect(criar.ok(), await criar.text()).toBe(true);
    const lista = dados(await (await request.get('/api/associacoes', { headers: auth })).json()) as any[];
    assoc = lista.find(a => a.nome === `Associação Pagamentos ${sufixo}`).id;
  });

  await test.step('a situação mostra Rede, Stone e Asaas sem conta, e nada em uso', async () => {
    const r = await request.get(`/api/associacoes/${assoc}/pagamentos`, { headers: auth });
    expect(r.ok()).toBe(true);
    const s = dados(await r.json());
    expect(s.provedores.map((p: any) => p.provedor)).toEqual(['Rede', 'Stone', 'Asaas']);
    expect(s.provedores.every((p: any) => p.ambientes.length === 2 && p.ambientes.every((a: any) => a.salvo === false))).toBe(true);
    expect(s.provedorEscolhido).toBeNull();
  });

  await test.step('a API recusa o que não faz sentido', async () => {
    const base = `/api/associacoes/${assoc}/pagamentos`;
    const semConta = await request.put(`${base}/provedor-em-uso`, { data: { provedor: 'Rede', cancelarLinksAbertos: false }, headers: auth });
    expect(semConta.status()).toBe(400);
    expect(await semConta.text()).toContain('Salve as credenciais');

    const desconhecido = await request.put(`${base}/provedor-em-uso`, { data: { provedor: 'MercadoPago', cancelarLinksAbertos: false }, headers: auth });
    expect(desconhecido.status()).toBe(400);

    const semChave = await request.put(`${base}/provedores/Stone`, { data: { producao: false }, headers: auth });
    expect(semChave.status()).toBe(400);
    expect(await semChave.text()).toContain('chave secreta');

    const testeEmProducao = await request.put(`${base}/provedores/Stone`, { data: { producao: true, chaveSecreta: 'sk_test_' + 'abcdefghijkl' }, headers: auth });
    expect(testeEmProducao.status()).toBe(400);
    expect(await testeEmProducao.text()).toContain('chave de teste');

    const testarSemSalvar = await request.post(`${base}/provedores/Rede/testar`, { headers: auth });
    expect(testarSemSalvar.status()).toBe(400);
    expect(await testarSemSalvar.text()).toContain('Salve as credenciais');

    const producaoSemConta = await request.put(`${base}/provedor-em-uso`, { data: { provedor: 'Rede', producao: true, cancelarLinksAbertos: false }, headers: auth });
    expect(producaoSemConta.status()).toBe(400);
    expect(await producaoSemConta.text()).toContain('produção');
  });

  await test.step('na tela: o provedor em uso e a conta de cada provedor', async () => {
    // Sem estar logado, abrir a página leva ao login e, depois de entrar, volta para ela (o ?voltar=).
    await page.goto(`/admin/associacoes/${assoc}/pagamento`);
    await expect(page).toHaveURL(/\/admin\/entrar\?voltar=/);
    await page.getByLabel('E-mail').fill(EMAIL);
    await page.getByLabel('Senha', { exact: true }).fill(SENHA_NOVA);
    await page.getByRole('button', { name: 'Entrar' }).click();
    await expect(page).toHaveURL(new RegExp(`/admin/associacoes/${assoc}/pagamento$`));

    await expect(page.getByRole('heading', { name: /Provedor de pagamento/ })).toBeVisible();
    await expect(page.getByLabel('Provedor em uso')).toBeVisible();
    // cada provedor mostra o simulador e a produção separados
    for (const ambiente of ['Simulador', 'Produção']) {
      await expect(page.getByRole('group', { name: `Rede (Itaú) — ${ambiente}` }).getByText('Não configurado')).toBeVisible();
      await expect(page.getByRole('group', { name: `Stone (Pagar.me) — ${ambiente}` }).getByLabel('Chave secreta')).toHaveAttribute('type', 'password');
      await expect(page.getByRole('group', { name: `Rede (Itaú) — ${ambiente}` }).getByRole('button', { name: 'Testar conexão' })).toBeDisabled();
    }
    await expect(page.getByLabel('Ambiente em uso')).toBeDisabled();   // sem provedor em uso, não há ambiente a escolher
    await expect(page.getByRole('button', { name: 'Usar este provedor' })).toBeDisabled();
  });
});
