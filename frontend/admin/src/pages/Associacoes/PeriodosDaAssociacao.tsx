import { useCallback, useEffect, useState } from 'react';
import { useDialogo } from '../../components/Dialogo/Dialogo';
import { useNavigate, useParams } from 'react-router-dom';
import { obterAssociacao } from '../../api/associacoes';
import { type Mandato, type PeriodoDaAssociacao, type SituacaoDoPeriodo, atualizarMandato, atualizarPeriodo, criarMandato, criarPeriodo, excluirMandato, listarMandatos, listarPeriodos } from '../../api/periodos';
import DataInput, { dataValida, ddmmParaIso } from '../../components/DataInput/DataInput';
import { formatarData, formatarMoeda, paraNumero } from '../../utils/formatacao';
import base from '../Fases/Fases.module.css';

const ROTULO: Record<SituacaoDoPeriodo, string> = { Futuro: 'Futuro', EmAndamento: 'Em andamento', Encerrado: 'Encerrado' };
const ESTILO: Record<SituacaoDoPeriodo, string> = { Futuro: base.stPlanejada, EmAndamento: base.stEmAndamento, Encerrado: base.stEncerrada };

const isoParaDdmm = (iso: string) => formatarData(iso);

interface Formulario { id: string | null; nome: string; inicio: string; fim: string; anuidade: string; mandatoId: string; ocultoNoAssocieSe: boolean }
interface FormularioMandato { id: string | null; nome: string; inicio: string; fim: string }

/**
 * Períodos da associação (o ano dela): datas livres (padrão 1º de janeiro a 31 de dezembro), sem sobreposição, e a anuidade de cada um.
 * Acima deles, os mandatos (gestões eleitas, de duração livre): a diretoria é do mandato; o período pode existir antes de a gestão ser eleita.
 */
