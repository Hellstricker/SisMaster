import { useEffect, useRef, useState } from 'react';
import { useNavigate, useParams } from 'react-router-dom';
import {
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

  const [camp, setCamp] = useState<CampeonatoDetalhe | null>(null);
  const [loading, setLoading] = useState(true);
  const [erro, setErro] = useState('');
  const [modalAberto, setModalAberto] = useState(false);
  const [salvando, setSalvando] = useState(false);
  const [editandoNome, setEditandoNome] = useState<string | null>(null);
  const [erroNome, setErroNome] = useState('');

  const anoAtual = new Date().getFullYear();
  const [form, setForm] = useState({ ano: String(anoAtual), dataInicio: '', dataFim: '', compInicio: '', compFim: '' });
  const [formErros, setFormErros] = useState({ ano: '', dataInicio: '', dataFim: '', compInicio: '', compFim: '' });
  const anoRef = useRef<HTMLInputElement>(null);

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
      setForm({ ano: String(anoAtual), dataInicio: '', dataFim: '', compInicio: '', compFim: '' });
      setFormErros({ ano: '', dataInicio: '', dataFim: '', compInicio: '', compFim: '' });
      setTimeout(() => anoRef.current?.focus(), 50);
    }
  }, [modalAberto]);

  function validar() {
    const erros = { ano: '', dataInicio: '', dataFim: '', compInicio: '', compFim: '' };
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
    return !erros.ano && !erros.dataInicio && !erros.dataFim && !erros.compInicio && !erros.compFim;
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

  async function acao(t: Temporada) {
    if (!camp) return;
    try {
      if (t.status === 'InscricoesAbertas') await encerrarInscricoes(camp.id, t.id);
      else if (t.status === 'InscricoesEncerradas') await iniciarTemporada(camp.id, t.id);
      else if (t.status === 'EmAndamento') await encerrarTemporada(camp.id, t.id);
      await carregar();
    } catch {
      // silencioso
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
        <button className={styles.btnSecondary} style={{ marginTop: 8 }} onClick={() => { setErroNome(''); setEditandoNome(camp.nome); }}>
          Editar nome
        </button>
      </div>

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

            <div className={styles.modalFooter}>
              <button className={styles.btnSecondary} onClick={() => setModalAberto(false)} disabled={salvando}>Cancelar</button>
              <button className={styles.btnPrimary} onClick={salvar} disabled={salvando}>
                {salvando ? 'Salvando...' : 'Criar temporada'}
              </button>
            </div>
          </div>
        </div>
      )}
    </div>
  );
}
