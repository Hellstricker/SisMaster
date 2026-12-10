import { useCallback, useEffect, useState } from 'react';
import { useNavigate, useParams } from 'react-router-dom';
import { type AssociadoDoPeriodo, type CargoDaDiretoria, modeloDaDiretoria, obterDiretoriaDoPeriodo, obterQuadroDoPeriodo, salvarDiretoriaDoPeriodo } from '../../api/periodos';
import DataInput, { dataValida, ddmmParaIso } from '../../components/DataInput/DataInput';
import { formatarData } from '../../utils/formatacao';
import base from '../Fases/Fases.module.css';

interface Linha { cargo: string; pessoaId: string | null; nome: string; inicio: string; fim: string; associado: boolean }

const paraLinha = (c: CargoDaDiretoria): Linha => ({
  cargo: c.cargo, pessoaId: c.pessoaId, nome: c.nome ?? '', inicio: c.inicio ? formatarData(c.inicio) : '', fim: c.fim ? formatarData(c.fim) : '', associado: !!c.associadoNoPeriodo,
});

/** Diretoria (mandato) do período: cargo, pessoa (um associado do período ou só o nome) e as datas do mandato (em branco = as do período). */
export default function DiretoriaDoPeriodo() {
  const { id, periodoId } = useParams<{ id: string; periodoId: string }>();
  const navigate = useNavigate();
  const [nomeDoPeriodo, setNomeDoPeriodo] = useState('');
  const [datasDoPeriodo, setDatasDoPeriodo] = useState('');
  const [linhas, setLinhas] = useState<Linha[]>([]);
  const [associados, setAssociados] = useState<AssociadoDoPeriodo[]>([]);
  const [loading, setLoading] = useState(true);
  const [erro, setErro] = useState('');
  const [aviso, setAviso] = useState('');
  const [salvando, setSalvando] = useState(false);

  const carregar = useCallback(async () => {
    if (!id || !periodoId) return;
    try {
      const [d, q] = await Promise.all([obterDiretoriaDoPeriodo(id, periodoId), obterQuadroDoPeriodo(id, periodoId)]);
      setNomeDoPeriodo(d.periodo.nome);
      setDatasDoPeriodo(`${formatarData(d.periodo.inicio)} a ${formatarData(d.periodo.fim)}`);
      setLinhas(d.cargos.map(paraLinha));
      setAssociados(q.associados);
    } catch (e) {
      setErro(e instanceof Error ? e.message : 'Não foi possível carregar a diretoria.');
    } finally {
      setLoading(false);
    }
  }, [id, periodoId]);

  useEffect(() => { void carregar(); }, [carregar]);
  useEffect(() => {
    if (!aviso) return;
    const t = setTimeout(() => setAviso(''), 5000);
    return () => clearTimeout(t);
  }, [aviso]);

  const mudar = (i: number, parte: Partial<Linha>) => setLinhas(l => l.map((x, j) => (j === i ? { ...x, ...parte } : x)));
  const mover = (i: number, d: number) => setLinhas(l => {
    const j = i + d;
    if (j < 0 || j >= l.length) return l;
    const c = [...l];
    [c[i], c[j]] = [c[j], c[i]];
    return c;
  });

  function escolherPessoa(i: number, pessoaId: string) {
    if (pessoaId === '') { mudar(i, { pessoaId: null }); return; }
    const a = associados.find(x => x.pessoaId === pessoaId);
    if (a) mudar(i, { pessoaId: a.pessoaId, nome: a.nome, associado: true });
  }

  async function usarModelo(origem: 'anterior' | 'pagina') {
    if (!id || !periodoId) return;
    if (linhas.length > 0 && !window.confirm('Isto substitui a lista que está na tela (só grava quando você salvar). Continuar?')) return;
    try {
      const modelo = await modeloDaDiretoria(id, periodoId, origem);
      if (modelo.length === 0) { setAviso(origem === 'anterior' ? 'Nenhum período anterior tem diretoria.' : 'A página pública não tem diretoria.'); return; }
      setLinhas(modelo.map(paraLinha));
      setAviso('Lista carregada: confira e salve.');
    } catch (e) {
      setErro(e instanceof Error ? e.message : 'Não foi possível buscar o modelo.');
    }
  }

  async function salvar() {
    if (!id || !periodoId) return;
    setErro('');
    for (const l of linhas) {
      if (!l.cargo.trim()) { setErro('Todo cargo precisa de um nome de cargo.'); return; }
      if ((l.inicio && !dataValida(l.inicio)) || (l.fim && !dataValida(l.fim))) { setErro('Confira as datas do mandato.'); return; }
    }
    setSalvando(true);
    try {
      await salvarDiretoriaDoPeriodo(id, periodoId, linhas.map(l => ({
        cargo: l.cargo.trim(), pessoaId: l.pessoaId, nome: l.nome.trim() || null,
        inicio: l.inicio ? ddmmParaIso(l.inicio) : undefined, fim: l.fim ? ddmmParaIso(l.fim) : undefined,
      })));
      setAviso('Diretoria salva.');
      await carregar();
    } catch (e) {
      setErro(e instanceof Error ? e.message : 'Não foi possível salvar.');
    } finally {
      setSalvando(false);
    }
  }

  if (loading) return <div className={base.page}><p className={base.info}>Carregando...</p></div>;

  return (
    <div className={base.page}>
      <p className={base.info} style={{ margin: '0 0 6px' }}>
        <button className={base.btnSecondary} onClick={() => navigate(`/associacoes/${id}/periodos`)}>‹ Períodos</button>
      </p>
      <h1 className={base.titulo}>Diretoria · {nomeDoPeriodo}</h1>
      <p className={base.sub}>
        {datasDoPeriodo}. Cada período tem a sua diretoria. A pessoa pode ser um associado do período ou só um nome digitado (não precisa ser associada).
        O mandato em branco vale as datas do período. O site mostra a diretoria do período em andamento; cargo sem nome não aparece.
      </p>
      {erro && <p className={base.erroGlobal} role="alert">{erro}</p>}

      <div className={base.toolbar}>
        <button className={base.btnSecondary} onClick={() => void usarModelo('anterior')}>Copiar do período anterior</button>
        <button className={base.btnSecondary} onClick={() => void usarModelo('pagina')}>Importar da página pública</button>
        <span style={{ flex: 1 }} />
        <button className={base.btnSecondary} onClick={() => setLinhas(l => [...l, { cargo: '', pessoaId: null, nome: '', inicio: '', fim: '', associado: false }])} disabled={linhas.length >= 30}>+ Novo cargo</button>
        <button className={base.btnPrimary} onClick={() => void salvar()} disabled={salvando}>{salvando ? 'Salvando...' : 'Salvar diretoria'}</button>
      </div>

      {linhas.length === 0 ? (
        <div className={base.vazio}>Nenhum cargo neste período ainda.</div>
      ) : linhas.map((l, i) => (
        <section key={i} className={base.card} data-cargo={l.cargo}>
          <div className={base.topo}>
            <span className={base.mover}>
              <button type="button" aria-label={`Subir ${l.cargo}`} onClick={() => mover(i, -1)} disabled={i === 0}>▲</button>
              <button type="button" aria-label={`Descer ${l.cargo}`} onClick={() => mover(i, 1)} disabled={i === linhas.length - 1}>▼</button>
            </span>
            <input className={base.input} style={{ maxWidth: 220 }} placeholder="Cargo" maxLength={60} aria-label="Cargo" value={l.cargo} onChange={e => mudar(i, { cargo: e.target.value })} />
            <input className={base.input} style={{ maxWidth: 260 }} placeholder="Nome" maxLength={150} aria-label={`Nome de ${l.cargo || 'cargo'}`} value={l.nome}
              onChange={e => mudar(i, { nome: e.target.value, pessoaId: null, associado: false })} />
            <select className={base.input} style={{ maxWidth: 240 }} aria-label="Escolher entre os associados" value={l.pessoaId && associados.some(a => a.pessoaId === l.pessoaId) ? l.pessoaId : ''} onChange={e => escolherPessoa(i, e.target.value)}>
              <option value="">Escolher entre os associados…</option>
              {associados.map(a => <option key={a.pessoaId} value={a.pessoaId}>{a.nome}</option>)}
            </select>
            {l.pessoaId && !l.associado && <span className={base.chip}>ainda não associado no período</span>}
            <span className={base.acoes}>
              <button className={`${base.btnSecondary} ${base.btnSm} ${base.btnPerigo}`} onClick={() => setLinhas(x => x.filter((_, j) => j !== i))}>Remover</button>
            </span>
          </div>
          <div className={base.topo} style={{ marginTop: 8 }}>
            <label className={base.meta} htmlFor={`ini-${i}`}>Mandato de</label>
            <DataInput id={`ini-${i}`} value={l.inicio} onChange={v => mudar(i, { inicio: v })} anoMin={2000} anoMax={2100} />
            <label className={base.meta} htmlFor={`fim-${i}`}>até</label>
            <DataInput id={`fim-${i}`} value={l.fim} onChange={v => mudar(i, { fim: v })} anoMin={2000} anoMax={2100} />
            <span className={base.dica}>em branco = as datas do período</span>
          </div>
        </section>
      ))}
      {aviso && <div className={base.toast} role="status">{aviso}</div>}
    </div>
  );
}
