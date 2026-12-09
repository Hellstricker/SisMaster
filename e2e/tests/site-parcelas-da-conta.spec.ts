import { test, expect, type APIRequestContext, type Page } from '@playwright/test';

/**
 * Parcelas da Minha conta (site): a pessoa vê as parcelas da própria cobrança e envia o comprovante, que fica "a conferir"
 * (não dá baixa). A diretoria vê o arquivo em "a conferir", registra o pagamento com ele e o site passa a mostrar "Pagamento registrado".
 */

const sufixo = Date.now().toString(36);
const EMAIL = process.env.E2E_ADMIN_EMAIL ?? 'admin@teste.local';
const SENHA_INICIAL = process.env.E2E_ADMIN_SENHA_INICIAL ?? 'Teste#Admin2026';
const SENHA_NOVA = 'Admin#E2E2026x';
const PNG = Buffer.concat([Buffer.from('iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mNkYPhfDwAChwGA60e6kgAAAABJRU5ErkJggg==', 'base64'), Buffer.from(`parc-${sufixo}`)]);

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
  const base = String(100000000 + n).slice(0, 9).split('').map(Number);
  const dv = (a: number[]) => { const s = a.reduce((t, x, i) => t + x * (a.length + 1 - i), 0); const r = (s * 10) % 11; return r === 10 ? 0 : r; };
  const d1 = dv(base);
  return [...base, d1, dv([...base, d1])].join('');
}

async function versaoVigente(request: APIRequestContext): Promise<string> {
  return (await (await request.get('/api/publico/associacoes/SITEE2E/legal')).json()).versao as string;
}

async function contaConfirmada(request: APIRequestContext, email: string, nome: string) {
  await request.post('/api/identidade/cadastrar', { data: { nome, email, senha: 'basquete2027', aceiteTermos: true, versaoTermos: await versaoVigente(request) } });
  let corpo = '';
  for (let i = 0; i < 30 && !corpo; i++) {
    const lista = (await (await request.get(`/api/identidade/teste/emails?para=${encodeURIComponent(email)}`)).json()) as { assunto: string; corpo: string }[];
    corpo = lista.find(e => e.assunto.startsWith('Confirme'))?.corpo ?? '';
    if (!corpo) await new Promise(r => setTimeout(r, 400));
  }
  const link = new URL(corpo.split('\n').map(l => l.trim()).find(l => l.includes('/confirmar-email?'))!);
  const r = await request.post('/api/identidade/confirmar-email', { data: { email: link.searchParams.get('email'), token: link.searchParams.get('token') } });
  expect(r.status(), await r.text()).toBe(200);
  const j = await r.json();
  return { accessToken: j.accessToken as string, expiraEm: Date.now() + j.expiresIn * 1000, usuario: { id: j.userToken.id, email: j.userToken.email, nome: j.userToken.nome, perfil: j.userToken.perfil } };
}

async function conectar(page: Page, sessao: unknown) {
  await page.goto('/');
  await page.evaluate(s => localStorage.setItem('sismaster.site.sessao', JSON.stringify(s)), sessao);
}

