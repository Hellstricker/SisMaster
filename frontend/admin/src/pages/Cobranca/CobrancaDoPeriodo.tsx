import { useCallback, useEffect, useState } from 'react';
import { useDialogo } from '../../components/Dialogo/Dialogo';
import { useNavigate, useParams } from 'react-router-dom';
import {
  type DetalheDoPeriodo, type FormaDePagamentoDoSistema, ROTULO_FORMA, ROTULO_SITUACAO,
  estornarPagamentoDaCobranca, gerarCobranca, obterPeriodoDaCobranca, registrarPagamentoDaCobranca, salvarParametros,
} from '../../api/cobranca';
import DataInput, { dataValida, ddmmParaIso, hojeDdmm } from '../../components/DataInput/DataInput';
import { formatarData, formatarDecimal, formatarMoeda, paraNumero } from '../../utils/formatacao';
import base from '../Fases/Fases.module.css';

const cel: React.CSSProperties = { padding: '8px 10px', borderTop: '1px solid var(--border)' };
const num: React.CSSProperties = { ...cel, textAlign: 'right', fontVariantNumeric: 'tabular-nums' };
const FORMAS = Object.keys(ROTULO_FORMA) as FormaDePagamentoDoSistema[];
const dec = (v: number) => formatarDecimal(v).replace(/\./g, '');