export default function PeriodosDaAssociacao() {
  const { confirmar } = useDialogo();
  const { id } = useParams<{ id: string }>();
  const navigate = useNavigate();
  const [nome, setNome] = useState('');
  const [periodos, setPeriodos] = useState<PeriodoDaAssociacao[]>([]);
  const [mandatos, setMandatos] = useState<Mandato[]>([]);
  const [formMandato, setFormMandato] = useState<FormularioMandato | null>(null);
  const [erroMandato, setErroMandato] = useState('');
  const [loading, setLoading] = useState(true);
  const [erro, setErro] = useState('');
  const [aviso, setAviso] = useState('');
  const [form, setForm] = useState<Formulario | null>(null);
  const [erroForm, setErroForm] = useState('');
  const [salvando, setSalvando] = useState(false);

  const carregar = useCallback(async () => {
    if (!id) return;
    try {
      const [a, p, m] = await Promise.all([obterAssociacao(id), listarPeriodos(id), listarMandatos(id)]);
      setNome(a.nome);
      setPeriodos(p);
      setMandatos(m);
    } catch (e) {
      setErro(e instanceof Error ? e.message : 'Não foi possível carregar os períodos.');
    } finally {
      setLoading(false);
    }
  }, [id]);

  useEffect(() => { void carregar(); }, [carregar]);

  useEffect(() => {
    if (!aviso) return;
    const t = setTimeout(() => setAviso(''), 5000);
    return () => clearTimeout(t);
  }, [aviso]);

  function novo() {
    // o padrão é o ano seguinte ao último período (ou o ano corrente), de 1º de janeiro a 31 de dezembro, com a anuidade do último
    const ultimo = periodos[0];
    const ano = ultimo ? Number(ultimo.fim.slice(0, 4)) + 1 : new Date().getFullYear();
    setErroForm('');
    setForm({ id: null, nome: String(ano), inicio: `01/01/${ano}`, fim: `31/12/${ano}`, anuidade: String(ultimo?.anuidade ?? 300).replace('.', ','), mandatoId: ultimo?.mandatoId ?? '', ocultoNoAssocieSe: false });
  }

  function editar(p: PeriodoDaAssociacao) {
    setErroForm('');
    setForm({ id: p.id, nome: p.nome, inicio: isoParaDdmm(p.inicio), fim: isoParaDdmm(p.fim), anuidade: p.anuidade == null ? '' : String(p.anuidade).replace('.', ','), mandatoId: p.mandatoId ?? '', ocultoNoAssocieSe: p.ocultoNoAssocieSe });
  }

  async function salvar() {
    if (!id || !form) return;
    if (!form.nome.trim()) { setErroForm('Informe o nome do período.'); return; }
    if (!dataValida(form.inicio) || !dataValida(form.fim)) { setErroForm('Informe as datas de início e fim.'); return; }
    const anuidade = form.anuidade.trim() === '' ? null : paraNumero(form.anuidade);
    if (anuidade != null && (Number.isNaN(anuidade) || anuidade < 0)) { setErroForm('A anuidade deve ser um valor válido.'); return; }
    const dados = { nome: form.nome.trim(), inicio: ddmmParaIso(form.inicio), fim: ddmmParaIso(form.fim), anuidade, mandatoId: form.mandatoId || null, ocultoNoAssocieSe: form.ocultoNoAssocieSe };
    setSalvando(true); setErroForm('');
    try {
      if (form.id) await atualizarPeriodo(id, form.id, dados); else await criarPeriodo(id, dados);
      setForm(null);
      setAviso(form.id ? 'Período salvo.' : 'Período criado.');
      await carregar();
    } catch (e) {
      setErroForm(e instanceof Error ? e.message : 'Não foi possível salvar.');
    } finally {
      setSalvando(false);
    }
  }

  function novoMandato() {
    const ultimo = mandatos[0];
    const ano = ultimo ? Number(ultimo.fim.slice(0, 4)) + 1 : new Date().getFullYear();
    setErroMandato('');
    setFormMandato({ id: null, nome: `Gestão ${ano}`, inicio: `01/01/${ano}`, fim: `31/12/${ano + 1}` });
  }

  function editarMandato(m: Mandato) {
    setErroMandato('');
    setFormMandato({ id: m.id, nome: m.nome, inicio: isoParaDdmm(m.inicio), fim: isoParaDdmm(m.fim) });
  }

  async function salvarMandato() {
    if (!id || !formMandato) return;
    if (!formMandato.nome.trim()) { setErroMandato('Informe o nome do mandato.'); return; }
    if (!dataValida(formMandato.inicio) || !dataValida(formMandato.fim)) { setErroMandato('Informe as datas de início e fim.'); return; }
    const dados = { nome: formMandato.nome.trim(), inicio: ddmmParaIso(formMandato.inicio), fim: ddmmParaIso(formMandato.fim) };
    setSalvando(true); setErroMandato('');
    try {
      if (formMandato.id) await atualizarMandato(id, formMandato.id, dados); else await criarMandato(id, dados);
      setFormMandato(null);
      setAviso(formMandato.id ? 'Mandato salvo.' : 'Mandato criado.');
      await carregar();
    } catch (e) {
      setErroMandato(e instanceof Error ? e.message : 'Não foi possível salvar.');
    } finally {
      setSalvando(false);
    }
  }

  async function removerMandato(m: Mandato) {
    if (!id || !(await confirmar({ titulo: 'Excluir mandato', mensagem: `Excluir o mandato ${m.nome}? A diretoria dele também será excluída.`, confirmar: 'Excluir', perigo: true }))) return;
    try {
      await excluirMandato(id, m.id);
      setAviso('Mandato excluído.');
      await carregar();
    } catch (e) {
      setErro(e instanceof Error ? e.message : 'Não foi possível excluir.');
    }
  }

  if (loading) return <div className={base.page}><p className={base.info}>Carregando...</p></div>;

  return (
    <div className={base.page}>
      <p className={base.info} style={{ margin: '0 0 6px' }}>
        <button className={base.btnSecondary} onClick={() => navigate(`/associacoes/${id}`)}>‹ {nome || 'Associação'}</button>
      </p>
      <h1 className={base.titulo}>Períodos e mandatos</h1>
      <p className={base.sub}>
        O período é o ano da associação: tem as suas datas (padrão 1º de janeiro a 31 de dezembro), a sua anuidade e as suas temporadas (os campeonatos que a associação realiza nele).
        Os períodos não se sobrepõem, e cada um é separado dos outros. O mandato é a gestão eleita (duração livre): a diretoria é dele, e os períodos dele são seguidos, sem lacuna.
        O período pode ser planejado antes da eleição, sem mandato.
      </p>
      {erro && <p className={base.erroGlobal} role="alert">{erro}</p>}

      <h2 className={base.titulo} style={{ fontSize: 18 }}>Mandatos</h2>
      <div className={base.toolbar}>
        <span style={{ flex: 1 }} />
        <button className={base.btnPrimary} onClick={novoMandato}>+ Novo mandato</button>
      </div>
      {mandatos.length === 0 ? (
        <div className={base.vazio}>Nenhum mandato ainda. A diretoria é cadastrada dentro de um mandato.</div>
      ) : mandatos.map(m => (
        <section key={m.id} className={base.card} data-mandato={m.nome}>
          <div className={base.topo}>
            <span className={base.nome}>{m.nome}</span>
            <span className={`${base.status} ${ESTILO[m.situacao]}`}>{ROTULO[m.situacao]}</span>
            <span className={base.acoes}>
              <button className={`${base.btnSecondary} ${base.btnSm}`} onClick={() => navigate(`/associacoes/${id}/mandatos/${m.id}/diretoria`)}>Diretoria ({m.cargos})</button>
              <button className={`${base.btnSecondary} ${base.btnSm}`} onClick={() => editarMandato(m)}>Editar</button>
              <button className={`${base.btnSecondary} ${base.btnSm} ${base.btnPerigo}`} onClick={() => void removerMandato(m)} disabled={m.periodos.length > 0} title={m.periodos.length > 0 ? 'Tire os períodos do mandato antes de excluir' : undefined}>Excluir</button>
            </span>
          </div>
          <p className={base.meta}>{formatarData(m.inicio)} a {formatarData(m.fim)} · {m.periodos.length === 0 ? 'nenhum período' : `períodos: ${m.periodos.join(', ')}`}</p>
        </section>
      ))}

      <h2 className={base.titulo} style={{ fontSize: 18, marginTop: 24 }}>Períodos</h2>
      <div className={base.toolbar}>
        <span style={{ flex: 1 }} />
        <button className={base.btnPrimary} onClick={novo}>+ Novo período</button>
      </div>

      {periodos.length === 0 ? (
        <div className={base.vazio}>Nenhum período ainda. Ele é criado sozinho com a primeira temporada, ou você cria aqui.</div>
      ) : periodos.map(p => (
        <section key={p.id} className={base.card} data-periodo={p.nome}>
          <div className={base.topo}>
            <span className={base.nome}>{p.nome}</span>
            <span className={`${base.status} ${ESTILO[p.situacao]}`}>{ROTULO[p.situacao]}</span>
            {p.contasFechadas && <span className={base.chip}>Contas fechadas</span>}
            {p.mandatoId ? <span className={base.chip}>{p.mandatoNome}</span> : <span className={base.chip}>Gestão não definida</span>}
            <span className={base.acoes}>
              <button className={`${base.btnSecondary} ${base.btnSm}`} onClick={() => navigate(`/associacoes/${id}/periodos/${p.id}/associados`)}>Associados ({p.associados}){p.pedidosDeAssociacaoPendentes > 0 && <span className={base.chip} style={{ marginLeft: 6 }} title="Pedidos de associação esperando análise" data-testid="pedidos-pendentes">{p.pedidosDeAssociacaoPendentes} pendente{p.pedidosDeAssociacaoPendentes === 1 ? "" : "s"}</span>}</button>
              <button className={`${base.btnSecondary} ${base.btnSm}`} onClick={() => navigate(`/associacoes/${id}/periodos/${p.id}/balanco`)}>Balanço</button>
              <button className={`${base.btnSecondary} ${base.btnSm}`} onClick={() => editar(p)} disabled={p.contasFechadas} title={p.contasFechadas ? 'Reabra as contas (no Balanço) para editar o período' : undefined}>Editar</button>
            </span>
          </div>
          <p className={base.meta}>
            {formatarData(p.inicio)} a {formatarData(p.fim)} · anuidade {p.anuidade == null ? 'não definida (sem cobrança)' : formatarMoeda(p.anuidade)} · {p.temporadas} {p.temporadas === 1 ? 'temporada' : 'temporadas'}{p.ocultoNoAssocieSe ? ' · oculto na página Associe-se' : ''}
          </p>
        </section>
      ))}
      {aviso && <div className={base.toast} role="status">{aviso}</div>}

      {form && (
        <div className={base.overlay} onMouseDown={e => { if (e.target === e.currentTarget) setForm(null); }}>
          <div className={base.modal}>
            <h2 className={base.modalTitulo}>{form.id ? 'Editar período' : 'Novo período'}</h2>
            <div className={base.field}>
              <label htmlFor="per-nome">Nome</label>
              <input id="per-nome" className={base.input} maxLength={50} value={form.nome} onChange={e => setForm({ ...form, nome: e.target.value })} />
            </div>
            <div className={base.field}>
              <label htmlFor="per-inicio">Início</label>
              <DataInput id="per-inicio" value={form.inicio} onChange={v => setForm({ ...form, inicio: v })} anoMin={2000} anoMax={2100} />
            </div>
            <div className={base.field}>
              <label htmlFor="per-fim">Fim</label>
              <DataInput id="per-fim" value={form.fim} onChange={v => setForm({ ...form, fim: v })} anoMin={2000} anoMax={2100} />
            </div>
            <div className={base.field}>
              <label htmlFor="per-mandato">Mandato <small>(opcional)</small></label>
              <select id="per-mandato" className={base.input} value={form.mandatoId} onChange={e => setForm({ ...form, mandatoId: e.target.value })}>
                <option value="">Sem mandato (gestão não definida)</option>
                {mandatos.map(m => <option key={m.id} value={m.id}>{m.nome} ({formatarData(m.inicio)} a {formatarData(m.fim)})</option>)}
              </select>
            </div>
            <div className={base.field}>
              <label htmlFor="per-anuidade">Anuidade (R$) <small>(taxa de associação, paga uma vez por pessoa; vazio = sem anuidade)</small></label>
              <input id="per-anuidade" className={base.input} inputMode="decimal" value={form.anuidade} onChange={e => setForm({ ...form, anuidade: e.target.value })} />
            </div>
            <div className={base.field}>
              <label htmlFor="per-oculto" style={{ display: 'flex', gap: 8, alignItems: 'center' }}>
                <input id="per-oculto" type="checkbox" checked={form.ocultoNoAssocieSe} onChange={e => setForm({ ...form, ocultoNoAssocieSe: e.target.checked })} />
                Ocultar da página Associe-se do site
              </label>
              <small>Use em período de teste ou que ainda não deve receber pedidos. Quem já tem pedido nele continua vendo a situação.</small>
            </div>
            {erroForm && <p className={base.fieldErro} role="alert">{erroForm}</p>}
            <div className={base.modalFooter}>
              <button className={base.btnSecondary} onClick={() => setForm(null)}>Cancelar</button>
              <button className={base.btnPrimary} onClick={() => void salvar()} disabled={salvando}>{salvando ? 'Salvando...' : 'Salvar'}</button>
            </div>
          </div>
        </div>
      )}
      {formMandato && (
        <div className={base.overlay} onMouseDown={e => { if (e.target === e.currentTarget) setFormMandato(null); }}>
          <div className={base.modal}>
            <h2 className={base.modalTitulo}>{formMandato.id ? 'Editar mandato' : 'Novo mandato'}</h2>
            <div className={base.field}>
              <label htmlFor="man-nome">Nome</label>
              <input id="man-nome" className={base.input} maxLength={50} value={formMandato.nome} onChange={e => setFormMandato({ ...formMandato, nome: e.target.value })} />
            </div>
            <div className={base.field}>
              <label htmlFor="man-inicio">Início</label>
              <DataInput id="man-inicio" value={formMandato.inicio} onChange={v => setFormMandato({ ...formMandato, inicio: v })} anoMin={2000} anoMax={2100} />
            </div>
            <div className={base.field}>
              <label htmlFor="man-fim">Fim</label>
              <DataInput id="man-fim" value={formMandato.fim} onChange={v => setFormMandato({ ...formMandato, fim: v })} anoMin={2000} anoMax={2100} />
            </div>
            {erroMandato && <p className={base.fieldErro} role="alert">{erroMandato}</p>}
            <div className={base.modalFooter}>
              <button className={base.btnSecondary} onClick={() => setFormMandato(null)}>Cancelar</button>
              <button className={base.btnPrimary} onClick={() => void salvarMandato()} disabled={salvando}>{salvando ? 'Salvando...' : 'Salvar'}</button>
            </div>
          </div>
        </div>
      )}
    </div>
  );
}
