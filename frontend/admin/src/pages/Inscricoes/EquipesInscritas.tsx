import { useCallback, useEffect, useMemo, useState } from 'react';
import { useNavigate, useParams } from 'react-router-dom';
import {
  type AtletaInscrito,
  type DetalheEquipeInscrita,
  type EquipeInscrita,
  type EquipesInscritasDaTemporada,
  type SituacaoEquipeInscrita,
  aprovarEquipeInscrita,
  listarEquipesInscritas,
  obterEquipeInscrita,
  recusarEquipeInscrita,
  registrarTaxasDaEquipe,
  enviarComprovanteDaEquipe,
  gerarLinkDaEquipe,
  listarLinksDaEquipe,
} from '../../api/equipesInscritas';
import DataInput, { dataValida, ddmmParaIso, hojeDdmm } from '../../components/DataInput/DataInput';
import { formatarData, formatarMoeda } from '../../utils/formatacao';
import { type ConfigDoLink, type LinkDePagamentoOnline, type StatusDoLink, atualizarLinkDePagamento, cancelarLinkDePagamento, comprovanteDe, estornarLinkDePagamento } from '../../api/inscricoes';
import { useDialogo } from '../../components/Dialogo/Dialogo';
import Modal from './Modal';
import { CampoComprovante, useComprovante } from './ModaisDiretoria';
import styles from './Inscricoes.module.css';
import cartoes from '../../components/TabelaCartoes.module.css';

const SITUACOES: SituacaoEquipeInscrita[] = ['AguardandoConfirmacoes', 'EmAnalise', 'Aprovada', 'Recusada'];
const ROTULO: Record<SituacaoEquipeInscrita, string> = {
  AguardandoConfirmacoes: 'Aguardando confirmações', EmAnalise: 'Em análise', Aprovada: 'Aprovada', Recusada: 'Recusada',
};
const ESTILO: Record<SituacaoEquipeInscrita, string> = {
  AguardandoConfirmacoes: styles.stPendente, EmAnalise: styles.stAguardandoPagamento, Aprovada: styles.stEfetivada, Recusada: styles.stRecusada,
};

type ModalAberto =
  | { tipo: 'atletas'; equipe: EquipeInscrita }
  | { tipo: 'aprovar'; equipe: EquipeInscrita }
  | { tipo: 'recusar'; equipe: EquipeInscrita }
  | { tipo: 'taxa'; equipe: EquipeInscrita; atletas: AtletaInscrito[]; taxa: number | null }
  | { tipo: 'link'; equipe: EquipeInscrita; atletas: AtletaInscrito[]; taxa: number | null };

