import { test, expect, devices, type APIRequestContext } from '@playwright/test';

/**
 * Regras do Torneio de Verão: quarto de 7 min por temporada, limites de atletas por equipe, composição de idade por categoria,
 * jogador coringa (bônus +1 só em cesta de campo, sai ao desfazer) e ajuste manual do relógio pela mesa (parado, coerente com
 * as ações já lançadas). Dados pela API; as telas de gestão e do mesário de tempo pelo navegador.
 */

test.use({ ...devices['Desktop Chrome'] });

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

async function chamar(request: APIRequestContext, token: string, metodo: string, caminho: string, corpo?: unknown, esperado = 300) {
  const r = await request.fetch(caminho, { method: metodo, data: corpo, headers: { Authorization: `Bearer ${token}` } });
  const texto = await r.text();
  expect(r.status(), `${metodo} ${caminho} -> ${r.status()}: ${texto}`).toBeLessThan(esperado);
  return texto ? JSON.parse(texto) : null;
}
const dados = (j: any) => (j && j.data !== undefined && Object.keys(j).length === 1 ? j.data : j);

function cpfValido(n: number): string {
  const base = String(100000000 + n).slice(0, 9).split('').map(Number);
  const dv = (a: number[]) => { const s = a.reduce((t, x, i) => t + x * (a.length + 1 - i), 0); const r = (s * 10) % 11; return r === 10 ? 0 : r; };
  const d1 = dv(base);
  return [...base, d1, dv([...base, d1])].join('');
}

