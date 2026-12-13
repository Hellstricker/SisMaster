import { useCallback, useEffect, useState } from 'react';
import { useDialogo } from '../../components/Dialogo/Dialogo';
import { useNavigate } from 'react-router-dom';
import {
  type CategoriaDeCusto, type Custo, type PeriodicidadeDoCusto, ROTULO_CATEGORIA, ROTULO_PERIODICIDADE,
  atualizarCusto, criarCusto, excluirCusto, listarCustos, obterVisaoGeral,
} from '../../api/cobranca';
import DataInput, { dataValida, ddmmParaIso } from '../../components/DataInput/DataInput';
import { formatarData, formatarMoeda, paraNumero } from '../../utils/formatacao';
import base from '../Fases/Fases.module.css';

const cel: React.CSSProperties = { padding: '8px 10px', borderTop: '1px solid var(--border)' };
const num: React.CSSProperties = { ...cel, textAlign: 'right', fontVariantNumeric: 'tabular-nums' };
const CATEGORIAS = Object.keys(ROTULO_CATEGORIA) as CategoriaDeCusto[];
const PERIODICIDADES = Object.keys(ROTULO_PERIODICIDADE) as PeriodicidadeDoCusto[];

interface Formulario { id: string | null; descricao: string; categoria: CategoriaDeCusto; periodicidade: PeriodicidadeDoCusto; valor: string; pagoEm: string; inicio: string; fim: string; observacao: string }

