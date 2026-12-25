import { test, expect, type APIRequestContext, type Page } from '@playwright/test';
import { mkdirSync } from 'node:fs';
import { resolve } from 'node:path';

/**
 * Gera as capturas de tela do manual da diretoria (docs/manual/telas/*.png) com DADOS FICTÍCIOS, no ambiente descartável.
 * Cada tela é independente: se uma falhar, as outras continuam e o resumo no fim diz quais faltaram.
 * NUNCA aponte para o ambiente de uso diário (tem dados pessoais reais).
 */

const SAIDA = process.env.MANUAL_TELAS_DIR ?? resolve(process.cwd(), '..', 'docs', 'manual', 'telas');
const EMAIL = process.env.E2E_ADMIN_EMAIL ?? 'admin@teste.local';
const SENHA_INICIAL = process.env.E2E_ADMIN_SENHA_INICIAL ?? 'Teste#Admin2026';
const SENHA_NOVA = 'Admin#Manual2026x';

const dados = (j: any) => (j && j.data !== undefined && Object.keys(j).length === 1 ? j.data : j);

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

function cpfValido(n: number): string {
  const base = String(100000000 + (n * 7919) % 800000000).slice(0, 9).split('').map(Number);
  const dv = (a: number[]) => { const s = a.reduce((t, x, i) => t + x * (a.length + 1 - i), 0); const r = (s * 10) % 11; return r === 10 ? 0 : r; };
  const d1 = dv(base);
  return [...base, d1, dv([...base, d1])].join('');
}

const faltaram: string[] = [];
const feitas: string[] = [];

/** Abre a tela, espera assentar e salva o PNG; qualquer erro só registra a falta. */
async function tela(page: Page, arquivo: string, preparar: () => Promise<void>, cheia = false, recorte?: { y?: number; h: number; ancora?: string }) {
  try {
    await preparar();
    await page.waitForLoadState('networkidle').catch(() => {});
    // o ambiente descartável não tem a chave de proteção de segredos: o aviso vermelho não faz parte do manual
    await page.evaluate(() => {
      for (const el of Array.from(document.querySelectorAll('p, div, span'))) {
        if (el.children.length <= 1 && /ainda não foi habilitad[ao] no servidor/.test(el.textContent ?? '') && (el.textContent ?? '').length < 250) (el as HTMLElement).style.display = 'none';
      }
    });
    // o manual é da diretoria: o menu lateral não mostra os itens que só o Administrador do sistema vê
    await page.evaluate(() => {
      document.querySelectorAll('nav[aria-label="Menu principal"] a[href$="/acessos-ao-site"], nav[aria-label="Menu principal"] a[href$="/cobranca-sistema"]').forEach(el => el.remove());
    });
    await page.waitForTimeout(500);
    if (cheia) {
      // telas muito altas ficam ilegíveis na página do PDF: limita a 1500 px (ou o recorte pedido)
      // sem o espaço vazio no fim da tela: corta no último elemento visível
      const total = await page.evaluate(() => {
        let fundo = 0;
        for (const el of Array.from(document.body.querySelectorAll('*'))) {
          const r = el.getBoundingClientRect();
          if (el.children.length === 0 && r.width > 0 && r.height > 0 && r.height < 400) fundo = Math.max(fundo, r.bottom + window.scrollY);
        }
        return Math.ceil(fundo) + 24;
      });
      // ancora: o recorte começa no título (ou negrito) que começa com esse texto, para não depender da altura dos blocos de cima
      const topoDaAncora = recorte?.ancora
        ? await page.evaluate(t => {
            const exato = Array.from(document.querySelectorAll('*')).find(e => e.tagName !== 'OPTION' && e.children.length === 0 && (e.textContent ?? '').trim() === t);
            const el = exato ?? Array.from(document.querySelectorAll('h2, h3, h4, b, strong')).find(e => (e.textContent ?? '').trim().startsWith(t));
            return el ? Math.max(0, Math.floor(el.getBoundingClientRect().top + window.scrollY) - 12) : null;
          }, recorte.ancora)
        : null;
      const y = topoDaAncora ?? recorte?.y ?? 0;
      const h = Math.max(300, Math.min(recorte?.h ?? 1500, total - y));
      await page.screenshot({ path: resolve(SAIDA, `${arquivo}.png`), fullPage: true, clip: { x: 0, y, width: 1280, height: h } });
    } else {
      await page.screenshot({ path: resolve(SAIDA, `${arquivo}.png`) });
    }
    feitas.push(arquivo);
  } catch (e) {
    faltaram.push(`${arquivo}: ${(e as Error).message.split('\n')[0]}`);
  }
}

