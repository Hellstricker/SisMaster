import { type ReactNode, useCallback, useEffect, useMemo, useState } from 'react';
import { useNavigate, useParams, useSearchParams } from 'react-router-dom';
import { useAuth } from '../../auth/AuthContext';
import Trilha from '../../components/Trilha/Trilha';
import { useTitulo } from '../../hooks/useTitulo';
import { useDialogo } from '../../components/Dialogo/Dialogo';
import {
  type CategoriaPedida,
  type Ficha,
  type StatusInscricao,
  ID_ASSOCIACAO,
  aprovarAssociacao,
  definirLinkDePagamento,
  recusarAssociacao,
  desfazerAprovacaoDeAssociacao,
  reabrirAssociacao,
  incluirEmCategoria,
  aprovarInscricao,
  listarFichasDaTemporada,
  recusarInscricao,
  comprovanteDe,
  enviarComprovante,
  listarComprovantesAConferir,
  registrarPagamentoSaldo,
  registrarPagamentoTaxa,
  corrigirIdentificacao,
  unirCadastros,
  autorizarLigacaoDeConta,
  desfazerAprovacao,
  editarDadosDaFicha,
  salvarDadosComplementares,
  estornarPagamento,
  resolverExcedente,
  reabrirPedido,
  definirIndicador,
  aplicarDescontoIndividual,
  removerDescontoIndividual,
  listarTiposDeDesconto,
  criarTipoDeDesconto,
  atualizarTipoDeDesconto,
  removerTipoDeDesconto,
  type TipoDeDesconto,
} from '../../api/inscricoes';
import {
  type TemporadaDetalhe,
  alterarInscricoesHabilitadas,
  definirDesconto,
  definirDataLimiteDaTaxa,
  definirTaxaInscricao,
  removerDesconto,
  definirValorCategoria,
  gerarCobrancas,
  obterTemporada,
} from '../../api/temporadas';
import { formatarData, formatarMoeda } from '../../utils/formatacao';
import EscolhaDeCobranca from '../../components/EscolhaDeCobranca';
import { LARGURA_CELULAR, useCelular } from '../../hooks/useCelular';
import ModalNovaInscricao from './ModalNovaInscricao';
import ModalIncluirEmCategoria from './ModalIncluirEmCategoria';
import {
  ModalAprovar,
  ModalCobranca,
  ModalPagamento,
  ModalRecusar,
  ModalValoresCategorias,
} from './ModaisDiretoria';
import {
  ModalDesfazerAprovacao, ModalEditarFicha, ModalExportar, ModalIdentificacao, ModalImportar, ModalIndicacao, ModalLigacaoDeConta, ModalPagamentos, ModalReabrir, ModalUnir,
} from './ModaisG7';
import { ModalDescontosDaFicha } from './ModaisDescontos';
import { ModalAviso, ModalLinkDePagamento } from './ModaisAviso';
import { ModalLinkOnline } from './ModalLinkOnline';
import ModalCobrancaDaFicha from '../Financeiro/CobrancaDaFicha';
import styles from './Inscricoes.module.css';

const STATUS: StatusInscricao[] = ['Pendente', 'AguardandoPagamento', 'Efetivada', 'Recusada'];
const ROTULO: Record<StatusInscricao, string> = {
  Pendente: 'Pendente',
  AguardandoPagamento: 'Aguardando pagamento',
  Efetivada: 'Efetivada',
  Recusada: 'Recusada',
};
const ESTILO: Record<StatusInscricao, string> = {
  Pendente: styles.stPendente,
  AguardandoPagamento: styles.stAguardandoPagamento,
  Efetivada: styles.stEfetivada,
  Recusada: styles.stRecusada,
};

type Ordem = 'nome' | 'idade' | 'envio' | 'situacao' | 'saldo';
const TAMANHOS = [10, 25, 50, 100];
const PESO_STATUS: Record<StatusInscricao, number> = { Pendente: 0, AguardandoPagamento: 1, Efetivada: 2, Recusada: 3 };

type Modal =
  | { tipo: 'nova' }
  | { tipo: 'aprovar'; ficha: Ficha; pedido: CategoriaPedida }
  | { tipo: 'recusar'; ficha: Ficha; pedido: CategoriaPedida }
  | { tipo: 'taxa'; ficha: Ficha }
  | { tipo: 'saldo'; ficha: Ficha }
  | { tipo: 'valores' }
  | { tipo: 'cobranca' }
  | { tipo: 'recalcular' }
  | { tipo: 'editar'; ficha: Ficha }
  | { tipo: 'identificacao'; ficha: Ficha }
  | { tipo: 'unir'; ficha: Ficha }
  | { tipo: 'ligacao'; ficha: Ficha }
  | { tipo: 'indicacao'; ficha: Ficha }
  | { tipo: 'pagamentos'; ficha: Ficha }
  | { tipo: 'descontos'; ficha: Ficha }
  | { tipo: 'cobranca-ficha'; ficha: Ficha }
  | { tipo: 'link'; ficha: Ficha }
  | { tipo: 'link-online'; ficha: Ficha }
  | { tipo: 'whatsapp'; ficha: Ficha }
  | { tipo: 'aviso-email'; ficha: Ficha }
  | { tipo: 'incluir'; ficha: Ficha }
  | { tipo: 'reabrir'; ficha: Ficha; pedido: CategoriaPedida }
  | { tipo: 'desfazer'; ficha: Ficha; pedido: CategoriaPedida }
  | { tipo: 'exportar' }
  | { tipo: 'importar' };

/** Iniciais do avatar: primeira letra do primeiro e do último nome. */
const iniciais = (nome: string) => {
  const p = nome.trim().split(/\s+/);
  return ((p[0]?.[0] ?? '') + (p.length > 1 ? p[p.length - 1][0] : '')).toUpperCase();
};

/**
 * Inscrições da temporada: uma linha por ficha (pessoa), com as categorias pedidas dentro.
 * Aprovar/recusar são por categoria; taxa e saldo são por ficha.
 */
