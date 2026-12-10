import { useCallback, useEffect, useState } from 'react';
import { useNavigate, useParams } from 'react-router-dom';
import { obterAssociacao } from '../../api/associacoes';
import { type PeriodoDaAssociacao, type SituacaoDoPeriodo, atualizarPeriodo, criarPeriodo, listarPeriodos } from '../../api/periodos';
import DataInput, { dataValida, ddmmParaIso } from '../../components/DataInput/DataInput';
import { formatarData, formatarMoeda, paraNumero } from '../../utils/formatacao';
import base from '../Fases/Fases.module.css';

const ROTULO: Record<SituacaoDoPeriodo, string> = { Futuro: 'Futuro', EmAndamento: 'Em andamento', Encerrado: 'Encerrado' };
const ESTILO: Record<SituacaoDoPeriodo, string> = { Futuro: base.stPlanejada, EmAndamento: base.stEmAndamento, Encerrado: base.stEncerrada };

const isoParaDdmm = (iso: string) => formatarData(iso);

interface Formulario { id: string | null; nome: string; inicio: string; fim: string; anuidade: string }

/** Períodos da associação (o ano dela): datas livres (padrão 1º de janeiro a 31 de dezembro), sem sobreposição, e a anuidade de cada um. */
export default function PeriodosDaAssociacao() {
  const { id } = useParams<{ id: string }>();
  const navigate = useNavigate();
  const [nome, setNome] = useState('');
  const [periodos, setPeriodos] = useState<PeriodoDaAssociacao[]>([]);
  const [loading, setLoading] = useState(true);
  const [erro, setErro] = useState('');
  const [aviso, setAviso] = useState('');
  const [form, setForm] = useState<Formulario | null>(null);
  const [erroForm, setErroForm] = useState('');
  const [salvando, setSalvando] = useState(false);

  const carregar = useCallback(async () => {
    if (!id) return;
    try {
      const [a, p] = await Promise.all([obterAssociacao(id), listarPeriodos(id)]);
      setNome(a.nome);
      setPeriodos(p);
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
    setForm({ id: null, nome: String(ano), inicio: `01/01/${ano}`, fim: `31/12/${ano}`, anuidade: String(ultimo?.anuidade ?? 300).replace('.', ',') });
  }

  function editar(p: PeriodoDaAssociacao) {
    setErroForm('');
    setForm({ id: p.id, nome: p.nome, inicio: isoParaDdmm(p.inicio), fim: isoParaDdmm(p.fim), anuidade: p.anuidade == null ? '' : String(p.anuidade).replace('.', ',') });
  }

  async function salvar() {
    if (!id || !form) return;
    if (!form.nome.trim()) { setErroForm('Informe o nome do período.'); return; }
    if (!dataValida(form.inicio) || !dataValida(form.fim)) { setErroForm('Informe as datas de início e fim.'); return; }
    const anuidade = form.anuidade.trim() === '' ? null : paraNumero(form.anuidade);
    if (anuidade != null && (Number.isNaN(anuidade) || anuidade < 0)) { setErroForm('A anuidade deve ser um valor válido.'); return; }
    const dados = { nome: form.nome.trim(), inicio: ddmmParaIso(form.inicio), fim: ddmmParaIso(form.fim), anuidade };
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

  if (loading) return <div className={base.page}><p className={base.info}>Carregando...</p></div>;

  return (
    <div className={base.page}>
      <p className={base.info} style={{ margin: '0 0 6px' }}>
        <button className={base.btnSecondary} onClick={() => navigate(`/associacoes/${id}`)}>‹ {nome || 'Associação'}</button>
      </p>
      <h1 className={base.titulo}>Períodos</h1>
      <p className={base.sub}>
        O período é o ano da associação: tem as suas datas (padrão 1º de janeiro a 31 de dezembro), a sua anuidade e as suas temporadas (os campeonatos que a associação realiza nele).
        Os períodos não se sobrepõem, e cada um é separado dos outros.
      </p>
      {erro && <p className={base.erroGlobal} role="alert">{erro}</p>}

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
            <span className={base.acoes}>
              <button className={`${base.btnSecondary} ${base.btnSm}`} onClick={() => navigate(`/associacoes/${id}/periodos/${p.id}/associados`)}>Associados ({p.associados})</button>
              <button className={`${base.btnSecondary} ${base.btnSm}`} onClick={() => navigate(`/associacoes/${id}/periodos/${p.id}/diretoria`)}>Diretoria</button>
              <button className={`${base.btnSecondary} ${base.btnSm}`} onClick={() => navigate(`/associacoes/${id}/periodos/${p.id}/balanco`)}>Balanço</button>
              <button className={`${base.btnSecondary} ${base.btnSm}`} onClick={() => editar(p)} disabled={p.contasFechadas} title={p.contasFechadas ? 'Reabra as contas (no Balanço) para editar o período' : undefined}>Editar</button>
            </span>
          </div>
          <p className={base.meta}>
            {formatarData(p.inicio)} a {formatarData(p.fim)} · anuidade {p.anuidade == null ? 'não definida (sem cobrança)' : formatarMoeda(p.anuidade)} · {p.temporadas} {p.temporadas === 1 ? 'temporada' : 'temporadas'}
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
              <label htmlFor="per-anuidade">Anuidade (R$) <small>(taxa de associação, paga uma vez por pessoa; vazio = sem anuidade)</small></label>
              <input id="per-anuidade" className={base.input} inputMode="decimal" value={form.anuidade} onChange={e => setForm({ ...form, anuidade: e.target.value })} />
            </div>
            {erroForm && <p className={base.fieldErro} role="alert">{erroForm}</p>}
            <div className={base.modalFooter}>
              <button className={base.btnSecondary} onClick={() => setForm(null)}>Cancelar</button>
              <button className={base.btnPrimary} onClick={() => void salvar()} disabled={salvando}>{salvando ? 'Salvando...' : 'Salvar'}</button>
            </div>
          </div>
        </div>
      )}
    </div>
  );
}