/** Equipes inscritas em um torneio aberto: acompanhar as confirmações, aprovar ou recusar e registrar a taxa de cada atleta (que o coloca no elenco). */
export default function EquipesInscritas() {
  const { id } = useParams<{ id: string }>();
  const navigate = useNavigate();
  const [dados, setDados] = useState<EquipesInscritasDaTemporada | null>(null);
  const [erro, setErro] = useState('');
  const [filtro, setFiltro] = useState<SituacaoEquipeInscrita | 'Todas'>('Todas');
  const [modal, setModal] = useState<ModalAberto | null>(null);
  const [aviso, setAviso] = useState<{ texto: string; erro: boolean } | null>(null);

  const carregar = useCallback(async () => {
    if (!id) return;
    try {
      setErro('');
      setDados(await listarEquipesInscritas(id));
    } catch (e) {
      setErro(e instanceof Error ? e.message : 'Não foi possível carregar as equipes inscritas.');
    }
  }, [id]);

  useEffect(() => { void carregar(); }, [carregar]);

  const equipes = dados?.equipes ?? [];
  const contagem = useMemo(() => {
    const c: Record<string, number> = {};
    for (const e of equipes) c[e.situacao] = (c[e.situacao] ?? 0) + 1;
    return c;
  }, [equipes]);
  const lista = filtro === 'Todas' ? equipes : equipes.filter(e => e.situacao === filtro);

  function avisar(texto: string, comErro = false) {
    setAviso({ texto, erro: comErro });
    window.setTimeout(() => setAviso(null), 6000);
  }

  if (erro) return <div className={styles.page}><p className={styles.erroGlobal}>{erro}</p></div>;
  if (!dados) return <div className={styles.page}><p>Carregando…</p></div>;
  const t = dados.temporada;

  async function abrirTaxa(equipe: EquipeInscrita, atletas: AtletaInscrito[], taxa: number | null) {
    setModal({ tipo: 'taxa', equipe, atletas, taxa });
  }

  return (
    <div className={styles.page}>
      <div className={styles.topbar}>
        <button className={styles.btnVoltar} onClick={() => navigate(`/temporadas/${t.id}`)}>‹ Voltar</button>
      </div>
      <h1 className={styles.titulo}>Equipes inscritas — {t.campeonato} {t.ano}</h1>
      <p className={styles.sub}>
        Torneio <b>{t.aberta ? 'aberto' : 'de associados'}</b>: participar {t.aberta ? 'não cria vínculo de associado' : 'cria o vínculo de associado na temporada'}.
        {t.taxaInscricao != null ? <> Taxa de <b>{formatarMoeda(t.taxaInscricao)}</b> por atleta.</> : ' A taxa de inscrição ainda não foi definida.'} Elenco de 5 a 15 atletas.
      </p>
      <div className={styles.banner + ' ' + styles.bannerOn}><span>
        Fluxo: o responsável inscreve a equipe e convida os atletas → cada atleta confirma → <b>você aprova a equipe</b> → você registra a <b>taxa de cada atleta</b>:
        ao registrar, o atleta fica <b>efetivado e entra no elenco da equipe</b> sozinho. A equipe não espera todos pagarem.
      </span></div>

      {aviso && <div className={aviso.erro ? styles.toastErro : styles.toast} role={aviso.erro ? 'alert' : 'status'}>{aviso.texto}</div>}

      <div className={styles.tiles}>
        {SITUACOES.map(s => (
          <button key={s} className={`${styles.tile} ${filtro === s ? styles.tileOn : ''}`} onClick={() => setFiltro(filtro === s ? 'Todas' : s)}>
            <span className={styles.tileN}>{contagem[s] ?? 0}</span><span className={styles.tileL}>{ROTULO[s]}</span>
          </button>
        ))}
      </div>
      <div className={styles.tabs}>
        <button className={`${styles.tab} ${filtro === 'Todas' ? styles.tabAtiva : ''}`} onClick={() => setFiltro('Todas')}>Todas<small>{equipes.length}</small></button>
        {SITUACOES.map(s => (
          <button key={s} className={`${styles.tab} ${filtro === s ? styles.tabAtiva : ''}`} onClick={() => setFiltro(s)}>{ROTULO[s]}<small>{contagem[s] ?? 0}</small></button>
        ))}
      </div>

      {equipes.length === 0 ? (
        <div className={styles.vazio}>Nenhuma equipe inscrita ainda. As equipes aparecem aqui quando um responsável as inscreve pelo site.</div>
      ) : (
        <div className={styles.tabelaWrap}>
          <table className={`${styles.tabela} ${cartoes.cartoes}`}>
            <thead><tr><th>Equipe</th><th>Categoria</th><th>Responsável</th><th>Elenco</th><th>Situação</th><th /></tr></thead>
            <tbody>
              {lista.map(e => {
                const pendente = e.situacao === 'AguardandoConfirmacoes' || e.situacao === 'EmAnalise';
                const aprovavel = pendente && e.confirmados >= e.minimo;
                return (
                  <tr key={e.id} data-equipe={e.nome}>
                    <td data-titulo><span><b>{e.nome}</b><div className={styles.mutado}>#{e.protocolo} · enviada em {formatarData(e.enviadaEm)}</div></span></td>
                    <td data-label="Categoria">{e.categoria}</td>
                    <td data-label="Responsável"><span>{e.responsavel}<div className={styles.mutado}>{e.responsavelEmail}{e.responsavelTelefone ? ` · ${e.responsavelTelefone}` : ''}</div></span></td>
                    <td data-label="Elenco">{e.confirmados} confirmados{e.emAberto > 0 ? `, ${e.emAberto} sem resposta` : ''}</td>
                    <td data-label="Situação"><span className={`${styles.selo} ${ESTILO[e.situacao]}`}>{ROTULO[e.situacao]}</span></td>
                    <td className={styles.direita} data-acoes>
                      <button className={`${styles.btnSecondary} ${styles.btnSm}`} onClick={() => setModal({ tipo: 'atletas', equipe: e })}>Ver atletas e taxas</button>{' '}
                      {pendente && (
                        <>
                          <button className={`${styles.btnPrimary} ${styles.btnSm}`} disabled={!aprovavel} title={aprovavel ? '' : `Precisa de ${e.minimo} atletas confirmados`}
                            onClick={() => setModal({ tipo: 'aprovar', equipe: e })}>Aprovar</button>{' '}
                          <button className={`${styles.btnSecondary} ${styles.btnSm} ${styles.btnPerigo}`} onClick={() => setModal({ tipo: 'recusar', equipe: e })}>Recusar</button>
                        </>
                      )}
                    </td>
                  </tr>
                );
              })}
            </tbody>
          </table>
        </div>
      )}
      <p className={styles.dica}>Inscrições individuais (atletas sem equipe) continuam na tela de Inscrições: ao serem efetivadas, você as coloca em uma equipe pela tela de Equipes.</p>

      {modal?.tipo === 'atletas' && (
        <ModalAtletas equipe={modal.equipe} onFechar={() => setModal(null)} onRegistrarTaxa={abrirTaxa}
          onLinkOnline={(equipe, atletas, taxa) => setModal({ tipo: 'link', equipe, atletas, taxa })} />
      )}
      {modal?.tipo === 'aprovar' && (
        <ModalAprovarEquipe equipe={modal.equipe} onFechar={() => setModal(null)}
          onConfirmar={async justificativa => {
            await aprovarEquipeInscrita(modal.equipe.id, justificativa);
            setModal(null); await carregar();
            avisar('Equipe aprovada. Registre a taxa de cada atleta quando receber.');
          }} />
      )}
      {modal?.tipo === 'recusar' && (
        <ModalRecusarEquipe equipe={modal.equipe} onFechar={() => setModal(null)}
          onConfirmar={async motivo => {
            await recusarEquipeInscrita(modal.equipe.id, motivo);
            setModal(null); await carregar();
            avisar('Equipe recusada.');
          }} />
      )}
      {modal?.tipo === 'link' && (
        <ModalLinkDaEquipe equipe={modal.equipe} atletas={modal.atletas} taxa={modal.taxa} onMudou={() => void carregar()} onFechar={() => setModal(null)} />
      )}
      {modal?.tipo === 'taxa' && (
        <ModalTaxaEmLote equipe={modal.equipe} atletas={modal.atletas} taxa={modal.taxa} onFechar={() => setModal(null)}
          onConcluir={async (ok, falhas) => {
            setModal(null); await carregar();
            if (falhas.length > 0) avisar(`${ok} taxa(s) registrada(s). Não foi possível registrar: ${falhas.join('; ')}`, true);
            else avisar(`${ok} taxa${ok === 1 ? ' registrada' : 's registradas'}: ${ok === 1 ? 'atleta efetivado e no elenco' : 'atletas efetivados e no elenco'}.`);
          }} />
      )}
    </div>
  );
}

