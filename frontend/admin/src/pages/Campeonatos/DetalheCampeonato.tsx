import { useEffect, useRef, useState } from 'react';
import { useDialogo } from '../../components/Dialogo/Dialogo';
import { useTitulo } from '../../hooks/useTitulo';
import { useNavigate, useParams } from 'react-router-dom';
import {
  alterarVisibilidadeNoSite,
  type CampeonatoDetalhe,
  type StatusTemporada,
  type Temporada,
  criarTemporada,
  editarCampeonato,
  encerrarInscricoes,
  encerrarTemporada,
  iniciarTemporada,
  obterCampeonato,
} from '../../api/campeonatos';
import { type PeriodoDaAssociacao, listarPeriodos } from '../../api/periodos';
import DataInput, { dataValida as dataValidaGeral, ddmmParaIso } from '../../components/DataInput/DataInput';
import { formatarData } from '../../utils/formatacao';
import styles from './DetalheCampeonato.module.css';

const STATUS_LABEL: Record<StatusTemporada, string> = {
  InscricoesAbertas: 'Inscrições abertas',
  InscricoesEncerradas: 'Inscrições encerradas',
  EmAndamento: 'Em andamento',
  Encerrada: 'Encerrada',
};

const STATUS_PILL: Record<StatusTemporada, string> = {
  InscricoesAbertas: styles.pillAberta,
  InscricoesEncerradas: styles.pillEncerradaInsc,
  EmAndamento: styles.pillEmAndamento,
  Encerrada: styles.pillEncerrada,
};

const dataValida = (v: string) => dataValidaGeral(v, 2000, 2100);

const TEMP_FAIXA: Record<StatusTemporada, string> = {
  InscricoesAbertas: styles.tempAberta,
  InscricoesEncerradas: styles.tempEncerrando,
  EmAndamento: styles.tempAndamento,
  Encerrada: styles.tempEncerrada,
};

/** Dias de hoje até a data (só a parte da data), pelo calendário do navegador. */
function diasAte(iso: string): number {
  const [y, m, d] = iso.split('T')[0].split('-').map(Number);
  const hoje = new Date();
  const base = Date.UTC(hoje.getFullYear(), hoje.getMonth(), hoje.getDate());
  return Math.round((Date.UTC(y, m - 1, d) - base) / 86_400_000);
}

function textoDeDias(prefixo: string, iso: string): string {
  const n = diasAte(iso);
  const dm = formatarData(iso).slice(0, 5);
  if (n === 0) return `${prefixo} hoje (${dm})`;
  return `${prefixo} em ${n} ${n === 1 ? 'dia' : 'dias'} (${dm})`;
}

/** Frase de prazo do card: quando as inscrições encerram ou quando a competição termina. */
function prazoDaTemporada(t: Temporada): string | null {
  if (t.status === 'InscricoesAbertas') {
    return diasAte(t.dataFimInscricoes) < 0 ? `prazo das inscrições venceu em ${formatarData(t.dataFimInscricoes).slice(0, 5)}` : textoDeDias('encerram', t.dataFimInscricoes);
  }
  if (t.status === 'EmAndamento' && t.dataFimCompeticao) {
    return diasAte(t.dataFimCompeticao) < 0 ? `fim previsto era ${formatarData(t.dataFimCompeticao).slice(0, 5)}` : textoDeDias('termina', t.dataFimCompeticao);
  }
  return null;
}

