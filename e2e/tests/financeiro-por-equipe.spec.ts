import { randomUUID } from 'node:crypto';
import { test, expect, type APIRequestContext } from '@playwright/test';

/**
 * Financeiro, aba "Por equipe" (torneio aberto): a diretoria registra a taxa de vários atletas de uma equipe com um comprovante só,
 * cada atleta vira um lançamento próprio e entra no elenco; o mesmo arquivo em outro pagamento (outra equipe) pede motivo.
 * A equipe é montada pela API (o fluxo do site já tem o seu e2e); a diretoria usa as telas.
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
  return (await r.json()).accessToken as string;
}

async function codigoDoConvite(request: APIRequestContext, email: string): Promise<string> {
  for (let i = 0; i < 30; i++) {
    const lista = (await (await request.get(`/api/teste/emails?para=${encodeURIComponent(email)}`)).json()) as { assunto: string; corpo: string }[];
    const m = lista.find(e => e.assunto.startsWith('Convite para a equipe'))?.corpo.match(/\/convites\/(\S+)/);
    if (m) return m[1];
    await new Promise(r => setTimeout(r, 400));
  }
  throw new Error(`Não chegou o convite para ${email}`);
}

// PNG mínimo válido (1×1) com sobra no fim para o arquivo ser único a cada rodada (o servidor confere o começo, não o fim).
const PNG = Buffer.concat([Buffer.from('iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mNkYPhfDwAChwGA60e6kgAAAABJRU5ErkJggg==', 'base64'), Buffer.from(`fin-${sufixo}`)]);

test('Financeiro por equipe: um comprovante para vários atletas, um lançamento por atleta', async ({ page, request }) => {
  const hoje = new Date();
  const token = await tokenDoAdministrador(request);
  const base = Date.now() % 70_000_000;
  const nomeEquipe = `Tubarões Fin ${sufixo}`;
  const atletas = Array.from({ length: 5 }, (_, i) => ({
    nome: `Atl${i + 1} Fin${sufixo.slice(-3)}`, cpf: cpfValido(base + i * 13), email: `fin${i + 1}.${sufixo}@exemplo.com`,
  }));
  let temporada = '';
  let equipeId = '';

  await test.step('prepara o torneio aberto, a equipe com 5 atletas confirmados e a aprovação', async () => {
    const lista = dados(await chamar(request, token, 'GET', '/api/associacoes')) as any[];
    if (!lista.find(a => a.nome === 'Associação do Site E2E')) await chamar(request, token, 'POST', '/api/associacoes', { nome: 'Associação do Site E2E', sigla: 'SITEE2E', uf: 'BA' });
    const assoc = (dados(await chamar(request, token, 'GET', '/api/associacoes')) as any[]).find(a => a.nome === 'Associação do Site E2E').id;
    const nomeCategoria = `Livre 35+ Fin ${sufixo}`;
    await chamar(request, token, 'POST', `/api/associacoes/${assoc}/categorias`, { nome: nomeCategoria, idadeMinima: 35, sexo: 'Masculino', aceitaAbaixoIdadeMinima: true, minimoPeriodosEmQuadra: 1, minimoPeriodosForaQuadra: 1 });
    const cat = (dados(await chamar(request, token, 'GET', `/api/associacoes/${assoc}/categorias`)) as any[]).find(c => c.nome === nomeCategoria).id;
    const nomeCamp = `Verão Fin ${sufixo}`;
    await chamar(request, token, 'POST', `/api/associacoes/${assoc}/campeonatos`, { nome: nomeCamp });
    const campId = dados(await chamar(request, token, 'GET', `/api/associacoes/${assoc}`)).campeonatos.find((c: any) => c.nome === nomeCamp).id;
    await chamar(request, token, 'POST', `/api/campeonatos/${campId}/temporadas`, {
      ano: hoje.getFullYear(), dataInicioInscricoes: new Date(hoje.getTime() - 86_400_000).toISOString(), dataFimInscricoes: new Date(hoje.getTime() + 20 * 86_400_000).toISOString(),
    });
    temporada = dados(await chamar(request, token, 'GET', `/api/campeonatos/${campId}`)).temporadas[0].id;
    await chamar(request, token, 'POST', `/api/temporadas/${temporada}/categorias`, { categoriaId: cat });
    await chamar(request, token, 'PATCH', `/api/temporadas/${temporada}/publico`, { publico: 'Aberto' });
    await chamar(request, token, 'PATCH', `/api/temporadas/${temporada}/taxa-inscricao`, { taxa: 150 });
    const tc = dados(await chamar(request, token, 'GET', `/api/temporadas/${temporada}`)).categorias[0].id;

    const resp = await contaConfirmada(request, `resp.fin.${sufixo}@exemplo.com`, 'Maria Responsável');
    const criada = await request.post('/api/participante/equipes', {
      headers: { Authorization: `Bearer ${resp}` },
      data: {
        temporadaId: temporada, temporadaCategoriaId: tc, codigoDeEnvio: randomUUID(), nome: nomeEquipe, responsavelNome: 'Maria Responsável',
        responsavelTelefone: '71988887777', responsavelJoga: false,
        atletas: atletas.map(a => ({ nome: a.nome, cpf: a.cpf, nascimento: '1980-03-15', sexo: 'Masculino', email: a.email })),
      },
    });
    expect(criada.status(), await criada.text()).toBeLessThan(300);

    for (const a of atletas) {
      const codigo = await codigoDoConvite(request, a.email);
      const sessao = await contaConfirmada(request, a.email, a.nome);
      const r = await request.post(`/api/participante/convites/${codigo}/confirmar`, {
        headers: { Authorization: `Bearer ${sessao}` },
        data: { telefone: '71977776666', alturaCm: 180, pesoKg: 80, posicao: 'Ala', possuiPlanoSaude: false, aceiteDados: true, aceiteImagem: true, versaoTermos: await versaoVigente(request) },
      });
      expect(r.status(), await r.text()).toBe(200);
    }
    const equipes = dados(await chamar(request, token, 'GET', `/api/temporadas/${temporada}/equipes-inscritas`)).equipes as any[];
    equipeId = equipes.find(e => e.nome === nomeEquipe).id;
    await chamar(request, token, 'POST', `/api/equipes-inscritas/${equipeId}/aprovar`, {});
  });

  await test.step('a diretoria abre o Financeiro e vê a equipe com nada pago', async () => {
    await page.goto('/admin/entrar');
    await page.getByLabel('E-mail').fill(EMAIL);
    await page.getByLabel('Senha', { exact: true }).fill(SENHA_NOVA);
    await page.getByRole('button', { name: 'Entrar' }).click();
    await expect(page.getByRole('button', { name: '+ Nova associação' })).toBeVisible();
    await page.goto(`/admin/temporadas/${temporada}/financeiro`);
    await page.getByRole('button', { name: 'Por equipe' }).click();
    const linha = page.locator(`tr[data-equipe="${nomeEquipe}"]`);
    await expect(linha).toContainText('0 de 5');
    await expect(linha).toContainText('Nada pago');
    await expect(linha).toContainText('R$ 750,00');
  });

  await test.step('um Pix cobre 4 atletas: um comprovante, quatro lançamentos, quatro no elenco', async () => {
    const linha = page.locator(`tr[data-equipe="${nomeEquipe}"]`);
    await linha.getByRole('button', { name: 'Pagamento da equipe…' }).click();
    await page.getByRole('checkbox', { name: atletas[4].nome }).uncheck();
    await expect(page.getByText(/4 × R\$\s*150,00 = R\$\s*600,00/)).toBeVisible();
    await page.getByLabel(/^Comprovante/).setInputFiles({ name: 'pix-equipe.png', mimeType: 'image/png', buffer: PNG });
    await expect(page.getByText(/arquivo novo, nunca usado antes/)).toBeVisible();
    await page.getByRole('button', { name: 'Registrar', exact: true }).click();
    await expect(page.getByText(/Taxa de 4 atletas registradas: R\$\s*600,00/)).toBeVisible();

    await expect(linha).toContainText('4 de 5');
    await expect(linha).toContainText('Parcial');
    await expect(linha.getByRole('button', { name: /📎 pix-equipe\.png/ })).toBeVisible();

    const fichas = dados(await chamar(request, token, 'GET', `/api/temporadas/${temporada}/inscricoes`)) as any[];
    for (const a of atletas.slice(0, 4)) {
      const f = fichas.find(x => x.pessoa.nome === a.nome);
      const taxa = f.financeiro.pagamentos.filter((p: any) => p.tipo === 'Taxa' && !p.estornado);
      expect(taxa, a.nome).toHaveLength(1);
      expect(taxa[0].comprovanteNome).toBe('pix-equipe.png');
    }
    const elenco = dados(await chamar(request, token, 'GET', `/api/temporadas/${temporada}/equipes`));
    const eq = elenco.categorias.flatMap((c: any) => c.equipes).find((e: any) => e.nome === nomeEquipe);
    expect(eq.atletas).toHaveLength(4);
  });

  await test.step('o quinto paga depois: o mesmo arquivo avisa e só passa com motivo', async () => {
    const linha = page.locator(`tr[data-equipe="${nomeEquipe}"]`);
    await linha.getByRole('button', { name: 'Pagamento da equipe…' }).click();
    await page.getByLabel(/^Comprovante/).setInputFiles({ name: 'copia.png', mimeType: 'image/png', buffer: PNG });
    await expect(page.getByText('Este arquivo já foi usado.')).toBeVisible();
    await page.getByRole('button', { name: 'Registrar', exact: true }).click();
    await expect(page.getByText(/Explique o motivo para registrar mesmo assim/)).toBeVisible();
    await page.getByLabel('Motivo de usar o mesmo comprovante').fill('Pix do quinto atleta veio junto no mesmo comprovante');
    await page.getByRole('button', { name: 'Registrar', exact: true }).click();
    await expect(page.getByText(/Taxa de 1 atleta registrada: R\$\s*150,00/)).toBeVisible();
    await expect(linha).toContainText('Quitada');
    await page.screenshot({ path: 'test-results/financeiro-por-equipe.png', fullPage: true });
  });
});
