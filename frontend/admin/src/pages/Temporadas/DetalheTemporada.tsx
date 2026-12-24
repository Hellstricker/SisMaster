import { useCallback, useEffect, useMemo, useState } from 'react';
import { useNavigate, useParams } from 'react-router-dom';
import EscolhaDeCobranca from '../../components/EscolhaDeCobranca';
import Trilha from '../../components/Trilha/Trilha';
import { useTitulo } from '../../hooks/useTitulo';
import { useDialogo } from '../../components/Dialogo/Dialogo';
import { encerrarInscricoes, encerrarTemporada, iniciarTemporada, reabrirInscricoes } from '../../api/campeonatos';
import { type Categoria, obterCategoriasDaAssociacao } from '../../api/categorias';
import {
  type ResumoTemporada, type TemporadaDetalhe, type TipoDesconto,
  adicionarCategoria, alterarDatas, alterarInscricoesHabilitadas, configurarBonificacao, configurarIndicacao, definirDesconto,
  definirPublico,
  definirComposicaoPorIdade, definirParcelasNoCartao, definirPlanoDePagamento, definirRegrasDeAtraso, definirRegrasDeJogo, definirTaxaInscricao, definirValorCategoria, gerarCobrancas, obterResumo, obterTemporada, removerCategoria, removerDesconto,
} from '../../api/temporadas';
import DataInput, { dataValida, ddmmParaIso } from '../../components/DataInput/DataInput';
import { listarEquipesInscritas } from '../../api/equipesInscritas';
import { formatarData, formatarMoeda, paraNumero } from '../../utils/formatacao';
import styles from './DetalheTemporada.module.css';
import cartoes from '../../components/TabelaCartoes.module.css';

type Aba = 'andamento' | 'datas' | 'regras' | 'financeiro' | 'categorias';
const ABAS: { chave: Aba; rotulo: string }[] = [
  { chave: 'andamento', rotulo: 'Andamento' }, { chave: 'datas', rotulo: 'Datas e inscrições' }, { chave: 'regras', rotulo: 'Regras de jogo' },
  { chave: 'financeiro', rotulo: 'Financeiro' }, { chave: 'categorias', rotulo: 'Categorias e descontos' },
];
type Status = 'InscricoesAbertas' | 'InscricoesEncerradas' | 'EmAndamento' | 'Encerrada';
const ORDEM: Status[] = ['InscricoesAbertas', 'InscricoesEncerradas', 'EmAndamento', 'Encerrada'];
const ROTULO: Record<Status, string> = {
  InscricoesAbertas: 'Inscrições abertas',
  InscricoesEncerradas: 'Inscrições encerradas',
  EmAndamento: 'Em andamento',
  Encerrada: 'Encerrada',
};
const PILL: Record<Status, string> = {
  InscricoesAbertas: styles.pillAberta,
  InscricoesEncerradas: styles.pillEncerradaInsc,
  EmAndamento: styles.pillEmAndamento,
  Encerrada: styles.pillEncerrada,
};
const PROXIMO: Partial<Record<Status, string>> = {
  InscricoesAbertas: 'Encerrar inscrições',
  InscricoesEncerradas: 'Iniciar temporada',
  EmAndamento: 'Encerrar temporada',
};

type Nivel = 'ok' | 'aviso' | 'bloqueio';
interface Condicao { nivel: Nivel; texto: string }

const isoParaDdmm = (iso: string | null | undefined) => (iso ? formatarData(iso) : '');
const dinheiro = (v: number | null) => (v == null ? '' : v.toFixed(2).replace('.', ','));

type Modal = 'avanco' | 'reabrir' | 'recalcular' | 'categoria' | 'desconto' | null;

/** "2x50, 1x60" = 2 atletas com 50+ e 1 com 60+ (da maior idade para a menor, como o servidor guarda). */
function textoDeComposicao(ex: { idadeMinima: number; quantidade: number }[] | undefined) {
  return (ex ?? []).map(e => `${e.quantidade}x${e.idadeMinima}`).join(', ');
}

