import { test, expect, type APIRequestContext, type Page } from '@playwright/test';
import { mkdirSync, writeFileSync } from 'node:fs';
import { resolve } from 'node:path';

/**
 * Confere o layout da tela do mesário de estatísticas em notebook, tablet e celular, com um jogo fictício (8 atletas por equipe,
 * 5 titulares e 3 no banco), e salva as capturas. Roda só pelo `scripts/verificar.ps1 -SoManual -ManualFiltro layout-mesario`,
 * no ambiente descartável. Não reprova por layout: grava um relatório (relatorio.json) com o que estourou a tela.
 */

const SAIDA = process.env.LAYOUT_DIR ?? resolve(process.cwd(), 'test-results', 'layout-mesario');
const EMAIL = process.env.E2E_ADMIN_EMAIL ?? 'admin@teste.local';
const SENHA_INICIAL = process.env.E2E_ADMIN_SENHA_INICIAL ?? 'Teste#Admin2026';
const SENHA_NOVA = 'Admin#Layout2026x';
let senhaEmUso = SENHA_NOVA;
const sufixo = Date.now().toString(36);

const dados = (j: any) => (j && j.data !== undefined && Object.keys(j).length === 1 ? j.data : j);

async function tokenDoAdministrador(request: APIRequestContext): Promise<string> {
  for (const senha of [SENHA_NOVA, 'Admin#Manual2026x', SENHA_INICIAL]) {
    const r = await request.post('/api/identidade/autenticar', { data: { email: EMAIL, password: senha } });
    if (!r.ok()) continue;
    const corpo = await r.json();
    if (!corpo.userToken.trocarSenha) { senhaEmUso = senha; return corpo.accessToken as string; }
    const troca = await request.post('/api/identidade/trocar-senha', {
      data: { senhaAtual: senha, novaSenha: SENHA_NOVA }, headers: { Authorization: `Bearer ${corpo.accessToken}` },
    });
    expect(troca.ok(), `troca de senha: ${await troca.text()}`).toBe(true);
    senhaEmUso = SENHA_NOVA;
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

const TAMANHOS = [
  { nome: 'notebook', width: 1366, height: 768 },
  { nome: 'tablet', width: 768, height: 1024 },
  { nome: 'celular', width: 375, height: 812 },
];

test('layout do mesário em notebook, tablet e celular', async ({ browser, request }) => {
  test.setTimeout(540_000);
  mkdirSync(SAIDA, { recursive: true });
  const hoje = new Date();
  const ano = hoje.getFullYear();
  const token = await tokenDoAdministrador(request);
  let jogoId = '';
  let partidaId = '';

  await test.step('monta o jogo com a súmula iniciada (8 atletas por equipe: 5 titulares e 3 no banco)', async () => {
    await chamar(request, token, 'POST', '/api/associacoes', { nome: `Associação Layout ${sufixo}`, sigla: 'LY', uf: 'BA' });
    const assoc = (dados(await chamar(request, token, 'GET', '/api/associacoes')) as any[]).find(a => a.nome === `Associação Layout ${sufixo}`).id;
    await chamar(request, token, 'POST', `/api/associacoes/${assoc}/categorias`, {
      nome: 'Master 40+', idadeMinima: 40, sexo: 'Masculino', aceitaAbaixoIdadeMinima: false, minimoPeriodosEmQuadra: 1, minimoPeriodosForaQuadra: 1,
    });
    const categoriaId = (dados(await chamar(request, token, 'GET', `/api/associacoes/${assoc}/categorias`)) as any[])[0].id;
    await chamar(request, token, 'POST', `/api/associacoes/${assoc}/campeonatos`, { nome: 'Campeonato Layout' });
    const campeonatoId = dados(await chamar(request, token, 'GET', `/api/associacoes/${assoc}`)).campeonatos[0].id;
    await chamar(request, token, 'POST', `/api/campeonatos/${campeonatoId}/temporadas`, {
      ano, dataInicioInscricoes: new Date(hoje.getTime() - 86_400_000).toISOString(), dataFimInscricoes: new Date(hoje.getTime() + 30 * 86_400_000).toISOString(),
    });
    const temporadaId = dados(await chamar(request, token, 'GET', `/api/campeonatos/${campeonatoId}`)).temporadas[0].id;
    await chamar(request, token, 'POST', `/api/temporadas/${temporadaId}/categorias`, { categoriaId });
    const tc = dados(await chamar(request, token, 'GET', `/api/temporadas/${temporadaId}`)).categorias[0].id;
    await chamar(request, token, 'PATCH', `/api/temporadas/${temporadaId}/taxa-inscricao`, { taxa: 100 });
    await chamar(request, token, 'PATCH', `/api/campeonatos/${campeonatoId}/temporadas/${temporadaId}/encerrar-inscricoes`, {});
    for (const nome of ['Águias', 'Ursos'])
      await chamar(request, token, 'POST', `/api/temporadas/${temporadaId}/equipes`, { temporadaId, temporadaCategoriaId: tc, nome, cor: nome === 'Águias' ? '#f97316' : '#3b82f6' });
    const equipes = dados(await chamar(request, token, 'GET', `/api/temporadas/${temporadaId}/equipes`)).categorias[0].equipes as any[];
    let n = Date.now() % 80_000_000;
    for (const equipe of equipes) {
      for (let i = 0; i < 8; i++) {
        const nome = `${equipe.nome} Atleta ${i + 1}`;
        await chamar(request, token, 'POST', '/api/inscricoes', {
          temporadaId, nome, cpf: cpfValido(n++), nascimento: '1975-05-10', sexo: 'Masculino', email: `ly.${sufixo}.${n}@teste.com`,
          telefone: '71999990000', consentimentoLgpd: true, temporadaCategoriaIds: [tc],
        });
        const ficha = (dados(await chamar(request, token, 'GET', `/api/temporadas/${temporadaId}/inscricoes`)) as any[]).find(f => f.pessoa.nome === nome);
        const pedido = ficha.categorias[0].id;
        await chamar(request, token, 'PATCH', `/api/inscricoes-categorias/${pedido}/aprovar`, {});
        await chamar(request, token, 'POST', `/api/inscricoes/${ficha.id}/pagamentos/taxa`, { dataPagamento: hoje.toISOString().slice(0, 10) });
        await chamar(request, token, 'POST', `/api/equipes/${equipe.id}/atletas`, { inscricaoCategoriaId: pedido });
      }
    }
    await chamar(request, token, 'POST', `/api/temporadas/${temporadaId}/fases`, { temporadaId, temporadaCategoriaId: tc, nome: 'Fase única', tipo: 'PontosCorridos', numeroTurnos: 1 });
    await chamar(request, token, 'POST', `/api/temporadas/${temporadaId}/fases/encerrar-cadastro`, {});
    await chamar(request, token, 'POST', `/api/temporadas/${temporadaId}/tabela-jogos`, {});
    jogoId = (dados(await chamar(request, token, 'GET', `/api/temporadas/${temporadaId}/jogos`)).jogos as any[])[0].id;

    await chamar(request, token, 'POST', `/api/jogos/${jogoId}/sumula`);
    const preparo = dados(await chamar(request, token, 'GET', `/api/jogos/${jogoId}/sumula`));
    for (const time of preparo.times as any[]) {
      const atletas = time.elenco as any[];
      await chamar(request, token, 'PUT', `/api/jogos/${jogoId}/sumula/relacao`, {
        lado: time.lado === 'Casa' ? 0 : 1, capitaoAtletaId: atletas[0].atletaId,
        jogadores: atletas.map((a, i) => ({ atletaId: a.atletaId, numero: String(i + 4), titular: i < 5 })),
      });
    }
    await chamar(request, token, 'POST', `/api/jogos/${jogoId}/sumula/iniciar`);
    partidaId = dados(await chamar(request, token, 'GET', `/api/jogos/${jogoId}/sumula`)).sumula.id;
  });

  const relatorio: Record<string, string[]> = {};

  for (const t of TAMANHOS) {
    const problemas: string[] = [];
    relatorio[t.nome] = problemas;
    const contexto = await browser.newContext({ viewport: { width: t.width, height: t.height }, locale: 'pt-BR', timezoneId: 'America/Bahia', hasTouch: t.nome !== 'notebook', isMobile: t.nome === 'celular' });
    const page = await contexto.newPage();
    await page.route(/cdnjs\.cloudflare\.com/, rota => rota.abort());

    /** Salva a captura e confere o que estoura a tela: rolagem lateral e caixas que passam da janela. */
    const foto = async (arquivo: string, seletores: string[] = []) => {
      await page.waitForTimeout(250);
      await page.screenshot({ path: resolve(SAIDA, `${t.nome}-${arquivo}.png`) });
      const estouro = await page.evaluate((sels: string[]) => {
        const r: string[] = [];
        const de = document.documentElement;
        if (de.scrollWidth > window.innerWidth + 1) r.push(`rolagem lateral (${de.scrollWidth} > ${window.innerWidth})`);
        for (const s of sels) {
          const el = document.querySelector(s) as HTMLElement | null;
          if (!el) { r.push(`${s}: não encontrado`); continue; }
          const b = el.getBoundingClientRect();
          if (b.width === 0 && b.height === 0) { r.push(`${s}: invisível`); continue; }
          if (b.right > window.innerWidth + 1 || b.left < -1) r.push(`${s}: passa dos lados (${Math.round(b.left)}..${Math.round(b.right)} de ${window.innerWidth})`);
          if (b.bottom > window.innerHeight + 1) r.push(`${s}: passa embaixo (${Math.round(b.bottom)} de ${window.innerHeight})`);
          if (b.top < -1) r.push(`${s}: passa em cima (${Math.round(b.top)})`);
        }
        return r;
      }, seletores);
      for (const e of estouro) problemas.push(`${arquivo}: ${e}`);
    };
    const clicar = async (loc: ReturnType<Page['locator']>) => { await loc.scrollIntoViewIfNeeded(); await loc.click(); };
    const fecharPainel = async () => { if (await page.locator('#main.panel-open').count()) await page.locator('.panel-close').click(); };

    await test.step(`${t.nome}: entra e abre o mesário`, async () => {
      await page.goto('/arbitros/entrar');
      await page.getByLabel('E-mail').fill(EMAIL);
      await page.getByLabel('Senha', { exact: true }).fill(senhaEmUso);
      await page.getByRole('button', { name: 'Entrar' }).click();
      await expect(page.getByRole('heading', { name: 'Jogos do dia' })).toBeVisible();
      await page.waitForTimeout(800);
      await foto('0-jogos-do-dia');
      await page.goto(`/arbitros/mesario-stats.html?partidaId=${partidaId}`);
      await expect(page.locator('#connTxt')).toHaveText('Conectado');
      await expect(page.locator('.player-item').first()).toBeVisible({ timeout: 15_000 }).catch(() => {});
      await foto('1-inicio');
    });

    await test.step(`${t.nome}: ação escolhida, lista de jogadores e confirmação`, async () => {
      await clicar(page.locator('.action-btn', { hasText: 'Bandeja' }).first());
      await expect(page.locator('#playerPanel')).toBeVisible();
      await foto('2-jogadores', ['#playerPanel']);
      await clicar(page.locator('.player-item', { hasText: 'Águias Atleta 2' }));
      await foto('3-confirmar', ['#confirmStrip']);
      await fecharPainel();
    });

    await test.step(`${t.nome}: técnica de quem está no banco pergunta a quem lançar`, async () => {
      await clicar(page.locator('.action-btn', { hasText: 'Falta Técnica' }).first());
      await clicar(page.locator('.player-item', { hasText: 'Águias Atleta 7' }));
      await clicar(page.locator('#confirmStrip .btn-confirm'));
      await expect(page.locator('#faltaOverlay')).toBeVisible();
      await foto('4-tecnica-banco', ['#faltaBox']);
      await clicar(page.locator('#faltaCorpo .voltar'));
      await fecharPainel();
    });

    await test.step(`${t.nome}: desqualificante pede confirmação`, async () => {
      await clicar(page.locator('.action-btn', { hasText: 'Desqualificante' }).first());
      await clicar(page.locator('.player-item', { hasText: 'Águias Atleta 2' }));
      await clicar(page.locator('#confirmStrip .btn-confirm'));
      await expect(page.locator('#faltaOverlay')).toBeVisible();
      await foto('5-desqualificante', ['#faltaBox']);
      await clicar(page.locator('#faltaCorpo .voltar'));
      await fecharPainel();
    });

    await test.step(`${t.nome}: assistência e rebote`, async () => {
      await clicar(page.locator('.action-btn', { hasText: 'Bandeja' }).first());
      await clicar(page.locator('.player-item', { hasText: 'Águias Atleta 2' }));
      await clicar(page.locator('#confirmStrip .btn-confirm'));
      await expect(page.locator('#encOverlay')).toBeVisible();
      await foto('6-assistencia', ['#encOverlay .modal-box']);
      await clicar(page.locator('#encOverlay .opt', { hasText: 'Sem assistência' }));
      await clicar(page.locator('.action-btn', { hasText: 'Erro 2pts' }).first());
      await clicar(page.locator('.player-item', { hasText: 'Águias Atleta 2' }));
      await clicar(page.locator('#confirmStrip .btn-confirm'));
      await expect(page.locator('#encOverlay')).toBeVisible();
      await foto('7-rebote', ['#encOverlay .modal-box']);
      await clicar(page.locator('#encOverlay .opt', { hasText: 'Sem rebote' }));
    });

    await test.step(`${t.nome}: substituição e rodízio`, async () => {
      await fecharPainel();
      await clicar(page.locator('.action-btn', { hasText: 'Substituição' }));
      await expect(page.locator('#subOverlay')).toBeVisible();
      await foto('8-substituicao', ['#subOverlay .modal-box']);
      await page.locator('#subOverlay .btn-outline').first().click().catch(() => {});
      await page.evaluate(() => { (document.getElementById('subOverlay') as HTMLElement).hidden = true; });
      await clicar(page.locator('.action-btn', { hasText: 'Rodízio' }));
      await expect(page.locator('#rodOverlay')).toBeVisible();
      await foto('9-rodizio', ['#rodOverlay .modal-box']);
    });

    await test.step(`${t.nome}: tela do tempo`, async () => {
      await page.goto(`/arbitros/mesario-tempo.html?partidaId=${partidaId}`);
      await expect(page.locator('#connTxt')).toHaveText('Conectado');
      await foto('10-tempo');
    });

    await contexto.close();
  }

  writeFileSync(resolve(SAIDA, 'relatorio.json'), JSON.stringify(relatorio, null, 2));
  console.log('RELATORIO_LAYOUT ' + JSON.stringify(relatorio, null, 2));
});