// ---------------------------------------------------------------- atletas e taxas

function ModalAtletas({ equipe, onFechar, onRegistrarTaxa, onLinkOnline }: {
  equipe: EquipeInscrita; onFechar: () => void; onRegistrarTaxa: (e: EquipeInscrita, atletas: AtletaInscrito[], taxa: number | null) => void;
  onLinkOnline: (e: EquipeInscrita, atletas: AtletaInscrito[], taxa: number | null) => void;
}) {
  const [d, setD] = useState<DetalheEquipeInscrita | null>(null);
  const [erro, setErro] = useState('');
  const [marcados, setMarcados] = useState<Set<string>>(new Set());

  useEffect(() => { void obterEquipeInscrita(equipe.id).then(setD).catch(e => setErro(e instanceof Error ? e.message : 'Erro ao carregar os atletas.')); }, [equipe.id]);

  const aprovada = d?.situacao === 'Aprovada';
  const podePagar = (a: AtletaInscrito) => aprovada && a.status === 'Confirmado' && a.fichaId !== null && !a.taxaPaga && a.pedido === 'AguardandoPagamento';
  const pagaveis = d?.atletas.filter(podePagar) ?? [];
  const selecionados = pagaveis.filter(a => marcados.has(a.id));

  function alternar(a: AtletaInscrito, on: boolean) {
    setMarcados(prev => { const n = new Set(prev); if (on) n.add(a.id); else n.delete(a.id); return n; });
  }

  return (
    <div className={styles.overlay} onMouseDown={e => { if (e.target === e.currentTarget) onFechar(); }}>
      <div className={`${styles.modal} ${styles.modalLargo}`} style={{ maxWidth: 760 }}>
        <h2 className={styles.modalTitulo}>{equipe.nome}</h2>
        {erro && <p className={styles.fieldErro}>{erro}</p>}
        {!d && !erro && <p>Carregando…</p>}
        {d && (
          <>
            <p className={styles.modalTexto}>{d.categoria} · responsável {d.responsavel.nome} · {d.atletas.length} atletas (máximo {d.maximo})</p>
            {!aprovada && <div className={styles.aviso}>A taxa só pode ser registrada depois que a equipe for <b>aprovada</b>{d.situacao === 'Recusada' ? ' (esta foi recusada).' : '.'}</div>}
            {d.situacao === 'Recusada' && d.motivoRecusa && <p className={styles.modalTexto}>Motivo da recusa: {d.motivoRecusa}</p>}
            <div className={styles.tabelaWrap}>
              <table className={styles.tabela}>
                <thead>
                  <tr>
                    <th style={{ width: 28 }}>
                      <input type="checkbox" aria-label="Selecionar todos os que podem pagar" disabled={pagaveis.length === 0}
                        checked={pagaveis.length > 0 && selecionados.length === pagaveis.length}
                        onChange={e => setMarcados(e.target.checked ? new Set(pagaveis.map(a => a.id)) : new Set())} />
                    </th>
                    <th>Atleta</th><th>Convite</th><th>Taxa</th><th>Elenco</th>
                  </tr>
                </thead>
                <tbody>
                  {d.atletas.map(a => (
                    <tr key={a.id} data-atleta={a.nome}>
                      <td><input type="checkbox" aria-label={`Selecionar ${a.nome}`} disabled={!podePagar(a)} checked={marcados.has(a.id)} onChange={e => alternar(a, e.target.checked)} /></td>
                      <td><b>{a.nome}</b>{a.ehResponsavel ? ' (responsável)' : ''}<div className={styles.mutado}>{a.email}{a.cpf ? ` · ${a.cpf}` : ''}</div></td>
                      <td><span className={`${styles.selo} ${a.status === 'Confirmado' ? styles.stEfetivada : a.status === 'Enviado' ? styles.stPendente : styles.stRecusada}`}>{a.status === 'Enviado' ? 'Sem resposta' : a.status === 'Confirmado' ? 'Confirmou' : a.status === 'Recusou' ? 'Recusou' : 'Vencido'}</span></td>
                      <td>{a.taxaPaga ? <span className={`${styles.selo} ${styles.stEfetivada}`}>Paga {d.taxa != null ? formatarMoeda(d.taxa) : ''}</span> : a.pedido === 'AguardandoPagamento' ? <span className={`${styles.selo} ${styles.stAguardandoPagamento}`}>A pagar</span> : <span className={styles.mutado}>—</span>}</td>
                      <td>{a.naEquipe ? <span className={`${styles.selo} ${styles.stEfetivada}`}>no elenco</span> : <span className={styles.mutado}>—</span>}</td>
                    </tr>
                  ))}
                </tbody>
              </table>
            </div>
            <div className={styles.modalFooter} style={{ justifyContent: 'space-between', alignItems: 'center' }}>
              <span className={styles.modalTexto} style={{ margin: 0 }}>
                {selecionados.length > 0
                  ? <><b>{selecionados.length} selecionado{selecionados.length > 1 ? 's' : ''}</b>{d.taxa != null ? <> · {selecionados.length} × {formatarMoeda(d.taxa)} = <b>{formatarMoeda(selecionados.length * d.taxa)}</b></> : null}</>
                  : aprovada ? 'Marque os atletas cuja taxa foi recebida.' : ''}
              </span>
              <span style={{ display: 'flex', gap: 8 }}>
                <button className={styles.btnSecondary} onClick={onFechar}>Fechar</button>
                <button className={styles.btnSecondary} id="link-taxas" disabled={!aprovada} onClick={() => onLinkOnline(equipe, selecionados, d.taxa)}>Link de pagamento (cartão/Pix)…</button>
                <button className={styles.btnPrimary} id="registrar-taxas" disabled={selecionados.length === 0} onClick={() => onRegistrarTaxa(equipe, selecionados, d.taxa)}>Registrar taxa dos selecionados</button>
              </span>
            </div>
          </>
        )}
      </div>
    </div>
  );
}