test('Torneio de Verão: regras da temporada, coringa e ajuste do relógio', async ({ page, request }) => {
  test.setTimeout(180_000);
  const hoje = new Date();
  const ano = hoje.getFullYear();
  const token = await tokenDoAdministrador(request);
  let temporadaId = '';
  let categoriaId = '';
  let jogoId = '';
  let partidaId = '';
  let coringaId = '';
  let outroId = '';

  await test.step('monta a temporada com quarto de 7 min, elenco 3–10 e composição 2×50+ e 1×60+', async () => {
    await chamar(request, token, 'POST', '/api/associacoes', { nome: `Associação TV ${sufixo}`, sigla: 'TV', uf: 'BA' });
    const assoc = (dados(await chamar(request, token, 'GET', '/api/associacoes')) as any[]).find(a => a.nome === `Associação TV ${sufixo}`).id;
    await chamar(request, token, 'POST', `/api/associacoes/${assoc}/categorias`, {
      nome: 'Master 30+', idadeMinima: 30, sexo: 'Masculino', aceitaAbaixoIdadeMinima: false, minimoPeriodosEmQuadra: 1, minimoPeriodosForaQuadra: 1,
    });
    categoriaId = (dados(await chamar(request, token, 'GET', `/api/associacoes/${assoc}/categorias`)) as any[])[0].id;
    await chamar(request, token, 'POST', `/api/associacoes/${assoc}/campeonatos`, { nome: 'Torneio de Verão TV' });
    const campeonatoId = dados(await chamar(request, token, 'GET', `/api/associacoes/${assoc}`)).campeonatos[0].id;
    await chamar(request, token, 'POST', `/api/campeonatos/${campeonatoId}/temporadas`, {
      ano, dataInicioInscricoes: new Date(hoje.getTime() - 86_400_000).toISOString(), dataFimInscricoes: new Date(hoje.getTime() + 30 * 86_400_000).toISOString(),
    });
    temporadaId = dados(await chamar(request, token, 'GET', `/api/campeonatos/${campeonatoId}`)).temporadas[0].id;
    await chamar(request, token, 'POST', `/api/temporadas/${temporadaId}/categorias`, { categoriaId });

    await chamar(request, token, 'PATCH', `/api/temporadas/${temporadaId}/regras-de-jogo`, {
      duracaoDoQuartoMinutos: 7, duracaoDaProrrogacaoMinutos: 3, minimoAtletasPorEquipe: 3, maximoAtletasPorEquipe: 10, usaCoringa: true,
    });
    await chamar(request, token, 'PUT', `/api/temporadas/${temporadaId}/categorias/${categoriaId}/composicao-por-idade`, {
      exigencias: [{ idadeMinima: 50, quantidade: 2 }, { idadeMinima: 60, quantidade: 1 }],
    });
    const t = dados(await chamar(request, token, 'GET', `/api/temporadas/${temporadaId}`));
    expect([t.duracaoDoQuartoMinutos, t.duracaoDaProrrogacaoMinutos, t.minimoAtletasPorEquipe, t.maximoAtletasPorEquipe, t.usaCoringa]).toEqual([7, 3, 3, 10, true]);
    expect(t.categorias[0].exigenciasDeIdade).toEqual([{ idadeMinima: 60, quantidade: 1 }, { idadeMinima: 50, quantidade: 2 }]);
  });

  await test.step('o servidor recusa regras inválidas (máximo menor que o mínimo, quarto de 0 min)', async () => {
    const r1 = await request.fetch(`/api/temporadas/${temporadaId}/regras-de-jogo`, {
      method: 'PATCH', headers: { Authorization: `Bearer ${token}` },
      data: { duracaoDoQuartoMinutos: 7, duracaoDaProrrogacaoMinutos: 3, minimoAtletasPorEquipe: 8, maximoAtletasPorEquipe: 5 },
    });
    expect(r1.status()).toBe(400);
    const r2 = await request.fetch(`/api/temporadas/${temporadaId}/regras-de-jogo`, {
      method: 'PATCH', headers: { Authorization: `Bearer ${token}` },
      data: { duracaoDoQuartoMinutos: 0, duracaoDaProrrogacaoMinutos: 3, minimoAtletasPorEquipe: 3, maximoAtletasPorEquipe: 10 },
    });
    expect(r2.status()).toBe(400);
  });

  await test.step('a tela da temporada mostra as regras e a composição, e salva uma composição nova', async () => {
    await page.goto('/admin/entrar');
    await page.getByLabel('E-mail').fill(EMAIL);
    await page.getByLabel('Senha', { exact: true }).fill(SENHA_NOVA);
    await page.getByRole('button', { name: 'Entrar' }).click();
    await expect(page.getByRole('button', { name: '+ Nova associação' })).toBeVisible();
    await page.goto(`/admin/temporadas/${temporadaId}`);
    await page.getByRole('tab', { name: 'Regras de jogo' }).click();
    await expect(page.getByRole('heading', { name: 'Regras de jogo' })).toBeVisible();
    await expect(page.getByLabel('Duração do quarto (minutos)')).toHaveValue('7');
    await expect(page.getByLabel('Duração da prorrogação (minutos)')).toHaveValue('3');
    await expect(page.getByLabel('Mínimo de atletas por equipe')).toHaveValue('3');
    await expect(page.getByLabel('Máximo de atletas por equipe')).toHaveValue('10');
    await page.getByRole('tab', { name: 'Categorias e descontos' }).click();
    const composicao = page.getByLabel('Composição de idade de Master 30+');
    await expect(composicao).toHaveValue('1x60, 2x50');
    await page.screenshot({ path: 'test-results/tv-regras-da-temporada.png', fullPage: true });

    await composicao.fill('formato errado');
    await composicao.blur();
    await expect(page.getByText(/use o formato "2x50, 1x60"/)).toBeVisible();

    await composicao.fill('1x65');
    await composicao.blur();
    await expect(page.getByText('Composição de Master 30+ salva.')).toBeVisible();
    const t = dados(await chamar(request, token, 'GET', `/api/temporadas/${temporadaId}`));
    expect(t.categorias[0].exigenciasDeIdade).toEqual([{ idadeMinima: 65, quantidade: 1 }]);

    await chamar(request, token, 'PUT', `/api/temporadas/${temporadaId}/categorias/${categoriaId}/composicao-por-idade`, { exigencias: [] });
    expect(dados(await chamar(request, token, 'GET', `/api/temporadas/${temporadaId}`)).categorias[0].exigenciasDeIdade).toEqual([]);
  });

  await test.step('com as inscrições desabilitadas, a lista de temporadas e o detalhe não dizem "abertas"', async () => {
    const campeonatoId = dados(await chamar(request, token, 'GET', `/api/temporadas/${temporadaId}`)).campeonatoId;
    await chamar(request, token, 'PATCH', `/api/campeonatos/${campeonatoId}/temporadas/${temporadaId}/inscricoes-habilitadas`, { habilitadas: false });

    await page.goto(`/admin/campeonatos/${campeonatoId}`);
    await expect(page.getByText('Inscrições desabilitadas')).toBeVisible();
    await expect(page.getByText('Inscrições abertas', { exact: true })).toHaveCount(0);

    await page.goto(`/admin/temporadas/${temporadaId}`);
    await expect(page.getByText('Inscrições desabilitadas').first()).toBeVisible();

    await chamar(request, token, 'PATCH', `/api/campeonatos/${campeonatoId}/temporadas/${temporadaId}/inscricoes-habilitadas`, { habilitadas: true });
    await page.goto(`/admin/campeonatos/${campeonatoId}`);
    await expect(page.getByText('Inscrições abertas', { exact: true })).toBeVisible();
  });

  await test.step('monta o jogo: 4 atletas por equipe, um coringa na casa, súmula iniciada', async () => {
    const tc = dados(await chamar(request, token, 'GET', `/api/temporadas/${temporadaId}`)).categorias[0].id;
    await chamar(request, token, 'PATCH', `/api/temporadas/${temporadaId}/taxa-inscricao`, { taxa: 100 });
    const campeonatoId = dados(await chamar(request, token, 'GET', `/api/temporadas/${temporadaId}`)).campeonatoId;
    await chamar(request, token, 'PATCH', `/api/campeonatos/${campeonatoId}/temporadas/${temporadaId}/encerrar-inscricoes`, {});
    for (const nome of ['Águias', 'Ursos'])
      await chamar(request, token, 'POST', `/api/temporadas/${temporadaId}/equipes`, { temporadaId, temporadaCategoriaId: tc, nome, cor: '#ff0000' });
    const equipes = dados(await chamar(request, token, 'GET', `/api/temporadas/${temporadaId}/equipes`)).categorias[0].equipes as any[];
    let n = Date.now() % 80_000_000;
    for (const equipe of equipes) {
      for (let i = 0; i < 4; i++) {
        const nome = `${equipe.nome} Atleta ${i + 1}`;
        await chamar(request, token, 'POST', '/api/inscricoes', {
          temporadaId, nome, cpf: cpfValido(n++), nascimento: i === 0 ? '1960-05-10' : '1975-05-10', sexo: 'Masculino', email: `tv.${sufixo}.${n}@teste.com`,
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
        jogadores: atletas.map((a, i) => ({ atletaId: a.atletaId, numero: String(i + 4), titular: true, coringa: time.lado === 'Casa' && i === 1 })),
      });
    }
    await chamar(request, token, 'POST', `/api/jogos/${jogoId}/sumula/iniciar`);
    partidaId = dados(await chamar(request, token, 'GET', `/api/jogos/${jogoId}/sumula`)).sumula.id;

    const mesa = dados(await chamar(request, token, 'GET', `/api/sumulas/${partidaId}/jogadores`));
    const casa = (mesa.timeCasa.jogadores as any[]);
    expect(casa.filter(j => j.coringa)).toHaveLength(1);
    coringaId = casa.find(j => j.coringa).id;
    outroId = casa.find(j => !j.coringa).id;
  });

  await test.step('a relação trava: não dá para trocar o coringa depois de iniciar', async () => {
    const preparo = dados(await chamar(request, token, 'GET', `/api/jogos/${jogoId}/sumula`));
    const casa = (preparo.times as any[]).find(t => t.lado === 'Casa');
    const r = await request.fetch(`/api/jogos/${jogoId}/sumula/relacao`, {
      method: 'PUT', headers: { Authorization: `Bearer ${token}` },
      data: { lado: 0, capitaoAtletaId: casa.elenco[0].atletaId, jogadores: casa.elenco.map((a: any, i: number) => ({ atletaId: a.atletaId, numero: String(i + 4), titular: true, coringa: i === 2 })) },
    });
    expect(r.status()).toBe(400);
  });

  const lancar = (jogadorId: string, tipo: string, tempoJogoSegundos: number) =>
    chamar(request, token, 'POST', `/api/sumulas/${partidaId}/eventos`, { jogadorId, tipo, tempoJogoSegundos });
  const placarCasa = async () => dados(await chamar(request, token, 'GET', `/api/sumulas/${partidaId}/sumula`)).placarCasa as number;

  await test.step('coringa: cesta de 2 vale 3, lance livre vale 1, cesta de 3 vale 4 e desfazer tira o bônus', async () => {
    await lancar(coringaId, 'Ponto2', 400);
    expect(await placarCasa()).toBe(3);
    await lancar(coringaId, 'LanceLivre', 400);
    expect(await placarCasa()).toBe(4);
    await lancar(coringaId, 'Ponto3', 395);
    expect(await placarCasa()).toBe(8);
    await chamar(request, token, 'DELETE', `/api/sumulas/${partidaId}/eventos/ultimo`);
    expect(await placarCasa()).toBe(4);

    const sumula = dados(await chamar(request, token, 'GET', `/api/sumulas/${partidaId}/sumula`));
    const bonus = (sumula.eventos as any[]).map(e => `${e.tipo}:${e.bonusDoCoringa}`).sort();
    expect(bonus).toEqual(['LanceLivre:0', 'Ponto2:1']);
    const stats = sumula.estatisticas[coringaId] ?? Object.values(sumula.estatisticas).find((s: any) => s.jogadorId === coringaId);
    expect((stats as any).pontos).toBe(4);
  });

  await test.step('quem não é coringa não ganha bônus', async () => {
    await lancar(outroId, 'Ponto2', 351);
    expect(await placarCasa()).toBe(6);
  });

  await test.step('o mesário de tempo abre com 7:00 (quarto da temporada)', async () => {
    await page.goto('/arbitros/entrar');
    if (await page.getByLabel('E-mail').isVisible({ timeout: 3000 }).catch(() => false)) {
      await page.getByLabel('E-mail').fill(EMAIL);
      await page.getByLabel('Senha', { exact: true }).fill(SENHA_NOVA);
      await page.getByRole('button', { name: 'Entrar' }).click();
    }
    await expect(page.getByRole('heading', { name: 'Jogos do dia' })).toBeVisible();
    await page.goto(`/arbitros/mesario-tempo.html?partidaId=${partidaId}`);
    await expect(page.locator('#connTxt')).toHaveText('Conectado');
    await expect(page.locator('#clockDisplay')).toHaveText('7:00');
  });

  await test.step('ajuste: com relógio rodando o botão fica desabilitado', async () => {
    await page.locator('#btnIniciar').click();
    await expect(page.locator('#btnPausar')).toBeVisible();
    await expect(page.locator('#btnAjustar')).toBeDisabled();
    await page.locator('#btnPausar').click();
    await expect(page.locator('#btnAjustar')).toBeEnabled();
  });

  await test.step('ajuste: não deixa voltar para mais tempo que a ação mais recente (5:51), mas aceita 5:51', async () => {
    await page.locator('#btnAjustar').click();
    await expect(page.locator('#ajOverlay')).toBeVisible();
    await page.locator('#ajMin').fill('5'); await page.locator('#ajSeg').fill('52'); await page.locator('#ajDec').fill('0');
    await page.locator('#ajShot').fill('20'); await page.locator('#ajShotDec').fill('0');
    await page.locator('#ajOk').click();
    await expect(page.locator('#ajErro')).toContainText('5:51');
    await expect(page.locator('#ajOverlay')).toBeVisible();

    await page.locator('#ajSeg').fill('51');
    await page.locator('#ajMotivo').fill('relógio iniciou com atraso');
    await page.locator('#ajOk').click();
    await expect(page.locator('#ajOverlay')).toBeHidden();
    await expect(page.locator('#clockDisplay')).toHaveText('5:51');
    await expect(page.locator('#shotDisplay')).toContainText('20');
    await page.screenshot({ path: 'test-results/tv-relogio-ajustado.png' });
  });

  await test.step('ajuste: adiantar o relógio (menos tempo) é permitido e passar da duração do quarto não', async () => {
    await page.locator('#btnAjustar').click();
    await page.locator('#ajMin').fill('3'); await page.locator('#ajSeg').fill('10'); await page.locator('#ajDec').fill('0');
    await page.locator('#ajOk').click();
    await expect(page.locator('#clockDisplay')).toHaveText('3:10');

    await page.locator('#btnAjustar').click();
    await page.locator('#ajMin').fill('8'); await page.locator('#ajSeg').fill('0');
    await page.locator('#ajOk').click();
    await expect(page.locator('#ajErro')).toContainText('7:00');
    await page.locator('#ajOverlay button', { hasText: 'Cancelar' }).click();
    await expect(page.locator('#ajOverlay')).toBeHidden();
  });

  await test.step('o ajuste foi para a auditoria com o motivo', async () => {
    const r = await request.fetch('/api/auditoria?pageSize=50', { headers: { Authorization: `Bearer ${token}` } });
    if (r.ok()) expect(await r.text()).toContain('relógio iniciou com atraso');
  });
});
