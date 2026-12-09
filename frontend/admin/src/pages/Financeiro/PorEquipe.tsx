import { Fragment, useEffect, useMemo, useState } from 'react';
import {
  type AtletaInscrito,
  type DetalheEquipeInscrita,
  enviarComprovanteDaEquipe,
  listarEquipesInscritas,
  obterEquipeInscrita,
  registrarTaxasDaEquipe,
} from '../../api/equipesInscritas';
import { type Ficha, abrirComprovante, comprovanteDe } from '../../api/inscricoes';
import DataInput, { dataValida, ddmmParaIso, hojeDdmm } from '../../components/DataInput/DataInput';
import { formatarMoeda } from '../../utils/formatacao';
import Modal from '../Inscricoes/Modal';
import { CampoComprovante, useComprovante } from '../Inscricoes/ModaisDiretoria';
import styles from '../Inscricoes/Inscricoes.module.css';

const podePagar = (a: AtletaInscrito) => a.status === 'Confirmado' && a.fichaId !== null && !a.taxaPaga && a.pedido === 'AguardandoPagamento';

/** O comprovante (e a ficha onde ele está) da taxa já paga de um atleta, se houver. */
function comprovanteDoAtleta(a: AtletaInscrito, fichas: Ficha[]) {
  const ficha = fichas.find(f => f.id === a.fichaId);
  const p = ficha?.financeiro.pagamentos.find(x => x.tipo === 'Taxa' && !x.estornado && x.comprovanteId);
  return ficha && p ? { fichaId: ficha.id, comprovanteId: p.comprovanteId!, nome: p.comprovanteNome ?? 'comprovante' } : null;
}

/**
 * Torneio aberto: a taxa é por atleta, mas quem paga costuma ser o responsável da equipe, de uma vez. Aqui a diretoria vê cada equipe
 * (quantos atletas já pagaram, quanto entrou e quanto falta) e registra o pagamento de vários atletas com um comprovante só.
 */