/** Cobrança de um período: margem e previsão, valor base calculado, valor cobrado (editável), cobranças geradas e pagamentos recebidos. */
export default function CobrancaDoPeriodo() {
  const { confirmar, pedirTexto } = useDialogo();
  const { periodoId } = useParams<{ periodoId: string }>();
  const navigate = useNavigate();
  const [d, setD] = useState<DetalheDoPeriodo | null>(null);
  const [erro, setErro] = useState('');
  const [aviso, setAviso] = useState('');
  const [margem, setMargem] = useState('');
  const [previstos, setPrevistos] = useState('');
  const [cobrado, setCobrado] = useState('');
  const [obsCobranca, setObsCobranca] = useState('');
  const [pData, setPData] = useState(hojeDdmm());
  const [pForma, setPForma] = useState<FormaDePagamentoDoSistema>('Pix');
  const [pValor, setPValor] = useState('');
  const [pObs, setPObs] = useState('');
  const [ocupado, setOcupado] = useState(false);

  const carregar = useCallback(async () => {
    if (!periodoId) return;
    try {
      const r = await obterPeriodoDaCobranca(periodoId);
      setD(r);
      setMargem(dec(r.parametros.margemPercentual));
      setPrevistos(r.parametros.associadosPrevistos == null ? '' : String(r.parametros.associadosPrevistos));
      setCobrado(r.apuracao.valorBase == null ? '' : dec(r.apuracao.valorBase));
    } catch (e) {
      setErro(e instanceof Error ? e.message : 'Não foi possível carregar o período.');
    }
  }, [periodoId]);

  useEffect(() => { void carregar(); }, [carregar]);
  useEffect(() => {
    if (!aviso) return;
    const t = setTimeout(() => setAviso(''), 5000);
    return () => clearTimeout(t);
  }, [aviso]);

  async function acao(fn: () => Promise<void>, ok: string) {
    setOcupado(true); setErro('');
    try { await fn(); setAviso(ok); await carregar(); }
    catch (e) { setErro(e instanceof Error ? e.message : 'Não foi possível concluir.'); }
    finally { setOcupado(false); }
  }

  if (erro && !d) return <div className={base.page}><p className={base.erroGlobal} role="alert">{erro}</p></div>;
  if (!d || !periodoId) return <div className={base.page}><p className={base.info}>Carregando...</p></div>;
  const a = d.apuracao;
  const valorCobrado = paraNumero(cobrado);
  const diferenca = a.valorBase == null || Number.isNaN(valorCobrado) ? null : valorCobrado - a.valorBase;

  const salvarParams = () => {
    const m = paraNumero(margem);
    if (Number.isNaN(m) || m < 0 || m > 1000) { setErro('Informe a margem entre 0% e 1000%.'); return; }
    const p = previstos.trim() === '' ? null : Number(previstos);
    if (p != null && (!Number.isInteger(p) || p < 1)) { setErro('Os associados previstos devem ser um número inteiro maior que zero (ou vazio).'); return; }
    void acao(() => salvarParametros(periodoId, m, p), 'Parâmetros salvos.');
  };

  const gerar = async () => {
    if (Number.isNaN(valorCobrado) || valorCobrado < 0) { setErro('Informe o valor cobrado por associado.'); return; }
    if (!(await confirmar({ titulo: 'Gerar cobrança', mensagem: `Gerar a cobrança de ${d.associadosACobrar} associado(s) a ${formatarMoeda(valorCobrado)} cada (total ${formatarMoeda(valorCobrado * d.associadosACobrar)})?`, confirmar: 'Gerar cobrança' }))) return;
    void acao(async () => { await gerarCobranca(periodoId, valorCobrado, obsCobranca.trim() || null); setObsCobranca(''); }, 'Cobrança gerada.');
  };

  const pagar = () => {
    const v = paraNumero(pValor);
    if (!dataValida(pData)) { setErro('Informe a data do pagamento.'); return; }
    if (!(v > 0)) { setErro('Informe o valor do pagamento.'); return; }
    void acao(async () => {
      await registrarPagamentoDaCobranca(periodoId, { data: ddmmParaIso(pData), forma: pForma, valor: v, observacao: pObs.trim() || null });
      setPValor(''); setPObs('');
    }, 'Pagamento registrado.');
  };

  const estornar = async (id: string) => {
    const motivo = await pedirTexto({ titulo: 'Estornar pagamento', mensagem: 'Por que estornar este pagamento? O motivo fica registrado.', rotulo: 'Motivo', confirmar: 'Estornar' });
    if (motivo === null) return;
    void acao(() => estornarPagamentoDaCobranca(id, motivo), 'Pagamento estornado.');
  };

  return (
    <div className={base.page}>
      <p className={base.info} style={{ margin: '0 0 6px' }}>
        <button className={base.btnSecondary} onClick={() => navigate('/cobranca-sistema')}>‹ Cobrança do sistema</button>
      </p>
      <h1 className={base.titulo}>Cobrança · {d.periodo.nome} · {d.periodo.associacao}</h1>
      <p className={base.sub}>{formatarData(d.periodo.inicio)} a {formatarData(d.periodo.fim)}. O valor base vem dos custos do sistema no período, divididos pelos associados, mais a margem.</p>
      {erro && <p className={base.erroGlobal} role="alert">{erro}</p>}
      <div className={base.chips}>
        <span className={base.chip} data-testid="cobrado">Cobrado <b>{formatarMoeda(d.resumo.cobrado)}</b></span>
        <span className={base.chip}>Pago <b>{formatarMoeda(d.resumo.pago)}</b></span>
        <span className={base.chip} data-testid="saldo">Saldo <b>{formatarMoeda(d.resumo.saldo)}</b></span>
        <span className={base.chip} data-testid="situacao">{ROTULO_SITUACAO[d.resumo.situacao]}</span>
      </div>

      <h2 className={base.modalTitulo}>Cálculo do valor base</h2>
      <section className={base.card}>
        <div style={{ display: 'flex', gap: 12, flexWrap: 'wrap' }}>
          <div className={base.field} style={{ maxWidth: 200 }}><label htmlFor="cp-margem">Margem de lucro (%)</label><input id="cp-margem" className={base.input} inputMode="decimal" value={margem} onChange={e => setMargem(e.target.value)} /></div>
          <div className={base.field} style={{ maxWidth: 260 }}>
            <label htmlFor="cp-prev">Associados previstos <small>(opcional)</small></label>
            <input id="cp-prev" className={base.input} inputMode="numeric" placeholder="vazio = usa os apurados" value={previstos} onChange={e => setPrevistos(e.target.value)} />
          </div>
          <div style={{ alignSelf: 'flex-end', paddingBottom: 12 }}><button className={base.btnSecondary} onClick={salvarParams} disabled={ocupado}>Salvar parâmetros</button></div>
        </div>
        <table style={{ borderCollapse: 'collapse', fontSize: 14, maxWidth: 520 }}>
          <tbody>
            <tr><td style={cel}>Custos do período</td><td style={num} data-testid="custo-periodo">{formatarMoeda(a.custoDoPeriodo)}</td></tr>
            <tr><td style={cel}>Associados apurados hoje <small>(efetivados no período)</small></td><td style={num} data-testid="apurados">{a.associadosApurados}</td></tr>
            <tr><td style={cel}>Associados usados no cálculo</td><td style={num}>{a.associadosUsados}{d.parametros.associadosPrevistos != null && ' (previsão)'}</td></tr>
            <tr><td style={cel}>Custo por associado</td><td style={num}>{formatarMoeda(a.custoPorAssociado)}</td></tr>
            <tr><td style={cel}>Margem ({formatarDecimal(d.parametros.margemPercentual)}%)</td><td style={num}>+ {formatarMoeda(a.margemPorAssociado)}</td></tr>
            <tr><td style={cel}><b>Valor base por associado</b></td><td style={num} data-testid="valor-base"><b>{a.valorBase == null ? '—' : formatarMoeda(a.valorBase)}</b></td></tr>
          </tbody>
        </table>
        <p className={base.info}>A margem mostrada é a salva. Para ver outro valor base, salve os parâmetros.</p>
      </section>

      <h2 className={base.modalTitulo}>Gerar cobrança</h2>
      <section className={base.card}>
        <p className={base.info} style={{ marginTop: 0 }}>
          Já cobrados: {d.associadosJaCobrados} · <b data-testid="a-cobrar">a cobrar agora: {d.associadosACobrar}</b>
          {d.cobrancas.length > 0 && ' (uma nova cobrança será complementar, só da diferença)'}
        </p>
        <div style={{ display: 'flex', gap: 12, flexWrap: 'wrap' }}>
          <div className={base.field} style={{ maxWidth: 240 }}>
            <label htmlFor="cp-cobrado">Valor cobrado por associado (R$)</label>
            <input id="cp-cobrado" className={base.input} inputMode="decimal" value={cobrado} onChange={e => setCobrado(e.target.value)} />
            <small>{diferenca == null ? '' : Math.abs(diferenca) < 0.005 ? 'igual ao valor base' : `${diferenca < 0 ? 'abaixo' : 'acima'} do valor base em ${formatarMoeda(Math.abs(diferenca))}`}</small>
          </div>
          <div className={base.field} style={{ flex: 1, minWidth: 220 }}>
            <label htmlFor="cp-obs">Observação sobre o valor <small>(opcional)</small></label>
            <input id="cp-obs" className={base.input} maxLength={200} value={obsCobranca} onChange={e => setObsCobranca(e.target.value)} />
          </div>
        </div>
        <button className={base.btnPrimary} onClick={gerar} disabled={ocupado || d.associadosACobrar <= 0 || a.valorBase == null}>Gerar cobrança do período</button>
      </section>

      <h2 className={base.modalTitulo}>Cobranças geradas</h2>
      {d.cobrancas.length === 0 ? <div className={base.vazio}>Nenhuma cobrança gerada neste período.</div> : (
        <section className={base.card} style={{ overflowX: 'auto' }}>
          <table style={{ width: '100%', borderCollapse: 'collapse', fontSize: 13 }}>
            <thead><tr style={{ textAlign: 'left', color: 'var(--text-secondary)' }}><th style={{ padding: '6px 10px' }}>Cobrança</th><th>Gerada em</th><th style={{ textAlign: 'right' }}>Associados</th><th style={{ textAlign: 'right' }}>Base</th><th style={{ textAlign: 'right' }}>Cobrado</th><th style={{ textAlign: 'right' }}>Total</th><th>Observação</th></tr></thead>
            <tbody>
              {d.cobrancas.map(c => (
                <tr key={c.id}>
                  <td style={cel}>#{c.numero}{c.complementar && ' (complementar)'}</td>
                  <td style={cel}>{c.geradaEm ? formatarData(c.geradaEm.slice(0, 10)) : '—'}</td>
                  <td style={num}>{c.quantidade}</td>
                  <td style={num}>{formatarMoeda(c.valorBase)}</td>
                  <td style={num}>{formatarMoeda(c.valorCobrado)}</td>
                  <td style={num}>{formatarMoeda(c.total)}</td>
                  <td style={cel}>{c.observacao ?? ''}</td>
                </tr>
              ))}
            </tbody>
          </table>
        </section>
      )}

      <h2 className={base.modalTitulo}>Pagamentos recebidos</h2>
      {d.pagamentos.length > 0 && (
        <section className={base.card} style={{ overflowX: 'auto' }}>
          <table style={{ width: '100%', borderCollapse: 'collapse', fontSize: 13 }}>
            <thead><tr style={{ textAlign: 'left', color: 'var(--text-secondary)' }}><th style={{ padding: '6px 10px' }}>Data</th><th>Forma</th><th style={{ textAlign: 'right' }}>Valor</th><th>Observação</th><th /></tr></thead>
            <tbody>
              {d.pagamentos.map(p => (
                <tr key={p.id} style={p.ativo ? undefined : { opacity: 0.6, textDecoration: 'line-through' }}>
                  <td style={cel}>{formatarData(p.data)}</td>
                  <td style={cel}>{ROTULO_FORMA[p.forma]}</td>
                  <td style={num}>{formatarMoeda(p.valor)}</td>
                  <td style={cel}>{p.observacao ?? ''}{!p.ativo && <small> · estornado: {p.motivoEstorno}</small>}</td>
                  <td style={cel}>{p.ativo && <button className={`${base.btnSecondary} ${base.btnSm}`} onClick={() => estornar(p.id)} disabled={ocupado}>Estornar</button>}</td>
                </tr>
              ))}
            </tbody>
          </table>
        </section>
      )}
      <section className={base.card}>
        <div style={{ display: 'flex', gap: 12, flexWrap: 'wrap' }}>
          <div className={base.field} style={{ maxWidth: 160 }}><label htmlFor="pg-data">Data</label><DataInput id="pg-data" value={pData} onChange={setPData} anoMin={2000} anoMax={2100} /></div>
          <div className={base.field} style={{ maxWidth: 170 }}>
            <label htmlFor="pg-forma">Forma</label>
            <select id="pg-forma" className={base.input} value={pForma} onChange={e => setPForma(e.target.value as FormaDePagamentoDoSistema)}>
              {FORMAS.map(f => <option key={f} value={f}>{ROTULO_FORMA[f]}</option>)}
            </select>
          </div>
          <div className={base.field} style={{ maxWidth: 170 }}><label htmlFor="pg-valor">Valor (R$)</label><input id="pg-valor" className={base.input} inputMode="decimal" value={pValor} onChange={e => setPValor(e.target.value)} /></div>
          <div className={base.field} style={{ flex: 1, minWidth: 200 }}><label htmlFor="pg-obs">Observação <small>(opcional)</small></label><input id="pg-obs" className={base.input} maxLength={200} value={pObs} onChange={e => setPObs(e.target.value)} /></div>
        </div>
        <button className={base.btnPrimary} onClick={pagar} disabled={ocupado}>Registrar pagamento</button>
      </section>
      {aviso && <div className={base.toast} role="status">{aviso}</div>}
    </div>
  );
}