test('Minha conta: parcelas e comprovante a conferir', async ({ page, request }) => {
  const hoje = new Date();
  const hojeIso = hoje.toISOString().slice(0, 10);
  const token = await tokenDoAdministrador(request);
  const cpf = cpfValido((Date.now() + 321) % 80_000_000);
  const email = `parc.${sufixo}@exemplo.com`;
  let temporada = '', fichaId = '';
  const auth = (s: { accessToken: string }) => ({ Authorization: `Bearer ${s.accessToken}` });

  await test.step('monta a temporada com taxa R$ 100, categoria R$ 1.000 e 3 parcelas (a primeira há 2 meses)', async () => {
    const lista = dados(await chamar(request, token, 'GET', '/api/associacoes')) as any[];
    if (!lista.find(a => a.nome === 'Associação do Site E2E')) await chamar(request, token, 'POST', '/api/associacoes', { nome: 'Associação do Site E2E', sigla: 'SITEE2E', uf: 'BA' });
    const assoc = (dados(await chamar(request, token, 'GET', '/api/associacoes')) as any[]).find(a => a.nome === 'Associação do Site E2E').id;
    const categoria = `Master Parc ${sufixo}`;
    await chamar(request, token, 'POST', `/api/associacoes/${assoc}/categorias`, { nome: categoria, idadeMinima: 40, sexo: 'Masculino', aceitaAbaixoIdadeMinima: true, minimoPeriodosEmQuadra: 1, minimoPeriodosForaQuadra: 1 });
    const cat = (dados(await chamar(request, token, 'GET', `/api/associacoes/${assoc}/categorias`)) as any[]).find(c => c.nome === categoria);
    const nomeCamp = `Parc ${sufixo}`;
    await chamar(request, token, 'POST', `/api/associacoes/${assoc}/campeonatos`, { nome: nomeCamp });
    const campId = dados(await chamar(request, token, 'GET', `/api/associacoes/${assoc}`)).campeonatos.find((c: any) => c.nome === nomeCamp).id;
    await chamar(request, token, 'POST', `/api/campeonatos/${campId}/temporadas`, {
      ano: hoje.getFullYear(), dataInicioInscricoes: new Date(hoje.getTime() - 86_400_000).toISOString(), dataFimInscricoes: new Date(hoje.getTime() + 20 * 86_400_000).toISOString(),
    });
    temporada = dados(await chamar(request, token, 'GET', `/api/campeonatos/${campId}`)).temporadas[0].id;
    await chamar(request, token, 'POST', `/api/temporadas/${temporada}/categorias`, { categoriaId: cat.id });
    await chamar(request, token, 'PATCH', `/api/temporadas/${temporada}/taxa-inscricao`, { taxa: 100 });
    await chamar(request, token, 'PATCH', `/api/temporadas/${temporada}/categorias/${cat.id}/valor`, { valor: 1000 });
    const inicio = new Date(hoje.getFullYear(), hoje.getMonth() - 2, 1);
    const mes = `${inicio.getFullYear()}-${String(inicio.getMonth() + 1).padStart(2, '0')}`;
    await chamar(request, token, 'PATCH', `/api/temporadas/${temporada}/plano-de-pagamento`, { primeiraParcela: mes, numeroParcelas: 3, diaVencimento: 10 });
  });

  const sessao = await contaConfirmada(request, email, 'Carlos Parcelas');

  await test.step('a pessoa se inscreve, a diretoria aprova, gera a cobrança e registra a taxa', async () => {
    const v = await request.post('/api/participante/vinculo', { headers: auth(sessao), data: { nome: 'Carlos Parcelas', cpf, nascimento: '1975-05-10', sexo: 'Masculino', telefone: '71988887777' } });
    expect(v.ok(), await v.text()).toBe(true);
    const detalhe = dados(await chamar(request, token, 'GET', `/api/temporadas/${temporada}`));
    const e = await request.post('/api/participante/inscricoes', {
      headers: auth(sessao),
      data: { temporadaId: temporada, codigoDeEnvio: crypto.randomUUID(), alturaCm: 182, pesoKg: 84, posicao: 'Ala', possuiPlanoSaude: false, aceiteDados: true, aceiteImagem: true, versaoTermos: '1.0', categoriaIds: [detalhe.categorias[0].id] },
    });
    expect(e.ok(), await e.text()).toBe(true);
    const ficha = (dados(await chamar(request, token, 'GET', `/api/temporadas/${temporada}/inscricoes`)) as any[]).find(f => f.pessoa.nome === 'Carlos Parcelas');
    fichaId = ficha.id;
    await chamar(request, token, 'PATCH', `/api/inscricoes-categorias/${ficha.categorias[0].id}/aprovar`, {});
    await chamar(request, token, 'PATCH', `/api/campeonatos/${detalhe.campeonatoId}/temporadas/${temporada}/inscricoes-habilitadas`, { habilitadas: false });
    await chamar(request, token, 'POST', `/api/temporadas/${temporada}/gerar-cobrancas`);
    await chamar(request, token, 'POST', `/api/inscricoes/${fichaId}/pagamentos/taxa`, { dataPagamento: hojeIso, avisarPorEmail: false });
  });

  await test.step('a aba Parcelas mostra a cobrança, as 3 parcelas e a primeira atrasada', async () => {
    await conectar(page, sessao);
    await page.goto('/minha-conta#parcelas');
    await expect(page.getByText(/saldo R\$\s*900,00/)).toBeVisible();
    await expect(page.getByRole('row').filter({ hasText: '1/3' })).toContainText('Atrasada');
    await expect(page.getByRole('row').filter({ hasText: '3/3' })).toBeVisible();
    await expect(page.getByText('Nenhum comprovante enviado.')).toBeVisible();
  });

  await test.step('enviar o comprovante deixa "a conferir" e não dá baixa', async () => {
    await page.getByLabel('Arquivo').setInputFiles({ name: 'pix.png', mimeType: 'image/png', buffer: PNG });
    await page.getByLabel(/Valor pago em R\$/).fill('300,00');
    await page.getByRole('button', { name: 'Enviar comprovante' }).click();
    await expect(page.getByText(/Comprovante enviado\./)).toBeVisible();
    await expect(page.getByRole('listitem').filter({ hasText: 'pix.png' })).toContainText('A conferir');
    await expect(page.getByText(/saldo R\$\s*900,00/)).toBeVisible();   // nada foi baixado
    const r = dados(await (await request.get('/api/participante/parcelas', { headers: auth(sessao) })).json());
    expect(r.fichas[0].saldo).toBe(900);
    expect(r.fichas[0].parcelas[0].pago).toBe(0);
  });

  await test.step('a diretoria vê o comprovante a conferir e registra o pagamento com ele', async () => {
    const doFichas = async () => (dados(await chamar(request, token, 'GET', `/api/temporadas/${temporada}/inscricoes`)) as any[]).find(x => x.id === fichaId);
    expect((await doFichas()).comprovantesAConferir).toBe(1);
    const lista = dados(await chamar(request, token, 'GET', `/api/inscricoes/${fichaId}/comprovantes/a-conferir`)) as any[];
    expect(lista).toHaveLength(1);
    expect(lista[0].valorInformado).toBe(300);
    expect(lista[0].usadoAntes).toHaveLength(0);
    await chamar(request, token, 'POST', `/api/inscricoes/${fichaId}/pagamentos/saldo`, { valor: 300, dataPagamento: hojeIso, comprovanteId: lista[0].id });
    expect(dados(await chamar(request, token, 'GET', `/api/inscricoes/${fichaId}/comprovantes/a-conferir`))).toHaveLength(0);
    expect((await doFichas()).comprovantesAConferir).toBe(0);
  });

  await test.step('o site passa a mostrar "Pagamento registrado" e a parcela 1 paga', async () => {
    await page.reload();
    await expect(page.getByRole('listitem').filter({ hasText: 'pix.png' })).toContainText('Pagamento registrado');
    await expect(page.getByRole('row').filter({ hasText: '1/3' })).toContainText('Paga');
    await expect(page.getByText(/saldo R\$\s*600,00/)).toBeVisible();
  });

  await test.step('arquivo que não é JPG, PNG nem PDF é recusado', async () => {
    await page.getByLabel('Arquivo').setInputFiles({ name: 'falso.png', mimeType: 'image/png', buffer: Buffer.from('isto nao e uma imagem') });
    await page.getByRole('button', { name: 'Enviar comprovante' }).click();
    await expect(page.getByText(/JPG, PNG ou PDF/).last()).toBeVisible();
  });
});