function ModalTaxaEmLote({ equipe, atletas, taxa, onFechar, onConcluir }: {
  equipe: EquipeInscrita; atletas: AtletaInscrito[]; taxa: number | null; onFechar: () => void; onConcluir: (ok: number, falhas: string[]) => Promise<void>;
}) {
  const [data, setData] = useState(hojeDdmm());
  const [erro, setErro] = useState('');
  const [salvando, setSalvando] = useState(false);
  const comp = useComprovante(arq => enviarComprovanteDaEquipe(equipe.id, arq), setErro);

  async function confirmar() {
    if (comp.enviando) return;
    if (!dataValida(data)) { setErro('Informe uma data válida.'); return; }
    const extra = comp.extra();
    if (extra === null) return;
    setSalvando(true); setErro('');
    try {
      const r = await registrarTaxasDaEquipe(equipe.id, ddmmParaIso(data), atletas.map(a => a.fichaId!), comprovanteDe(extra));
      const falhas = r.resultados.filter(x => !x.ok).map(x => `${atletas.find(a => a.fichaId === x.inscricaoId)?.nome ?? 'atleta'}: ${x.erro}`);
      await onConcluir(r.resultados.length - falhas.length, falhas);
    } catch (e) {
      setErro(e instanceof Error ? e.message : 'Erro ao registrar as taxas.');
      setSalvando(false);
    }
  }

  return (
    <Modal titulo="Registrar taxa de inscrição" erro={erro} salvando={salvando} rotuloConfirmar="Registrar" onConfirmar={() => void confirmar()} onFechar={onFechar}>
      <p className={styles.modalTexto}>
        Registrar a taxa de <b>{atletas.length} atleta{atletas.length > 1 ? 's' : ''}</b> da equipe <b>{equipe.nome}</b>
        {taxa != null ? <>: total de <b>{formatarMoeda(atletas.length * taxa)}</b></> : null}.
      </p>
      <div className={styles.field}>
        <label htmlFor="taxa-data">Data do pagamento</label>
        <DataInput id="taxa-data" value={data} onChange={setData} />
      </div>
      <CampoComprovante c={comp} setErro={setErro} exemplo="Ex.: mesmo Pix de outra equipe, pago junto" />
      <ul className={styles.mutado}>{atletas.map(a => <li key={a.id}>{a.nome}{taxa != null ? ` — ${formatarMoeda(taxa)}` : ''}</li>)}</ul>
      <div className={`${styles.banner} ${styles.bannerOn}`}>Cada atleta fica <b>efetivado</b> e entra no elenco da equipe. Um e-mail avisa quem se inscreveu pelo site.</div>
    </Modal>
  );
}