export default function DetalheCampeonato() {
  const { id } = useParams<{ id: string }>();
  const navigate = useNavigate();

  const { confirmar } = useDialogo();
  const [avisoAcao, setAvisoAcao] = useState('');
  const [camp, setCamp] = useState<CampeonatoDetalhe | null>(null);
  useTitulo(camp?.nome);
  const [loading, setLoading] = useState(true);
  const [erro, setErro] = useState('');
  const [modalAberto, setModalAberto] = useState(false);
  const [salvando, setSalvando] = useState(false);
  const [editandoNome, setEditandoNome] = useState<string | null>(null);
  const [erroNome, setErroNome] = useState('');

  const anoAtual = new Date().getFullYear();
  const [form, setForm] = useState({ ano: String(anoAtual), dataInicio: '', dataFim: '', compInicio: '', compFim: '', referencia: '', edicao: '' });
  const [formErros, setFormErros] = useState({ ano: '', dataInicio: '', dataFim: '', compInicio: '', compFim: '', referencia: '', edicao: '' });
  const anoRef = useRef<HTMLInputElement>(null);
  // Período da associação ao qual a temporada fica vinculada. Escolhido só na criação: depois não há como trocar.
  const [periodos, setPeriodos] = useState<PeriodoDaAssociacao[]>([]);
  const [periodoManual, setPeriodoManual] = useState<string | null>(null);

  async function carregar() {
    if (!id) return;
    try {
      setLoading(true);
      setErro('');
      setCamp(await obterCampeonato(id));
    } catch {
      setErro('Não foi possível carregar o campeonato.');
    } finally {
      setLoading(false);
    }
  }

  useEffect(() => { carregar(); }, [id]);

  useEffect(() => {
    if (modalAberto) {
      setForm({ ano: String(anoAtual), dataInicio: '', dataFim: '', compInicio: '', compFim: '', referencia: '', edicao: '' });
      setFormErros({ ano: '', dataInicio: '', dataFim: '', compInicio: '', compFim: '', referencia: '', edicao: '' });
      setPeriodoManual(null);
      setTimeout(() => anoRef.current?.focus(), 50);
    }
  }, [modalAberto]);

  useEffect(() => {
    if (!modalAberto || !camp) return;
    listarPeriodos(camp.associacaoId).then(setPeriodos).catch(() => setPeriodos([]));
  }, [modalAberto, camp?.associacaoId]);

  // Sugestão: o período que contém 1º de julho do ano da temporada; sem ele, o sistema cria o período do ano.
  const anoDaTemporada = Number(form.ano);
  const sugerido = periodos.find(p => p.inicio <= `${anoDaTemporada}-07-01` && p.fim >= `${anoDaTemporada}-07-01`)?.id ?? '';
  const periodoSel = periodoManual ?? sugerido;
  const periodoEscolhido = periodos.find(p => p.id === periodoSel);
  const nomeDoPeriodo = periodoEscolhido ? periodoEscolhido.nome : `${form.ano} (novo)`;

  function validar() {
    const erros = { ano: '', dataInicio: '', dataFim: '', compInicio: '', compFim: '', referencia: '', edicao: '' };
    const anoNum = Number(form.ano);
    if (!anoNum || anoNum < 2000 || anoNum > 2100) erros.ano = 'Ano inválido.';
    if (!dataValida(form.dataInicio)) erros.dataInicio = 'Data inválida (DD/MM/AAAA).';
    if (!dataValida(form.dataFim)) erros.dataFim = 'Data inválida (DD/MM/AAAA).';
    if (dataValida(form.dataInicio) && dataValida(form.dataFim)) {
      if (ddmmParaIso(form.dataFim) <= ddmmParaIso(form.dataInicio))
        erros.dataFim = 'Data fim deve ser posterior à data início.';
    }
    // datas da competição: opcionais; se preenchidas, precisam ser válidas e não podem terminar antes de começar
    if (form.compInicio && !dataValida(form.compInicio)) erros.compInicio = 'Data inválida (DD/MM/AAAA).';
    if (form.compFim && !dataValida(form.compFim)) erros.compFim = 'Data inválida (DD/MM/AAAA).';
    if (dataValida(form.compInicio) && dataValida(form.compFim) && ddmmParaIso(form.compFim) < ddmmParaIso(form.compInicio))
      erros.compFim = 'O fim da competição não pode ser antes do início.';
    setFormErros(erros);
    return !erros.ano && !erros.dataInicio && !erros.dataFim && !erros.compInicio && !erros.compFim && !erros.referencia;
  }

  async function salvar() {
    if (!camp || !validar()) return;
    setSalvando(true);
    try {
      await criarTemporada(camp.id, {
        ano: Number(form.ano),
        dataInicioInscricoes: ddmmParaIso(form.dataInicio),
        dataFimInscricoes: ddmmParaIso(form.dataFim),
        dataInicioCompeticao: dataValida(form.compInicio) ? ddmmParaIso(form.compInicio) : undefined,
        dataFimCompeticao: dataValida(form.compFim) ? ddmmParaIso(form.compFim) : undefined,
        periodoId: periodoSel || undefined,
        dataDeReferenciaDaIdade: dataValida(form.referencia) ? ddmmParaIso(form.referencia) : undefined,
        edicao: form.edicao.trim() || undefined,
      });
      setModalAberto(false);
      await carregar();
    } catch (e: unknown) {
      setFormErros(p => ({ ...p, ano: e instanceof Error ? e.message : 'Erro ao criar.' }));
    } finally {
      setSalvando(false);
    }
  }

  async function salvarNome() {
    if (!camp || editandoNome === null) return;
    const nome = editandoNome.trim();
    if (nome.length < 3) { setErroNome('Informe o nome (mín. 3 caracteres).'); return; }
    setSalvando(true);
    try {
      await editarCampeonato(camp.id, { nome });
      setEditandoNome(null);
      await carregar();
    } catch (e) {
      setErroNome(e instanceof Error ? e.message : 'Erro ao editar o campeonato.');
    } finally {
      setSalvando(false);
    }
  }

  async function alternarVisibilidade() {
    if (!camp) return;
    try {
      await alterarVisibilidadeNoSite(camp.id, !camp.ativo);
      await carregar();
    } catch (e) {
      setAvisoAcao(e instanceof Error ? e.message : 'Erro ao alterar a visibilidade no site.');
    }
  }

  async function acao(t: Temporada) {
    if (!camp) return;
    const aviso = t.status === 'InscricoesAbertas'
      ? { titulo: 'Encerrar inscrições', mensagem: `Encerrar as inscrições da temporada ${t.ano}? O site deixa de aceitar novas inscrições (dá para reabrir depois).`, confirmar: 'Encerrar inscrições' }
      : t.status === 'InscricoesEncerradas'
        ? { titulo: 'Iniciar temporada', mensagem: `Iniciar a temporada ${t.ano}? Ela passa a "em andamento" e aparece assim no site.`, confirmar: 'Iniciar temporada' }
        : { titulo: 'Encerrar temporada', mensagem: `Encerrar a temporada ${t.ano}? Ela vai para o histórico do site.`, confirmar: 'Encerrar temporada', perigo: true };
    if (!(await confirmar(aviso))) return;
    try {
      setAvisoAcao('');
      if (t.status === 'InscricoesAbertas') await encerrarInscricoes(camp.id, t.id);
      else if (t.status === 'InscricoesEncerradas') await iniciarTemporada(camp.id, t.id);
      else if (t.status === 'EmAndamento') await encerrarTemporada(camp.id, t.id);
      await carregar();
    } catch (e) {
      setAvisoAcao(e instanceof Error && e.message ? e.message : 'Não foi possível mudar a situação da temporada.');
    }
  }

  function labelAcao(status: StatusTemporada): string | null {
    if (status === 'InscricoesAbertas') return 'Encerrar inscrições';
    if (status === 'InscricoesEncerradas') return 'Iniciar temporada';
    if (status === 'EmAndamento') return 'Encerrar temporada';
    return null;
  }

  if (loading) return <div className={styles.page}><p className={styles.info}>Carregando...</p></div>;
  if (erro || !camp) return <div className={styles.page}><p className={styles.erroGlobal}>{erro || 'Campeonato não encontrado.'}</p></div>;

  return (
    <div className={styles.page}>
      <div className={styles.topbar}>
        <button className={styles.btnVoltar} onClick={() => navigate(`/associacoes/${camp.associacaoId}`)}>
          ‹ Voltar
        </button>
      </div>

      <div className={styles.card}>
        <h1 className={styles.nome}>{camp.nome}</h1>
        <div style={{ display: 'flex', gap: 8, flexWrap: 'wrap', alignItems: 'center', marginTop: 8 }}>
          <button className={styles.btnSecondary} onClick={() => { setErroNome(''); setEditandoNome(camp.nome); }}>
            Editar nome
          </button>
          <button className={styles.btnSecondary} onClick={() => void alternarVisibilidade()} data-testid="alternar-visibilidade">
            {camp.ativo ? 'Ocultar do site' : 'Mostrar no site'}
          </button>
          {!camp.ativo && <span className={styles.badge} data-testid="oculto-no-site">Oculto no site público</span>}
        </div>
      </div>

      {avisoAcao && <p role="alert" className={styles.erroGlobal}>{avisoAcao}</p>}

      <div className={styles.sectionHeader}>
        <span className={styles.sectionTitle}>
          Temporadas <span className={styles.badge}>{camp.temporadas.length}</span>
        </span>
        <button className={styles.btnPrimary} onClick={() => setModalAberto(true)}>
          + Nova temporada
        </button>
      </div>

      {camp.temporadas.length === 0 ? (
        <p className={styles.empty}>Nenhuma temporada cadastrada.</p>
      ) : (
        <div className={styles.list}>
          {camp.temporadas.map((t: Temporada) => {
            const btnLabel = labelAcao(t.status);
            const desabilitada = t.status === 'InscricoesAbertas' && t.inscricoesHabilitadas === false;
            const prazo = prazoDaTemporada(t);
            const estilo = desabilitada ? styles.tempEncerrando : TEMP_FAIXA[t.status];
            return (
              <div key={t.id} className={`${styles.tempCard} ${estilo}`}>
                <div className={styles.tempAno}>{t.ano}</div>
                <div className={styles.tempTopo}>
                  {desabilitada ? (
                    <span className={`${styles.pill} ${styles.pillEncerradaInsc}`} title="As inscrições estão desabilitadas: novas fichas não são aceitas">
                      Inscrições desabilitadas
                    </span>
                  ) : (
                    <span className={`${styles.pill} ${STATUS_PILL[t.status]}`}>
                      {STATUS_LABEL[t.status]}
                    </span>
                  )}
                  {desabilitada
                    ? <span className={styles.tempPrazo}>novas fichas não são aceitas</span>
                    : prazo && <span className={styles.tempPrazo}>{prazo}</span>}
                </div>
                <dl className={styles.tempDatas}>
                  <dt>Inscrições</dt>
                  <dd>{formatarData(t.dataInicioInscricoes)} a {formatarData(t.dataFimInscricoes)}</dd>
                  <dt>Competição</dt>
                  <dd>
                    {t.dataInicioCompeticao
                      ? `${formatarData(t.dataInicioCompeticao)}${t.dataFimCompeticao ? ` a ${formatarData(t.dataFimCompeticao)}` : ''}`
                      : <span className={styles.tempSemData}>datas não informadas</span>}
                  </dd>
                </dl>
                <div className={styles.tempActions}>
                  {btnLabel && (
                    <button className={styles.btnAcaoPrincipal} onClick={() => acao(t)}>
                      {btnLabel}
                    </button>
                  )}
                  <button
                    className={styles.btnDetalhe}
                    onClick={() => navigate(`/temporadas/${t.id}`)}
                  >
                    Detalhes
                  </button>
                </div>
              </div>
            );
          })}
        </div>
      )}

      {editandoNome !== null && (
        <div className={styles.overlay} onMouseDown={e => { if (e.target === e.currentTarget) setEditandoNome(null); }}>
          <div className={styles.modal}>
            <h2 className={styles.modalTitulo}>Editar campeonato</h2>
            <div className={styles.field}>
              <label htmlFor="camp-nome-edit">Nome</label>
              <input
                id="camp-nome-edit"
                className={styles.input}
                autoFocus
                maxLength={150}
                value={editandoNome}
                onChange={e => { setEditandoNome(e.target.value); setErroNome(''); }}
                onKeyDown={e => { if (e.key === 'Enter') salvarNome(); }}
              />
              {erroNome && <span className={styles.fieldErro}>{erroNome}</span>}
            </div>
            <div className={styles.modalFooter}>
              <button className={styles.btnSecondary} onClick={() => setEditandoNome(null)} disabled={salvando}>Cancelar</button>
              <button className={styles.btnPrimary} onClick={salvarNome} disabled={salvando}>{salvando ? 'Salvando...' : 'Salvar'}</button>
            </div>
          </div>
        </div>
      )}

      {modalAberto && (
        <div className={styles.overlay} onMouseDown={e => { if (e.target === e.currentTarget) setModalAberto(false); }}>
          <div className={styles.modal}>
            <h2 className={styles.modalTitulo}>Nova temporada</h2>

            <div className={styles.field}>
              <label htmlFor="temp-ano">Ano</label>
              <input
                id="temp-ano"
                ref={anoRef}
                type="number"
                className={styles.input}
                min={2000}
                max={2100}
                value={form.ano}
                onChange={e => { setForm(p => ({ ...p, ano: e.target.value })); setFormErros(p => ({ ...p, ano: '' })); }}
              />
              {formErros.ano && <span className={styles.fieldErro}>{formErros.ano}</span>}
            </div>

            <div className={styles.field}>
              <label htmlFor="temp-periodo">Período da associação</label>
              <select id="temp-periodo" className={styles.input} value={periodoSel} onChange={e => setPeriodoManual(e.target.value)}>
                {periodos.map(p => <option key={p.id} value={p.id}>{p.nome} ({formatarData(p.inicio)} a {formatarData(p.fim)})</option>)}
                <option value="">Criar o período de {form.ano} (01/01/{form.ano} a 31/12/{form.ano})</option>
              </select>
              <div role="note" data-testid="aviso-periodo" style={{ marginTop: 8, padding: '8px 10px', border: '1px solid var(--border)', borderRadius: 6, fontSize: 13 }}>
                <b>Atenção: o período não pode ser alterado depois que a temporada é criada.</b> É nele que ficam a anuidade, o quadro de associados e o balanço desta temporada.
                Confira antes de criar{periodoEscolhido ? '' : ': como nenhum período cobre este ano, o sistema criará o do ano, sem anuidade até você definir'}.
              </div>
            </div>

            <div className={styles.fieldsRow}>
              <div className={styles.field}>
                <label htmlFor="temp-inicio">Início das inscrições</label>
                <DataInput anoMin={2000} anoMax={2100} id="temp-inicio"
                  value={form.dataInicio}
                  onChange={v => { setForm(p => ({ ...p, dataInicio: v })); setFormErros(p => ({ ...p, dataInicio: '' })); }}
                />
                {formErros.dataInicio && <span className={styles.fieldErro}>{formErros.dataInicio}</span>}
              </div>
              <div className={styles.field}>
                <label htmlFor="temp-fim">Fim das inscrições</label>
                <DataInput anoMin={2000} anoMax={2100} id="temp-fim"
                  value={form.dataFim}
                  onChange={v => { setForm(p => ({ ...p, dataFim: v })); setFormErros(p => ({ ...p, dataFim: '' })); }}
                />
                {formErros.dataFim && <span className={styles.fieldErro}>{formErros.dataFim}</span>}
              </div>
            </div>

            <div className={styles.fieldsRow}>
              <div className={styles.field}>
                <label htmlFor="temp-comp-inicio">Início da competição <small>(opcional)</small></label>
                <DataInput anoMin={2000} anoMax={2100} id="temp-comp-inicio"
                  value={form.compInicio}
                  onChange={v => { setForm(p => ({ ...p, compInicio: v })); setFormErros(p => ({ ...p, compInicio: '' })); }}
                />
                {formErros.compInicio && <span className={styles.fieldErro}>{formErros.compInicio}</span>}
              </div>
              <div className={styles.field}>
                <label htmlFor="temp-comp-fim">Fim da competição <small>(opcional)</small></label>
                <DataInput anoMin={2000} anoMax={2100} id="temp-comp-fim"
                  value={form.compFim}
                  onChange={v => { setForm(p => ({ ...p, compFim: v })); setFormErros(p => ({ ...p, compFim: '' })); }}
                />
                {formErros.compFim && <span className={styles.fieldErro}>{formErros.compFim}</span>}
              </div>
            </div>

            <div className={styles.fieldsRow}>
              <div className={styles.field}>
                <label htmlFor="temp-referencia">Data de referência da idade <small>(opcional)</small></label>
                <DataInput anoMin={2000} anoMax={2100} id="temp-referencia"
                  value={form.referencia}
                  onChange={v => { setForm(p => ({ ...p, referencia: v })); setFormErros(p => ({ ...p, referencia: '' })); }}
                />
                {formErros.referencia && <span className={styles.fieldErro}>{formErros.referencia}</span>}
                <small>Vazio = 31/12 do ano do início da competição (ou do período). A idade é a completa nesta data.</small>
              </div>
              <div className={styles.field}>
                <label htmlFor="temp-edicao">Edição <small>(opcional)</small></label>
                <input id="temp-edicao" className={styles.input} maxLength={80} value={form.edicao}
                  onChange={e => setForm(p => ({ ...p, edicao: e.target.value }))} placeholder="Ex.: Torneio de Verão" />
              </div>
            </div>

            <div className={styles.modalFooter}>
              <button className={styles.btnSecondary} onClick={() => setModalAberto(false)} disabled={salvando}>Cancelar</button>
              <button className={styles.btnPrimary} onClick={salvar} disabled={salvando}>
                {salvando ? 'Salvando...' : `Criar temporada no período ${nomeDoPeriodo}`}
              </button>
            </div>
          </div>
        </div>
      )}
    </div>
  );
}