export default function PorEquipe({ temporadaId, fichas, taxa, somenteLeitura, onRegistrado }: {
  temporadaId: string;
  fichas: Ficha[];
  taxa: number;
  somenteLeitura: boolean;
  onRegistrado: (texto: string) => Promise<void>;
}) {
  const [equipes, setEquipes] = useState<DetalheEquipeInscrita[] | null>(null);
  const [erro, setErro] = useState('');
  const [aberta, setAberta] = useState<string | null>(null);
  const [pagando, setPagando] = useState<DetalheEquipeInscrita | null>(null);
  const [filtro, setFiltro] = useState<'todas' | 'saldo' | 'quitadas'>('todas');
  const [busca, setBusca] = useState('');
  const [versao, setVersao] = useState(0);

  useEffect(() => {
    let vivo = true;
    (async () => {
      try {
        const { equipes: lista } = await listarEquipesInscritas(temporadaId);
        const detalhes = await Promise.all(lista.filter(e => e.situacao === 'Aprovada').map(e => obterEquipeInscrita(e.id)));
        if (vivo) { setEquipes(detalhes); setErro(''); }
      } catch (e) {
        if (vivo) setErro(e instanceof Error ? e.message : 'Não foi possível carregar as equipes.');
      }
    })();
    return () => { vivo = false; };
  }, [temporadaId, versao, fichas]);

  const linhas = useMemo(() => {
    const termo = busca.trim().toLowerCase();
    return (equipes ?? []).map(e => {
      const atletas = e.atletas.filter(a => a.status === 'Confirmado');
      const pagos = atletas.filter(a => a.taxaPaga).length;
      const comps = atletas.map(a => comprovanteDoAtleta(a, fichas)).filter(c => c !== null);
      return { e, atletas, pagos, falta: (atletas.length - pagos) * taxa, recebido: pagos * taxa, comp: comps[0] ?? null };
    })
      .filter(l => filtro === 'todas' || (filtro === 'saldo' ? l.falta > 0 : l.falta === 0))
      .filter(l => termo === '' || l.e.nome.toLowerCase().includes(termo) || l.e.responsavel.nome.toLowerCase().includes(termo))
      .sort((a, b) => a.e.nome.localeCompare(b.e.nome, 'pt-BR', { sensitivity: 'base' }));
  }, [equipes, fichas, taxa, filtro, busca]);

  if (erro) return <p className={styles.erroGlobal}>{erro}</p>;
  if (!equipes) return <p className={styles.info}>Carregando equipes…</p>;

  return (
    <>
      <div className={styles.toolbar}>
        <div className={styles.tabs}>
          {([['todas', 'Todas'], ['saldo', 'Com saldo a receber'], ['quitadas', 'Quitadas']] as const).map(([k, r]) => (
            <button key={k} className={`${styles.tab} ${filtro === k ? styles.tabAtiva : ''}`} onClick={() => setFiltro(k)}>{r}</button>
          ))}
        </div>
        <input className={`${styles.input} ${styles.busca}`} placeholder="Buscar equipe ou responsável" value={busca} onChange={e => setBusca(e.target.value)} />
      </div>
      <div className={styles.tabelaWrap}>
        <table className={styles.tabela}>
          <thead><tr>
            <th>Equipe</th><th>Responsável</th><th className={styles.direita}>Atletas</th><th className={styles.direita}>Taxas pagas</th>
            <th className={styles.direita}>Recebido</th><th className={styles.direita}>A receber</th><th>Situação</th><th>Comprovante</th><th>Ações</th>
          </tr></thead>
          <tbody>
            {linhas.length === 0 && <tr><td colSpan={9} className={styles.vazio}>{equipes.length === 0 ? 'Nenhuma equipe aprovada ainda. A taxa só é registrada depois da aprovação.' : 'Nenhuma equipe neste filtro.'}</td></tr>}
            {linhas.map(({ e, atletas, pagos, falta, recebido, comp }) => (
              <Fragment key={e.id}>
                <tr data-equipe={e.nome} onClick={() => setAberta(aberta === e.id ? null : e.id)} style={{ cursor: 'pointer' }}>
                  <td><b>{aberta === e.id ? '▾' : '▸'} {e.nome}</b></td>
                  <td>{e.responsavel.nome}</td>
                  <td className={styles.direita}>{atletas.length}</td>
                  <td className={styles.direita}>{pagos} de {atletas.length}</td>
                  <td className={styles.direita}>{formatarMoeda(recebido)}</td>
                  <td className={styles.direita}><b>{formatarMoeda(falta)}</b></td>
                  <td><span className={`${styles.selo} ${falta === 0 ? styles.stEfetivada : pagos === 0 ? styles.stRecusada : styles.stAguardandoPagamento}`}>{falta === 0 ? 'Quitada' : pagos === 0 ? 'Nada pago' : 'Parcial'}</span></td>
                  <td onClick={ev => ev.stopPropagation()}>
                    {comp ? <button type="button" className={styles.btnSecondary} style={{ padding: '0 6px' }} onClick={() => void abrirComprovante(comp.fichaId, comp.comprovanteId)}>📎 {comp.nome}</button> : <span className={styles.mutado}>—</span>}
                  </td>
                  <td onClick={ev => ev.stopPropagation()}>
                    {atletas.some(podePagar)
                      ? <button className={`${styles.btnPrimary} ${styles.btnSm}`} disabled={somenteLeitura} onClick={() => setPagando(e)}>Pagamento da equipe…</button>
                      : <span className={styles.mutado}>—</span>}
                  </td>
                </tr>
                {aberta === e.id && (
                  <tr><td colSpan={9}>
                    <table className={styles.tabela}>
                      <thead><tr><th>Atleta</th><th>Taxa</th><th className={styles.direita}>Valor</th><th>Elenco</th><th>Comprovante</th></tr></thead>
                      <tbody>
                        {atletas.map(a => {
                          const c = comprovanteDoAtleta(a, fichas);
                          return (
                            <tr key={a.id} data-atleta={a.nome}>
                              <td>{a.nome}{a.ehResponsavel ? ' (responsável)' : ''}</td>
                              <td>{a.taxaPaga ? <span className={`${styles.selo} ${styles.stEfetivada}`}>Taxa paga</span> : <span className={`${styles.selo} ${styles.stAguardandoPagamento}`}>Taxa pendente</span>}</td>
                              <td className={styles.direita}>{formatarMoeda(taxa)}</td>
                              <td>{a.naEquipe ? 'no elenco' : '—'}</td>
                              <td>{c ? <button type="button" className={styles.btnSecondary} style={{ padding: '0 6px' }} onClick={() => void abrirComprovante(c.fichaId, c.comprovanteId)}>📎 {c.nome}</button> : <span className={styles.mutado}>—</span>}</td>
                            </tr>
                          );
                        })}
                      </tbody>
                    </table>
                  </td></tr>
                )}
              </Fragment>
            ))}
          </tbody>
        </table>
      </div>
      <p className={styles.dica}>
        Cada atleta continua com a sua própria taxa: quem tem a taxa registrada <b>entra sozinho no elenco</b>; a equipe não espera os outros.
        O pagamento da equipe é só uma forma de registrar várias taxas de uma vez, com um único comprovante. Torneio com taxa por atleta não tem cobrança final em parcelas.
      </p>

      {pagando && (
        <ModalPagamentoDaEquipe equipe={pagando} taxa={taxa} onFechar={() => setPagando(null)}
          onConcluido={async (texto) => { setPagando(null); setVersao(v => v + 1); await onRegistrado(texto); }} />
      )}
    </>
  );
}