// ---------------------------------------------------------------- link de pagamento online

const ROTULO_LINK: Record<StatusDoLink, string> = {
  Criada: 'Aguardando pagamento', Paga: 'Pago', Cancelada: 'Cancelado', Rejeitada: 'Recusado pela operadora', Estornada: 'Estornado', Expirada: 'Expirado',
};

/**
 * Um só link de cartão/Pix para a taxa de vários atletas da equipe. Quando o pagamento é confirmado, o sistema dá baixa na taxa de cada atleta
 * (cada um é efetivado e entra no elenco), se a associação deixar a baixa automática ligada.
 */
function ModalLinkDaEquipe({ equipe, atletas, taxa, onMudou, onFechar }: {
  equipe: EquipeInscrita; atletas: AtletaInscrito[]; taxa: number | null; onMudou: () => void; onFechar: () => void;
}) {
  const [config, setConfig] = useState<ConfigDoLink | null>(null);
  const [links, setLinks] = useState<LinkDePagamentoOnline[]>([]);
  const [erro, setErro] = useState('');
  const [ocupado, setOcupado] = useState(false);
  const [copiado, setCopiado] = useState<string | null>(null);
  const [parcelaEscolhida, setParcelaEscolhida] = useState<number | null>(null);   // nulo = o máximo permitido para a taxa
  const [cartao, setCartao] = useState(true);
  const [pix, setPix] = useState(true);
  const [dias, setDias] = useState(7);

  const carregar = useCallback(async () => {
    try {
      const r = await listarLinksDaEquipe(equipe.id);
      setConfig(r.config); setLinks(r.links);
      if (r.config.validadePadraoEmDias) setDias(r.config.validadePadraoEmDias);
      setCartao(r.config.aceitaCartao ?? true); setPix(r.config.aceitaPix ?? true);
    } catch (e) { setErro(e instanceof Error ? e.message : 'Não foi possível carregar os links.'); }
  }, [equipe.id]);

  useEffect(() => { void carregar(); }, [carregar]);

  const { pedirTexto } = useDialogo();

  async function estornar(l: LinkDePagamentoOnline) {
    const motivo = await pedirTexto({ titulo: 'Estornar no cartão', mensagem: `Estornar ${formatarMoeda(l.valor)} (todas as parcelas) no cartão da pessoa? O dinheiro volta para ela e não dá para desfazer. ${l.itens.some(i => i.tipo === 'Taxa') ? 'Como é taxa, o lançamento na ficha de cada atleta NÃO sai sozinho: depois, estorne-o em Ver / estornar pagamentos, se for o caso.' : 'Quando a Asaas confirmar, o pagamento sai do financeiro.'} Por que estornar? O motivo fica na auditoria.`, rotulo: 'Motivo', confirmar: 'Estornar agora' });
    if (motivo === null || !motivo.trim()) return;
    await acao(() => estornarLinkDePagamento(fichaDe(l), l.id, motivo.trim()));
  }

  async function acao(fn: () => Promise<unknown>) {
    setOcupado(true); setErro('');
    try { await fn(); await carregar(); onMudou(); } catch (e) { setErro(e instanceof Error ? e.message : 'Erro.'); } finally { setOcupado(false); }
  }

  function gerar() {
    if (!cartao && !pix) { setErro('Escolha cartão, Pix ou os dois.'); return; }
    void acao(() => gerarLinkDaEquipe(equipe.id, { inscricaoIds: atletas.map(a => a.fichaId!), parcelas: cartao ? parcelas : 1, cartao, pix, validadeEmDias: dias }));
  }

  async function copiar(l: LinkDePagamentoOnline) {
    if (!l.url) return;
    try { await navigator.clipboard.writeText(l.url); setCopiado(l.id); window.setTimeout(() => setCopiado(null), 2500); } catch { setErro('Não foi possível copiar. Selecione o endereço e copie.'); }
  }

  // consultar e cancelar usam qualquer ficha coberta pelo link (a verificação é "o link cobre esta ficha")
  const fichaDe = (l: LinkDePagamentoOnline) => l.itens[0].inscricaoId;
  const maxParcelas = config?.maximoDeParcelasDaTaxa ?? 1;
  const parcelas = Math.min(parcelaEscolhida ?? maxParcelas, maxParcelas);
  const maxDias = config?.validadeMaximaEmDias ?? 15;
  const limite = config?.dataLimiteDaTaxa ?? null;

  return (
    <Modal titulo="Link de pagamento da equipe" largo erro={erro} salvando={ocupado} rotuloConfirmar="Concluir" onConfirmar={onFechar} onFechar={onFechar}>
      <p className={styles.modalTexto}><b>{equipe.nome}</b></p>
      {config && !config.disponivel && (
        <p className={styles.mutado}>O pagamento online está desligado nesta associação (ou o ambiente ainda não tem provedor). Quem liga é a configuração de pagamento da associação.</p>
      )}

      {config?.disponivel && atletas.length === 0 && (
        <p className={styles.mutado}>Para gerar um link novo, volte, marque os atletas cuja taxa o link vai cobrir e abra esta tela de novo. Abaixo estão os links já gerados.</p>
      )}

      {config?.disponivel && atletas.length > 0 && (
        <div className={styles.fieldset}>
          <span className={styles.legenda}>Gerar um link para a taxa de {atletas.length} atleta{atletas.length > 1 ? 's' : ''}</span>
          <p className={styles.modalTexto}>
            {taxa != null ? <>{atletas.length} × {formatarMoeda(taxa)} = <b>{formatarMoeda(atletas.length * taxa)}</b></> : null}
          </p>
          <ul className={styles.mutado}>{atletas.map(a => <li key={a.id}>{a.nome}</li>)}</ul>
          {limite && <p className={styles.mutado}>A taxa vale até {limite.split('-').reverse().join('/')} (data limite da temporada): o link nunca passa dessa data.</p>}
          <div className={styles.field}>
            <span>Formas de pagamento</span>
            <label><input type="checkbox" checked={cartao} disabled={!config.aceitaCartao} onChange={e => setCartao(e.target.checked)} /> Cartão</label>{' '}
            <label><input type="checkbox" checked={pix} disabled={!config.aceitaPix} onChange={e => setPix(e.target.checked)} /> Pix</label>
          </div>
          {cartao && (
            <div className={styles.field}>
              <label htmlFor="le-parc">Parcelas no cartão</label>
              <select id="le-parc" className={styles.input} value={parcelas} onChange={e => setParcelaEscolhida(Number(e.target.value))}>
                {Array.from({ length: maxParcelas }, (_, i) => i + 1).map(n => <option key={n} value={n}>{n === 1 ? 'À vista' : `Até ${n}x`}</option>)}
              </select>
            </div>
          )}
          <div className={styles.field}>
            <label htmlFor="le-dias">Validade do link</label>
            <select id="le-dias" className={styles.input} value={dias} onChange={e => setDias(Number(e.target.value))}>
              {Array.from({ length: maxDias }, (_, i) => i + 1).map(n => <option key={n} value={n}>{n} {n === 1 ? 'dia' : 'dias'}</option>)}
            </select>
          </div>
          <p><button type="button" className={styles.btnPrimary} id="gerar-link-equipe" onClick={gerar} disabled={ocupado}>{ocupado ? 'Gerando...' : 'Gerar link'}</button></p>
        </div>
      )}

      <div className={styles.fieldset}>
        <span className={styles.legenda}>Links gerados</span>
        {links.length === 0 ? <p className={styles.mutado}>Nenhum link gerado para esta equipe.</p> : (
          <ul className={styles.descLista} style={{ display: 'grid', gap: 10 }}>
            {links.map(l => (
              <li key={l.id} style={{ display: 'block', borderBottom: '1px dashed var(--border)', paddingBottom: 8 }}>
                <div><b>{l.descricao}</b> — {formatarMoeda(l.valor)} <span className={styles.selo}>{ROTULO_LINK[l.status]}</span></div>
                <div className={styles.mutado}>
                  cobre {l.itens.length} atleta{l.itens.length > 1 ? 's' : ''} · criado em {new Date(l.criadaEm).toLocaleDateString('pt-BR')}
                  {l.status === 'Criada' ? ` · vale até ${l.expiraEm.split('-').reverse().join('/')}` : ''}
                  {l.pagaEm ? ` · pago em ${new Date(l.pagaEm).toLocaleDateString('pt-BR')}` : ''}
                </div>
                {l.origemDaBaixa && <div className={styles.mutado}>Baixa feita por {l.origemDaBaixa}</div>}
                {l.origemDoEstorno && <div className={styles.mutado}>Estorno conhecido por {l.origemDoEstorno}</div>}
                {l.atencao && <div className={styles.fieldErro}>{l.atencao}</div>}
                <div className={styles.descAcoes} style={{ marginTop: 6 }}>
                  {l.ativa && l.url && (
                    <>
                      <button type="button" className={`${styles.btnSecondary} ${styles.btnSm}`} onClick={() => void copiar(l)}>{copiado === l.id ? 'Copiado ✓' : 'Copiar link'}</button>
                      <a className={`${styles.btnSecondary} ${styles.btnSm}`} href={l.url} target="_blank" rel="noreferrer">Abrir</a>
                    </>
                  )}
                  {(l.status === 'Criada' || l.status === 'Paga') && (
                    <button type="button" className={`${styles.btnSecondary} ${styles.btnSm}`} onClick={() => void acao(() => atualizarLinkDePagamento(fichaDe(l), l.id))} disabled={ocupado}>Consultar pagamento</button>
                  )}
                  {l.status === 'Criada' && (
                    <button type="button" className={`${styles.btnSecondary} ${styles.btnSm} ${styles.btnPerigo}`} onClick={() => void acao(() => cancelarLinkDePagamento(fichaDe(l), l.id))} disabled={ocupado}>Cancelar</button>
                  )}
                  {l.status === 'Paga' && l.provedor === 'Asaas' && (
                    <button type="button" className={`${styles.btnSecondary} ${styles.btnSm} ${styles.btnPerigo}`} onClick={() => void estornar(l)} disabled={ocupado}>Estornar no cartão…</button>
                  )}
                </div>
              </li>
            ))}
          </ul>
        )}
      </div>
    </Modal>
  );
}

