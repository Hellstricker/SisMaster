import { test, expect, type APIRequestContext } from '@playwright/test';

/**
 * Mailing da associação (Mailchimp). Sem chave do Mailchimp no ambiente de teste, o que dá para provar de ponta a ponta é: o botão na
 * associação, a tela pedindo a conexão (e avisando que o servidor não tem a chave de proteção), e a API recusando uma chave fora do
 * formato e o envio de contatos sem conta conectada — sem nunca chamar o Mailchimp de verdade.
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

test('mailing: botão na associação, tela pedindo a conexão e API recusando chave inválida', async ({ page, request }) => {
  const token = await tokenDoAdministrador(request);
  const auth = { Authorization: `Bearer ${token}` };
  let assoc = '';

  await test.step('cria uma associação', async () => {
    const criar = await request.post('/api/associacoes', { data: { nome: `Associação Mailing ${sufixo}`, sigla: 'MAIL', uf: 'BA' }, headers: auth });
    expect(criar.ok(), await criar.text()).toBe(true);
    const lista = dados(await (await request.get('/api/associacoes', { headers: auth })).json()) as any[];
    assoc = lista.find(a => a.nome === `Associação Mailing ${sufixo}`).id;
  });

  await test.step('a API recusa chave fora do formato e envio sem conta conectada', async () => {
    const situacao = await request.get(`/api/associacoes/${assoc}/mailing/situacao`, { headers: auth });
    expect(situacao.ok()).toBe(true);
    const s = dados(await situacao.json());
    expect(s.configurado).toBe(false);
    expect(s.conectado).toBe(false);
    expect(s.saidas).toBe(0);
    // limites do plano grátis do Mailchimp e o que já saiu por aqui
    expect(s.limiteDeContatos).toBe(250);
    expect(s.limiteDeEnviosNoMes).toBe(500);
    expect(s.limiteDeEnviosNoDia).toBe(250);
    expect(s.enviosNoMes).toBe(0);
    expect(s.enviosHoje).toBe(0);

    const ruim = await request.put(`/api/associacoes/${assoc}/mailing/configuracao`, {
      data: { chaveApi: 'chave-invalida', nomeDoRemetente: 'ABABAS', emailDoRemetente: 'contato@exemplo.com.br' }, headers: auth,
    });
    expect(ruim.status()).toBe(400);
    expect(await ruim.text()).toMatch(/formato do Mailchimp|SEGREDOS_CHAVE/);

    const semConta = await request.post(`/api/associacoes/${assoc}/mailing/campanhas`, {
      data: { assunto: 'a', mensagem: 'b', textoDoBotao: 'c', destino: 'Campeonatos' }, headers: auth,
    });
    expect(semConta.status()).toBe(400);
    expect(await semConta.text()).toContain('Conecte primeiro');

    const atualizar = await request.post(`/api/associacoes/${assoc}/mailing/saidas/atualizar`, { headers: auth });
    expect(atualizar.status()).toBe(400);
    expect(await atualizar.text()).toContain('Conecte primeiro');

    const destinatarios = await request.get(`/api/associacoes/${assoc}/mailing/campanhas/00000000-0000-0000-0000-000000000001/destinatarios`, { headers: auth });
    expect(destinatarios.status()).toBe(400);
    expect(await destinatarios.text()).toContain('Conecte primeiro');

    // A prévia é o HTML do envio e não precisa de conta conectada.
    const previa = await request.post(`/api/associacoes/${assoc}/mailing/previa`, {
      headers: auth, data: { assunto: 'Convite', mensagem: 'Olá!', textoDoBotao: 'Participar', destino: 'Campeonatos', enderecoDoDestino: '' },
    });
    expect(previa.status()).toBe(200);
    const html = dados(await previa.json()).html as string;
    expect(html).toContain('Participar');
    expect(html).toContain('utm_source=mailchimp');
    expect(html).not.toContain('*|');
  });

  await test.step('na tela: botão Mailing na associação e formulário de conexão', async () => {
    await page.goto('/admin/entrar');
    await page.getByLabel('E-mail').fill(EMAIL);
    await page.getByLabel('Senha', { exact: true }).fill(SENHA_NOVA);
    await page.getByRole('button', { name: 'Entrar' }).click();
    await expect(page.getByRole('button', { name: '+ Nova associação' })).toBeVisible();
    await page.goto(`/admin/associacoes/${assoc}`);
    await page.getByRole('button', { name: 'Mailing' }).click();

    await expect(page).toHaveURL(new RegExp(`/associacoes/${assoc}/mailing$`));
    await expect(page.getByRole('heading', { name: 'Mailing', exact: true })).toBeVisible();
    await expect(page.getByRole('heading', { name: 'Conectar o Mailchimp da associação' })).toBeVisible();
    await expect(page.getByRole('button', { name: 'Nova campanha' })).toBeDisabled();
    await expect(page.getByLabel(/Chave de API/)).toHaveAttribute('type', 'password');
  });
});