test('capturas do manual da diretoria', async ({ page, request }) => {
  mkdirSync(SAIDA, { recursive: true });
  page.setDefaultTimeout(10_000);
  const hoje = new Date();
  const hojeIso = hoje.toISOString().slice(0, 10);
  const token = await tokenDoAdministrador(request);
  let assoc = '', campeonatoId = '', temporadaId = '', categoriaId = '';

  await test.step('monta a associação de exemplo', async () => {
    await chamar(request, token, 'POST', '/api/associacoes', { nome: 'Associação Exemplo de Basquete', sigla: 'AEB', uf: 'BA' });
    assoc = (dados(await chamar(request, token, 'GET', '/api/associacoes')) as any[]).find(a => a.sigla === 'AEB').id;
    for (const c of [
      { nome: 'Livre', idadeMinima: 18, sexo: 'Masculino' },
      { nome: 'Master 40+', idadeMinima: 40, sexo: 'Masculino' },
      { nome: 'Feminino', idadeMinima: 18, sexo: 'Feminino' },
    ]) {
      await chamar(request, token, 'POST', `/api/associacoes/${assoc}/categorias`, {
        ...c, aceitaAbaixoIdadeMinima: false, minimoPeriodosEmQuadra: 1, minimoPeriodosForaQuadra: 1,
      });
    }
    const categorias = dados(await chamar(request, token, 'GET', `/api/associacoes/${assoc}/categorias`)) as any[];
    categoriaId = categorias.find(c => c.nome === 'Master 40+').id;
    await chamar(request, token, 'POST', `/api/associacoes/${assoc}/locais`, { nome: 'Ginásio Municipal', cidade: 'Salvador', estado: 'BA' });
    await chamar(request, token, 'POST', `/api/associacoes/${assoc}/locais`, { nome: 'Quadra do Clube Atlético', cidade: 'Lauro de Freitas', estado: 'BA' });
    await chamar(request, token, 'POST', `/api/associacoes/${assoc}/campeonatos`, { nome: 'Campeonato Exemplo' });
    campeonatoId = dados(await chamar(request, token, 'GET', `/api/associacoes/${assoc}`)).campeonatos[0].id;
    await chamar(request, token, 'POST', `/api/campeonatos/${campeonatoId}/temporadas`, {
      ano: hoje.getFullYear(), dataInicioInscricoes: new Date(hoje.getTime() - 86_400_000).toISOString(), dataFimInscricoes: new Date(hoje.getTime() + 30 * 86_400_000).toISOString(),
    });
    temporadaId = dados(await chamar(request, token, 'GET', `/api/campeonatos/${campeonatoId}`)).temporadas[0].id;
    for (const c of categorias) await chamar(request, token, 'POST', `/api/temporadas/${temporadaId}/categorias`, { categoriaId: c.id });
    await chamar(request, token, 'PATCH', `/api/temporadas/${temporadaId}/taxa-inscricao`, { taxa: 100 });
    for (const c of categorias) await chamar(request, token, 'PATCH', `/api/temporadas/${temporadaId}/categorias/${c.id}/valor`, { valor: 600 });
  });

  await test.step('cadastra pessoas fictícias, aprova e registra pagamentos', async () => {
    const tc = (dados(await chamar(request, token, 'GET', `/api/temporadas/${temporadaId}`)).categorias as any[]);
    const master = tc.find(c => c.categoriaId === categoriaId || c.nome === 'Master 40+') ?? tc[0];
    const nomes = ['Carlos Eduardo Lima', 'Roberto Alves Pereira', 'Marcos Antônio Souza', 'Paulo Henrique Costa', 'José Ricardo Santos', 'Fernando Oliveira Dias'];
    for (const [i, nome] of nomes.entries()) {
      await chamar(request, token, 'POST', '/api/inscricoes', {
        temporadaId, nome, cpf: cpfValido(Date.now() % 1_000_000 + i * 13), nascimento: `${1970 + i}-0${i + 1}-1${i}`, sexo: 'Masculino',
        email: `exemplo${i}@exemplo.com`, telefone: '71999990000', consentimentoLgpd: true, temporadaCategoriaIds: [master.id],
      });
    }
    const fichas = dados(await chamar(request, token, 'GET', `/api/temporadas/${temporadaId}/inscricoes`)) as any[];
    // as quatro primeiras aprovadas; as duas últimas ficam pendentes para a tela de aprovação
    for (const f of fichas.slice(0, 4)) await chamar(request, token, 'PATCH', `/api/inscricoes-categorias/${f.categorias[0].id}/aprovar`, {});
    await chamar(request, token, 'PATCH', `/api/campeonatos/${campeonatoId}/temporadas/${temporadaId}/inscricoes-habilitadas`, { habilitadas: false });
    await chamar(request, token, 'POST', `/api/temporadas/${temporadaId}/gerar-cobrancas`);
    for (const f of fichas.slice(0, 2)) await chamar(request, token, 'POST', `/api/inscricoes/${f.id}/pagamentos/taxa`, { dataPagamento: hojeIso, avisarPorEmail: false });
    await chamar(request, token, 'POST', `/api/inscricoes/${fichas[0].id}/pagamentos/saldo`, { valor: 200, dataPagamento: hojeIso });
    const inicio = new Date(hoje.getFullYear(), hoje.getMonth() - 1, 1);
    const mes = `${inicio.getFullYear()}-${String(inicio.getMonth() + 1).padStart(2, '0')}`;
    await chamar(request, token, 'PATCH', `/api/temporadas/${temporadaId}/plano-de-pagamento`, { primeiraParcela: mes, numeroParcelas: 3, diaVencimento: 10 });
  }).catch(e => { faltaram.push(`dados das inscrições: ${(e as Error).message.split('\n')[0]}`); });

  await page.goto('/admin/entrar');
  await page.getByLabel('E-mail').fill(EMAIL);
  await page.getByLabel('Senha', { exact: true }).fill(SENHA_NOVA);
  await page.getByRole('button', { name: 'Entrar' }).click();
  await expect(page.getByRole('button', { name: '+ Nova associação' })).toBeVisible();
  const ir = (caminho: string) => async () => { await page.goto(`/admin${caminho}`); await page.waitForLoadState('domcontentloaded'); };

  await tela(page, '01-lista-de-associacoes', ir('/associacoes'));
  await tela(page, '02-associacao', ir(`/associacoes/${assoc}`), true);
  await tela(page, '03-categorias', ir(`/associacoes/${assoc}/categorias`), true);
  await tela(page, '04-locais', ir(`/associacoes/${assoc}/locais`), true);
  await tela(page, '05-pagina-publica', ir(`/associacoes/${assoc}/pagina-publica`), true);
  await tela(page, '06-textos-legais', ir(`/associacoes/${assoc}/textos-legais`), true);
  await tela(page, '07-pagamento-da-associacao', ir(`/associacoes/${assoc}/pagamento`), true, { y: 0, h: 1560 });
  await tela(page, '07b-pagamento-online', ir(`/associacoes/${assoc}/pagamento`), true, { ancora: 'Pagamento online (link)', h: 1000 });
  await tela(page, '07c-pagamento-asaas', ir(`/associacoes/${assoc}/pagamento`), true, { ancora: 'Asaas', h: 1020 });
  await tela(page, '08-mailing', ir(`/associacoes/${assoc}/mailing`), true);
  await tela(page, '09-periodos', ir(`/associacoes/${assoc}/periodos`), true);
  await tela(page, '10-pedidos-de-correcao', ir(`/associacoes/${assoc}/pedidos-de-correcao`), true);
  await tela(page, '11-campeonato', ir(`/campeonatos/${campeonatoId}`), true);
  await tela(page, '12-temporada', ir(`/temporadas/${temporadaId}`), true);
  await tela(page, '12b-temporada-aba-financeiro', async () => {
    await ir(`/temporadas/${temporadaId}`)();
    await page.getByRole('tab', { name: 'Financeiro' }).click();
  }, true);
  await tela(page, '13-inscricoes', ir(`/temporadas/${temporadaId}/inscricoes`), true);
  await tela(page, '14-inscricoes-menu-acoes', async () => {
    await ir(`/temporadas/${temporadaId}/inscricoes`)();
    await page.getByRole('button', { name: /^Ações ▾$/ }).first().click();
  });
  await tela(page, '15-aprovar-inscricao', async () => {
    await ir(`/temporadas/${temporadaId}/inscricoes`)();
    await page.locator('button:visible', { hasText: /^Aprovar$/ }).first().click();
  });
  await tela(page, '16-taxa-e-descontos', async () => {
    await ir(`/temporadas/${temporadaId}/inscricoes`)();
    await page.getByRole('button', { name: /Ações da temporada/ }).click();
    await page.getByRole('menuitem', { name: /Taxa e descontos/ }).click();
  });
  await tela(page, '17-financeiro', ir(`/temporadas/${temporadaId}/financeiro`), true);
  await tela(page, '18-financeiro-parcelas', async () => {
    await ir(`/temporadas/${temporadaId}/financeiro`)();
    await page.getByRole('button', { name: /Mais/ }).first().click();
    await page.getByRole('menuitem', { name: /^Parcelas/ }).first().click();
  });
  await tela(page, '19-equipes-inscritas', ir(`/temporadas/${temporadaId}/equipes-inscritas`), true);
  await tela(page, '23-usuarios', ir('/usuarios'), true);
  await tela(page, '24-contas-do-site', ir('/usuarios/contas-do-site'), true);
  await tela(page, '25-novo-usuario-perfis', async () => {
    await ir('/usuarios')();
    await page.getByRole('button', { name: /Novo usu/ }).click();
    await page.getByRole('heading', { name: 'Novo usuário' }).waitFor();
  });

  console.log(`\nCapturas feitas (${feitas.length}): ${feitas.join(', ')}`);
  if (faltaram.length) console.log(`\nFALTARAM (${faltaram.length}):\n - ${faltaram.join('\n - ')}`);
});