function ModalPagamentoDaEquipe({ equipe, taxa, onFechar, onConcluido }: {
  equipe: DetalheEquipeInscrita; taxa: number; onFechar: () => void; onConcluido: (texto: string) => Promise<void>;
}) {
  const pagaveis = equipe.atletas.filter(podePagar);
  const [marcados, setMarcados] = useState<Set<string>>(new Set(pagaveis.map(a => a.id)));
  const [data, setData] = useState(hojeDdmm());
  const [erro, setErro] = useState('');
  const [salvando, setSalvando] = useState(false);
  const comp = useComprovante(arq => enviarComprovanteDaEquipe(equipe.id, arq), setErro);
  const selecionados = pagaveis.filter(a => marcados.has(a.id));

  async function confirmar() {
    if (comp.enviando) return;
    if (selecionados.length === 0) { setErro('Marque pelo menos um atleta.'); return; }
    if (!dataValida(data)) { setErro('Informe uma data válida.'); return; }
    const extra = comp.extra();
    if (extra === null) return;
    setSalvando(true); setErro('');
    try {
      const r = await registrarTaxasDaEquipe(equipe.id, ddmmParaIso(data), selecionados.map(a => a.fichaId!), comprovanteDe(extra));
      const falhas = r.resultados.filter(x => !x.ok).map(x => `${selecionados.find(a => a.fichaId === x.inscricaoId)?.nome ?? 'atleta'}: ${x.erro}`);
      const ok = r.resultados.length - falhas.length;
      await onConcluido(falhas.length === 0
        ? `Taxa de ${ok} atleta${ok > 1 ? 's' : ''} registrada${ok > 1 ? 's' : ''}: ${formatarMoeda(ok * taxa)}.`
        : `${ok} taxa(s) registrada(s). Não foi possível registrar: ${falhas.join(' | ')}`);
    } catch (e) {
      setErro(e instanceof Error ? e.message : 'Erro ao registrar as taxas.');
      setSalvando(false);
    }
  }

  return (
    <Modal titulo={`Pagamento da equipe — ${equipe.nome}`} erro={erro} salvando={salvando} rotuloConfirmar="Registrar" onConfirmar={() => void confirmar()} onFechar={onFechar}>
      <p className={styles.modalTexto}>
        Marque os atletas cuja taxa de {formatarMoeda(taxa)} foi paga. Cada um vira um lançamento próprio, com o mesmo comprovante, e entra no elenco.
      </p>
      <div className={styles.field}>
        <label htmlFor="eq-data">Data do pagamento</label>
        <DataInput id="eq-data" value={data} onChange={v => { setData(v); setErro(''); }} anoMin={2000} anoMax={2100} />
      </div>
      <div className={styles.field}>
        <label>Atletas</label>
        {pagaveis.map(a => (
          <label key={a.id} className={styles.check}>
            <input type="checkbox" checked={marcados.has(a.id)}
              onChange={ev => setMarcados(prev => { const n = new Set(prev); if (ev.target.checked) n.add(a.id); else n.delete(a.id); return n; })} /> {a.nome}
          </label>
        ))}
        <span className={styles.mutado}><b>{selecionados.length}</b> × {formatarMoeda(taxa)} = <b>{formatarMoeda(selecionados.length * taxa)}</b></span>
      </div>
      <CampoComprovante c={comp} setErro={setErro} exemplo="Ex.: mesmo Pix de outra equipe, pago junto" />
    </Modal>
  );
}