/** Cadastro dos custos do sistema (hospedagem, domínio, e-mail, desenvolvimento...). Mostra quanto cada um pesa no período escolhido. */
export default function CustosDoSistema() {
  const { confirmar } = useDialogo();
  const navigate = useNavigate();
  const [periodos, setPeriodos] = useState<{ id: string; nome: string; associacao: string }[]>([]);
  const [periodoId, setPeriodoId] = useState('');
  const [custos, setCustos] = useState<Custo[]>([]);
  const [total, setTotal] = useState<number | null>(null);
  const [erro, setErro] = useState('');
  const [aviso, setAviso] = useState('');
  const [form, setForm] = useState<Formulario | null>(null);
  const [erroForm, setErroForm] = useState('');
  const [salvando, setSalvando] = useState(false);

  const carregar = useCallback(async (pid: string) => {
    try {
      const r = await listarCustos(pid || undefined);
      setCustos(r.custos);
      setTotal(r.totalNoPeriodo);
    } catch (e) {
      setErro(e instanceof Error ? e.message : 'Não foi possível carregar os custos.');
    }
  }, []);

  useEffect(() => {
    obterVisaoGeral().then(v => {
      const lista = v.periodos.map(p => ({ id: p.periodoId, nome: p.periodo, associacao: p.associacao }));
      setPeriodos(lista);
      const hoje = new Date().getFullYear().toString();
      setPeriodoId((lista.find(p => p.nome === hoje) ?? lista[0])?.id ?? '');
    }).catch(e => setErro(e instanceof Error ? e.message : 'Não foi possível carregar os períodos.'));
  }, []);
  useEffect(() => { void carregar(periodoId); }, [periodoId, carregar]);
  useEffect(() => {
    if (!aviso) return;
    const t = setTimeout(() => setAviso(''), 5000);
    return () => clearTimeout(t);
  }, [aviso]);

  const novo = () => { setErroForm(''); setForm({ id: null, descricao: '', categoria: 'Hospedagem', periodicidade: 'Mensal', valor: '', pagoEm: '', inicio: '', fim: '', observacao: '' }); };
  const editar = (c: Custo) => {
    setErroForm('');
    setForm({ id: c.id, descricao: c.descricao, categoria: c.categoria, periodicidade: c.periodicidade, valor: String(c.valor).replace('.', ','), pagoEm: c.dataDoPagamento ? formatarData(c.dataDoPagamento) : '', inicio: formatarData(c.competenciaInicio), fim: c.competenciaFim ? formatarData(c.competenciaFim) : '', observacao: c.observacao ?? '' });
  };

  async function salvar() {
    if (!form) return;
    if (!form.descricao.trim()) { setErroForm('Informe a descrição.'); return; }
    const valor = paraNumero(form.valor);
    if (Number.isNaN(valor) || valor < 0) { setErroForm('Informe o valor (zero ou mais).'); return; }
    if (!dataValida(form.inicio)) { setErroForm(form.periodicidade === 'Unico' ? 'Informe a data da competência.' : 'Informe o início da competência.'); return; }
    if (form.periodicidade !== 'Unico' && form.fim && !dataValida(form.fim)) { setErroForm('O fim da competência é inválido.'); return; }
    if (form.pagoEm && !dataValida(form.pagoEm)) { setErroForm('A data do pagamento é inválida.'); return; }
    const dados = {
      descricao: form.descricao.trim(), categoria: form.categoria, periodicidade: form.periodicidade, valor, dataDoPagamento: form.pagoEm ? ddmmParaIso(form.pagoEm) : null, competenciaInicio: ddmmParaIso(form.inicio),
      competenciaFim: form.periodicidade !== 'Unico' && form.fim ? ddmmParaIso(form.fim) : null, observacao: form.observacao.trim() || null,
    };
    setSalvando(true); setErroForm('');
    try {
      if (form.id) await atualizarCusto(form.id, dados); else await criarCusto(dados);
      setForm(null);
      setAviso(form.id ? 'Custo salvo.' : 'Custo cadastrado.');
      await carregar(periodoId);
    } catch (e) {
      setErroForm(e instanceof Error ? e.message : 'Não foi possível salvar.');
    } finally {
      setSalvando(false);
    }
  }

  async function excluir(c: Custo) {
    if (!(await confirmar({ titulo: 'Excluir custo', mensagem: `Excluir o custo "${c.descricao}"? As cobranças já geradas não mudam.`, confirmar: 'Excluir', perigo: true }))) return;
    try { await excluirCusto(c.id); setAviso('Custo excluído.'); await carregar(periodoId); }
    catch (e) { setErro(e instanceof Error ? e.message : 'Não foi possível excluir.'); }
  }

  return (
    <div className={base.page}>
      <p className={base.info} style={{ margin: '0 0 6px' }}>
        <button className={base.btnSecondary} onClick={() => navigate('/cobranca-sistema')}>‹ Cobrança do sistema</button>
      </p>
      <h1 className={base.titulo}>Custos do sistema</h1>
      <p className={base.sub}>
        Tudo o que o sistema custa para existir. Os custos recorrentes são convertidos para o período (mensal × meses; anual ÷ 12 × meses). Mudar um custo não altera cobranças já geradas.
      </p>
      {erro && <p className={base.erroGlobal} role="alert">{erro}</p>}
      <div className={base.field} style={{ maxWidth: 320 }}>
        <label htmlFor="cs-periodo">Ver o peso no período</label>
        <select id="cs-periodo" className={base.input} value={periodoId} onChange={e => setPeriodoId(e.target.value)}>
          <option value="">— sem período —</option>
          {periodos.map(p => <option key={p.id} value={p.id}>{p.nome} · {p.associacao}</option>)}
        </select>
      </div>
      {total != null && <div className={base.chips}><span className={base.chip} data-testid="custo-do-periodo">Custo do período <b>{formatarMoeda(total)}</b></span></div>}
      <p><button className={base.btnPrimary} onClick={novo}>+ Novo custo</button></p>
      {custos.length === 0 ? <div className={base.vazio}>Nenhum custo cadastrado.</div> : (
        <section className={base.card} style={{ overflowX: 'auto' }}>
          <table style={{ width: '100%', borderCollapse: 'collapse', fontSize: 13 }}>
            <thead>
              <tr style={{ textAlign: 'left', color: 'var(--text-secondary)' }}>
                <th style={{ padding: '6px 10px' }}>Descrição</th><th>Categoria</th><th>Periodicidade</th><th>Pago em</th><th>Competência</th>
                <th style={{ textAlign: 'right' }}>Valor</th><th style={{ textAlign: 'right' }}>No período</th><th />
              </tr>
            </thead>
            <tbody>
              {custos.map(c => (
                <tr key={c.id}>
                  <td style={cel}>{c.descricao}{c.observacao && <small> · {c.observacao}</small>}</td>
                  <td style={cel}>{ROTULO_CATEGORIA[c.categoria]}</td>
                  <td style={cel}>{ROTULO_PERIODICIDADE[c.periodicidade]}</td>
                  <td style={cel}>{c.dataDoPagamento ? formatarData(c.dataDoPagamento) : '—'}</td>
                  <td style={cel}>{formatarData(c.competenciaInicio)}{c.periodicidade !== 'Unico' && <> → {c.competenciaFim ? formatarData(c.competenciaFim) : 'sem fim'}</>}</td>
                  <td style={num}>{formatarMoeda(c.valor)}</td>
                  <td style={num}>{c.noPeriodo == null ? '—' : formatarMoeda(c.noPeriodo)}</td>
                  <td style={{ ...cel, whiteSpace: 'nowrap' }}>
                    <button className={`${base.btnSecondary} ${base.btnSm}`} onClick={() => editar(c)}>Editar</button>{' '}
                    <button className={`${base.btnSecondary} ${base.btnSm} ${base.btnPerigo}`} onClick={() => void excluir(c)}>Excluir</button>
                  </td>
                </tr>
              ))}
            </tbody>
          </table>
        </section>
      )}
      {aviso && <div className={base.toast} role="status">{aviso}</div>}

      {form && (
        <div className={base.overlay} onMouseDown={e => { if (e.target === e.currentTarget) setForm(null); }}>
          <div className={base.modal}>
            <h2 className={base.modalTitulo}>{form.id ? 'Editar custo' : 'Novo custo'}</h2>
            <div className={base.field}><label htmlFor="cu-desc">Descrição</label><input id="cu-desc" className={base.input} maxLength={150} value={form.descricao} onChange={e => setForm({ ...form, descricao: e.target.value })} /></div>
            <div className={base.field}>
              <label htmlFor="cu-cat">Categoria</label>
              <select id="cu-cat" className={base.input} value={form.categoria} onChange={e => setForm({ ...form, categoria: e.target.value as CategoriaDeCusto })}>
                {CATEGORIAS.map(c => <option key={c} value={c}>{ROTULO_CATEGORIA[c]}</option>)}
              </select>
            </div>
            <div className={base.field}>
              <label htmlFor="cu-per">Periodicidade</label>
              <select id="cu-per" className={base.input} value={form.periodicidade} onChange={e => setForm({ ...form, periodicidade: e.target.value as PeriodicidadeDoCusto })}>
                {PERIODICIDADES.map(p => <option key={p} value={p}>{ROTULO_PERIODICIDADE[p]}</option>)}
              </select>
            </div>
            <div className={base.field}><label htmlFor="cu-valor">Valor (R$)</label><input id="cu-valor" className={base.input} inputMode="decimal" value={form.valor} onChange={e => setForm({ ...form, valor: e.target.value })} /></div>
            <div className={base.field}><label htmlFor="cu-pago">Data do pagamento <small>(opcional; só registro, não define o período)</small></label><DataInput id="cu-pago" value={form.pagoEm} onChange={v => setForm({ ...form, pagoEm: v })} anoMin={2000} anoMax={2100} /></div>
            <div className={base.field}><label htmlFor="cu-ini">{form.periodicidade === 'Unico' ? 'Competência (data a que se refere)' : 'Competência: início'}</label><DataInput id="cu-ini" value={form.inicio} onChange={v => setForm({ ...form, inicio: v })} anoMin={2000} anoMax={2100} /></div>
            {form.periodicidade !== 'Unico' && (
              <div className={base.field}><label htmlFor="cu-fim">Competência: fim <small>(opcional)</small></label><DataInput id="cu-fim" value={form.fim} onChange={v => setForm({ ...form, fim: v })} anoMin={2000} anoMax={2100} /></div>
            )}
            <div className={base.field}><label htmlFor="cu-obs">Observação <small>(opcional)</small></label><input id="cu-obs" className={base.input} maxLength={200} value={form.observacao} onChange={e => setForm({ ...form, observacao: e.target.value })} /></div>
            {erroForm && <p className={base.fieldErro} role="alert">{erroForm}</p>}
            <div className={base.modalFooter}>
              <button className={base.btnSecondary} onClick={() => setForm(null)}>Cancelar</button>
              <button className={base.btnPrimary} onClick={() => void salvar()} disabled={salvando}>{salvando ? 'Salvando...' : 'Salvar custo'}</button>
            </div>
          </div>
        </div>
      )}
    </div>
  );
}
