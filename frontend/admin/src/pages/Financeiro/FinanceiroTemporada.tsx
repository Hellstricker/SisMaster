import { useCallback, useEffect, useMemo, useState } from 'react';
import { useNavigate, useParams } from 'react-router-dom';
import {
  type Ficha,
  abrirComprovante,
  estornarPagamento,
  resolverExcedente,
  listarFichasDaTemporada,
  comprovanteDe,
  enviarComprovante,
  listarComprovantesAConferir,
  registrarPagamentoSaldo,
  registrarPagamentoTaxa,
  definirPlanoIndividual,
  removerPlanoIndividual,
} from '../../api/inscricoes';
import Trilha from '../../components/Trilha/Trilha';
import { useTitulo } from '../../hooks/useTitulo';
import { type TemporadaDetalhe, obterTemporada } from '../../api/temporadas';
import { formatarData, formatarMoeda } from '../../utils/formatacao';
import { ModalPagamento } from '../Inscricoes/ModaisDiretoria';
import { ModalPagamentos } from '../Inscricoes/ModaisG7';
import PorEquipe from './PorEquipe';
import ModalCobrancaDaFicha from './CobrancaDaFicha';
import { ModalPlanoIndividual, ModalVoltarAoPlanoDaTemporada, type PlanoDeParcelas } from './PlanoIndividual';
import styles from '../Inscricoes/Inscricoes.module.css';

type Situacao = 'Recusada' | 'Pendente' | 'TaxaAReceber' | 'SemCobranca' | 'EmAberto' | 'Quitada';
type Filtro = 'todas' | 'aberto' | 'atrasadas' | 'quitada' | 'semcobranca' | 'soassoc';
type Aba = 'fichas' | 'equipes' | 'extrato';
type Modal = { tipo: 'taxa' | 'saldo' | 'pagamentos' | 'parcelas' | 'plano' | 'voltarplano' | 'cobranca'; ficha: Ficha };

const ROTULO: Record<Situacao, string> = {
  Recusada: 'Recusada',
  Pendente: 'Pendente de análise',
  TaxaAReceber: 'Taxa a receber',
  SemCobranca: 'Sem cobrança final ainda',
  EmAberto: 'Em aberto',
  Quitada: 'Quitada',
};
const ESTILO: Record<Situacao, string> = {
  Recusada: styles.stRecusada,
  Pendente: styles.stPendente,
  TaxaAReceber: styles.stAguardandoPagamento,
  SemCobranca: styles.stPendente,
  EmAberto: styles.stAguardandoPagamento,
  Quitada: styles.stEfetivada,
};

/** Em que pé está a conta da ficha, só com o que o sistema já guarda (taxa, pagamentos, cobrança final). */
function situacaoDa(f: Ficha): Situacao {
  const ativas = f.categorias.filter(c => c.status !== 'Recusada');
  if (ativas.length === 0) return 'Recusada';
  const fin = f.financeiro;
  if (fin.cobrancaGerada) return (fin.saldo ?? 0) > 0.004 ? 'EmAberto' : 'Quitada';
  if (!fin.taxaPaga) return ativas.some(c => c.status === 'AguardandoPagamento') ? 'TaxaAReceber' : 'Pendente';
  return f.soAssociacao ? 'Quitada' : 'SemCobranca';
}

/** Dias da parcela vencida mais antiga ainda em aberto (0 = nenhuma atrasada). */
function atrasoDa(f: Ficha): number {
  return Math.max(0, ...(f.financeiro.parcelas ?? []).filter(p => p.situacao === 'Atrasada').map(p => p.diasEmAtraso));
}

/** Quanto falta pagar da ficha: o saldo, se há cobrança; senão a taxa, se ainda não foi paga e o pedido foi aprovado. */
function faltaDa(f: Ficha, taxa: number): number {
  const s = situacaoDa(f);
  if (s === 'EmAberto') return f.financeiro.saldo ?? 0;
  if (s === 'TaxaAReceber') return taxa;
  return 0;
}

const nomesDasCategorias = (f: Ficha) => {
  const c = f.categorias.filter(x => x.status !== 'Recusada').map(x => x.nome);
  return c.length ? c.join(' · ') : '—';
};

/**
 * Financeiro da temporada: acompanhamento do que foi recebido e do que falta, com o que o sistema já guarda
 * (taxa, pagamentos, estornos, descontos e cobrança final). A análise dos pedidos continua em Inscrições.
 */