// ---------------------------------------------------------------- aprovar e recusar

function ModalAprovarEquipe({ equipe, onFechar, onConfirmar }: { equipe: EquipeInscrita; onFechar: () => void; onConfirmar: (justificativa?: string) => Promise<void> }) {
  const [justificativa, setJustificativa] = useState('');
  const [erro, setErro] = useState('');
  const [salvando, setSalvando] = useState(false);
  // O servidor avisa quais atletas estão fora do esperado; só então a justificativa passa a ser exigida.
  const [pedeJustificativa, setPedeJustificativa] = useState(false);

  async function confirmar() {
    setSalvando(true); setErro('');
    try {
      await onConfirmar(justificativa.trim() || undefined);
    } catch (e) {
      const m = e instanceof Error ? e.message : 'Erro ao aprovar a equipe.';
      if (m.includes('justificativa')) setPedeJustificativa(true);
      setErro(m);
      setSalvando(false);
    }
  }

  return (
    <Modal titulo="Aprovar equipe" erro={erro} salvando={salvando} rotuloConfirmar="Aprovar equipe" onConfirmar={() => void confirmar()} onFechar={onFechar}>
      <p className={styles.modalTexto}>
        A equipe <b>{equipe.nome}</b> tem <b>{equipe.confirmados} atletas confirmados</b> (mínimo {equipe.minimo}).
        {equipe.emAberto > 0 ? ` Os convites sem resposta (${equipe.emAberto}) seguem abertos até o prazo.` : ''}
      </p>
      <div className={`${styles.banner} ${styles.bannerOn}`}>Aprovar não cobra nada. Os atletas confirmados passam a <b>aguardar a taxa</b>; cada atleta entra no elenco quando a sua taxa é registrada.</div>
      {pedeJustificativa && (
        <div className={styles.field}>
          <label htmlFor="eq-just">Justificativa da diretoria (atleta fora do esperado para a categoria)</label>
          <textarea id="eq-just" className={styles.textarea} rows={3} maxLength={500} value={justificativa} onChange={e => { setJustificativa(e.target.value); setErro(''); }} />
        </div>
      )}
    </Modal>
  );
}