export default function InscricoesTemporada() {
  const { id } = useParams<{ id: string }>();
  const navigate = useNavigate();
  const [params, setParams] = useSearchParams();

  const [temporada, setTemporada] = useState<TemporadaDetalhe | null>(null);
  useTitulo('Inscrições', temporada?.campeonatoNome, temporada && `Temporada ${temporada.ano}`);
  const [fichas, setFichas] = useState<Ficha[]>([]);
  const [tipos, setTipos] = useState<TipoDeDesconto[]>([]);
  const [loading, setLoading] = useState(true);
  const [erro, setErro] = useState('');
  const [filtro, setFiltro] = useState<StatusInscricao | 'Todas'>('Todas');
  const [busca, setBusca] = useState('');
  // No celular a lista abre com as pendentes primeiro; no computador, por nome, como sempre foi.
  const [ordem, setOrdem] = useState<Ordem>(() => (window.matchMedia(`(max-width: ${LARGURA_CELULAR}px)`).matches ? 'situacao' : 'nome'));
  const [asc, setAsc] = useState(true);
  const [tamanho, setTamanho] = useState(25);
  const [pagina, setPagina] = useState(1);
  const [modal, setModal] = useState<Modal | null>(null);
  const [menuAberto, setMenuAberto] = useState<string | null>(null);
  const [menuPos, setMenuPos] = useState<{ top?: number; bottom?: number; right: number; maxHeight?: number }>({ right: 0 });
  const { usuario } = useAuth();
  const ehAdministrador = usuario?.perfil === 'Administrador';
  const [aviso, setAviso] = useState<{ texto: string; erro: boolean } | null>(null);
  const { confirmar } = useDialogo();
  // Aprovação em lote: ids dos pedidos escolhidos (só pedidos pendentes e sem alerta podem ser escolhidos).
  const [escolhidos, setEscolhidos] = useState<Set<string>>(new Set());
  const [aprovandoLote, setAprovandoLote] = useState(false);

  // Só no celular (abaixo de 700px): a tabela vira cartões e o topo da tela fica compacto.
  const celular = useCelular();
  const [explicacaoAberta, setExplicacaoAberta] = useState(false);
  const [regrasAbertas, setRegrasAbertas] = useState(false);
  const [ferramentasAbertas, setFerramentasAbertas] = useState(false);
  const [acoesAbertas, setAcoesAbertas] = useState(false);
  const [detalhesAbertos, setDetalhesAbertos] = useState<Set<string>>(new Set());
  const [mostrarTopo, setMostrarTopo] = useState(false);

  const categoriaFiltro = params.get('categoria') ?? 'todas';

  const carregar = useCallback(async () => {
    if (!id) return;
    try {
      setErro('');
      const [t, f, tp] = await Promise.all([obterTemporada(id), listarFichasDaTemporada(id), listarTiposDeDesconto(id)]);
      setTemporada(t);
      setFichas(f);
      setTipos(tp);
    } catch (e) {
      setErro(e instanceof Error ? e.message : 'Não foi possível carregar as inscrições.');
    } finally {
      setLoading(false);
    }
  }, [id]);

  useEffect(() => { carregar(); }, [carregar]);

  // O menu usa posição fixa, calculada pelo botão: abre para baixo se couber e para cima se não.
  function abrirMenu(botao: HTMLElement, id: string) {
    if (menuAberto === id) { setMenuAberto(null); return; }
    const r = botao.getBoundingClientRect();
    const right = window.innerWidth - r.right;
    // Abre do lado que tem mais espaço e limita a altura a esse espaço (o menu rola por dentro), para nunca sair da janela.
    const abaixo = window.innerHeight - r.bottom - 12;
    const acima = r.top - 12;
    setMenuPos(abaixo > 340 || abaixo >= acima
      ? { top: r.bottom + 4, right, maxHeight: abaixo }
      : { bottom: window.innerHeight - r.top + 4, right, maxHeight: acima });
    setMenuAberto(id);
  }

  // o menu de ações fecha ao clicar em qualquer outro lugar (e ao rolar ou redimensionar, porque a posição é fixa)
  useEffect(() => {
    if (menuAberto === null) return;
    const fechar = () => setMenuAberto(null);
    document.addEventListener('click', fechar);
    window.addEventListener('resize', fechar);
    // Rolar a página ou a tabela fecha o menu (a posição é fixa); rolar o próprio menu, quando é mais alto que a janela, não.
    // Os primeiros instantes são ignorados: a rolagem do próprio clique (que leva o botão à vista) chega logo depois de abrir.
    const abriuEm = Date.now();
    const aoRolar = (e: Event) => {
      if (Date.now() - abriuEm < 300) return;
      if (!(e.target instanceof Element && e.target.closest('[role="menu"]'))) fechar();
    };
    window.addEventListener('scroll', aoRolar, true);
    return () => {
      document.removeEventListener('click', fechar);
      window.removeEventListener('resize', fechar);
      window.removeEventListener('scroll', aoRolar, true);
    };
  }, [menuAberto]);

  // O menu "Importar / exportar" do celular fecha ao tocar em qualquer outro lugar.
  useEffect(() => {
    if (!ferramentasAbertas) return;
    const fechar = () => setFerramentasAbertas(false);
    document.addEventListener('click', fechar);
    return () => document.removeEventListener('click', fechar);
  }, [ferramentasAbertas]);

  useEffect(() => {
    if (!acoesAbertas) return;
    const fechar = () => setAcoesAbertas(false);
    document.addEventListener('click', fechar);
    return () => document.removeEventListener('click', fechar);
  }, [acoesAbertas]);

  // Botão "↑" para voltar ao topo, só depois de rolar bastante.
  useEffect(() => {
    if (!celular) { setMostrarTopo(false); return; }
    const aoRolar = () => setMostrarTopo(window.scrollY > 700);
    aoRolar();
    window.addEventListener('scroll', aoRolar, { passive: true });
    return () => window.removeEventListener('scroll', aoRolar);
  }, [celular]);

  useEffect(() => {
    if (!aviso) return;
    const t = setTimeout(() => setAviso(null), 4000);
    return () => clearTimeout(t);
  }, [aviso]);

  function escolherCategoria(valor: string) {
    const p = new URLSearchParams(params);
    if (valor === 'todas') p.delete('categoria'); else p.set('categoria', valor);
    setParams(p, { replace: true });
  }

  const todosPedidos = useMemo(() => fichas.flatMap(f => f.categorias), [fichas]);

  const contagem = useMemo(() => {
    const c: Record<string, number> = { Todas: todosPedidos.length };
    STATUS.forEach(s => { c[s] = todosPedidos.filter(p => p.status === s).length; });
    return c;
  }, [todosPedidos]);

  const casa = useCallback(
    (p: CategoriaPedida) =>
      (filtro === 'Todas' || p.status === filtro) &&
      (categoriaFiltro === 'todas' || p.temporadaCategoriaId === categoriaFiltro),
    [filtro, categoriaFiltro],
  );

  const linhas = useMemo(() => {
    const termo = busca.trim().toLowerCase();
    const digitos = busca.replace(/\D/g, '');
    return fichas.filter(f =>
      f.categorias.some(casa) &&
      (termo === '' || f.pessoa.nome.toLowerCase().includes(termo) || (f.pessoa.apelido ?? '').toLowerCase().includes(termo) || (digitos !== '' && f.pessoa.cpf.replace(/\D/g, '').includes(digitos))));
  }, [fichas, casa, busca]);

  /** Pedidos que podem ir em lote: pendentes, no filtro atual e sem nenhum alerta (fora do esperado). */
  const elegiveis = useMemo(() => linhas.flatMap(f => f.categorias
    .filter(c => c.status === 'Pendente' && casa(c) && c.foraDoEsperado.length === 0)
    .map(c => ({ ficha: f, pedido: c }))), [linhas, casa]);
  const idsElegiveis = useMemo(() => new Set(elegiveis.map(e => e.pedido.id)), [elegiveis]);
  const escolhidosValidos = elegiveis.filter(e => escolhidos.has(e.pedido.id));
  const alternarEscolha = (id: string) => setEscolhidos(prev => { const n = new Set(prev); if (n.has(id)) n.delete(id); else n.add(id); return n; });

  async function aprovarEscolhidos() {
    const alvo = escolhidosValidos;
    if (alvo.length === 0) return;
    const n = alvo.length;
    const ok = await confirmar({
      titulo: n === 1 ? 'Aprovar 1 pedido?' : `Aprovar ${n} pedidos?`,
      mensagem: `Os ${n} pedidos escolhidos serão aprovados e passam a aguardar o pagamento da taxa de inscrição. Pedidos com alerta (fora do esperado) não entram aqui: continuam pendentes para análise individual.`,
      confirmar: n === 1 ? 'Aprovar 1 pedido' : `Aprovar ${n} pedidos`,
    });
    if (!ok) return;
    setAprovandoLote(true);
    let aprovados = 0;
    // Falhas agrupadas por motivo: se 30 pedidos falham pelo mesmo erro (ex.: link de pagamento online), o motivo aparece uma vez.
    const falhas = new Map<string, string[]>();
    for (const { ficha, pedido } of alvo) {
      try {
        await (pedido.ehAssociacao ? aprovarAssociacao(ficha.id, false) : aprovarInscricao(pedido.id));
        aprovados++;
      } catch (e) {
        const motivo = e instanceof Error ? e.message : 'erro';
        falhas.set(motivo, [...(falhas.get(motivo) ?? []), `${ficha.pessoa.nome} (${pedido.nome})`]);
      }
    }
    setEscolhidos(new Set());
    setAprovandoLote(false);
    const totalFalhas = [...falhas.values()].reduce((t, l) => t + l.length, 0);
    setAviso(totalFalhas === 0
      ? { texto: aprovados === 1 ? '1 pedido aprovado.' : `${aprovados} pedidos aprovados.`, erro: false }
      : {
        texto: `${aprovados} aprovado${aprovados === 1 ? '' : 's'}; ${totalFalhas} não pôde${totalFalhas === 1 ? '' : 'ram'} ser aprovado${totalFalhas === 1 ? '' : 's'}. ${[...falhas].map(([motivo, quem]) =>
          `${motivo} (${quem.slice(0, 3).join(', ')}${quem.length > 3 ? ` e mais ${quem.length - 3}` : ''})`).join(' · ')}`,
        erro: true,
      });
    await carregar();
  }

  const ordenadas = useMemo(() => {
    const dir = asc ? 1 : -1;
    const situacao = (f: Ficha) => Math.min(...f.categorias.filter(casa).map(c => PESO_STATUS[c.status]));
    const chave = (f: Ficha): string | number => {
      switch (ordem) {
        case 'idade': return f.pessoa.idade;
        case 'envio': return f.dataEnvio;
        case 'situacao': return situacao(f);
        case 'saldo': return f.financeiro.cobrancaGerada ? (f.financeiro.saldo ?? 0) : Number.NEGATIVE_INFINITY;
        default: return f.pessoa.nome;
      }
    };
    return [...linhas].sort((x, y) => {
      const a = chave(x), b = chave(y);
      const c = typeof a === 'number' && typeof b === 'number' ? a - b : String(a).localeCompare(String(b), 'pt-BR', { sensitivity: 'base' });
      return (c || x.pessoa.nome.localeCompare(y.pessoa.nome, 'pt-BR', { sensitivity: 'base' })) * (c ? dir : 1);
    });
  }, [linhas, ordem, asc, casa]);

  const totalPaginas = Math.max(1, Math.ceil(ordenadas.length / tamanho));
  const paginaAtual = Math.min(pagina, totalPaginas);
  const visiveis = ordenadas.slice((paginaAtual - 1) * tamanho, paginaAtual * tamanho);

  // Qualquer mudança de filtro, busca, ordem ou tamanho volta para a primeira página.
  useEffect(() => { setPagina(1); }, [filtro, categoriaFiltro, busca, ordem, asc, tamanho]);

  function ordenarPor(o: Ordem) {
    if (ordem === o) setAsc(a => !a); else { setOrdem(o); setAsc(true); }
  }
  const seta = (o: Ordem) => (ordem === o ? (asc ? ' ▲' : ' ▼') : '');

  /** Executa a ação, fecha o modal, avisa e recarrega; erros sobem para o modal que chamou. */
  async function executar(fn: () => Promise<void>, sucesso: string) {
    await fn();
    setModal(null);
    setAviso({ texto: sucesso, erro: false });
    await carregar();
  }

  async function acaoDireta(fn: () => Promise<void>, sucesso: string) {
    try { await executar(fn, sucesso); } catch (e) {
      setAviso({ texto: e instanceof Error ? e.message : 'Operação não concluída.', erro: true });
    }
  }

  if (loading) return <div className={styles.page}><p className={styles.info}>Carregando...</p></div>;
  if (erro || !temporada) {
    return <div className={styles.page}><p className={styles.erroGlobal}>{erro || 'Temporada não encontrada.'}</p></div>;
  }

  const habilitadas = temporada.inscricoesHabilitadas;
  const encerrada = temporada.status === 'Encerrada';
  const taxa = temporada.taxaInscricao;
  /** O que a ficha deve para efetivar: taxa do torneio + anuidade do período (só de quem ainda não é associado nele). */
  const anuidadeDoPeriodo = temporada.publico !== 'Aberto' ? (temporada.periodoAnuidade ?? 0) : 0;
  const textoDaTaxa = [anuidadeDoPeriodo > 0 ? `anuidade ${formatarMoeda(anuidadeDoPeriodo)} (1× por período)` : null, taxa != null ? `taxa do torneio ${formatarMoeda(taxa)}` : null]
    .filter(Boolean).join(' + ') || 'a definir';
  const devidoDe = (f: Ficha) => f.financeiro.taxaDevida ?? taxa ?? 0;
  const descricaoDoDevido = (f: Ficha) => (f.financeiro.anuidadeDevida ?? 0) > 0
    ? `Anuidade do período ${formatarMoeda(f.financeiro.anuidadeDevida!)}${(f.financeiro.taxaDoTorneio ?? 0) > 0 ? ` + taxa do torneio ${formatarMoeda(f.financeiro.taxaDoTorneio!)}` : ''}`
    : `Taxa de ${formatarMoeda(devidoDe(f))}`;
  const haCobranca = fichas.some(f => f.financeiro.cobrancaGerada);
  const fichasSemCobranca = fichas.filter(f => !f.financeiro.cobrancaGerada && !f.soAssociacao && f.categorias.some(c => c.status !== 'Recusada')).length;

  const descontoTexto = temporada.descontos.length === 0
    ? 'nenhum'
    : temporada.descontos.map(d => `${d.categorias.join(' + ')} −${d.tipo === 'Percentual' ? `${d.valor}%` : formatarMoeda(d.valor)}`).join(' · ');
  const chipsCategorias = temporada.categorias.map(c => (
    <span key={c.id} className={styles.chip}>
      {c.nome} · {c.idadeMinima > 0 ? `${c.idadeMinima}+` : 'qualquer idade'} · {c.sexo ?? 'mista'}
      {c.aceitaAbaixoIdadeMinima ? ' · aceita abaixo da idade' : ''} · <b>{c.valor == null ? 'a definir' : formatarMoeda(c.valor)}</b>
    </span>
  ));
  const dicaDeValores = 'O valor de cada categoria é definido depois do fim das inscrições; quem joga mais de uma pode receber desconto conforme a combinação de categorias.';
  const textoApresentacao = 'A pessoa se inscreve na temporada, em uma ou mais categorias, numa única ficha. Cada categoria é aprovada ou recusada separadamente; a taxa e a cobrança final pertencem à ficha.';

  const seletorCategoria = (
    <select className={`${styles.select} ${styles.filtroCat}`} value={categoriaFiltro} onChange={e => escolherCategoria(e.target.value)} aria-label="Filtrar por categoria">
      <option value="todas">Todas as categorias</option>
      {temporada.categorias.map(c => <option key={c.id} value={c.id}>{c.nome}</option>)}
      {temporada.publico !== 'Aberto' && <option value={ID_ASSOCIACAO}>Só associação</option>}
    </select>
  );
  const campoBusca = <input className={`${styles.input} ${styles.busca}`} placeholder="Buscar por nome, apelido ou CPF" value={busca} onChange={e => setBusca(e.target.value)} />;
  const botoesAbas = (['Todas', ...STATUS] as const).map(s => (
    <button key={s} className={`${styles.tab} ${filtro === s ? styles.tabAtiva : ''}`} onClick={() => setFiltro(s)}>
      {s === 'Todas' ? 'Todas' : celular && s === 'AguardandoPagamento' ? 'Aguardando' : ROTULO[s]}<small>{contagem[s]}</small>
    </button>
  ));
  const textoResumo = ordenadas.length === 0
    ? 'Nenhuma ficha'
    : `Mostrando ${(paginaAtual - 1) * tamanho + 1}–${Math.min(paginaAtual * tamanho, ordenadas.length)} de ${ordenadas.length} fichas`;
  const seletorTamanho = (
    <select className={styles.select} value={tamanho} onChange={e => setTamanho(Number(e.target.value))} aria-label="Fichas por página">
      {TAMANHOS.map(t => <option key={t} value={t}>{t}</option>)}
    </select>
  );

  const abrirNova = () => setModal({ tipo: 'nova' });
  const tituloNova = encerrada ? 'Temporada encerrada' : habilitadas ? '' : 'Inscrição pela diretoria: vale mesmo com as inscrições encerradas';

  /** Selo da ficha no cabeçalho do cartão: o que mais precisa de atenção. */
  function seloDaFicha(f: Ficha): { texto: string; estilo: string } {
    const pendentes = f.categorias.filter(c => c.status === 'Pendente').length;
    if (pendentes > 0) return { texto: pendentes === 1 ? 'Pendente' : `${pendentes} pendentes`, estilo: ESTILO.Pendente };
    if (f.categorias.some(c => c.status === 'AguardandoPagamento')) return { texto: ROTULO.AguardandoPagamento, estilo: ESTILO.AguardandoPagamento };
    if (f.categorias.some(c => c.status === 'Efetivada')) return { texto: ROTULO.Efetivada, estilo: ESTILO.Efetivada };
    return { texto: ROTULO.Recusada, estilo: ESTILO.Recusada };
  }

  /** Frase da indicação da ficha: quem indicou (ou o texto a conferir) e quantas pessoas ela indicou. Nulo se não há o que dizer. */
  function renderIndicacao(f: Ficha) {
    const i = f.indicacao;
    if (!i) return null;
    const partes: ReactNode[] = [];
    if (i.indicadoPorNome) partes.push(<span key="por">Indicado por {i.indicadoPorNome}</span>);
    else if (i.indicadoPorTexto) partes.push(<span key="txt">Indicado por “{i.indicadoPorTexto}” <b className={styles.indicConferir}>· conferir</b></span>);
    const aguardando = (i.indicados ?? []).filter(x => !x.conta).length;
    if (i.validas > 0 || aguardando > 0) {
      partes.push(<span key="indicou">
        Indicou {i.validas} {i.validas === 1 ? 'pessoa' : 'pessoas'}{i.percentual > 0 ? ` (${String(i.percentual).replace('.', ',')}% de desconto)` : ''}
        {aguardando > 0 ? ` · ${aguardando} aguardando a taxa` : ''}
      </span>);
    }
    if (partes.length === 0) return null;
    return <span className={styles.indicLinha}>{partes.map((p, k) => <span key={k}>{k > 0 && ' · '}{p}</span>)}</span>;
  }

  /** Menu "Ações ▾" da ficha (o mesmo na tabela e no cartão do celular). */
  function renderAcoesMenu(f: Ficha) {
    const fin = f.financeiro;
    return (
      <span className={styles.menuWrap} onClick={e => e.stopPropagation()}>
        <button className={`${styles.btnSecondary} ${styles.btnSm} ${styles.btnAcoes}`} aria-haspopup="menu" aria-expanded={menuAberto === f.id}
          onClick={e => abrirMenu(e.currentTarget, f.id)}>Ações ▾</button>
        {menuAberto === f.id && (
          <div className={styles.menuLista} role="menu" style={menuPos}>
            <div className={styles.menuGrupo}>Cadastro</div>
            <button className={styles.menuItem} role="menuitem" disabled={encerrada} onClick={() => { setMenuAberto(null); setModal({ tipo: 'editar', ficha: f }); }}>
              Corrigir dados da ficha<small>altura, peso, posição…</small>
            </button>
            {ehAdministrador && (
              <button className={styles.menuItem} role="menuitem" disabled={encerrada} onClick={() => { setMenuAberto(null); setModal({ tipo: 'identificacao', ficha: f }); }}>
                Corrigir identificação<span className={styles.menuAdm}>Administrador</span><small>nome, CPF, nascimento e sexo</small>
              </button>
            )}
            {ehAdministrador && !f.contaLigada && (
              <button className={styles.menuItem} role="menuitem" disabled={encerrada} onClick={() => { setMenuAberto(null); setModal({ tipo: 'ligacao', ficha: f }); }}>
                Autorizar ligação com conta do site<span className={styles.menuAdm}>Administrador</span><small>para conta criada com outro e-mail</small>
              </button>
            )}
            {ehAdministrador && (
              <button className={styles.menuItem} role="menuitem" disabled={encerrada} onClick={() => { setMenuAberto(null); setModal({ tipo: 'unir', ficha: f }); }}>
                Unir cadastro duplicado<span className={styles.menuAdm}>Administrador</span><small>passa as fichas e a conta do duplicado para este</small>
              </button>
            )}
            {f.indicacao && (
              <button className={styles.menuItem} role="menuitem" disabled={encerrada} onClick={() => { setMenuAberto(null); setModal({ tipo: 'indicacao', ficha: f }); }}>
                Indicação<small>{f.indicacao.indicadoPorNome ? `indicado por ${f.indicacao.indicadoPorNome}` : f.indicacao.indicadoPorTexto ? 'conferir e vincular quem indicou' : 'vincular quem indicou'}</small>
              </button>
            )}
            {f.soAssociacao && f.categorias.some(c => c.status !== 'Recusada') && (
              <>
                <div className={styles.menuSep} />
                <div className={styles.menuGrupo}>Campeonato</div>
                <button className={styles.menuItem} role="menuitem" disabled={encerrada} onClick={() => { setMenuAberto(null); setModal({ tipo: 'incluir', ficha: f }); }}>
                  Incluir em categoria…<small>passa a participar do campeonato (só diretoria)</small>
                </button>
              </>
            )}
            <div className={styles.menuSep} />
            <div className={styles.menuGrupo}>Financeiro</div>
            <button className={styles.menuItem} role="menuitem" onClick={() => { setMenuAberto(null); setModal({ tipo: 'descontos', ficha: f }); }}>
              Descontos…<small>{f.descontos.length === 0 ? 'nenhum aplicado' : `${f.descontos.length} aplicado(s)`}</small>
            </button>
            {(fin.cobrancaGerada || (!f.soAssociacao && f.categorias.some(c => c.status !== 'Recusada'))) && (
              <button className={styles.menuItem} role="menuitem" disabled={encerrada || habilitadas}
                onClick={() => { setMenuAberto(null); setModal({ tipo: 'cobranca-ficha', ficha: f }); }}>
                {fin.cobrancaGerada ? 'Recalcular cobrança…' : 'Gerar cobrança…'}
                <small>{habilitadas ? 'desabilite as inscrições da temporada antes' : fin.cobrancaGerada ? 'refaz a conta só desta ficha' : 'cobra só esta ficha'}</small>
              </button>
            )}
            <button className={styles.menuItem} role="menuitem" disabled={fin.pagamentos.length === 0} onClick={() => { setMenuAberto(null); setModal({ tipo: 'pagamentos', ficha: f }); }}>
              Ver / estornar pagamentos<small>{fin.pagamentos.length === 0 ? 'sem pagamentos' : `${fin.pagamentos.length} lançamento(s)`}</small>
            </button>
            <button className={styles.menuItem} role="menuitem" disabled={encerrada} onClick={() => { setMenuAberto(null); setModal({ tipo: 'link', ficha: f }); }}>
              Link de pagamento…<small>{f.linkDePagamento ?? 'nenhum informado'}</small>
            </button>
            <button className={styles.menuItem} role="menuitem" disabled={encerrada} onClick={() => { setMenuAberto(null); setModal({ tipo: 'link-online', ficha: f }); }}>
              Cobrança online (cartão/Pix)…<small>gera o link (cartão ou Pix) e dá baixa sozinho</small>
            </button>
            <div className={styles.menuSep} />
            <div className={styles.menuGrupo}>Avisar</div>
            <button className={styles.menuItem} role="menuitem" disabled={!f.pessoa.telefone || !f.pessoa.telefoneWhatsapp} onClick={() => { setMenuAberto(null); setModal({ tipo: 'whatsapp', ficha: f }); }}>
              Avisar por WhatsApp…<small>{!f.pessoa.telefone ? 'indisponível: ficha sem telefone' : !f.pessoa.telefoneWhatsapp ? 'indisponível: o telefone não está marcado como WhatsApp' : 'inscrição recebida, aprovação, lembrete de taxa, cobrança, recusa'}</small>
            </button>
            <button className={styles.menuItem} role="menuitem" onClick={() => { setMenuAberto(null); setModal({ tipo: 'aviso-email', ficha: f }); }}>
              Enviar aviso por e-mail…<small>inscrição recebida, aprovação, lembrete, cobrança, recusa</small>
            </button>
            {f.categorias.some(c => c.status === 'Recusada' || c.status === 'AguardandoPagamento' || c.status === 'Efetivada') && (
              <>
                <div className={styles.menuSep} />
                <div className={styles.menuGrupo}>Pedidos</div>
              </>
            )}
            {f.categorias.filter(c => c.status === 'Recusada').map(c => (
              <button key={`r${c.id}`} className={styles.menuItem} role="menuitem" disabled={encerrada} onClick={() => { setMenuAberto(null); setModal({ tipo: 'reabrir', ficha: f, pedido: c }); }}>
                Reabrir pedido recusado<small>{c.nome}</small>
              </button>
            ))}
            {f.categorias.filter(c => c.status === 'AguardandoPagamento' || c.status === 'Efetivada').map(c => (
              <button key={`d${c.id}`} className={`${styles.menuItem} ${styles.menuPerigo}`} role="menuitem" disabled={encerrada} onClick={() => { setMenuAberto(null); setModal({ tipo: 'desfazer', ficha: f, pedido: c }); }}>
                Desfazer aprovação<small>{c.ehAssociacao ? c.nome : `${c.nome} · só sem equipe formada`}</small>
              </button>
            ))}
          </div>
        )}
      </span>
    );
  }

  /** Uma ficha como cartão (celular): decisão em destaque, financeiro só quando há o que fazer, detalhes recolhidos. */
  function renderCartao(f: Ficha) {
    const fin = f.financeiro;
    const todasRecusadas = f.categorias.every(c => c.status === 'Recusada');
    const temAguardando = f.categorias.some(c => c.status === 'AguardandoPagamento');
    const temEfetivada = f.categorias.some(c => c.status === 'Efetivada');
    const temPendente = f.categorias.some(c => c.status === 'Pendente');
    const saldoAberto = fin.cobrancaGerada && (fin.saldo ?? 0) > 0;
    const selo = seloDaFicha(f);
    const aberto = detalhesAbertos.has(f.id);
    const alternarDetalhes = () => setDetalhesAbertos(a => { const n = new Set(a); if (n.has(f.id)) n.delete(f.id); else n.add(f.id); return n; });
    return (
      <article key={f.id} className={`${styles.ficha} ${temPendente ? styles.fichaPendente : ''}`} data-testid="ficha-cartao">
        <div className={styles.fichaTopo}>
          <div className={styles.fichaQuem}>
            <b>{f.pessoa.nome}{f.pessoa.apelido && <span className={styles.apelido}>“{f.pessoa.apelido}”</span>}</b>
            <span>{f.pessoa.cpf} · {f.pessoa.idade} anos · {f.torneioAberto ? 'Torneio aberto (sem vínculo)' : f.associadoNaTemporada ? `Associado em ${temporada?.periodoNome ?? 'no período'}` : `Não associado em ${temporada?.periodoNome ?? 'no período'}`}</span>
            {renderIndicacao(f)}
          </div>
          <span>
            <span className={`${styles.selo} ${selo.estilo}`}>{selo.texto}</span>
            {f.estornoNoCartaoAAcertar && <> <span className={`${styles.selo} ${styles.stRecusada}`} title="O provedor já devolveu a taxa no cartão, mas o lançamento continua na ficha. Para acertar, abra Ver / estornar pagamentos (isso também tira o atleta da efetivação).">Estorno no cartão: acertar a taxa</span></>}
          </span>
        </div>

        {f.categorias.map(c => (
          <div key={c.id} className={`${styles.fichaCat} ${casa(c) ? '' : styles.catLinhaOff}`}>
            <div className={styles.fichaCatLinha}>
              <span className={styles.catNome}>{c.nome}</span>
              <span className={styles.fichaCatSelos}>
                {c.foraDoEsperado.length > 0 && !c.justificativaExcecao && c.status === 'Pendente' && <span className={styles.tagExc}>fora do esperado</span>}
                {c.justificativaExcecao && <span className={styles.tagExc}>exceção aprovada</span>}
                {(c.status !== 'Pendente' || f.categorias.length > 1) && <span className={`${styles.selo} ${ESTILO[c.status]}`}>{ROTULO[c.status]}</span>}
              </span>
            </div>
            {c.status === 'Pendente' && c.foraDoEsperado.length > 0 && !c.justificativaExcecao && <div className={styles.aviso}>{c.foraDoEsperado.join('; ')}</div>}
            {c.recusadaEm && <div className={styles.catInfo}>em {formatarData(c.recusadaEm)}: {c.motivoRecusa}</div>}
            {c.justificativaExcecao && <div className={styles.catInfo}>{c.justificativaExcecao}</div>}
            {c.status === 'Pendente' && idsElegiveis.has(c.id) && (
              <label className={styles.escolha}>
                <input type="checkbox" checked={escolhidos.has(c.id)} onChange={() => alternarEscolha(c.id)} aria-label={`Incluir ${f.pessoa.nome}${c.ehAssociacao ? "" : ` — ${c.nome}`} na aprovação em lote`} /> Incluir na aprovação em lote
              </label>
            )}
            {c.status === 'Pendente' && (
              <div className={styles.decisao}>
                <button className={`${styles.btnPrimary} ${styles.btnGrande}`} onClick={() => setModal({ tipo: 'aprovar', ficha: f, pedido: c })}>Aprovar</button>
                <button className={`${styles.btnSecondary} ${styles.btnPerigo} ${styles.btnGrande} ${styles.btnPerigoBorda}`} onClick={() => setModal({ tipo: 'recusar', ficha: f, pedido: c })}>Recusar</button>
              </div>
            )}
          </div>
        ))}

        <div className={styles.fichaRodape}>
          {temAguardando || (temEfetivada && saldoAberto) ? (
            <>
              <span className={styles.mutado}>
                {temAguardando ? 'Taxa pendente' : <>Saldo <b>{formatarMoeda(fin.saldo ?? 0)}</b></>}
              </span>
              {temAguardando ? (
                <button className={`${styles.btnPrimary} ${styles.btnGrande}`} disabled={!(devidoDe(f) > 0)}
                  title={devidoDe(f) > 0 ? descricaoDoDevido(f) : 'Defina a taxa de inscrição da temporada (ou a anuidade do período)'}
                  onClick={() => setModal({ tipo: 'taxa', ficha: f })}>
                  Registrar taxa{devidoDe(f) > 0 ? ` (${formatarMoeda(devidoDe(f))})` : ''}
                </button>
              ) : (
                <button className={`${styles.btnPrimary} ${styles.btnGrande}`} onClick={() => setModal({ tipo: 'saldo', ficha: f })}>Registrar saldo</button>
              )}
            </>
          ) : (
            <>
              <span className={styles.mutado}>
                {todasRecusadas ? 'Histórico' : temEfetivada ? `${fin.taxaPaga ? 'Taxa paga · ' : ''}${fin.cobrancaGerada ? 'Quitada · ' : ''}${f.soAssociacao ? 'associação efetivada' : 'pronta para equipe'}` : ''}
              </span>
              {renderAcoesMenu(f)}
            </>
          )}
        </div>
        {(temAguardando || (temEfetivada && saldoAberto)) && <div className={styles.fichaRodapeMenu}>{renderAcoesMenu(f)}</div>}

        <button className={styles.btnDetalhes} aria-expanded={aberto} onClick={alternarDetalhes}>
          {aberto ? 'Ocultar detalhes ▴' : 'Ver detalhes ▾'}
        </button>
        {aberto && (
          <dl className={styles.detalhes}>
            <dt>Enviada em</dt>
            <dd>{formatarData(f.dataEnvio)} · {f.origem === 'Site' ? `Site · #${f.protocolo}` : 'Diretoria'}{f.contaLigada && ' · conta ligada'}</dd>
            {f.ligacaoAutorizadaPara && <><dt>Ligação</dt><dd>autorizada para {f.ligacaoAutorizadaPara}</dd></>}
            <dt>Altura / peso</dt>
            <dd>{f.dados.alturaCm ? `${f.dados.alturaCm} cm` : '—'} · {f.dados.pesoKg ? `${f.dados.pesoKg} kg` : '—'} · {f.dados.posicao ?? '—'}</dd>
            {f.origem === 'Site' && f.autorizacoes.imagem && (
              <><dt>Autorizações</dt><dd>dados e imagem em {formatarData(f.autorizacoes.dados)} (termos v{f.autorizacoes.versaoTermos})</dd></>
            )}
            {!todasRecusadas && (
              <>
                <dt>Financeiro</dt>
                <dd>
                  {fin.taxaPaga ? 'Taxa paga' : 'Taxa pendente'}
                  {fin.cobrancaGerada
                    ? <> · Final {formatarMoeda(fin.valorFinal ?? 0)} (desc. {formatarMoeda(fin.valorDesconto ?? 0)}{(fin.valorDescontoIndicacao ?? 0) > 0 && <>, indicação {formatarMoeda(fin.valorDescontoIndicacao ?? 0)}</>}) · Saldo {formatarMoeda(fin.saldo ?? 0)}</>
                    : ' · cobrança final não gerada'}
                </dd>
              </>
            )}
          </dl>
        )}
      </article>
    );
  }

  return (
    <div className={`${styles.page} ${celular ? styles.pageCelular : ''}`}>
      <div className={styles.topbar}>
        <button className={styles.btnVoltar} onClick={() => navigate(`/temporadas/${temporada.id}`)}>‹ Voltar</button>
      </div>
      <Trilha passos={[
        { rotulo: 'Associação', para: `/associacoes/${temporada.associacaoId}` },
        { rotulo: temporada.campeonatoNome ?? 'Campeonato', para: `/campeonatos/${temporada.campeonatoId}` },
        { rotulo: `Temporada ${temporada.ano}`, para: `/temporadas/${temporada.id}` },
        { rotulo: 'Inscrições' },
      ]} />

      <h1 className={styles.titulo}>Inscrições — Temporada {temporada.ano}</h1>
      {(
        <>
          <p className={styles.sub}>
            Uma ficha por pessoa, com uma ou mais categorias.{' '}
            <button className={styles.recolhe} aria-expanded={explicacaoAberta} onClick={() => setExplicacaoAberta(v => !v)}>
              Como funciona {explicacaoAberta ? '▴' : '▾'}
            </button>
          </p>
          {explicacaoAberta && <p className={styles.sub}>{textoApresentacao}</p>}
          <div className={styles.card}>
            <div className={styles.linhaTaxa}>
              <span>Taxa por ficha: <b>{textoDaTaxa}</b></span>
              <span>Desconto: <b>{descontoTexto}</b></span>
            </div>
            <button className={styles.recolhe} aria-expanded={regrasAbertas} onClick={() => setRegrasAbertas(v => !v)}>
              Ver valores por categoria {regrasAbertas ? '▴' : '▾'}
            </button>
            {regrasAbertas && (
              <>
                <div className={styles.chips}>{chipsCategorias}</div>
                <p className={styles.dica}>{dicaDeValores}</p>
              </>
            )}
          </div>
        </>
      )}

      <div className={`${styles.banner} ${habilitadas ? styles.bannerOn : styles.bannerOff}`}>
        <span>
          {habilitadas
            ? <><b>Inscrições habilitadas.</b> Novas fichas estão sendo aceitas.</>
            : <><b>Inscrições desabilitadas.</b> Nenhuma nova ficha é aceita{encerrada ? '' : '; já é possível gerar as cobranças finais'}.</>}
        </span>
        <span className={styles.bannerAcoes} onClick={e => e.stopPropagation()}>
          <span className={styles.ferramentas} style={{ display: 'inline-block' }}>
            <button className={`${styles.btnSecondary} ${styles.btnSm}`} aria-haspopup="menu" aria-expanded={acoesAbertas}
              onClick={() => setAcoesAbertas(v => !v)}>Ações da temporada ▾</button>
            {acoesAbertas && (
              <div className={styles.menuFerramentas} style={{ top: 34 }} role="menu">
                <button className={styles.menuItemGrande} role="menuitem" onClick={() => { setAcoesAbertas(false); navigate(`/temporadas/${temporada.id}/financeiro`); }}>Financeiro</button>
                <button className={styles.menuItemGrande} role="menuitem" disabled={encerrada} onClick={() => { setAcoesAbertas(false); setModal({ tipo: 'cobranca' }); }}>Taxa e descontos</button>
                <button className={styles.menuItemGrande} role="menuitem" disabled={encerrada} onClick={() => { setAcoesAbertas(false); setModal({ tipo: 'valores' }); }}>Valores das categorias</button>
                <button className={styles.menuItemGrande} role="menuitem" disabled={habilitadas || encerrada}
                  title={habilitadas ? 'Desabilite as inscrições antes de gerar as cobranças' : 'Calcula o valor final de todas as fichas da temporada'}
                  onClick={() => { setAcoesAbertas(false); if (haCobranca) setModal({ tipo: 'recalcular' }); else void acaoDireta(() => gerarCobrancas(temporada.id), 'Cobranças geradas.'); }}>
                  {haCobranca ? 'Recalcular cobranças' : 'Gerar cobranças'}
                </button>
                <button className={styles.menuItemGrande} role="menuitem" disabled={encerrada}
                  onClick={() => { setAcoesAbertas(false); void acaoDireta(() => alterarInscricoesHabilitadas(temporada.campeonatoId, temporada.id, !habilitadas), habilitadas ? 'Inscrições desabilitadas.' : 'Inscrições habilitadas.'); }}>
                  {habilitadas ? 'Desabilitar inscrições' : 'Habilitar inscrições'}
                </button>
              </div>
            )}
          </span>
        </span>
      </div>

      <p className={styles.legendaTiles}>Os números abaixo contam pedidos de categoria; uma ficha pode ter mais de um (a lista conta fichas).</p>
      <div className={styles.tiles}>
        {(['Pendente', 'AguardandoPagamento', 'Efetivada', 'Recusada'] as const).map(st => (
          <button key={st} className={`${styles.tile} ${filtro === st ? styles.tileOn : ''} ${st === 'Pendente' && contagem[st] > 0 ? styles.tileAlerta : ''}`} onClick={() => setFiltro(filtro === st ? 'Todas' : st)}>
            <span className={styles.tileN}>{contagem[st]}</span>
            <span className={styles.tileL}>{st === 'Pendente' ? 'Pendentes de análise' : ROTULO[st]}</span>
          </button>
        ))}
        <div className={`${styles.tile} ${styles.tileFixo}`}>
          <span className={styles.tileN}>{formatarMoeda(fichas.reduce((a, x) => a + (x.financeiro.cobrancaGerada ? Math.max(x.financeiro.saldo ?? 0, 0) : 0), 0))}</span>
          <span className={styles.tileL}>A receber (fichas com cobrança)</span>
        </div>
      </div>

      {elegiveis.length > 0 && !encerrada && (
        <div className={escolhidosValidos.length > 0 ? styles.barraLote : styles.barraLoteLeve} role="region" aria-label="Aprovação em lote">
          {escolhidosValidos.length > 0 && <span><b>{escolhidosValidos.length}</b> {escolhidosValidos.length === 1 ? 'selecionado' : 'selecionados'}</span>}
          <span className={styles.barraLoteEsp} />
          <button className={`${styles.btnSecondary} ${styles.btnSm}`} onClick={() => setEscolhidos(new Set(idsElegiveis))} disabled={escolhidosValidos.length === elegiveis.length}>
            Selecionar todos sem alerta ({elegiveis.length})
          </button>
          {escolhidosValidos.length > 0 && <button className={`${styles.btnSecondary} ${styles.btnSm}`} onClick={() => setEscolhidos(new Set())}>Limpar seleção</button>}
          {escolhidosValidos.length > 0 && <button className={`${styles.btnPrimary} ${styles.btnSm}`} disabled={aprovandoLote} onClick={() => void aprovarEscolhidos()}>
            {aprovandoLote ? 'Aprovando…' : escolhidosValidos.length > 0 ? `Aprovar ${escolhidosValidos.length} selecionado${escolhidosValidos.length > 1 ? 's' : ''}` : 'Aprovar selecionados'}
          </button>}
        </div>
      )}

      {celular ? (
        <>
          <button className={`${styles.btnPrimary} ${styles.btnGrande} ${styles.btnNovaCel}`} disabled={encerrada} onClick={abrirNova} title={tituloNova}>
            + Nova inscrição
          </button>
          <div className={styles.dupla}>
            {seletorCategoria}
            <span className={styles.ferramentas} onClick={e => e.stopPropagation()}>
              <button className={`${styles.btnSecondary} ${styles.btnGrande}`} aria-haspopup="menu" aria-expanded={ferramentasAbertas}
                onClick={() => setFerramentasAbertas(v => !v)}>Importar / exportar ▾</button>
              {ferramentasAbertas && (
                <div className={styles.menuFerramentas} role="menu">
                  <button className={styles.menuItemGrande} role="menuitem" disabled={encerrada} title={encerrada ? 'Temporada encerrada' : ''}
                    onClick={() => { setFerramentasAbertas(false); setModal({ tipo: 'importar' }); }}>⬆ Importar planilha</button>
                  <button className={styles.menuItemGrande} role="menuitem"
                    onClick={() => { setFerramentasAbertas(false); setModal({ tipo: 'exportar' }); }}>⬇ Exportar lista (CSV)</button>
                </div>
              )}
            </span>
          </div>
          {/* busca e abas ficam fixas no topo enquanto a lista rola */}
          <div className={styles.fixa}>
            {campoBusca}
            <div className={styles.abasCel}>{botoesAbas}</div>
          </div>
        </>
      ) : (
        <>
          <div className={styles.toolbar}>
            {seletorCategoria}
            {campoBusca}
            <span className={styles.barraAcoes}>
              <button className={styles.btnSecondary} onClick={() => setModal({ tipo: 'importar' })} disabled={encerrada} title={encerrada ? 'Temporada encerrada' : ''}>⬆ Importar planilha</button>
              <button className={styles.btnSecondary} onClick={() => setModal({ tipo: 'exportar' })}>⬇ Exportar lista (CSV)</button>
              <button className={`${styles.btnPrimary} ${styles.btnNova}`} disabled={encerrada} onClick={abrirNova} title={tituloNova}>
                + Nova inscrição
              </button>
            </span>
          </div>

          {filtro !== 'Todas' && (
            <div className={styles.toolbar}>
              <button className={`${styles.btnSecondary} ${styles.btnSm}`} onClick={() => setFiltro('Todas')}>Mostrar todas as fichas ({contagem.Todas})</button>
            </div>
          )}
        </>
      )}

      {celular ? (
        <>
          <div className={styles.resumoCel}>
            <span className={styles.mutado}>{textoResumo}</span>
            <label className={styles.mutado}>Por página {seletorTamanho}</label>
          </div>
          <div className={styles.ordenarCel}>
            <label htmlFor="ordenar-celular">Ordenar por</label>
            <select id="ordenar-celular" className={styles.select} value={ordem}
              onChange={e => { const o = e.target.value as Ordem; setOrdem(o); setAsc(o === 'nome' || o === 'idade' || o === 'situacao'); }}>
              <option value="situacao">Pendentes primeiro</option>
              <option value="nome">Pessoa (A–Z)</option>
              <option value="idade">Idade</option>
              <option value="envio">Enviada em (mais recentes)</option>
              <option value="saldo">Saldo (maiores)</option>
            </select>
          </div>
        </>
      ) : (
        <div className={styles.barraTabela}>
          <span className={styles.mutado}>{textoResumo}</span>
          <span className={styles.paginacaoControles}>
            <label className={styles.mutado}>
              Por página{' '}
              {seletorTamanho}
            </label>
            <button className={`${styles.btnSecondary} ${styles.btnSm}`} disabled={paginaAtual <= 1} onClick={() => setPagina(1)} aria-label="Primeira página">«</button>
            <button className={`${styles.btnSecondary} ${styles.btnSm}`} disabled={paginaAtual <= 1} onClick={() => setPagina(paginaAtual - 1)}>‹ Anterior</button>
            <span>Página {paginaAtual} de {totalPaginas}</span>
            <button className={`${styles.btnSecondary} ${styles.btnSm}`} disabled={paginaAtual >= totalPaginas} onClick={() => setPagina(paginaAtual + 1)}>Próxima ›</button>
            <button className={`${styles.btnSecondary} ${styles.btnSm}`} disabled={paginaAtual >= totalPaginas} onClick={() => setPagina(totalPaginas)} aria-label="Última página">»</button>
          </span>
        </div>
      )}

      {celular ? (
        <>
          {linhas.length === 0 && <p className={styles.vazioCel}>Nenhuma inscrição neste filtro.</p>}
          {visiveis.map(renderCartao)}
          {totalPaginas > 1 && (
            <nav className={styles.pagerCel} aria-label="Paginação">
              <button className={`${styles.btnSecondary} ${styles.btnGrande}`} disabled={paginaAtual <= 1} onClick={() => setPagina(paginaAtual - 1)}>‹ Anterior</button>
              <span>Página <b>{paginaAtual}</b> de <b>{totalPaginas}</b></span>
              <button className={`${styles.btnSecondary} ${styles.btnGrande}`} disabled={paginaAtual >= totalPaginas} onClick={() => setPagina(paginaAtual + 1)}>Próxima ›</button>
            </nav>
          )}
        </>
      ) : (
      <div className={styles.lista} role="table" aria-label="Inscrições da temporada">
        <div className={`${styles.listaGrade} ${styles.listaCab}`} role="row">
          <div role="columnheader">
            <button className={styles.thOrdem} onClick={() => ordenarPor('nome')}>Pessoa{seta('nome')}</button>
            {' · '}
            <button className={styles.thOrdem} onClick={() => ordenarPor('idade')}>Idade{seta('idade')}</button>
            {' · '}
            <button className={styles.thOrdem} onClick={() => ordenarPor('envio')}>Enviada em{seta('envio')}</button>
          </div>
          <div role="columnheader"><button className={styles.thOrdem} onClick={() => ordenarPor('situacao')}>Categorias pedidas{seta('situacao')}</button></div>
          <div role="columnheader"><button className={styles.thOrdem} onClick={() => ordenarPor('saldo')}>Financeiro{seta('saldo')}</button></div>
          <div role="columnheader">Ação</div>
        </div>
        {linhas.length === 0 && <div className={styles.vazio} role="row"><div role="cell">Nenhuma inscrição neste filtro.</div></div>}
        {visiveis.map(f => {
          const fin = f.financeiro;
          const todasRecusadas = f.categorias.every(c => c.status === 'Recusada');
          const temAguardando = f.categorias.some(c => c.status === 'AguardandoPagamento');
          const temEfetivada = f.categorias.some(c => c.status === 'Efetivada');
          const temPendente = f.categorias.some(c => c.status === 'Pendente');
          const saldoAberto = fin.cobrancaGerada && (fin.saldo ?? 0) > 0;
          const estiloLinha = temPendente ? styles.linPendente
            : (temAguardando || (temEfetivada && saldoAberto)) ? styles.linAguardando
            : temEfetivada ? styles.linPronta
            : todasRecusadas ? styles.linRecusada : '';
          const pago = fin.cobrancaGerada && fin.valorFinal ? Math.max(0, Math.min(100, Math.round(((fin.valorFinal - (fin.saldo ?? 0)) / fin.valorFinal) * 100))) : null;
          return (
            <div key={f.id} role="row" className={`${styles.listaGrade} ${styles.listaLinha} ${estiloLinha}`}>
              <div role="cell" className={styles.quem}>
                <span className={styles.avatar} aria-hidden="true">{iniciais(f.pessoa.nome)}</span>
                <div>
                  <b>{f.pessoa.nome}</b>{f.pessoa.apelido && <span className={styles.apelido}>“{f.pessoa.apelido}”</span>}
                  <span className={styles.quemL2}>
                    {[f.pessoa.cpf, `${f.pessoa.idade} anos`, f.dados.alturaCm ? `${f.dados.alturaCm} cm` : null, f.dados.pesoKg ? `${f.dados.pesoKg} kg` : null, f.dados.posicao].filter(Boolean).join(' · ')} · enviada {formatarData(f.dataEnvio)}
                  </span>
                  <div className={styles.etiquetas}>
                    <span className={styles.etiqueta}>{f.torneioAberto ? 'Torneio aberto (sem vínculo)' : f.associadoNaTemporada ? `Associado em ${temporada?.periodoNome ?? 'no período'}` : `Não associado em ${temporada?.periodoNome ?? 'no período'}`}</span>
                    {f.origem === 'Site' && <span className={styles.etiqueta}>{`Site · #${f.protocolo}`}</span>}
                    {f.contaLigada && <span className={styles.etiqueta}>conta ligada</span>}
                    {f.ligacaoAutorizadaPara && <span className={styles.etiqueta}>ligação autorizada para {f.ligacaoAutorizadaPara}</span>}
                    {f.origem === 'Site' && f.autorizacoes.imagem && (
                      <span className={styles.etiqueta} title={`Dados e imagem autorizados em ${formatarData(f.autorizacoes.dados)} (termos v${f.autorizacoes.versaoTermos})`}>autorizações ok</span>
                    )}
                  </div>
                  {renderIndicacao(f)}
                </div>
              </div>

              <div role="cell">
                {f.categorias.map(c => (
                  <div key={c.id} className={`${styles.catCartao} ${casa(c) ? '' : styles.catLinhaOff}`}>
                    <div className={styles.catTopo}>
                      <span className={styles.catNome}>{c.nome}</span>
                      <span className={`${styles.selo} ${ESTILO[c.status]}`}>{ROTULO[c.status]}</span>
                      {c.foraDoEsperado.length > 0 && !c.justificativaExcecao && c.status === 'Pendente' &&
                        <span className={styles.tagExc} title={c.foraDoEsperado.join('; ')}>fora do esperado</span>}
                      {c.justificativaExcecao && <span className={styles.tagExc} title={c.justificativaExcecao}>exceção aprovada</span>}
                    </div>
                    {c.status === 'Pendente' && c.foraDoEsperado.length > 0 && !c.justificativaExcecao && <div className={styles.aviso}>{c.foraDoEsperado.join('; ')}</div>}
                    {c.recusadaEm && <div className={styles.catInfo}>em {formatarData(c.recusadaEm)}: {c.motivoRecusa}</div>}
                    {c.justificativaExcecao && <div className={styles.catInfo}>{c.justificativaExcecao}</div>}
                    {c.status === 'Pendente' && (
                      <div className={styles.catDecisao}>
                        {idsElegiveis.has(c.id) && (
                          <input type="checkbox" className={styles.escolhaCaixa} checked={escolhidos.has(c.id)} onChange={() => alternarEscolha(c.id)} aria-label={`Incluir ${f.pessoa.nome}${c.ehAssociacao ? "" : ` — ${c.nome}`} na aprovação em lote`} />
                        )}
                        <button className={`${styles.btnPrimary} ${styles.btnSm}`} onClick={() => setModal({ tipo: 'aprovar', ficha: f, pedido: c })}>Aprovar</button>
                        <button className={`${styles.btnSecondary} ${styles.btnSm} ${styles.btnPerigo}`} onClick={() => setModal({ tipo: 'recusar', ficha: f, pedido: c })}>Recusar</button>
                      </div>
                    )}
                  </div>
                ))}
              </div>

              <div role="cell" className={styles.fin}>
                {todasRecusadas ? <span className={styles.mutado}>—</span> : (
                  <>
                    <span className={`${styles.selo} ${fin.taxaPaga ? styles.stEfetivada : styles.stPendente}`}>
                      {fin.taxaPaga ? 'Taxa paga' : 'Taxa pendente'}
                    </span>
                    {fin.cobrancaGerada ? (
                      <>
                        <div className={styles.mini}>
                          Final {formatarMoeda(fin.valorFinal ?? 0)} (desc. {formatarMoeda(fin.valorDesconto ?? 0)}
                          {(fin.valorDescontoIndicacao ?? 0) > 0 && <>, indicação {formatarMoeda(fin.valorDescontoIndicacao ?? 0)}</>}
                          {(fin.valorDescontoIndividual ?? 0) > 0 && <>, {f.descontos.map(d => d.nome).join(' + ')} {formatarMoeda(fin.valorDescontoIndividual ?? 0)}</>})
                        </div>
                        {pago !== null && <div className={styles.barra} aria-hidden="true"><i style={{ width: `${pago}%` }} /></div>}
                        <div className={styles.saldoLinha}>
                          <span className={styles.mutado}>Saldo</span>
                          <b className={(fin.saldo ?? 0) > 0 ? styles.saldoDevendo : styles.saldoQuitado}>{formatarMoeda(fin.saldo ?? 0)}</b>
                        </div>
                      </>
                    ) : <div className={styles.mini}>Cobrança final: não gerada</div>}
                  </>
                )}
              </div>

              <div role="cell" className={styles.acaoColuna}>
                {temPendente && <span className={styles.acaoNota}>decida o pedido</span>}
                {temAguardando && (
                  <button className={`${styles.btnPrimary} ${styles.btnSm}`} disabled={!(devidoDe(f) > 0)}
                    title={devidoDe(f) > 0 ? descricaoDoDevido(f) : 'Defina a taxa de inscrição da temporada (ou a anuidade do período)'}
                    onClick={() => setModal({ tipo: 'taxa', ficha: f })}>
                    Registrar taxa{devidoDe(f) > 0 ? ` (${formatarMoeda(devidoDe(f))})` : ''}
                  </button>
                )}
                {temEfetivada && saldoAberto && (
                  <button className={`${styles.btnPrimary} ${styles.btnSm}`} onClick={() => setModal({ tipo: 'saldo', ficha: f })}>Registrar saldo</button>
                )}
                {!temPendente && !temAguardando && !(temEfetivada && saldoAberto) && (
                  todasRecusadas
                    ? <span className={styles.acaoNota}>Histórico</span>
                    : temEfetivada ? <span className={styles.acaoNota}>{fin.cobrancaGerada ? 'Quitada · ' : ''}{f.soAssociacao ? 'associação efetivada' : 'pronta para equipe'}</span> : null
                )}
                {renderAcoesMenu(f)}
              </div>
            </div>
          );
        })}
      </div>
      )}

      {modal?.tipo === 'recalcular' && (
        <EscolhaDeCobranca semCobranca={fichasSemCobranca} onCancelar={() => setModal(null)}
          onEscolher={apenasNovas => void acaoDireta(() => gerarCobrancas(temporada.id, apenasNovas), apenasNovas ? 'Cobranças das fichas novas geradas.' : 'Cobranças recalculadas.')} />
      )}

      {modal?.tipo === 'nova' && (
        <ModalNovaInscricao
          temporadaId={temporada.id}
          anoTemporada={temporada.ano}
          categorias={temporada.categorias}
          comIndicacao={(temporada.indicacaoPercentual ?? 0) > 0}
          torneioAberto={temporada.publico === 'Aberto'}
          categoriasIniciais={categoriaFiltro === 'todas' ? [] : [categoriaFiltro]}
          onFechar={() => setModal(null)}
          onEnviado={() => { setModal(null); setAviso({ texto: 'Inscrição enviada.', erro: false }); carregar(); }}
        />
      )}
      {modal?.tipo === 'aprovar' && (
        <ModalAprovar nome={`${modal.ficha.pessoa.nome} — ${modal.pedido.nome}`} fichaId={modal.ficha.id} foraDoEsperado={modal.pedido.foraDoEsperado}
          avisoDaDiretoria={modal.ficha.origem === 'Diretoria'} onFechar={() => setModal(null)}
          linkAtual={modal.ficha.linkDePagamento}
          onConfirmar={({ justificativa, avisar, link }) => executar(() => modal.pedido.ehAssociacao ? aprovarAssociacao(modal.ficha.id, avisar, link) : aprovarInscricao(modal.pedido.id, justificativa, avisar, link),
            celular ? `${modal.ficha.pessoa.nome} aprovado(a) em ${modal.pedido.nome}.` : 'Inscrição aprovada.')} />
      )}
      {modal?.tipo === 'recusar' && (
        <ModalRecusar nome={`${modal.ficha.pessoa.nome} — ${modal.pedido.nome}`} avisoDaDiretoria={modal.ficha.origem === 'Diretoria'} onFechar={() => setModal(null)}
          onConfirmar={({ motivo, avisar }) => executar(() => modal.pedido.ehAssociacao ? recusarAssociacao(modal.ficha.id, motivo, avisar) : recusarInscricao(modal.pedido.id, motivo, avisar),
            celular ? `${modal.ficha.pessoa.nome}: ${modal.pedido.nome} recusada e mantida no histórico.` : 'Categoria recusada e mantida no histórico.')} />
      )}
      {modal?.tipo === 'taxa' && (
        <ModalPagamento tipo="taxa" nome={modal.ficha.pessoa.nome} taxa={devidoDe(modal.ficha) > 0 ? devidoDe(modal.ficha) : null} avisoDaDiretoria={modal.ficha.origem === 'Diretoria'} enviarComprovante={arq => enviarComprovante(modal.ficha.id, arq)} buscarAConferir={() => listarComprovantesAConferir(modal.ficha.id)} onFechar={() => setModal(null)}
          onConfirmar={({ dataIso, avisar, ...comp }) => executar(() => registrarPagamentoTaxa(modal.ficha.id, dataIso, avisar, comprovanteDe(comp)),
            `Taxa registrada: ${modal.ficha.pessoa.nome} agora é Associado.`)} />
      )}
      {modal?.tipo === 'saldo' && (
        <ModalPagamento tipo="saldo" nome={modal.ficha.pessoa.nome} saldo={modal.ficha.financeiro.saldo ?? 0} enviarComprovante={arq => enviarComprovante(modal.ficha.id, arq)} buscarAConferir={() => listarComprovantesAConferir(modal.ficha.id)} onFechar={() => setModal(null)}
          onConfirmar={({ valor, dataIso, ...comp }) => executar(() => registrarPagamentoSaldo(modal.ficha.id, valor!, dataIso, comprovanteDe(comp)), 'Pagamento registrado.')} />
      )}
      {modal?.tipo === 'editar' && (
        <ModalEditarFicha ficha={modal.ficha} onFechar={() => setModal(null)}
          onConfirmar={({ complementares, ...dados }) => executar(async () => {
            await editarDadosDaFicha(modal.ficha.id, dados);
            if (complementares) await salvarDadosComplementares(modal.ficha.id, complementares);
          }, 'Dados da ficha salvos.')} />
      )}
      {modal?.tipo === 'identificacao' && (
        <ModalIdentificacao ficha={modal.ficha} anoTemporada={temporada.ano} onFechar={() => setModal(null)}
          onConfirmar={dados => executar(() => corrigirIdentificacao(modal.ficha.pessoa.id, dados), 'Identificação corrigida e registrada na auditoria.')} />
      )}
      {modal?.tipo === 'ligacao' && (
        <ModalLigacaoDeConta ficha={modal.ficha} onFechar={() => setModal(null)}
          onConfirmar={email => executar(() => autorizarLigacaoDeConta(modal.ficha.pessoa.id, email), email ? 'Ligação autorizada e registrada na auditoria.' : 'Autorização cancelada.')} />
      )}
      {modal?.tipo === 'unir' && (
        <ModalUnir ficha={modal.ficha} onFechar={() => setModal(null)}
          onConfirmar={cpf => executar(() => unirCadastros(modal.ficha.pessoa.id, cpf), 'Cadastros unidos e registrados na auditoria.')} />
      )}
      {modal?.tipo === 'indicacao' && (
        <ModalIndicacao ficha={modal.ficha} candidatos={fichas} percentual={temporada.indicacaoPercentual} onFechar={() => setModal(null)}
          onConfirmar={indicadorId => executar(() => definirIndicador(modal.ficha.id, indicadorId), indicadorId ? 'Indicação vinculada.' : 'Vínculo de indicação desfeito.')} />
      )}
      {modal?.tipo === 'pagamentos' && (
        <ModalPagamentos ficha={fichas.find(x => x.id === modal.ficha.id) ?? modal.ficha} somenteLeitura={encerrada} onFechar={() => setModal(null)}
          onEstornar={(pagamentoId, motivo) => executar(() => estornarPagamento(modal.ficha.id, pagamentoId, motivo), 'Pagamento estornado e registrado no histórico.')}
          onResolverExcedente={(pagamentoId, nota) => executar(() => resolverExcedente(modal.ficha.id, pagamentoId, nota), 'Valor pago a mais marcado como resolvido.')} />
      )}
      {modal?.tipo === 'cobranca-ficha' && (
        <ModalCobrancaDaFicha ficha={fichas.find(x => x.id === modal.ficha.id) ?? modal.ficha} aoFechar={() => setModal(null)}
          aoConcluir={async texto => { setModal(null); setAviso({ texto, erro: false }); await carregar(); }} />
      )}
      {modal?.tipo === 'descontos' && (
        <ModalDescontosDaFicha ficha={fichas.find(x => x.id === modal.ficha.id) ?? modal.ficha} tipos={tipos} somenteLeitura={encerrada} onFechar={() => setModal(null)}
          onAplicar={async dados => { await aplicarDescontoIndividual(modal.ficha.id, dados); setAviso({ texto: 'Desconto aplicado.', erro: false }); await carregar(); }}
          onRemover={async d => { await removerDescontoIndividual(modal.ficha.id, d.id); setAviso({ texto: 'Desconto removido.', erro: false }); await carregar(); }} />
      )}
      {modal?.tipo === 'link-online' && (
        <ModalLinkOnline ficha={modal.ficha} taxa={devidoDe(modal.ficha) > 0 ? devidoDe(modal.ficha) : null} onMudou={carregar} onFechar={() => setModal(null)} />
      )}
      {modal?.tipo === 'link' && (
        <ModalLinkDePagamento ficha={modal.ficha} onFechar={() => setModal(null)}
          onConfirmar={link => executar(() => definirLinkDePagamento(modal.ficha.id, link), link ? 'Link de pagamento salvo.' : 'Link de pagamento removido.')} />
      )}
      {(modal?.tipo === 'whatsapp' || modal?.tipo === 'aviso-email') && (
        <ModalAviso ficha={modal.ficha} canal={modal.tipo === 'whatsapp' ? 'whatsapp' : 'email'} onFechar={() => setModal(null)}
          onConcluido={texto => { setModal(null); setAviso({ texto, erro: false }); }} />
      )}
      {modal?.tipo === 'incluir' && (
        <ModalIncluirEmCategoria ficha={modal.ficha} categorias={temporada.categorias} onFechar={() => setModal(null)}
          onConfirmar={dados => executar(() => incluirEmCategoria(modal.ficha.id, dados), `${modal.ficha.pessoa.nome} agora participa do campeonato: aprove o pedido da categoria.`)} />
      )}
      {modal?.tipo === 'reabrir' && (
        <ModalReabrir nome={`${modal.ficha.pessoa.nome} — ${modal.pedido.nome}`} motivoAnterior={modal.pedido.motivoRecusa} onFechar={() => setModal(null)}
          onConfirmar={() => executar(() => modal.pedido.ehAssociacao ? reabrirAssociacao(modal.ficha.id) : reabrirPedido(modal.pedido.id), 'Pedido reaberto: está pendente.')} />
      )}
      {modal?.tipo === 'desfazer' && (
        <ModalDesfazerAprovacao nome={`${modal.ficha.pessoa.nome} — ${modal.pedido.nome}`} onFechar={() => setModal(null)}
          onConfirmar={motivo => executar(() => modal.pedido.ehAssociacao ? desfazerAprovacaoDeAssociacao(modal.ficha.id, motivo) : desfazerAprovacao(modal.pedido.id, motivo), 'Aprovação desfeita: o pedido voltou para pendente.')} />
      )}
      {modal?.tipo === 'exportar' && (
        <ModalExportar temporadaId={temporada.id} ano={temporada.ano} quantidade={ordenadas.length}
          rotuloFiltro={`${filtro === 'Todas' ? 'todas as situações' : ROTULO[filtro]}${categoriaFiltro === 'todas' ? '' : ', uma categoria'}${busca.trim() ? ', com busca' : ''}`}
          filtro={{ status: filtro, categoriaId: categoriaFiltro, busca }}
          onFechar={exportou => { setModal(null); if (exportou) setAviso({ texto: 'Arquivo gerado (a exportação foi registrada).', erro: false }); }} />
      )}
      {modal?.tipo === 'importar' && (
        <ModalImportar temporadaId={temporada.id} onFechar={() => setModal(null)}
          onConcluido={r => { setModal(null); setAviso({ texto: `Importação concluída: ${r.criadas} criadas, ${r.ignoradas} ignoradas, ${r.comErro} com erro.`, erro: r.comErro > 0 }); void carregar(); }} />
      )}
      {modal?.tipo === 'valores' && (
        <ModalValoresCategorias
          categorias={temporada.categorias}
          onFechar={() => setModal(null)}
          onSalvar={async (categoriaId, valor) => {
            await definirValorCategoria(temporada.id, categoriaId, valor);
            setAviso({ texto: 'Valor salvo.', erro: false });
            await carregar();
          }}
        />
      )}
      {modal?.tipo === 'cobranca' && (
        <ModalCobranca
          taxaAtual={taxa}
          dataLimiteAtual={temporada.dataLimiteDaTaxa}
          onSalvarDataLimite={async v => { await definirDataLimiteDaTaxa(temporada.id, v); setAviso({ texto: 'Data limite salva.', erro: false }); await carregar(); }}
          descontos={temporada.descontos}
          categorias={temporada.categorias}
          tipos={tipos}
          onSalvarTipo={async (tipoId, dados) => {
            if (tipoId) await atualizarTipoDeDesconto(temporada.id, tipoId, dados); else await criarTipoDeDesconto(temporada.id, dados);
            setAviso({ texto: 'Tipo de desconto salvo.', erro: false }); await carregar();
          }}
          onRemoverTipo={async t => { await removerTipoDeDesconto(temporada.id, t.id); setAviso({ texto: 'Tipo de desconto removido.', erro: false }); await carregar(); }}
          onFechar={() => setModal(null)}
          onSalvarTaxa={async v => { await definirTaxaInscricao(temporada.id, v); setAviso({ texto: 'Taxa salva.', erro: false }); await carregar(); }}
          onSalvarDesconto={async d => { await definirDesconto(temporada.id, d); setAviso({ texto: 'Desconto salvo.', erro: false }); await carregar(); }}
          onRemoverDesconto={async d => { await removerDesconto(temporada.id, d.id); setAviso({ texto: 'Desconto removido.', erro: false }); await carregar(); }}
        />
      )}

      {celular && mostrarTopo && (
        <button className={styles.btnTopo} aria-label="Voltar ao topo" onClick={() => window.scrollTo({ top: 0, behavior: 'smooth' })}>↑</button>
      )}

      {aviso && <div className={`${styles.toast} ${aviso.erro ? styles.toastErro : ''}`} role="status">{aviso.texto}</div>}
    </div>
  );
}