export default function DetalheTemporada() {
  const { confirmar } = useDialogo();
  const { id } = useParams<{ id: string }>();
  const navigate = useNavigate();

  const [temporada, setTemporada] = useState<TemporadaDetalhe | null>(null);
  useTitulo(temporada?.campeonatoNome, temporada && `Temporada ${temporada.ano}`);
  const [resumo, setResumo] = useState<ResumoTemporada | null>(null);
  /** Torneio aberto: quantas equipes foram inscritas pelo site e quantas esperam a diretoria. */
  const [equipesInscritas, setEquipesInscritas] = useState<{ total: number; pendentes: number } | null>(null);
  const [loading, setLoading] = useState(true);
  const [erro, setErro] = useState('');
  const [aviso, setAviso] = useState<{ tipo: 'ok' | 'erro'; texto: string } | null>(null);
  const [salvando, setSalvando] = useState(false);
  const [modal, setModal] = useState<Modal>(null);
  const [aba, setAba] = useState<Aba>('andamento');
  const [aRemover, setARemover] = useState<{ categoriaId: string; nome: string } | null>(null);

  // campos editáveis
  const [datas, setDatas] = useState({ inscIni: '', inscFim: '', compIni: '', compFim: '', referencia: '' });
  const [erroDatas, setErroDatas] = useState('');
  const [taxa, setTaxa] = useState('');
  const [planoMes, setPlanoMes] = useState('');
  const [planoN, setPlanoN] = useState('');
  const [planoDia, setPlanoDia] = useState('');
  const [parcTorneio, setParcTorneio] = useState('');   // '' = usar o padrão da associação
  const [parcCustos, setParcCustos] = useState('');
  const [avisoJogos, setAvisoJogos] = useState(true);
  const [avisoDias, setAvisoDias] = useState('30');
  const [bonif, setBonif] = useState('');
  const [indicLigada, setIndicLigada] = useState(false);
  const [indicPct, setIndicPct] = useState('10');
  const [indicTeto, setIndicTeto] = useState('30');
  const [quarto, setQuarto] = useState('10');
  const [usaCoringa, setUsaCoringa] = useState(false);
  const [prorrog, setProrrog] = useState('5');
  const [minAtl, setMinAtl] = useState('5');
  const [maxAtl, setMaxAtl] = useState('15');
  const [valores, setValores] = useState<Record<string, string>>({});
  const [composicoes, setComposicoes] = useState<Record<string, string>>({});

  // modais
  const [catalogo, setCatalogo] = useState<Categoria[]>([]);
  const [novaCat, setNovaCat] = useState('');
  const [desc, setDesc] = useState<{ ids: string[]; tipo: TipoDesconto; valor: string }>({ ids: [], tipo: 'Percentual', valor: '' });
  const [erroModal, setErroModal] = useState('');

  const carregar = useCallback(async () => {
    if (!id) return;
    try {
      const [t, r] = await Promise.all([obterTemporada(id), obterResumo(id)]);
      setTemporada(t);
      setResumo(r);
      if (t.publico === 'Aberto') {
        const e = await listarEquipesInscritas(t.id).catch(() => null);
        setEquipesInscritas(e ? { total: e.equipes.length, pendentes: e.equipes.filter(x => x.situacao === 'EmAnalise' || x.situacao === 'AguardandoConfirmacoes').length } : null);
      } else setEquipesInscritas(null);
      setDatas({ inscIni: isoParaDdmm(t.dataInicioInscricoes), inscFim: isoParaDdmm(t.dataFimInscricoes), compIni: isoParaDdmm(t.dataInicioCompeticao), compFim: isoParaDdmm(t.dataFimCompeticao), referencia: isoParaDdmm(t.dataDeReferenciaDaIdade) });
      setTaxa(dinheiro(t.taxaInscricao));
      setPlanoMes(t.planoPrimeiraParcela ? t.planoPrimeiraParcela.slice(5, 7) + '/' + t.planoPrimeiraParcela.slice(0, 4) : '');
      setPlanoN(t.planoNumeroParcelas ? String(t.planoNumeroParcelas) : '');
      setPlanoDia(t.planoDiaVencimento ? String(t.planoDiaVencimento) : '');
      setParcTorneio(t.parcelasNoCartaoTorneio ? String(t.parcelasNoCartaoTorneio) : '');
      setParcCustos(t.parcelasNoCartaoCustosFinais ? String(t.parcelasNoCartaoCustosFinais) : '');
      setAvisoJogos(t.avisoDeAtrasoNosJogos);
      setAvisoDias(String(t.avisoDeAtrasoDias));
      setIndicLigada((t.indicacaoPercentual ?? 0) > 0);
      setIndicPct(String(t.indicacaoPercentual ?? 10).replace('.', ','));
      setIndicTeto(String(t.indicacaoLimitePercentual ?? 30).replace('.', ','));
      setQuarto(String(t.duracaoDoQuartoMinutos ?? 10));
      setUsaCoringa(t.usaCoringa === true);
      setProrrog(String(t.duracaoDaProrrogacaoMinutos ?? 5));
      setMinAtl(String(t.minimoAtletasPorEquipe ?? 5));
      setMaxAtl(String(t.maximoAtletasPorEquipe ?? 15));
      setBonif(String(t.valorBonificacaoPorAtleta ?? 0).replace('.', ','));
      setValores(Object.fromEntries(t.categorias.map(c => [c.categoriaId, dinheiro(c.valor)])));
      setComposicoes(Object.fromEntries(t.categorias.map(c => [c.categoriaId, textoDeComposicao(c.exigenciasDeIdade)])));
      setErro('');
    } catch {
      setErro('Não foi possível carregar a temporada.');
    } finally {
      setLoading(false);
    }
  }, [id]);

  useEffect(() => { void carregar(); }, [carregar]);

  /** Executa uma ação, mostra o resultado e recarrega os números. */
  async function executar(acao: () => Promise<void>, sucesso: string) {
    setSalvando(true);
    setAviso(null);
    try {
      await acao();
      setAviso({ tipo: 'ok', texto: sucesso });
      await carregar();
      return true;
    } catch (e) {
      setAviso({ tipo: 'erro', texto: e instanceof Error ? e.message : 'Não foi possível concluir a ação.' });
      return false;
    } finally {
      setSalvando(false);
    }
  }

  const status = (temporada?.status ?? 'InscricoesAbertas') as Status;
  const encerrada = status === 'Encerrada';

  const condicoes = useMemo<Condicao[]>(() => {
    if (!temporada || !resumo) return [];
    const cats = temporada.categorias;
    const lista: Condicao[] = [];
    if (status === 'InscricoesAbertas') {
      lista.push(resumo.pedidosPendentes === 0
        ? { nivel: 'ok', texto: 'Nenhum pedido de inscrição pendente.' }
        : { nivel: 'aviso', texto: `${resumo.pedidosPendentes} pedidos pendentes de análise. Aprove ou recuse antes de encerrar.` });
      lista.push(cats.length > 0
        ? { nivel: 'ok', texto: `${cats.length} ${cats.length === 1 ? 'categoria' : 'categorias'} na temporada.` }
        : { nivel: 'bloqueio', texto: 'Adicione ao menos uma categoria.' });
    } else if (status === 'InscricoesEncerradas') {
      const semValor = cats.filter(c => c.valor == null);
      lista.push(semValor.length === 0
        ? { nivel: 'ok', texto: 'Valor definido em todas as categorias.' }
        : { nivel: 'aviso', texto: `Falta o valor de: ${semValor.map(c => c.nome).join(', ')}.` });
      lista.push(resumo.cobranca.geradaEm
        ? { nivel: 'ok', texto: 'Cobranças geradas.' }
        : { nivel: 'aviso', texto: 'Cobranças ainda não geradas.' });
      lista.push(temporada.categorias.length > 0 && resumo.jogosTotal > 0
        ? { nivel: 'ok', texto: 'Tabela de jogos gerada.' }
        : { nivel: 'bloqueio', texto: 'Gere a tabela de jogos (equipes e fases) antes de iniciar.' });
    } else if (status === 'EmAndamento') {
      lista.push(resumo.jogosEmAberto === 0
        ? { nivel: 'ok', texto: 'Todos os jogos estão encerrados.' }
        : { nivel: 'bloqueio', texto: `${resumo.jogosEmAberto} ${resumo.jogosEmAberto === 1 ? 'jogo ainda agendado ou em andamento' : 'jogos ainda agendados ou em andamento'}.` });
      lista.push({ nivel: 'aviso', texto: 'Encerrar fecha a temporada: valores, equipes e fases deixam de poder ser alterados.' });
    }
    return lista;
  }, [temporada, resumo, status]);

  const bloqueado = condicoes.some(c => c.nivel === 'bloqueio');

  async function avancar() {
    if (!temporada) return;
    const { campeonatoId, id: tid } = temporada;
    const acao = status === 'InscricoesAbertas' ? () => encerrarInscricoes(campeonatoId, tid)
      : status === 'InscricoesEncerradas' ? () => iniciarTemporada(campeonatoId, tid)
        : () => encerrarTemporada(campeonatoId, tid);
    setModal(null);
    await executar(acao, `Situação alterada: ${PROXIMO[status]}.`);
  }

  function salvarDatas() {
    if (!temporada) return;
    setErroDatas('');
    if (!dataValida(datas.inscIni) || !dataValida(datas.inscFim)) return setErroDatas('Informe as duas datas das inscrições (DD/MM/AAAA).');
    if (ddmmParaIso(datas.inscFim) <= ddmmParaIso(datas.inscIni)) return setErroDatas('O fim das inscrições deve ser depois do início.');
    if (datas.compIni && !dataValida(datas.compIni)) return setErroDatas('Início da competição inválido (DD/MM/AAAA).');
    if (datas.compFim && !dataValida(datas.compFim)) return setErroDatas('Fim da competição inválido (DD/MM/AAAA).');
    if (dataValida(datas.compIni) && dataValida(datas.compFim) && ddmmParaIso(datas.compFim) < ddmmParaIso(datas.compIni))
      return setErroDatas('O fim da competição não pode ser antes do início.');
    if (datas.referencia && !dataValida(datas.referencia)) return setErroDatas('Data de referência da idade inválida (DD/MM/AAAA).');
    const corpo = {
      dataInicioInscricoes: ddmmParaIso(datas.inscIni),
      dataFimInscricoes: ddmmParaIso(datas.inscFim),
      dataInicioCompeticao: dataValida(datas.compIni) ? ddmmParaIso(datas.compIni) : undefined,
      dataFimCompeticao: dataValida(datas.compFim) ? ddmmParaIso(datas.compFim) : undefined,
      dataDeReferenciaDaIdade: dataValida(datas.referencia) ? ddmmParaIso(datas.referencia) : undefined,
    };
    void executar(async () => {
      try {
        await alterarDatas(temporada.id, corpo);
      } catch (e) {
        const m = e instanceof Error ? e.message : '';
        if (!m.includes('CONFIRMAR:')) throw e;
        if (!(await confirmar({ titulo: 'Confirmar alteração', mensagem: m.replace(/^.*CONFIRMAR:\s*/, ''), confirmar: 'Confirmar' }))) throw new Error('Alteração cancelada.');
        await alterarDatas(temporada.id, { ...corpo, confirmar: true });
      }
    }, 'Datas salvas.');
  }

  function salvarTaxa() {
    if (!temporada) return;
    const n = taxa.trim() === '' ? null : paraNumero(taxa);
    if (n !== null && (Number.isNaN(n) || n < 0)) return setAviso({ tipo: 'erro', texto: 'Informe um valor válido para a taxa.' });
    void executar(() => definirTaxaInscricao(temporada.id, n), 'Taxa salva.');
  }

  function salvarPlano() {
    if (!temporada) return;
    const vazio = !planoMes.trim() && !planoN.trim() && !planoDia.trim();
    if (vazio) return void executar(() => definirPlanoDePagamento(temporada.id, { primeiraParcela: null, numeroParcelas: null, diaVencimento: null }), 'Plano de pagamento removido.');
    const m = /^(\d{1,2})\/(\d{4})$/.exec(planoMes.trim());
    const n = Number(planoN);
    const d = Number(planoDia);
    if (!m || Number(m[1]) < 1 || Number(m[1]) > 12) return setAviso({ tipo: 'erro', texto: 'Informe o mês da primeira parcela como mm/aaaa (ex.: 03/2027).' });
    if (!Number.isInteger(n) || n < 1 || n > 24) return setAviso({ tipo: 'erro', texto: 'O número de parcelas deve ficar entre 1 e 24.' });
    if (!Number.isInteger(d) || d < 1 || d > 28) return setAviso({ tipo: 'erro', texto: 'O dia do vencimento deve ficar entre 1 e 28.' });
    void executar(() => definirPlanoDePagamento(temporada.id, { primeiraParcela: `${m[2]}-${m[1].padStart(2, '0')}`, numeroParcelas: n, diaVencimento: d }), 'Plano de pagamento salvo.');
  }

  function salvarParcelasNoCartao() {
    if (!temporada) return;
    void executar(() => definirParcelasNoCartao(temporada.id, { torneio: parcTorneio ? Number(parcTorneio) : null, custosFinais: parcCustos ? Number(parcCustos) : null }), 'Parcelas no cartão salvas.');
  }

  function salvarRegrasDeAtraso() {
    if (!temporada) return;
    const d = Number(avisoDias);
    if (!Number.isInteger(d) || d < 1 || d > 365) return setAviso({ tipo: 'erro', texto: 'O aviso nos jogos vale de 1 a 365 dias de atraso.' });
    void executar(() => definirRegrasDeAtraso(temporada.id, { avisoDeAtrasoNosJogos: avisoJogos, avisoDeAtrasoDias: d }), 'Aviso de atraso salvo.');
  }

  function salvarIndicacao() {
    if (!temporada) return;
    if (!indicLigada) return void executar(() => configurarIndicacao(temporada.id, null, null), 'Desconto por indicação desligado.');
    const pct = paraNumero(indicPct), teto = paraNumero(indicTeto);
    if (Number.isNaN(pct) || pct <= 0 || pct > 100) return setAviso({ tipo: 'erro', texto: 'Informe o desconto por indicação (de 0,01 a 100%).' });
    if (Number.isNaN(teto) || teto <= 0 || teto > 100 || teto < pct)
      return setAviso({ tipo: 'erro', texto: 'Informe o desconto máximo (até 100%, não menor que o de uma indicação).' });
    void executar(() => configurarIndicacao(temporada.id, pct, teto), 'Desconto por indicação salvo.');
  }

  function salvarRegrasDeJogo() {
    if (!temporada) return;
    const q = Number(quarto), p = Number(prorrog), mi = Number(minAtl), ma = Number(maxAtl);
    if (!Number.isInteger(mi) || !Number.isInteger(ma) || mi < 1 || ma > 30 || ma < mi)
      return setAviso({ tipo: 'erro', texto: 'Informe o mínimo e o máximo de atletas por equipe (de 1 a 30, máximo não menor que o mínimo).' });
    if (!Number.isInteger(q) || q < 1 || q > 20 || !Number.isInteger(p) || p < 1 || p > 20)
      return setAviso({ tipo: 'erro', texto: 'Informe as durações em minutos inteiros, de 1 a 20.' });
    void executar(() => definirRegrasDeJogo(temporada.id, q, p, mi, ma, usaCoringa), 'Regras de jogo salvas.');
  }

  function salvarBonificacao() {
    if (!temporada) return;
    const n = bonif.trim() === '' ? 0 : paraNumero(bonif);
    if (Number.isNaN(n) || n < 0) return setAviso({ tipo: 'erro', texto: 'Informe um valor válido para a bonificação.' });
    void executar(() => configurarBonificacao(temporada.campeonatoId, temporada.id, n), 'Bonificação salva.');
  }

  function salvarValor(categoriaId: string, nome: string, atual: number | null) {
    if (!temporada) return;
    const texto = valores[categoriaId] ?? '';
    const n = texto.trim() === '' ? null : paraNumero(texto);
    if (n !== null && (Number.isNaN(n) || n < 0)) return setAviso({ tipo: 'erro', texto: `Valor inválido para ${nome}.` });
    if (n === atual) return;
    void executar(() => definirValorCategoria(temporada.id, categoriaId, n), `Valor de ${nome} salvo.`);
  }

  function salvarComposicao(categoriaId: string, nome: string, atual: string) {
    if (!temporada) return;
    const texto = composicoes[categoriaId] ?? '';
    if (texto.trim() === atual) return;
    const exigencias: { idadeMinima: number; quantidade: number }[] = [];
    for (const parte of texto.split(',').map(p => p.trim()).filter(Boolean)) {
      const m = /^(\d+)\s*[x×]\s*(\d+)$/i.exec(parte);
      if (!m) return setAviso({ tipo: 'erro', texto: `Composição de ${nome}: use o formato "2x50, 1x60" (quantidade x idade).` });
      exigencias.push({ quantidade: Number(m[1]), idadeMinima: Number(m[2]) });
    }
    void executar(() => definirComposicaoPorIdade(temporada.id, categoriaId, exigencias), `Composição de ${nome} salva.`);
  }

  async function abrirNovaCategoria() {
    if (!temporada) return;
    setNovaCat('');
    setErroModal('');
    setModal('categoria');
    obterCategoriasDaAssociacao(temporada.associacaoId).then(setCatalogo).catch(() => setCatalogo([]));
  }

  async function confirmarNovaCategoria() {
    if (!temporada) return;
    if (!novaCat) return setErroModal('Selecione uma categoria.');
    setSalvando(true);
    try {
      await adicionarCategoria(temporada.id, { categoriaId: novaCat });
      setModal(null);
      setAviso({ tipo: 'ok', texto: 'Categoria adicionada.' });
      await carregar();
    } catch (e) {
      setErroModal(e instanceof Error ? e.message : 'Erro ao adicionar categoria.');
    } finally {
      setSalvando(false);
    }
  }

  async function confirmarRemocao() {
    if (!temporada || !aRemover) return;
    const alvo = aRemover;
    setARemover(null);
    await executar(() => removerCategoria(temporada.id, alvo.categoriaId), 'Categoria removida.');
  }

  function abrirDesconto() {
    setDesc({ ids: [], tipo: 'Percentual', valor: '' });
    setErroModal('');
    setModal('desconto');
  }

  async function salvarDesconto() {
    if (!temporada) return;
    const v = paraNumero(desc.valor);
    if (desc.ids.length < 2) return setErroModal('Marque ao menos 2 categorias.');
    if (!(v > 0)) return setErroModal('Informe um valor maior que zero.');
    if (desc.tipo === 'Percentual' && v > 100) return setErroModal('O percentual não pode passar de 100%.');
    setSalvando(true);
    try {
      await definirDesconto(temporada.id, { temporadaCategoriaIds: desc.ids, tipo: desc.tipo, valor: v });
      setModal(null);
      setAviso({ tipo: 'ok', texto: 'Desconto salvo.' });
      await carregar();
    } catch (e) {
      setErroModal(e instanceof Error ? e.message : 'Erro ao salvar o desconto.');
    } finally {
      setSalvando(false);
    }
  }

  if (loading) return <div className={styles.page}><p className={styles.info}>Carregando...</p></div>;
  if (erro || !temporada || !resumo) return <div className={styles.page}><p className={styles.erroGlobal}>{erro || 'Temporada não encontrada.'}</p></div>;

  const habilitadas = temporada.inscricoesHabilitadas;
  const cobranca = resumo.cobranca;
  const cobrancaGerada = cobranca.geradaEm != null;
  const faltaValor = temporada.categorias.some(c => c.valor == null);

  // Abas com edição ainda não salva: comparam o que está na tela com o que veio do servidor (ponto laranja na aba).
  const t0 = temporada;
  const mesPlano = t0.planoPrimeiraParcela ? t0.planoPrimeiraParcela.slice(5, 7) + '/' + t0.planoPrimeiraParcela.slice(0, 4) : '';
  const sujas: Record<Aba, boolean> = {
    andamento: false,
    datas: datas.inscIni !== isoParaDdmm(t0.dataInicioInscricoes) || datas.inscFim !== isoParaDdmm(t0.dataFimInscricoes)
      || datas.compIni !== isoParaDdmm(t0.dataInicioCompeticao) || datas.compFim !== isoParaDdmm(t0.dataFimCompeticao)
      || datas.referencia !== isoParaDdmm(t0.dataDeReferenciaDaIdade),
    regras: quarto !== String(t0.duracaoDoQuartoMinutos ?? 10) || prorrog !== String(t0.duracaoDaProrrogacaoMinutos ?? 5)
      || minAtl !== String(t0.minimoAtletasPorEquipe ?? 5) || maxAtl !== String(t0.maximoAtletasPorEquipe ?? 15) || usaCoringa !== (t0.usaCoringa === true),
    financeiro: taxa !== dinheiro(t0.taxaInscricao) || planoMes !== mesPlano || planoN !== (t0.planoNumeroParcelas ? String(t0.planoNumeroParcelas) : '')
      || planoDia !== (t0.planoDiaVencimento ? String(t0.planoDiaVencimento) : '')
      || parcTorneio !== (t0.parcelasNoCartaoTorneio ? String(t0.parcelasNoCartaoTorneio) : '') || parcCustos !== (t0.parcelasNoCartaoCustosFinais ? String(t0.parcelasNoCartaoCustosFinais) : '')
      || avisoJogos !== t0.avisoDeAtrasoNosJogos || avisoDias !== String(t0.avisoDeAtrasoDias)
      || bonif !== String(t0.valorBonificacaoPorAtleta ?? 0).replace('.', ',') || indicLigada !== ((t0.indicacaoPercentual ?? 0) > 0)
      || (indicLigada && (indicPct !== String(t0.indicacaoPercentual ?? 10).replace('.', ',') || indicTeto !== String(t0.indicacaoLimitePercentual ?? 30).replace('.', ','))),
    categorias: t0.categorias.some(c => (valores[c.categoriaId] ?? '') !== dinheiro(c.valor) || (composicoes[c.categoriaId] ?? '') !== textoDeComposicao(c.exigenciasDeIdade)),
    };
  const catsDisponiveis = catalogo.filter(c => !temporada.categorias.some(tc => tc.categoriaId === c.id));
  const indice = ORDEM.indexOf(status);

  const alternarInscricoes = () => {
    if (encerrada) return;
    void executar(
      () => alterarInscricoesHabilitadas(temporada.campeonatoId, temporada.id, !habilitadas),
      habilitadas ? 'Inscrições desabilitadas.' : 'Inscrições habilitadas.');
  };

  const tiles: { n: number; rotulo: string; chip: [string, string]; ir: string }[] = [
    { n: resumo.fichas, rotulo: 'Fichas de inscrição', ir: `/temporadas/${temporada.id}/inscricoes`,
      chip: resumo.pedidosPendentes > 0 ? [`${resumo.pedidosPendentes} pendentes`, styles.miniAviso] : ['em dia', styles.miniOk] },
    ...(equipesInscritas ? [{ n: equipesInscritas.total, rotulo: 'Equipes inscritas', ir: `/temporadas/${temporada.id}/equipes-inscritas`,
      chip: (equipesInscritas.pendentes > 0 ? [`${equipesInscritas.pendentes} para analisar`, styles.miniAviso] : ['em dia', styles.miniOk]) as [string, string] }] : []),
    { n: resumo.equipes, rotulo: 'Equipes', ir: `/temporadas/${temporada.id}/equipes`,
      chip: status === 'InscricoesAbertas' ? ['após encerrar inscrições', ''] : resumo.equipes > 0 ? ['formadas', styles.miniOk] : ['a formar', styles.miniAviso] },
    { n: resumo.fases, rotulo: 'Fases', ir: `/temporadas/${temporada.id}/fases`,
      chip: resumo.jogosTotal > 0 ? ['cadastro encerrado', styles.miniOk] : ['em montagem', ''] },
    { n: resumo.jogosTotal, rotulo: 'Jogos', ir: `/temporadas/${temporada.id}/jogos`,
      chip: resumo.jogosTotal === 0 ? ['tabela não gerada', '']
        : resumo.jogosEmAberto > 0 ? [`${resumo.jogosTotal - resumo.jogosEmAberto} encerrados`, styles.miniInfo] : ['todos encerrados', styles.miniOk] },
  ];

  return (
    <div className={styles.page}>
      <div className={styles.topbar}>
        <button className={styles.btnVoltar} onClick={() => navigate(`/campeonatos/${temporada.campeonatoId}`)}>‹ Voltar</button>
      </div>
      <Trilha passos={[
        { rotulo: 'Associação', para: `/associacoes/${temporada.associacaoId}` },
        { rotulo: temporada.campeonatoNome ?? 'Campeonato', para: `/campeonatos/${temporada.campeonatoId}` },
        { rotulo: `Temporada ${temporada.ano}`, para: `/temporadas/${temporada.id}` },
        { rotulo: 'Configuração' },
      ]} />

      {aviso && (
        <div className={`${styles.faixa} ${aviso.tipo === 'ok' ? styles.faixaOk : styles.faixaErro}`} role={aviso.tipo === 'ok' ? 'status' : 'alert'}>
          {aviso.texto}
        </div>
      )}

      {/* Ciclo de vida */}
      <div className={styles.card}>
        <div className={styles.cardHeader}>
          <div>
            <h1 className={styles.titulo}>Temporada {temporada.ano}{temporada.periodoNome ? ` · período ${temporada.periodoNome}` : ''}</h1>
            <p className={styles.datas}>
              Inscrições: {formatarData(temporada.dataInicioInscricoes)} – {formatarData(temporada.dataFimInscricoes)}
              {temporada.dataInicioCompeticao && ` · Competição: ${formatarData(temporada.dataInicioCompeticao)}${temporada.dataFimCompeticao ? ` – ${formatarData(temporada.dataFimCompeticao)}` : ''}`}
            </p>
          </div>
          <div style={{ display: 'flex', gap: 8, alignItems: 'center', flexWrap: 'wrap' }}>
            <button className={styles.btnSecondary} onClick={() => navigate(`/temporadas/${temporada.id}/financeiro`)}>💰 Financeiro</button>
            {status === 'InscricoesAbertas' && !habilitadas
              ? <span className={`${styles.pill} ${styles.pillEncerradaInsc}`} title="Novas fichas não são aceitas">Inscrições desabilitadas</span>
              : <span className={`${styles.pill} ${PILL[status]}`}>{ROTULO[status]}</span>}
          </div>
        </div>

        <div className={styles.steps}>
          {ORDEM.map((s, k) => (
            <div key={s} data-n={k + 1} className={`${styles.step} ${k < indice ? styles.stepFeita : k === indice ? styles.stepAgora : ''}`}>{ROTULO[s]}</div>
          ))}
        </div>
        {status === 'InscricoesAbertas' && !habilitadas && (
          <p className={styles.dica} style={{ marginTop: 6 }}>Etapa: inscrições abertas · novas fichas não estão sendo aceitas (interruptor "Inscrições" desligado).</p>
        )}

        {encerrada ? (
          <div className={`${styles.faixa} ${styles.faixaInfo}`}>Temporada encerrada. Nada mais pode ser alterado; o histórico fica disponível para consulta.</div>
        ) : (
          <div className={styles.avanco}>
            <div className={styles.avancoLista}>
              <h3 className={styles.h3}>Antes de avançar</h3>
              <ul className={styles.check}>
                {condicoes.map((c, i) => (
                  <li key={i}>
                    <span className={`${styles.icone} ${c.nivel === 'ok' ? styles.iconeOk : c.nivel === 'bloqueio' ? styles.iconeBloqueio : styles.iconeAviso}`}>
                      {c.nivel === 'ok' ? '✓' : c.nivel === 'bloqueio' ? '✕' : '!'}
                    </span>
                    <span>{c.texto}{c.nivel !== 'ok' && <span className={styles.etiqueta}>({c.nivel === 'bloqueio' ? 'bloqueia' : 'aviso'})</span>}</span>
                  </li>
                ))}
              </ul>
            </div>
            <div className={styles.avancoBotao}>
              <button className={styles.btnPrimary} disabled={bloqueado || salvando} onClick={() => setModal('avanco')}>{PROXIMO[status]}</button>
              {bloqueado && <span className={styles.dica}>Resolva os itens que bloqueiam.</span>}
              {status === 'InscricoesEncerradas' && (
                <button className={styles.btnSecondary} disabled={salvando} onClick={() => setModal('reabrir')}
                  title="Volta a aceitar fichas pelo site. Só vale antes de gerar a tabela de jogos.">Reabrir inscrições</button>
              )}
            </div>
          </div>
        )}
      </div>

      <div className={styles.abas} role="tablist" aria-label="Seções da temporada">
        {ABAS.map(a => (
          <button key={a.chave} role="tab" aria-selected={aba === a.chave} className={`${styles.aba} ${aba === a.chave ? styles.abaOn : ''}`} onClick={() => setAba(a.chave)}>
            {a.rotulo}
            {sujas[a.chave] && <span className={styles.abaPonto} title="Há alterações não salvas nesta aba" aria-label="alterações não salvas">•</span>}
          </button>
        ))}
      </div>

      {aba === 'andamento' && (
      <div className={styles.card}>
        <div className={styles.sectionHeader}>
          <div><h2 className={styles.h2}>Andamento</h2><p className={styles.dica}>Cada bloco abre a tela daquela etapa.</p></div>
        </div>
        <div className={styles.tiles}>
          {tiles.map(t => (
            <button key={t.rotulo} className={styles.tile} onClick={() => navigate(t.ir)}>
              <span className={styles.tileN}>{t.n}</span>
              <span className={styles.tileL}>{t.rotulo}</span>
              <span className={styles.tileS}><span className={`${styles.mini} ${t.chip[1]}`}>{t.chip[0]}</span></span>
            </button>
          ))}
        </div>
      </div>
      )}

      {aba === 'datas' && (
        <div className={styles.card}>
          <div className={styles.sectionHeader}>
            <div><h2 className={styles.h2}>Datas e inscrições</h2><p className={styles.dica}>As datas da competição são opcionais.</p></div>
          </div>
          <div className={styles.linha}>
            <div className={styles.field}><label htmlFor="d-ii">Início das inscrições</label><DataInput id="d-ii" anoMin={2000} anoMax={2100} value={datas.inscIni} onChange={v => setDatas(d => ({ ...d, inscIni: v }))} /></div>
            <div className={styles.field}><label htmlFor="d-if">Fim das inscrições</label><DataInput id="d-if" anoMin={2000} anoMax={2100} value={datas.inscFim} onChange={v => setDatas(d => ({ ...d, inscFim: v }))} /></div>
          </div>
          <div className={styles.linha}>
            <div className={styles.field}><label htmlFor="d-ci">Início da competição <small>(opcional)</small></label><DataInput id="d-ci" anoMin={2000} anoMax={2100} value={datas.compIni} onChange={v => setDatas(d => ({ ...d, compIni: v }))} /></div>
            <div className={styles.field}><label htmlFor="d-cf">Fim da competição <small>(opcional)</small></label><DataInput id="d-cf" anoMin={2000} anoMax={2100} value={datas.compFim} onChange={v => setDatas(d => ({ ...d, compFim: v }))} /></div>
          </div>
          <div className={styles.linha}>
            <div className={styles.field}><label htmlFor="d-ref">Data de referência da idade</label><DataInput id="d-ref" anoMin={2000} anoMax={2100} value={datas.referencia} onChange={v => setDatas(d => ({ ...d, referencia: v }))} /><small>A idade dos atletas é a completa nesta data.</small></div>
          </div>
          {erroDatas && <p className={styles.fieldErro}>{erroDatas}</p>}
          <button className={styles.btnSecondary} onClick={salvarDatas} disabled={encerrada || salvando}>Salvar datas</button>

          <div className={styles.field} style={{ marginTop: 16 }}>
            <label htmlFor="t-publico">Público do campeonato</label>
            <select id="t-publico" className={styles.select} value={temporada.publico} disabled={encerrada || salvando}
              onChange={e => void executar(() => definirPublico(temporada.id, e.target.value as 'Associados' | 'Aberto'),
                e.target.value === 'Aberto' ? 'Campeonato aberto: qualquer pessoa pode se inscrever e participar não cria vínculo de associado.' : 'Só associados: a inscrição efetivada cria o vínculo de associado na temporada.')}>
              <option value="Associados">Só associados</option>
              <option value="Aberto">Aberto (qualquer pessoa)</option>
            </select>
            <small className={styles.dica}>Em campeonato aberto, o site oferece a inscrição de equipe e a individual, e participar <b>não torna a pessoa associada</b>.</small>
          </div>

          <div className={styles.switch} style={{ marginTop: 16 }}>
            <button className={`${styles.sw} ${habilitadas ? styles.swOn : ''}`} onClick={alternarInscricoes}
              disabled={encerrada || salvando || (!habilitadas && cobrancaGerada)} aria-label="Habilitar inscrições" aria-pressed={habilitadas}
              title={!habilitadas && cobrancaGerada ? 'Com as cobranças geradas não é possível reabrir as inscrições' : ''} />
            <div className={styles.switchTexto}>
              <b>{habilitadas ? 'Inscrições habilitadas' : 'Inscrições desabilitadas'}</b>
              <span className={styles.dica}>
                {habilitadas ? 'Novas fichas estão sendo aceitas.'
                  : encerrada ? 'Temporada encerrada.'
                    : cobrancaGerada ? 'Cobranças já geradas: não dá para reabrir. A diretoria ainda pode inscrever alguém na tela de Inscrições.'
                      : 'Não entram novas fichas. Dá para reabrir enquanto não houver cobrança gerada. A diretoria pode inscrever alguém mesmo assim.'}
              </span>
            </div>
          </div>
        </div>
      )}

      {aba === 'regras' && (
        <div className={styles.card}>
          <div className={styles.sectionHeader}>
            <div><h2 className={styles.h2}>Regras de jogo</h2><p className={styles.dica}>Valem para as súmulas criadas daqui em diante; as já criadas mantêm a duração com que nasceram.</p></div>
          </div>
          <div className={styles.linha}>
            <div className={styles.field}><label htmlFor="quarto">Duração do quarto (minutos)</label>
              <input id="quarto" className={styles.input} inputMode="numeric" value={quarto} onChange={e => setQuarto(e.target.value)} disabled={encerrada} /></div>
            <div className={styles.field}><label htmlFor="prorrog">Duração da prorrogação (minutos)</label>
              <input id="prorrog" className={styles.input} inputMode="numeric" value={prorrog} onChange={e => setProrrog(e.target.value)} disabled={encerrada} /></div>
            <div className={styles.field}><label htmlFor="minAtl">Mínimo de atletas por equipe</label>
              <input id="minAtl" className={styles.input} inputMode="numeric" value={minAtl} onChange={e => setMinAtl(e.target.value)} disabled={encerrada} /></div>
            <div className={styles.field}><label htmlFor="maxAtl">Máximo de atletas por equipe</label>
              <input id="maxAtl" className={styles.input} inputMode="numeric" value={maxAtl} onChange={e => setMaxAtl(e.target.value)} disabled={encerrada} /></div>
            <div className={styles.field}><label htmlFor="usaCoringa" style={{ display: 'flex', gap: 8, alignItems: 'center' }}>
              <input id="usaCoringa" type="checkbox" checked={usaCoringa} onChange={e => setUsaCoringa(e.target.checked)} disabled={encerrada} />
              Usar jogador coringa</label>
              <small className={styles.dica}>A cesta de campo do coringa vale +1. Desligado, a súmula nem mostra a coluna do coringa.</small></div>
            <button className={styles.btnSecondary} onClick={salvarRegrasDeJogo} disabled={encerrada || salvando}>Salvar</button>
          </div>
        </div>
      )}

      {aba === 'financeiro' && (
        <div className={styles.card}>
          <div className={styles.sectionHeader}>
            <div><h2 className={styles.h2}>Financeiro</h2><p className={styles.dica}>Valores que valem para toda a temporada.</p></div>
          </div>
          <div className={styles.linha}>
            <div className={styles.field}><label htmlFor="taxa">Taxa de inscrição (R$, 1× por ficha)</label>
              <input id="taxa" className={styles.input} inputMode="decimal" value={taxa} onChange={e => setTaxa(e.target.value)} placeholder="a definir" disabled={encerrada} /></div>
            <button className={styles.btnSecondary} onClick={salvarTaxa} disabled={encerrada || salvando}>Salvar</button>
          </div>
          <h3 className={styles.h3}>Plano de parcelas da cobrança final</h3>
          <p className={styles.dica}>A cobrança final (menos a taxa) é dividida em parcelas mensais. Tudo vazio = pagamento sem parcelas.</p>
          <div className={styles.linha}>
            <div className={styles.field}><label htmlFor="plano-mes">1ª parcela (mm/aaaa)</label>
              <input id="plano-mes" className={styles.input} value={planoMes} onChange={e => setPlanoMes(e.target.value)} placeholder="03/2027" disabled={encerrada} /></div>
            <div className={styles.field}><label htmlFor="plano-n">Nº de parcelas</label>
              <input id="plano-n" className={styles.input} inputMode="numeric" value={planoN} onChange={e => setPlanoN(e.target.value)} placeholder="1 a 24" disabled={encerrada} /></div>
            <div className={styles.field}><label htmlFor="plano-dia">Dia do vencimento</label>
              <input id="plano-dia" className={styles.input} inputMode="numeric" value={planoDia} onChange={e => setPlanoDia(e.target.value)} placeholder="1 a 28" disabled={encerrada} /></div>
            <button className={styles.btnSecondary} onClick={salvarPlano} disabled={encerrada || salvando}>Salvar plano</button>
          </div>

          <h3 className={styles.h3}>Parcelas no cartão (link de pagamento)</h3>
          <p className={styles.dica}>
            Máximo de parcelas que a pessoa pode escolher no link, por tipo de cobrança. Não é o plano de parcelas acima, que é como a cobrança final é dividida no sistema.
            Em branco, vale o padrão da associação. A taxa de associação (anuidade) é definida só na associação ({temporada.padraoParcelasNoCartaoAssociacao}x).
            Vale para links novos.
          </p>
          <div className={styles.linha}>
            <div className={styles.field}><label htmlFor="parc-torneio">Taxa de torneio</label>
              <select id="parc-torneio" className={styles.input} value={parcTorneio} onChange={e => setParcTorneio(e.target.value)} disabled={encerrada}>
                <option value="">Usar o padrão da associação ({temporada.padraoParcelasNoCartaoTorneio}x)</option>
                {Array.from({ length: 12 }, (_, i) => i + 1).map(n => <option key={n} value={n}>{n}x</option>)}
              </select></div>
            <div className={styles.field}><label htmlFor="parc-custos">Custos finais</label>
              <select id="parc-custos" className={styles.input} value={parcCustos} onChange={e => setParcCustos(e.target.value)} disabled={encerrada}>
                <option value="">Usar o padrão da associação ({temporada.padraoParcelasNoCartaoCustosFinais}x)</option>
                {Array.from({ length: 12 }, (_, i) => i + 1).map(n => <option key={n} value={n}>{n}x</option>)}
              </select></div>
            <button className={styles.btnSecondary} onClick={salvarParcelasNoCartao} disabled={encerrada || salvando}>Salvar parcelas</button>
          </div>

          <h3 className={styles.h3}>Aviso de atraso nos jogos</h3>
          <p className={styles.dica}>Mostra, no detalhe do jogo, quem tem parcela atrasada. Só a diretoria vê, e o aviso nunca impede de jogar.</p>
          <div className={styles.linha}>
            <label><input type="checkbox" checked={avisoJogos} onChange={e => setAvisoJogos(e.target.checked)} disabled={encerrada} /> Avisar a diretoria no jogo</label>
            <div className={styles.field}><label htmlFor="aviso-dias">Após quantos dias de atraso</label>
              <input id="aviso-dias" className={styles.input} inputMode="numeric" value={avisoDias} onChange={e => setAvisoDias(e.target.value)} disabled={encerrada || !avisoJogos} /></div>
            <button className={styles.btnSecondary} onClick={salvarRegrasDeAtraso} disabled={encerrada || salvando}>Salvar aviso</button>
          </div>

          <div className={styles.linha}>
            <div className={styles.field}><label htmlFor="bonif">Bonificação por atleta no rodízio (pontos)</label>
              <input id="bonif" className={styles.input} inputMode="decimal" value={bonif} onChange={e => setBonif(e.target.value)} disabled={encerrada} /></div>
            <button className={styles.btnSecondary} onClick={salvarBonificacao} disabled={encerrada || salvando}>Salvar</button>
          </div>
          <p className={styles.dica} style={{ marginTop: -6, marginBottom: 12 }}>0 desliga a bonificação.</p>

          <h3 className={styles.h3}>Desconto por indicação</h3>
          <label style={{ display: 'flex', gap: 8, alignItems: 'center', marginBottom: 10 }}>
            <input type="checkbox" checked={indicLigada} onChange={e => setIndicLigada(e.target.checked)} disabled={encerrada} />
            Ligar o desconto por indicação nesta temporada
          </label>
          {indicLigada && (
            <div className={styles.linha}>
              <div className={styles.field}><label htmlFor="indicPct">Desconto por indicação (%)</label>
                <input id="indicPct" className={styles.input} inputMode="decimal" value={indicPct} onChange={e => setIndicPct(e.target.value)} disabled={encerrada} /></div>
              <div className={styles.field}><label htmlFor="indicTeto">Desconto máximo (%)</label>
                <input id="indicTeto" className={styles.input} inputMode="decimal" value={indicTeto} onChange={e => setIndicTeto(e.target.value)} disabled={encerrada} /></div>
            </div>
          )}
          <p className={styles.dica} style={{ marginBottom: 12 }}>
            {indicLigada
              ? 'O formulário do site passa a perguntar "Quem indicou você?". O desconto só vale quando o indicado paga a taxa e é calculado sobre o total das categorias já descontada a combinação. Depois de mudar, gere as cobranças com "Todas as fichas" para recalcular.'
              : 'Desligado: o formulário do site não pergunta quem indicou e nenhuma indicação entra no cálculo.'}
          </p>
          <button className={styles.btnSecondary} onClick={salvarIndicacao} disabled={encerrada || salvando} style={{ marginBottom: 16 }}>Salvar desconto por indicação</button>

          <h3 className={styles.h3}>Cobranças</h3>
          {cobrancaGerada ? (
            <>
              <div className={`${styles.faixa} ${styles.faixaOk}`}>
                <b>Cobranças geradas em {formatarData(cobranca.geradaEm!)}</b> · {cobranca.fichasComCobranca} fichas
              </div>
              <div className={styles.tiles} style={{ marginBottom: 10 }}>
                <div className={styles.tile} style={{ cursor: 'default' }}><span className={styles.tileL}>Previsto</span><span className={styles.tileN}>{formatarMoeda(cobranca.previsto)}</span></div>
                <div className={styles.tile} style={{ cursor: 'default' }}><span className={styles.tileL}>Recebido</span><span className={styles.tileN}>{formatarMoeda(cobranca.recebido)}</span></div>
              </div>
              <p style={{ margin: '0 0 12px' }}>
                <button className={styles.btnPrimary} onClick={() => navigate(`/temporadas/${temporada.id}/financeiro`)}>Abrir o Financeiro ›</button>
              </p>
            </>
          ) : (
            <div className={`${styles.faixa} ${habilitadas ? styles.faixaAviso : styles.faixaInfo}`}>
              {habilitadas ? 'Desabilite as inscrições antes de gerar as cobranças.' : 'Pronto para gerar: calcula o valor final de cada ficha (valor das categorias − desconto).'}
            </div>
          )}
          {cobrancaGerada && cobranca.fichasSemCobranca > 0 && (
            <div className={`${styles.faixa} ${styles.faixaAviso}`}>
              {cobranca.fichasSemCobranca} {cobranca.fichasSemCobranca === 1 ? 'ficha entrou' : 'fichas entraram'} depois das cobranças. Recalcule para incluí-las.
            </div>
          )}
          <button className={styles.btnPrimary} disabled={habilitadas || encerrada || faltaValor || salvando}
            onClick={() => cobrancaGerada ? setModal('recalcular') : void executar(() => gerarCobrancas(temporada.id), 'Cobranças geradas.')}>
            {cobrancaGerada ? 'Recalcular cobranças' : 'Gerar cobranças'}
          </button>
          {faltaValor && !habilitadas && !encerrada && <p className={styles.dica}>Defina o valor de todas as categorias para gerar.</p>}
        </div>
      )}

      {aba === 'categorias' && (<>
      {/* Categorias */}
      <div className={styles.card}>
        <div className={styles.sectionHeader}>
          <div>
            <h2 className={styles.h2}>Categorias da temporada <span className={styles.badge}>{temporada.categorias.length}</span></h2>
            <p className={styles.dica}>O valor de cada categoria é definido depois de encerradas as inscrições.</p>
          </div>
          <button className={styles.btnPrimary} onClick={abrirNovaCategoria} disabled={status !== 'InscricoesAbertas'}
            title={status !== 'InscricoesAbertas' ? 'Categorias só podem ser adicionadas com as inscrições abertas' : ''}>
            + Adicionar categoria
          </button>
        </div>
        <table className={`${styles.tabela} ${cartoes.cartoes}`}>
          <thead>
            <tr><th>Categoria</th><th>Regra</th><th className={styles.num}>Fichas</th><th className={styles.num}>Equipes</th><th className={styles.num}>Fases</th><th className={styles.num}>Valor (R$)</th><th /></tr>
          </thead>
          <tbody>
            {temporada.categorias.length === 0 && <tr><td colSpan={7} className={styles.mudo}>Nenhuma categoria. Adicione ao menos uma.</td></tr>}
            {temporada.categorias.map(c => {
              const pedidos = resumo.categorias[c.id]?.pedidos ?? 0;
              const eq = resumo.equipesPorCategoria[c.id] ?? 0;
              const fs = resumo.fasesPorCategoria[c.id] ?? 0;
              const motivos = [pedidos && `${pedidos} fichas`, eq && `${eq} equipes`, fs && `${fs} fases`].filter(Boolean).join(', ');
              const travada = encerrada || motivos !== '';
              const regra = `${c.idadeMinima > 0 ? `${c.idadeMinima}+ anos` : 'qualquer idade'} · ${c.sexo ?? 'mista'}${c.aceitaAbaixoIdadeMinima ? ' · aceita mais novos' : ''}`;
              return (
                <tr key={c.id} className={styles.catLinha}>
                  <td data-titulo className={styles.catTitulo}><b>{c.nome}</b></td>
                  <td className={`${styles.mudo} ${styles.catRegra}`}><span>{regra}</span>
                    <input className={styles.input} placeholder="Composição por equipe: ex. 2x50, 1x60" disabled={encerrada}
                      value={composicoes[c.categoriaId] ?? ''} aria-label={`Composição de idade de ${c.nome}`}
                      title="Opcional: N atletas com idade a partir de X (quantidade x idade). Cada atleta conta para uma exigência só."
                      onChange={e => setComposicoes(v => ({ ...v, [c.categoriaId]: e.target.value }))}
                      onBlur={() => salvarComposicao(c.categoriaId, c.nome, textoDeComposicao(c.exigenciasDeIdade))}
                      onKeyDown={e => { if (e.key === 'Enter') (e.target as HTMLInputElement).blur(); }} />
                  </td>
                  <td className={`${styles.num} ${styles.catNum}`} data-label="Fichas">{pedidos}</td>
                  <td className={`${styles.num} ${styles.catNum}`} data-label="Equipes">{eq}</td>
                  <td className={`${styles.num} ${styles.catNum}`} data-label="Fases">{fs}</td>
                  <td className={`${styles.num} ${styles.catValor}`} data-label="Valor (R$)">
                    <input className={`${styles.input} ${styles.dinheiro}`} inputMode="decimal" placeholder="a definir" disabled={encerrada}
                      value={valores[c.categoriaId] ?? ''} aria-label={`Valor de ${c.nome}`}
                      onChange={e => setValores(v => ({ ...v, [c.categoriaId]: e.target.value }))}
                      onBlur={() => salvarValor(c.categoriaId, c.nome, c.valor)}
                      onKeyDown={e => { if (e.key === 'Enter') (e.target as HTMLInputElement).blur(); }} />
                  </td>
                  <td className={`${styles.num} ${styles.catAcoes}`} data-acoes>
                    <button className={`${styles.btnSecondary} ${styles.btnSm} ${styles.btnPerigo}`} disabled={travada || salvando}
                      title={encerrada ? 'Temporada encerrada' : motivos ? `Não dá para remover: há ${motivos}` : 'Remover a categoria da temporada'}
                      onClick={() => setARemover({ categoriaId: c.categoriaId, nome: c.nome })}>Remover</button>
                  </td>
                </tr>
              );
            })}
          </tbody>
        </table>
      </div>

      {/* Descontos */}
      <div className={styles.card}>
        <div className={styles.sectionHeader}>
          <div>
            <h2 className={styles.h2}>Descontos por combinação <span className={styles.badge}>{temporada.descontos.length}</span></h2>
            <p className={styles.dica}>Vale só para quem joga exatamente as categorias da combinação (2 ou mais).</p>
          </div>
          <button className={styles.btnPrimary} onClick={abrirDesconto} disabled={encerrada || temporada.categorias.length < 2}>+ Novo desconto</button>
        </div>
        {temporada.descontos.length === 0 ? (
          <p className={styles.mudo}>Sem descontos: cada ficha paga a soma dos valores das categorias.</p>
        ) : (
          <table className={`${styles.tabela} ${cartoes.cartoes}`}>
            <thead><tr><th>Combinação</th><th>Desconto</th><th /></tr></thead>
            <tbody>
              {temporada.descontos.map(d => (
                <tr key={d.id}>
                  <td data-titulo><b>{d.categorias.join(' + ')}</b></td>
                  <td data-label="Desconto">− {d.tipo === 'Percentual' ? `${d.valor}%` : formatarMoeda(d.valor)}</td>
                  <td className={styles.num} data-acoes>
                    <button className={`${styles.btnSecondary} ${styles.btnSm} ${styles.btnPerigo}`} disabled={encerrada || salvando}
                      onClick={() => void executar(() => removerDesconto(temporada.id, d.id), 'Desconto removido.')}>Remover</button>
                  </td>
                </tr>
              ))}
            </tbody>
          </table>
        )}
      </div>
      </>)}

      {/* Modais */}
      {modal === 'recalcular' && temporada && (
        <EscolhaDeCobranca semCobranca={resumo?.cobranca.fichasSemCobranca ?? 0} onCancelar={() => setModal(null)}
          onEscolher={apenasNovas => { setModal(null); void executar(() => gerarCobrancas(temporada.id, apenasNovas), apenasNovas ? 'Cobranças das fichas novas geradas.' : 'Cobranças recalculadas.'); }} />
      )}
      {modal === 'reabrir' && temporada && (
        <div className={styles.overlay} onClick={e => { if (e.target === e.currentTarget) setModal(null); }}>
          <div className={styles.modal}>
            <h2 className={styles.modalTitulo}>Reabrir inscrições</h2>
            <p className={styles.info}>
              A temporada volta para &quot;Inscrições abertas&quot; e o site volta a aceitar fichas. Só é possível antes de gerar a tabela
              de jogos. Se o prazo já passou, ajuste o fim das inscrições em &quot;Datas&quot;, senão o site continua fechado.
              {resumo?.cobranca.geradaEm ? " As cobranças já foram geradas: depois de encerrar as inscrições de novo, gere as cobranças outra vez (todas são recalculadas; não mude os valores das categorias nesse meio-tempo)." : ""}
            </p>
            <div className={styles.modalFooter}>
              <button className={styles.btnSecondary} onClick={() => setModal(null)}>Cancelar</button>
              <button className={styles.btnPrimary} disabled={salvando} onClick={async () => {
                setModal(null);
                await executar(() => reabrirInscricoes(temporada.campeonatoId, temporada.id), 'Inscrições reabertas.');
              }}>Reabrir</button>
            </div>
          </div>
        </div>
      )}
      {modal === 'avanco' && (
        <div className={styles.overlay} onClick={e => { if (e.target === e.currentTarget) setModal(null); }}>
          <div className={styles.modal}>
            <h2 className={styles.modalTitulo}>{PROXIMO[status]}</h2>
            <p className={styles.info}>
              {status === 'InscricoesAbertas' && 'As inscrições fecham e as equipes passam a poder ser formadas. Pedidos pendentes continuam podendo ser analisados.'}
              {status === 'InscricoesEncerradas' && 'A temporada entra em andamento e os jogos podem ser disputados.'}
              {status === 'EmAndamento' && 'A temporada é encerrada. Depois disso nada pode ser alterado.'}
            </p>
            <ul className={styles.check}>
              {condicoes.filter(c => c.nivel !== 'ok').map((c, i) => (
                <li key={i}><span className={`${styles.icone} ${styles.iconeAviso}`}>!</span><span>{c.texto}</span></li>
              ))}
            </ul>
            <div className={styles.modalFooter}>
              <button className={styles.btnSecondary} onClick={() => setModal(null)}>Cancelar</button>
              <button className={styles.btnPrimary} onClick={avancar}>Confirmar</button>
            </div>
          </div>
        </div>
      )}

      {aRemover && (
        <div className={styles.overlay} onClick={e => { if (e.target === e.currentTarget) setARemover(null); }}>
          <div className={styles.modal}>
            <h2 className={styles.modalTitulo}>Remover categoria</h2>
            <p className={styles.info}>Remover <b>{aRemover.nome}</b> desta temporada? Só é possível porque não há fichas, equipes nem fases nela.</p>
            <div className={styles.modalFooter}>
              <button className={styles.btnSecondary} onClick={() => setARemover(null)}>Cancelar</button>
              <button className={styles.btnPrimary} onClick={confirmarRemocao}>Remover</button>
            </div>
          </div>
        </div>
      )}

      {modal === 'categoria' && (
        <div className={styles.overlay} onClick={e => { if (e.target === e.currentTarget) setModal(null); }}>
          <div className={styles.modal}>
            <h2 className={styles.modalTitulo}>Adicionar categoria</h2>
            <div className={styles.field}>
              <label htmlFor="cat-select">Categoria da associação</label>
              <select id="cat-select" className={styles.select} value={novaCat} onChange={e => { setNovaCat(e.target.value); setErroModal(''); }}>
                <option value="">Selecione...</option>
                {catsDisponiveis.map(c => <option key={c.id} value={c.id}>{c.nome}</option>)}
              </select>
              <span className={styles.dica}>Só aparecem as categorias que ainda não estão na temporada.</span>
            </div>
            {erroModal && <p className={styles.fieldErro}>{erroModal}</p>}
            <div className={styles.modalFooter}>
              <button className={styles.btnSecondary} onClick={() => setModal(null)} disabled={salvando}>Cancelar</button>
              <button className={styles.btnPrimary} onClick={confirmarNovaCategoria} disabled={salvando}>{salvando ? 'Salvando...' : 'Adicionar'}</button>
            </div>
          </div>
        </div>
      )}

      {modal === 'desconto' && (
        <div className={styles.overlay} onClick={e => { if (e.target === e.currentTarget) setModal(null); }}>
          <div className={styles.modal}>
            <h2 className={styles.modalTitulo}>Novo desconto por combinação</h2>
            <div className={styles.field}>
              <label>Categorias da combinação (marque 2 ou mais)</label>
              {temporada.categorias.map(c => (
                <label key={c.id} className={styles.cb}>
                  <input type="checkbox" checked={desc.ids.includes(c.id)}
                    onChange={() => setDesc(d => ({ ...d, ids: d.ids.includes(c.id) ? d.ids.filter(x => x !== c.id) : [...d.ids, c.id] }))} />
                  {c.nome}
                </label>
              ))}
            </div>
            <div className={styles.linha}>
              <div className={styles.field}>
                <label htmlFor="d-tipo">Tipo</label>
                <select id="d-tipo" className={styles.select} value={desc.tipo} onChange={e => setDesc(d => ({ ...d, tipo: e.target.value as TipoDesconto }))}>
                  <option value="Percentual">Percentual (%)</option>
                  <option value="Valor">Valor (R$)</option>
                </select>
              </div>
              <div className={styles.field}>
                <label htmlFor="d-valor">Valor</label>
                <input id="d-valor" className={styles.input} inputMode="decimal" placeholder="10" value={desc.valor} onChange={e => setDesc(d => ({ ...d, valor: e.target.value }))} />
              </div>
            </div>
            {erroModal && <p className={styles.fieldErro}>{erroModal}</p>}
            <div className={styles.modalFooter}>
              <button className={styles.btnSecondary} onClick={() => setModal(null)} disabled={salvando}>Cancelar</button>
              <button className={styles.btnPrimary} onClick={salvarDesconto} disabled={salvando}>{salvando ? 'Salvando...' : 'Salvar'}</button>
            </div>
          </div>
        </div>
      )}
    </div>
  );
}