export default function FinanceiroTemporada() {
  const { id } = useParams<{ id: string }>();
  const navigate = useNavigate();
  const [temporada, setTemporada] = useState<TemporadaDetalhe | null>(null);
  useTitulo('Financeiro', temporada?.campeonatoNome, temporada && `Temporada ${temporada.ano}`);
  const [fichas, setFichas] = useState<Ficha[]>([]);
  const [loading, setLoading] = useState(true);
  const [erro, setErro] = useState('');
  const [aba, setAba] = useState<Aba>('fichas');
  const [filtro, setFiltro] = useState<Filtro>('todas');
  const [busca, setBusca] = useState('');
  const [modal, setModal] = useState<Modal | null>(null);
  const [menuAberto, setMenuAberto] = useState<string | null>(null);
  const [menuPos, setMenuPos] = useState<{ top?: number; bottom?: number; right: number; maxHeight?: number }>({ right: 0 });
  const [aviso, setAviso] = useState<{ texto: string; erro: boolean } | null>(null);

  const carregar = useCallback(async () => {
    if (!id) return;
    try {
      setErro('');
      const [t, f] = await Promise.all([obterTemporada(id), listarFichasDaTemporada(id)]);
      setTemporada(t);
      setFichas(f);
    } catch (e) {
      setErro(e instanceof Error ? e.message : 'Não foi possível carregar o financeiro.');
    } finally {
      setLoading(false);
    }
  }, [id]);

  useEffect(() => { carregar(); }, [carregar]);

  useEffect(() => {
    if (!aviso) return;
    const t = setTimeout(() => setAviso(null), 4000);
    return () => clearTimeout(t);
  }, [aviso]);

  // O menu "Mais" usa posição fixa, calculada pelo botão: a tabela tem rolagem própria e cortaria um menu posicionado dentro dela.
  function abrirMenu(botao: HTMLElement, fichaId: string) {
    if (menuAberto === fichaId) { setMenuAberto(null); return; }
    const r = botao.getBoundingClientRect();
    const right = window.innerWidth - r.right;
    const abaixo = window.innerHeight - r.bottom - 12;
    const acima = r.top - 12;
    setMenuPos(abaixo > 260 || abaixo >= acima
      ? { top: r.bottom + 4, right, maxHeight: abaixo }
      : { bottom: window.innerHeight - r.top + 4, right, maxHeight: acima });
    setMenuAberto(fichaId);
  }

  useEffect(() => {
    if (menuAberto === null) return;
    const fechar = () => setMenuAberto(null);
    document.addEventListener('click', fechar);
    window.addEventListener('resize', fechar);
    // Rolar a página ou a tabela fecha o menu (a posição é fixa); os primeiros instantes são ignorados por causa da rolagem do próprio clique.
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

  const taxa = temporada?.taxaInscricao ?? 0;
  const planoDaTemporada: PlanoDeParcelas | null = temporada?.planoPrimeiraParcela && temporada.planoNumeroParcelas && temporada.planoDiaVencimento
    ? { primeiraParcela: temporada.planoPrimeiraParcela, numeroParcelas: temporada.planoNumeroParcelas, diaVencimento: temporada.planoDiaVencimento } : null;

  const resumo = useMemo(() => {
    let taxaRecebida = 0, saldoRecebido = 0, taxaAReceber = 0, saldoAReceber = 0, taxaEmAnalise = 0;
    let previsto = 0, dComb = 0, dInd = 0, dIndiv = 0, comCobranca = 0, quitadas = 0, abertas = 0;
    for (const f of fichas) {
      const fin = f.financeiro;
      for (const p of fin.pagamentos) {
        if (p.estornado) continue;
        if (p.tipo === 'Taxa') taxaRecebida += p.valor; else saldoRecebido += p.valor;
      }
      const s = situacaoDa(f);
      // O que a ficha deve de taxa: a do torneio mais a anuidade do período, de quem ainda não é associado nele.
      const devidoTaxa = fin.taxaDevida ?? taxa;
      if (s === 'TaxaAReceber') taxaAReceber += devidoTaxa;
      if (s === 'Pendente') taxaEmAnalise += devidoTaxa;
      if (fin.cobrancaGerada) {
        comCobranca++;
        previsto += fin.valorFinal ?? 0;
        saldoAReceber += Math.max(fin.saldo ?? 0, 0);
        const ind = fin.valorDescontoIndicacao ?? 0, indiv = fin.valorDescontoIndividual ?? 0;
        dInd += ind; dIndiv += indiv; dComb += Math.max((fin.valorDesconto ?? 0) - ind - indiv, 0);
        if (s === 'Quitada') quitadas++; else abertas++;
      }
    }
    const recebido = taxaRecebida + saldoRecebido;
    return { taxaRecebida, saldoRecebido, taxaAReceber, saldoAReceber, taxaEmAnalise, previsto, dComb, dInd, dIndiv, comCobranca, quitadas, abertas, recebido, aReceber: taxaAReceber + saldoAReceber };
  }, [fichas, taxa]);

  const linhas = useMemo(() => {
    const termo = busca.trim().toLowerCase();
    const digitos = busca.replace(/\D/g, '');
    return fichas
      .filter(f => {
        const s = situacaoDa(f);
        if (filtro === 'aberto') return s === 'EmAberto' || s === 'TaxaAReceber';
        if (filtro === 'atrasadas') return atrasoDa(f) > 0;
        if (filtro === 'quitada') return s === 'Quitada';
        if (filtro === 'semcobranca') return s === 'SemCobranca';
        if (filtro === 'soassoc') return f.soAssociacao;
        return true;
      })
      .filter(f => termo === '' || f.pessoa.nome.toLowerCase().includes(termo) || (f.pessoa.apelido ?? '').toLowerCase().includes(termo)
        || (digitos !== '' && f.pessoa.cpf.replace(/\D/g, '').includes(digitos)))
      .sort((a, b) => a.pessoa.nome.localeCompare(b.pessoa.nome, 'pt-BR', { sensitivity: 'base' }));
  }, [fichas, filtro, busca]);

  const extrato = useMemo(() => fichas
    .flatMap(f => f.financeiro.pagamentos.map(p => ({ ...p, ficha: f })))
    .sort((a, b) => b.data.localeCompare(a.data) || a.ficha.pessoa.nome.localeCompare(b.ficha.pessoa.nome, 'pt-BR')), [fichas]);

  async function executar(fn: () => Promise<void>, sucesso: string) {
    await fn();
    setModal(null);
    setAviso({ texto: sucesso, erro: false });
    await carregar();
  }

  if (loading) return <div className={styles.page}><p className={styles.info}>Carregando...</p></div>;
  if (erro || !temporada) return <div className={styles.page}><p className={styles.erroGlobal}>{erro || 'Temporada não encontrada.'}</p></div>;

  const encerrada = temporada.status === 'Encerrada';
  const habilitadas = temporada.inscricoesHabilitadas;
  const haCobranca = resumo.comCobranca > 0;
  const tile = (valor: string, rotulo: string, extra?: string) => (
    <div className={`${styles.tile} ${styles.tileFixo}`}>
      <span className={styles.tileN}>{valor}</span>
      <span className={styles.tileL}>{rotulo}</span>
      {extra && <span className={styles.mutado}>{extra}</span>}
    </div>
  );
  const linhaResumo = (rotulo: string, valor: number, forte = false) => (valor === 0 && !forte && /a receber|Por /.test(rotulo) ? null :
    <tr key={rotulo}><td>{forte ? <b>{rotulo}</b> : rotulo}</td><td className={styles.direita}>{forte ? <b>{formatarMoeda(valor)}</b> : formatarMoeda(valor)}</td></tr>
  );
  const fichaAtual = (f: Ficha) => fichas.find(x => x.id === f.id) ?? f;

  return (
    <div className={styles.page}>
      <div className={styles.topbar} style={{ display: 'flex', gap: 8, flexWrap: 'wrap', justifyContent: 'space-between' }}>
        <button className={styles.btnVoltar} onClick={() => navigate(`/temporadas/${temporada.id}`)}>‹ Voltar à temporada</button>
        <button className={styles.btnSecondary} onClick={() => navigate(`/temporadas/${temporada.id}/inscricoes`)}>Ir para Inscrições ›</button>
      </div>
      <Trilha passos={[
        { rotulo: 'Associação', para: `/associacoes/${temporada.associacaoId}` },
        { rotulo: temporada.campeonatoNome ?? 'Campeonato', para: `/campeonatos/${temporada.campeonatoId}` },
        { rotulo: `Temporada ${temporada.ano}`, para: `/temporadas/${temporada.id}` },
        { rotulo: 'Financeiro' },
      ]} />

      {aviso && (
        <div className={`${styles.banner} ${aviso.erro ? styles.bannerOff : styles.bannerOn}`} role={aviso.erro ? 'alert' : 'status'}>{aviso.texto}</div>
      )}

      <h1 className={styles.titulo}>Financeiro — Temporada {temporada.ano}</h1>
      <p className={styles.sub}>
        Acompanhamento do que foi recebido e do que falta: taxa de inscrição, pagamentos, estornos, descontos e cobrança final.
        A análise dos pedidos continua em Inscrições.
      </p>

      <div className={`${styles.banner} ${haCobranca ? styles.bannerOn : styles.bannerOff}`}>
        <span>
          {haCobranca
            ? <><b>Cobranças geradas.</b> {resumo.comCobranca} {resumo.comCobranca === 1 ? 'ficha' : 'fichas'} com cobrança final.</>
            : habilitadas
              ? <><b>Inscrições habilitadas.</b> Ainda não há cobrança final: aqui você acompanha as taxas de inscrição.</>
              : <><b>Inscrições desabilitadas.</b> Já é possível gerar as cobranças finais, em Inscrições.</>}
        </span>
      </div>

      <div className={styles.tiles}>
        {tile(formatarMoeda(resumo.recebido), 'Recebido', `taxas ${formatarMoeda(resumo.taxaRecebida)} · cobrança final ${formatarMoeda(resumo.saldoRecebido)}`)}
        {tile(formatarMoeda(resumo.aReceber), 'A receber', `taxas ${formatarMoeda(resumo.taxaAReceber)} · cobrança final ${formatarMoeda(resumo.saldoAReceber)}`)}
        {tile(formatarMoeda(resumo.dComb + resumo.dInd + resumo.dIndiv), 'Descontos concedidos')}
        {tile(haCobranca ? formatarMoeda(resumo.previsto) : '—', 'Cobrança final prevista', haCobranca ? `${resumo.quitadas} quitadas · ${resumo.abertas} em aberto` : 'ainda não gerada')}
      </div>
      {resumo.taxaEmAnalise > 0 && (
        <p className={styles.dica} style={{ marginTop: -4, marginBottom: 12 }}>
          Mais {formatarMoeda(resumo.taxaEmAnalise)} em taxas de fichas ainda pendentes de análise (entram em “a receber” quando forem aprovadas).
        </p>
      )}

      <div style={{ display: 'grid', gridTemplateColumns: 'repeat(auto-fit, minmax(320px, 1fr))', gap: 12 }}>
        <div className={styles.card}>
          <h2 style={{ fontSize: 14, margin: '0 0 8px' }}>Receita por origem</h2>
          <table className={styles.tabela}><tbody>
            {linhaResumo('Taxa de inscrição — recebida', resumo.taxaRecebida)}
            {linhaResumo('Taxa de inscrição — a receber', resumo.taxaAReceber)}
            {linhaResumo('Cobrança final — recebida', resumo.saldoRecebido)}
            {linhaResumo('Cobrança final — a receber', resumo.saldoAReceber)}
          </tbody></table>
        </div>
        <div className={styles.card}>
          <h2 style={{ fontSize: 14, margin: '0 0 8px' }}>Descontos concedidos</h2>
          <table className={styles.tabela}><tbody>
            {linhaResumo('Por combinação de categorias', resumo.dComb)}
            {linhaResumo('Por indicação', resumo.dInd)}
            {linhaResumo('Individuais (ex.: ABABAS CAMP)', resumo.dIndiv)}
            {linhaResumo('Total de descontos', resumo.dComb + resumo.dInd + resumo.dIndiv, true)}
          </tbody></table>
        </div>
      </div>

      <div className={styles.toolbar} style={{ marginTop: 16 }}>
        <div className={styles.tabs}>
          <button className={`${styles.tab} ${aba === 'fichas' ? styles.tabAtiva : ''}`} onClick={() => setAba('fichas')}>Fichas</button>
          {temporada.publico === 'Aberto' && (
            <button className={`${styles.tab} ${aba === 'equipes' ? styles.tabAtiva : ''}`} onClick={() => setAba('equipes')}>Por equipe</button>
          )}
          <button className={`${styles.tab} ${aba === 'extrato' ? styles.tabAtiva : ''}`} onClick={() => setAba('extrato')}>Extrato de lançamentos <small>{extrato.length}</small></button>
        </div>
      </div>

      {aba === 'fichas' && (
        <>
          <div className={styles.toolbar}>
            <div className={styles.tabs}>
              {([['todas', 'Todas'], ['aberto', 'Em aberto'], ['atrasadas', 'Com parcela atrasada'], ['quitada', 'Quitadas'], ['semcobranca', 'Sem cobrança ainda'], ['soassoc', 'Só associação']] as [Filtro, string][]).map(([k, r]) => (
                <button key={k} className={`${styles.tab} ${filtro === k ? styles.tabAtiva : ''}`} onClick={() => setFiltro(k)}>{r}</button>
              ))}
            </div>
            <input className={`${styles.input} ${styles.busca}`} placeholder="Buscar por nome, apelido ou CPF" value={busca} onChange={e => setBusca(e.target.value)} />
          </div>
          <div className={styles.tabelaWrap}>
            <table className={styles.tabela}>
              <thead><tr>
                <th>Pessoa</th><th>Categorias</th><th>Situação</th>
                <th className={styles.direita}>Devido</th><th className={styles.direita}>Pago</th><th className={styles.direita}>Saldo</th><th>Plano</th><th>Ações</th>
              </tr></thead>
              <tbody>
                {linhas.length === 0 && <tr><td colSpan={8} className={styles.vazio}>Nenhuma ficha neste filtro.</td></tr>}
                {linhas.map(f => {
                  const s = situacaoDa(f), fin = f.financeiro, falta = faltaDa(f, fin.taxaDevida ?? taxa);
                  const devido = fin.cobrancaGerada ? fin.valorFinal : (s === 'TaxaAReceber' || s === 'Pendente' ? (fin.taxaDevida ?? taxa) : null);
                  return (
                    <tr key={f.id}>
                      <td className={styles.pessoa}><b>{f.pessoa.nome}{f.pessoa.apelido ? ` “${f.pessoa.apelido}”` : ''}</b><span>{f.pessoa.cpf}</span></td>
                      <td>{nomesDasCategorias(f)}</td>
                      <td>{!(s === 'EmAberto' && atrasoDa(f) > 0) && <span className={`${styles.selo} ${ESTILO[s]}`}>{ROTULO[s]}</span>}{atrasoDa(f) > 0 && <> <span className={`${styles.selo} ${styles.stRecusada}`}>Atrasada {atrasoDa(f)} d</span></>}{f.comprovantesAConferir > 0 && <> <span className={`${styles.selo} ${styles.stAguardandoPagamento}`} title="A pessoa enviou comprovante pelo site. Registre o pagamento escolhendo o arquivo na janela de pagamento.">📎 {f.comprovantesAConferir} a conferir</span></>}{f.estornoNoCartaoAAcertar && <> <span className={`${styles.selo} ${styles.stRecusada}`} title="O provedor já devolveu a taxa no cartão, mas o lançamento continua na ficha. Para acertar, abra Ver / estornar pagamentos (isso também tira o atleta da efetivação).">Estorno no cartão: acertar a taxa</span></>}</td>
                      <td className={styles.direita}>{devido == null ? '—' : formatarMoeda(devido)}</td>
                      <td className={styles.direita}>{formatarMoeda(fin.totalPago)}</td>
                      <td className={styles.direita}>{s === 'SemCobranca' || s === 'Recusada' || s === 'Pendente' ? '—' : <b>{formatarMoeda(falta)}</b>}</td>
                      <td>
                        {!fin.cobrancaGerada || (!fin.planoIndividual && !planoDaTemporada) ? <span className={styles.mutado}>—</span> : (
                          <span style={{ whiteSpace: 'nowrap' }} title={fin.planoIndividual ? 'Plano só desta ficha, definido pela diretoria' : 'Plano da temporada'}>
                            {fin.planoIndividual ? <b>Individual</b> : 'Da temporada'}{' · '}<small className={styles.mutado}>{fin.planoIndividual?.numeroParcelas ?? planoDaTemporada!.numeroParcelas}x · dia {fin.planoIndividual?.diaVencimento ?? planoDaTemporada!.diaVencimento}</small>
                          </span>
                        )}
                      </td>
                      <td onClick={e => e.stopPropagation()}>
                        <div style={{ display: 'flex', gap: 6, flexWrap: 'wrap' }}>
                          {(s === 'TaxaAReceber' || s === 'EmAberto') && (
                            <button className={`${styles.btnPrimary} ${styles.btnSm}`} disabled={encerrada}
                              onClick={() => setModal({ tipo: s === 'TaxaAReceber' ? 'taxa' : 'saldo', ficha: f })}>
                              {s === 'TaxaAReceber' ? 'Registrar taxa…' : 'Registrar pagamento…'}
                            </button>
                          )}
                          {s === 'SemCobranca' && (
                            <button className={`${styles.btnPrimary} ${styles.btnSm}`} disabled={encerrada || habilitadas}
                              title={habilitadas ? 'Desabilite as inscrições da temporada antes de gerar cobranças.' : ''}
                              onClick={() => setModal({ tipo: 'cobranca', ficha: f })}>Gerar cobrança…</button>
                          )}
                          {!(s === 'TaxaAReceber' || s === 'EmAberto' || s === 'SemCobranca') && (
                            <button className={`${styles.btnSecondary} ${styles.btnSm}`} onClick={() => setModal({ tipo: 'pagamentos', ficha: f })}>
                              Pagamentos{fin.pagamentos.length ? ` (${fin.pagamentos.length})` : ''}
                            </button>
                          )}
                          <span className={styles.menuWrap}>
                            <button className={`${styles.btnSecondary} ${styles.btnSm}`} aria-haspopup="menu" aria-expanded={menuAberto === f.id}
                              onClick={e => { e.stopPropagation(); abrirMenu(e.currentTarget, f.id); }}>Mais ▾</button>
                            {menuAberto === f.id && (
                              <div className={styles.menuLista} role="menu" style={menuPos}>
                                {(fin.parcelas?.length ?? 0) > 0 ? (
                                  <button role="menuitem" className={styles.menuItem}
                                    onClick={() => { setMenuAberto(null); setModal({ tipo: 'parcelas', ficha: f }); }}>
                                    Parcelas ({fin.parcelas!.filter(p => p.situacao === 'Paga').length}/{fin.parcelas!.length})
                                  </button>
                                ) : fin.cobrancaGerada && !encerrada && (fin.valorFinal ?? 0) > taxa && (
                                  <button role="menuitem" className={styles.menuItem}
                                    onClick={() => { setMenuAberto(null); setModal({ tipo: 'plano', ficha: f }); }}>Parcelar…</button>
                                )}
                                <button role="menuitem" className={styles.menuItem}
                                  onClick={() => { setMenuAberto(null); setModal({ tipo: 'pagamentos', ficha: f }); }}>
                                  Pagamentos{fin.pagamentos.length ? ` (${fin.pagamentos.length})` : ''}
                                </button>
                                <button role="menuitem" className={styles.menuItem}
                                  onClick={() => navigate(`/temporadas/${temporada.id}/inscricoes`)}>Abrir em Inscrições ›</button>
                                {fin.cobrancaGerada && (
                                  <button role="menuitem" className={styles.menuItem}
                                    disabled={encerrada || habilitadas}
                                    title={habilitadas ? 'Desabilite as inscrições da temporada antes de recalcular cobranças.' : ''}
                                    onClick={() => setModal({ tipo: 'cobranca', ficha: f })}>Recalcular cobrança…</button>
                                )}
                              </div>
                            )}
                          </span>
                        </div>
                      </td>
                    </tr>
                  );
                })}
              </tbody>
            </table>
          </div>
          <p className={styles.dica}>
            Saldo = valor final da cobrança − tudo que já foi pago (a taxa conta como pagamento). Antes de gerar a cobrança final, “Devido” mostra só a taxa.
            Descontos, link de pagamento e avisos continuam no menu de ações da ficha, em Inscrições.
          </p>
        </>
      )}

      {aba === 'equipes' && temporada.publico === 'Aberto' && (
        <PorEquipe temporadaId={temporada.id} fichas={fichas} taxa={taxa} somenteLeitura={encerrada}
          onRegistrado={async texto => { setAviso({ texto, erro: false }); await carregar(); }} />
      )}

      {aba === 'extrato' && (
        <>
          <div className={styles.tabelaWrap}>
            <table className={styles.tabela}>
              <thead><tr><th>Data</th><th>Pessoa</th><th>Tipo</th><th className={styles.direita}>Valor</th><th>Situação</th></tr></thead>
              <tbody>
                {extrato.length === 0 && <tr><td colSpan={5} className={styles.vazio}>Nenhum lançamento ainda. Os pagamentos aparecem aqui assim que forem registrados.</td></tr>}
                {extrato.map(p => (
                  <tr key={p.id} style={p.estornado ? { color: 'var(--pill-inactive-text)' } : undefined}>
                    <td>{formatarData(p.data)}</td>
                    <td>{p.ficha.pessoa.nome}</td>
                    <td>{p.tipo === 'Taxa' ? 'Taxa de inscrição' : 'Cobrança final'}</td>
                    <td className={styles.direita}>{formatarMoeda(p.valor)}</td>
                    <td>{p.estornado ? `Estornado${p.estornadoEm ? ' em ' + formatarData(p.estornadoEm) : ''}${p.motivoEstorno ? ` — ${p.motivoEstorno}` : ''}` : 'Registrado'}{p.comprovanteId && <> · <button type="button" className={styles.btnSecondary} style={{ padding: '0 6px' }} onClick={() => void abrirComprovante(p.ficha.id, p.comprovanteId!)}>📎 {p.comprovanteNome ?? 'comprovante'}</button></>}</td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
          <p className={styles.dica}>Estorno aparece em vermelho, com o motivo, e não apaga o lançamento original.</p>
        </>
      )}

      {modal?.tipo === 'taxa' && (
        <ModalPagamento tipo="taxa" nome={modal.ficha.pessoa.nome} taxa={modal.ficha.financeiro.taxaDevida ?? temporada.taxaInscricao} avisoDaDiretoria={modal.ficha.origem === 'Diretoria'} enviarComprovante={arq => enviarComprovante(modal.ficha.id, arq)} buscarAConferir={() => listarComprovantesAConferir(modal.ficha.id)} onFechar={() => setModal(null)}
          onConfirmar={({ dataIso, avisar, ...comp }) => executar(() => registrarPagamentoTaxa(modal.ficha.id, dataIso, avisar, comprovanteDe(comp)),
            `Taxa registrada: ${modal.ficha.pessoa.nome} agora é Associado.`)} />
      )}
      {modal?.tipo === 'saldo' && (
        <ModalPagamento tipo="saldo" nome={modal.ficha.pessoa.nome} saldo={fichaAtual(modal.ficha).financeiro.saldo ?? 0} enviarComprovante={arq => enviarComprovante(modal.ficha.id, arq)} buscarAConferir={() => listarComprovantesAConferir(modal.ficha.id)} onFechar={() => setModal(null)}
          onConfirmar={({ valor, dataIso, ...comp }) => executar(() => registrarPagamentoSaldo(modal.ficha.id, valor!, dataIso, comprovanteDe(comp)), 'Pagamento registrado.')} />
      )}
      {modal?.tipo === 'parcelas' && (
        <div className={styles.overlay} onMouseDown={e => { if (e.target === e.currentTarget) setModal(null); }}>
          <div className={styles.modal}>
            <h2 className={styles.modalTitulo}>Parcelas — {modal.ficha.pessoa.nome}</h2>
            <p className={styles.modalTexto}>
              Cobrança final de {formatarMoeda(fichaAtual(modal.ficha).financeiro.valorFinal ?? 0)}, menos a taxa de {formatarMoeda(taxa)}, dividida em parcelas.
              O que foi pago quita as parcelas em ordem (pagar adiantado quita as seguintes).{' '}
              {fichaAtual(modal.ficha).financeiro.planoIndividual
                ? <span className={`${styles.selo} ${styles.stAguardandoPagamento}`}>Plano individual</span>
                : <span className={`${styles.selo} ${styles.stPendente}`}>Plano da temporada</span>}
            </p>
            {(() => {
              const pi = fichaAtual(modal.ficha).financeiro.planoIndividual;
              return pi ? (
                <p className={styles.dica} style={{ marginTop: 0, marginBottom: 10 }}>
                  Esta ficha tem plano próprio{planoDaTemporada ? ` (o da temporada é ${planoDaTemporada.numeroParcelas}x, dia ${planoDaTemporada.diaVencimento})` : ''}.
                  Motivo: {pi.motivo}{pi.por || pi.em ? ` · definido${pi.por ? ` por ${pi.por}` : ''}${pi.em ? ` em ${new Date(pi.em).toLocaleString('pt-BR')}` : ''}` : ''}.
                </p>
              ) : null;
            })()}
            <table className={styles.tabela}>
              <thead><tr><th>#</th><th>Vencimento</th><th className={styles.direita}>Valor</th><th className={styles.direita}>Pago</th><th>Situação</th></tr></thead>
              <tbody>
                {(fichaAtual(modal.ficha).financeiro.parcelas ?? []).map(p => (
                  <tr key={p.numero}>
                    <td>{p.numero}</td><td>{formatarData(p.vencimento)}</td>
                    <td className={styles.direita}>{formatarMoeda(p.valor)}</td><td className={styles.direita}>{formatarMoeda(p.pago)}</td>
                    <td>{p.situacao === 'Paga' ? 'Paga' : p.situacao === 'Parcial' ? 'Paga em parte' : p.situacao === 'Atrasada' ? `Atrasada há ${p.diasEmAtraso} d` : 'A vencer'}</td>
                  </tr>
                ))}
              </tbody>
            </table>
            <div className={styles.modalFooter}>
              <button className={styles.btnSecondary} onClick={() => setModal(null)}>Fechar</button>
              {!encerrada && fichaAtual(modal.ficha).financeiro.planoIndividual && (
                <button className={styles.btnSecondary} onClick={() => setModal({ tipo: 'voltarplano', ficha: modal.ficha })}>Voltar ao plano da temporada…</button>
              )}
              {!encerrada && (
                <button className={styles.btnPrimary} onClick={() => setModal({ tipo: 'plano', ficha: modal.ficha })}>
                  {fichaAtual(modal.ficha).financeiro.planoIndividual ? 'Alterar plano desta ficha…' : 'Definir plano individual…'}
                </button>
              )}
            </div>
          </div>
        </div>
      )}
      {modal?.tipo === 'cobranca' && (
        <ModalCobrancaDaFicha ficha={fichaAtual(modal.ficha)} aoFechar={() => setModal(null)}
          aoConcluir={async texto => { setModal(null); setAviso({ texto, erro: false }); await carregar(); }} />
      )}
      {modal?.tipo === 'plano' && (
        <ModalPlanoIndividual ficha={fichaAtual(modal.ficha)} taxa={taxa} planoDaTemporada={planoDaTemporada}
          aoVoltar={() => setModal((fichaAtual(modal.ficha).financeiro.parcelas?.length ?? 0) > 0 || fichaAtual(modal.ficha).financeiro.planoIndividual ? { tipo: 'parcelas', ficha: modal.ficha } : null)}
          aoSalvar={async plano => { await definirPlanoIndividual(modal.ficha.id, plano); setAviso({ texto: 'Plano individual salvo.', erro: false }); await carregar(); setModal({ tipo: 'parcelas', ficha: modal.ficha }); }} />
      )}
      {modal?.tipo === 'voltarplano' && (
        <ModalVoltarAoPlanoDaTemporada ficha={fichaAtual(modal.ficha)} taxa={taxa} planoDaTemporada={planoDaTemporada}
          aoCancelar={() => setModal({ tipo: 'parcelas', ficha: modal.ficha })}
          aoConfirmar={async () => { await removerPlanoIndividual(modal.ficha.id); setAviso({ texto: 'A ficha voltou ao plano da temporada.', erro: false }); await carregar(); setModal(null); }} />
      )}
      {modal?.tipo === 'pagamentos' && (
        <ModalPagamentos ficha={fichaAtual(modal.ficha)} somenteLeitura={encerrada} onFechar={() => setModal(null)}
          onEstornar={(pagamentoId, motivo) => executar(() => estornarPagamento(modal.ficha.id, pagamentoId, motivo), 'Pagamento estornado e registrado no histórico.')}
          onResolverExcedente={(pagamentoId, nota) => executar(() => resolverExcedente(modal.ficha.id, pagamentoId, nota), 'Valor pago a mais marcado como resolvido.')} />
      )}
    </div>
  );
}
