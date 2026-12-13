import { useCallback, useEffect, useState } from 'react';
import { useDialogo } from '../../components/Dialogo/Dialogo';
import { useNavigate, useParams } from 'react-router-dom';
import { type CargoDaDiretoria, modeloDaDiretoria, obterDiretoriaDoMandato, salvarDiretoriaDoMandato } from '../../api/periodos';
import DataInput, { dataValida, ddmmParaIso } from '../../components/DataInput/DataInput';
import { formatarData } from '../../utils/formatacao';
import base from '../Fases/Fases.module.css';

interface Linha { cargo: string; pessoaId: string | null; nome: string; inicio: string; fim: string; associado: boolean }

const paraLinha = (c: CargoDaDiretoria): Linha => ({
  cargo: c.cargo, pessoaId: c.pessoaId, nome: c.nome ?? '', inicio: c.inicio ? formatarData(c.inicio) : '', fim: c.fim ? formatarData(c.fim) : '', associado: !!c.associadoNoMandato,
});

/** Diretoria do mandato: cargo, pessoa (um associado de um período do mandato ou só o nome) e as datas do cargo (em branco = as do mandato). */
export default function DiretoriaDoMandato() {
  const { confirmar } = useDialogo();
  const { id, mandatoId } = useParams<{ id: string; mandatoId: string }>();
  const navigate = useNavigate();
  const [nomeDoMandato, setNomeDoMandato] = useState('');
  const [datasDoMandato, setDatasDoMandato] = useState('');
  const [linhas, setLinhas] = useState<Linha[]>([]);
  const [associados, setAssociados] = useState<{ pessoaId: string; nome: string }[]>([]);
  const [loading, setLoading] = useState(true);
  const [erro, setErro] = useState('');
  const [aviso, setAviso] = useState('');
  const [salvando, setSalvando] = useState(false);

  const carregar = useCallback(async () => {
    if (!id || !mandatoId) return;
    try {
      const d = await obterDiretoriaDoMandato(id, mandatoId);
      setNomeDoMandato(d.mandato.nome);
      setDatasDoMandato(`${formatarData(d.mandato.inicio)} a ${formatarData(d.mandato.fim)}`);
      setLinhas(d.cargos.map(paraLinha));
      setAssociados(d.associados);
    } catch (e) {
      setErro(e instanceof Error ? e.message : 'Não foi possível carregar a diretoria.');
    } finally {
      setLoading(false);
    }
  }, [id, mandatoId]);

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

  async function copiarDoAnterior() {
    if (!id || !mandatoId) return;
    if (linhas.length > 0 && !(await confirmar({ titulo: 'Substituir a lista', mensagem: 'Isto substitui a lista que está na tela (só grava quando você salvar). Continuar?', confirmar: 'Substituir' }))) return;
    try {
      const modelo = await modeloDaDiretoria(id, mandatoId);
      if (modelo.length === 0) { setAviso('Nenhum mandato anterior tem diretoria.'); return; }
      setLinhas(modelo.map(paraLinha));
      setAviso('Lista carregada: confira e salve.');
    } catch (e) {
      setErro(e instanceof Error ? e.message : 'Não foi possível buscar o modelo.');
    }
  }

  async function salvar() {
    if (!id || !mandatoId) return;
    setErro('');
    for (const l of linhas) {
      if (!l.cargo.trim()) { setErro('Todo cargo precisa de um nome de cargo.'); return; }
      if ((l.inicio && !dataValida(l.inicio)) || (l.fim && !dataValida(l.fim))) { setErro('Confira as datas dos cargos.'); return; }
    }
    setSalvando(true);
    try {
      await salvarDiretoriaDoMandato(id, mandatoId, linhas.map(l => ({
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
        <button className={base.btnSecondary} onClick={() => navigate(`/associacoes/${id}/periodos`)}>‹ Períodos e mandatos</button>
      </p>
      <h1 className={base.titulo}>Diretoria · {nomeDoMandato}</h1>
      <p className={base.sub}>
        {datasDoMandato}. A diretoria é do mandato (vale para todos os períodos dele). A pessoa pode ser um associado de um período do mandato ou só um nome digitado (não precisa ser associada).
        Cargo sem datas vale as do mandato. O site mostra a diretoria do mandato em andamento; cargo sem nome não aparece.
      </p>
      {erro && <p className={base.erroGlobal} role="alert">{erro}</p>}

      <div className={base.toolbar}>
        <button className={base.btnSecondary} onClick={() => void copiarDoAnterior()}>Copiar do mandato anterior</button>
        <span style={{ flex: 1 }} />
        <button className={base.btnSecondary} onClick={() => setLinhas(l => [...l, { cargo: '', pessoaId: null, nome: '', inicio: '', fim: '', associado: false }])} disabled={linhas.length >= 30}>+ Novo cargo</button>
        <button className={base.btnPrimary} onClick={() => void salvar()} disabled={salvando}>{salvando ? 'Salvando...' : 'Salvar diretoria'}</button>
      </div>

      {linhas.length === 0 ? (
        <div className={base.vazio}>Nenhum cargo neste mandato ainda.</div>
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
            {l.pessoaId && !l.associado && <span className={base.chip}>ainda não associado</span>}
            <span className={base.acoes}>
              <button className={`${base.btnSecondary} ${base.btnSm} ${base.btnPerigo}`} onClick={() => setLinhas(x => x.filter((_, j) => j !== i))}>Remover</button>
            </span>
          </div>
          <div className={base.topo} style={{ marginTop: 8 }}>
            <label className={base.meta} htmlFor={`ini-${i}`}>Cargo de</label>
            <DataInput id={`ini-${i}`} value={l.inicio} onChange={v => mudar(i, { inicio: v })} anoMin={2000} anoMax={2100} />
            <label className={base.meta} htmlFor={`fim-${i}`}>até</label>
            <DataInput id={`fim-${i}`} value={l.fim} onChange={v => mudar(i, { fim: v })} anoMin={2000} anoMax={2100} />
            <span className={base.dica}>em branco = as datas do mandato</span>
          </div>
        </section>
      ))}
      {aviso && <div className={base.toast} role="status">{aviso}</div>}
    </div>
  );
}