function ModalRecusarEquipe({ equipe, onFechar, onConfirmar }: { equipe: EquipeInscrita; onFechar: () => void; onConfirmar: (motivo: string) => Promise<void> }) {
  const [motivo, setMotivo] = useState('');
  const [erro, setErro] = useState('');
  const [salvando, setSalvando] = useState(false);

  async function confirmar() {
    if (!motivo.trim()) { setErro('Informe o motivo da recusa.'); return; }
    setSalvando(true); setErro('');
    try {
      await onConfirmar(motivo.trim());
    } catch (e) {
      setErro(e instanceof Error ? e.message : 'Erro ao recusar a equipe.');
      setSalvando(false);
    }
  }

  return (
    <Modal titulo="Recusar equipe" erro={erro} salvando={salvando} rotuloConfirmar="Recusar equipe" onConfirmar={() => void confirmar()} onFechar={onFechar}>
      <p className={styles.modalTexto}>Recusar a equipe <b>{equipe.nome}</b>. O responsável é avisado, os pedidos dos atletas que já confirmaram são recusados e nada foi cobrado.</p>
      <div className={styles.field}>
        <label htmlFor="eq-motivo">Motivo (obrigatório; o responsável vê)</label>
        <input id="eq-motivo" className={styles.input} maxLength={500} placeholder="Ex.: categoria completa neste torneio" value={motivo} onChange={e => { setMotivo(e.target.value); setErro(''); }} />
      </div>
    </Modal>
  );
}
