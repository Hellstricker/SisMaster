import { useCallback, useEffect, useState } from 'react';
import { useNavigate, useParams } from 'react-router-dom';
import {
  type AtletaItem,
  type EquipeItem,
  type EquipesDaTemporada,
  adicionarAtleta,
  criarEquipe,
  desligarAtleta,
  editarEquipe,
  excluirEquipe,
  obterEquipesDaTemporada,
  religarAtleta,
  removerAtleta,
  transferirAtleta,
} from '../../api/equipes';
import { formatarData, formatarMoeda } from '../../utils/formatacao';
import styles from './Equipes.module.css';

type Modal =
  | { tipo: 'form'; equipe: EquipeItem | null }
  | { tipo: 'excluir'; equipe: EquipeItem }
  | { tipo: 'transferir'; equipe: EquipeItem; atleta: AtletaItem }
  | { tipo: 'desligar'; equipe: EquipeItem; atleta: AtletaItem };

/**
 * Equipes da temporada: por categoria, atletas efetivados (sem equipe) entram em equipes da MESMA categoria.
 * Só disponível depois de encerradas as inscrições.
 */
export default function EquipesTemporada() {
  const { id } = useParams<{ id: string }>();
  const navigate = useNavigate();

  const [dados, setDados] = useState<EquipesDaTemporada | null>(null);
  const [loading, setLoading] = useState(true);
  const [erro, setErro] = useState('');
  const [catId, setCatId] = useState<string | null>(null);
  const [modal, setModal] = useState<Modal | null>(null);
  const [destino, setDestino] = useState<Record<string, string>>({});
  const [aviso, setAviso] = useState<{ texto: string; erro: boolean } | null>(null);

  const carregar = useCallback(async () => {
    if (!id) return;
    try {
      setErro('');
      const d = await obterEquipesDaTemporada(id);
      setDados(d);
      setCatId(atual => (atual && d.categorias.some(c => c.temporadaCategoriaId === atual) ? atual : d.categorias[0]?.temporadaCategoriaId ?? null));
    } catch (e) {
      setErro(e instanceof Error ? e.message : 'Não foi possível carregar as equipes.');
    } finally {
      setLoading(false);
    }
  }, [id]);

  useEffect(() => { carregar(); }, [carregar]);

  useEffect(() => {
    if (!aviso) return;
    const t = setTimeout(() => setAviso(null), 4000);
    return () => clearTimeout(t);
  }, [aviso]);

  async function acao(fn: () => Promise<void>, sucesso: string) {
    try {
      await fn();
      setAviso({ texto: sucesso, erro: false });
      await carregar();
    } catch (e) {
      setAviso({ texto: e instanceof Error ? e.message : 'Operação não concluída.', erro: true });
    }
  }

  if (loading) return <div className={styles.page}><p className={styles.info}>Carregando...</p></div>;
  if (erro || !dados || !id) return <div className={styles.page}><p className={styles.erroGlobal}>{erro || 'Temporada não encontrada.'}</p></div>;

  const liberado = dados.permiteFormarEquipes;
  const cat = dados.categorias.find(c => c.temporadaCategoriaId === catId) ?? null;

  return (
    <div className={styles.page}>
      <div className={styles.topbar}>
        <button className={styles.btnVoltar} onClick={() => navigate(`/temporadas/${id}`)}>‹ Voltar</button>
      </div>

      <h1 className={styles.titulo}>Equipes — Temporada {dados.ano}</h1>
      <p className={styles.sub}>
        As equipes são criadas por categoria e recebem os atletas <b>efetivados</b> (aprovados e com a taxa paga) daquela categoria.
        O elenco é o conjunto desses vínculos.
      </p>

      {!liberado && (
        <div className={styles.banner}>
          <b>Formação de equipes indisponível.</b>{' '}
          {dados.status === 'Encerrada' ? 'A temporada está encerrada.' : 'Disponível depois de encerrar as inscrições da temporada.'}
        </div>
      )}

      <div className={styles.toolbar}>
        <div className={styles.tabs}>
          {dados.categorias.map(c => (
            <button key={c.temporadaCategoriaId} className={`${styles.tab} ${c.temporadaCategoriaId === catId ? styles.tabAtiva : ''}`}
              onClick={() => setCatId(c.temporadaCategoriaId)}>
              {c.nome}
              <small>{c.equipes.reduce((n, e) => n + e.atletas.filter(a => a.ativo).length, 0) + c.semEquipe.length} atletas · {c.equipes.length} equipes</small>
            </button>
          ))}
        </div>
        <button className={styles.btnPrimary} disabled={!liberado || !cat} onClick={() => setModal({ tipo: 'form', equipe: null })}>+ Nova equipe</button>
      </div>

      {dados.categorias.length === 0 && <p className={styles.vazio}>A temporada não tem categorias.</p>}

      {cat && (
        <div className={styles.cols}>
          <div className={styles.card}>
            <h3 className={styles.cardTitulo}>Sem equipe <span className={styles.badge}>{cat.semEquipe.length}</span></h3>
            <p className={styles.dica}>Atletas efetivados desta categoria ainda sem equipe.</p>
            {cat.semEquipe.length === 0 && <p className={styles.vazio}>Todos os atletas efetivados desta categoria já têm equipe.</p>}
            {cat.semEquipe.map(a => (
              <LinhaDisponivel key={a.inscricaoCategoriaId} atleta={a} equipes={cat.equipes} liberado={liberado}
                escolhida={destino[a.inscricaoCategoriaId] ?? cat.equipes[0]?.id ?? ''}
                onEscolher={v => setDestino(p => ({ ...p, [a.inscricaoCategoriaId]: v }))}
                onAdicionar={equipeId => acao(() => adicionarAtleta(equipeId, a.inscricaoCategoriaId), `${a.nome} entrou na equipe.`)} />
            ))}
          </div>

          <div>
            {cat.equipes.length === 0 && <div className={`${styles.card} ${styles.vazio}`}>Nenhuma equipe nesta categoria. Crie a primeira em “+ Nova equipe”.</div>}
            {cat.equipes.map(e => (
              <div key={e.id} className={styles.equipe}>
                <div className={styles.equipeTopo}>
                  <span className={styles.cor} style={{ background: e.cor ?? '#6f6659' }} />
                  <span className={styles.equipeNome}>{e.nome}</span>
                  <span className={styles.cnt}>{e.atletas.filter(a => a.ativo).length} atleta{e.atletas.filter(a => a.ativo).length === 1 ? '' : 's'}{e.atletas.some(a => !a.ativo) ? ` · ${e.atletas.filter(a => !a.ativo).length} desligado${e.atletas.filter(a => !a.ativo).length === 1 ? '' : 's'}` : ''}</span>
                  <span className={styles.equipeAcoes}>
                    <button className={`${styles.btnSecondary} ${styles.btnSm}`} disabled={!liberado} onClick={() => setModal({ tipo: 'form', equipe: e })}>Editar</button>
                    <button className={`${styles.btnSecondary} ${styles.btnSm} ${styles.btnPerigo}`} disabled={!liberado} onClick={() => setModal({ tipo: 'excluir', equipe: e })}>Excluir</button>
                  </span>
                </div>
                {e.atletas.length === 0 ? <div className={styles.vazio}>Equipe sem atletas.</div> : (
                  <ul className={styles.elenco}>
                    {e.atletas.map(a => !a.ativo ? (
                      <li key={a.id} className={styles.desligado}>
                        <span className={styles.nome}>{a.nome}</span>
                        <span className={styles.selo}>desligado</span>
                        {a.jogos > 0 && <span className={`${styles.selo} ${styles.seloJogos}`}>{a.jogos} jogo{a.jogos === 1 ? '' : 's'}</span>}
                        <button className={`${styles.btnSecondary} ${styles.btnSm}`} disabled={!liberado}
                          onClick={() => acao(() => religarAtleta(e.id, a.id), `${a.nome} foi religado.`)}>Religar</button>
                        <span className={styles.motivo}>{a.motivoDoDesligamento}{a.observacaoDoDesligamento ? ` — ${a.observacaoDoDesligamento}` : ''}{a.desligadoEm ? ` · desligado em ${formatarData(a.desligadoEm)}` : ''}</span>
                      </li>
                    ) : (
                      <li key={a.id}>
                        <span className={styles.nome}>{a.nome}</span>
                        {a.equipesAnteriores.length > 0 && (
                          <span className={styles.historico}>
                            veio de {a.equipesAnteriores.map(h => `${h.equipeNome} (${h.jogos} jogo${h.jogos === 1 ? '' : 's'})`).join(' › ')}
                          </span>
                        )}
                        {a.jogos > 0 && <span className={`${styles.selo} ${styles.seloJogos}`}>{a.jogos} jogo{a.jogos === 1 ? '' : 's'}</span>}
                        {a.saldoEmAberto != null && <span className={styles.selo} title={`Saldo em aberto: ${formatarMoeda(a.saldoEmAberto)}`}>saldo em aberto</span>}
                        <button className={`${styles.btnSecondary} ${styles.btnSm}`} disabled={!liberado || cat.equipes.length < 2}
                          onClick={() => setModal({ tipo: 'transferir', equipe: e, atleta: a })}>Transferir</button>
                        <button className={`${styles.btnSecondary} ${styles.btnSm}`} disabled={!liberado || a.jogos > 0}
                          title={a.jogos > 0 ? 'Quem já jogou não pode ser removido; transfira para outra equipe.' : undefined}
                          onClick={() => acao(() => removerAtleta(e.id, a.id), `${a.nome} voltou para “Sem equipe”.`)}>Remover</button>
                        {a.jogos > 0 && (
                          <button className={`${styles.btnSecondary} ${styles.btnSm} ${styles.btnPerigo}`} disabled={!liberado}
                            title="Saiu do campeonato: deixa de contar no elenco e de aparecer para o mesário; o histórico fica."
                            onClick={() => setModal({ tipo: 'desligar', equipe: e, atleta: a })}>Desligar</button>
                        )}
                      </li>
                    ))}
                  </ul>
                )}
              </div>
            ))}
          </div>
        </div>
      )}

      {modal?.tipo === 'form' && cat && (
        <FormEquipe
          equipe={modal.equipe}
          nomeCategoria={cat.nome}
          onFechar={() => setModal(null)}
          onSalvar={async ({ nome, cor }) => {
            if (modal.equipe) await editarEquipe(modal.equipe.id, { nome, cor });
            else await criarEquipe(id, { temporadaCategoriaId: cat.temporadaCategoriaId, nome, cor });
            setModal(null);
            setAviso({ texto: modal.equipe ? 'Equipe atualizada.' : 'Equipe criada.', erro: false });
            await carregar();
          }}
        />
      )}

      {modal?.tipo === 'excluir' && (
        <ConfirmarExclusao
          equipe={modal.equipe}
          onFechar={() => setModal(null)}
          onConfirmar={async () => {
            await excluirEquipe(modal.equipe.id);
            setModal(null);
            setAviso({ texto: 'Equipe excluída.', erro: false });
            await carregar();
          }}
        />
      )}

      {modal?.tipo === 'transferir' && cat && (
        <TransferirAtletaModal
          origem={modal.equipe}
          atleta={modal.atleta}
          equipes={cat.equipes}
          onFechar={() => setModal(null)}
          onConfirmar={async (destinoId, trocaId) => {
            await transferirAtleta(modal.equipe.id, modal.atleta.id, destinoId, trocaId);
            const destino = cat.equipes.find(q => q.id === destinoId);
            const outro = trocaId ? destino?.atletas.find(x => x.id === trocaId)?.nome : null;
            setModal(null);
            setAviso({ texto: outro ? `${modal.atleta.nome} e ${outro} trocaram de equipe.` : `${modal.atleta.nome} foi para ${destino?.nome ?? 'a nova equipe'}.`, erro: false });
            await carregar();
          }}
        />
      )}

      {modal?.tipo === 'desligar' && (
        <DesligarAtletaModal
          atleta={modal.atleta}
          equipe={modal.equipe}
          onFechar={() => setModal(null)}
          onConfirmar={async (motivo, observacao) => {
            await desligarAtleta(modal.equipe.id, modal.atleta.id, motivo, observacao);
            setModal(null);
            setAviso({ texto: `${modal.atleta.nome} foi desligado do elenco.`, erro: false });
            await carregar();
          }}
        />
      )}

      {aviso && <div className={`${styles.toast} ${aviso.erro ? styles.toastErro : ''}`} role="status">{aviso.texto}</div>}
    </div>
  );
}

function LinhaDisponivel({ atleta, equipes, liberado, escolhida, onEscolher, onAdicionar }: {
  atleta: AtletaItem;
  equipes: EquipeItem[];
  liberado: boolean;
  escolhida: string;
  onEscolher: (equipeId: string) => void;
  onAdicionar: (equipeId: string) => void;
}) {
  const semOpcao = !liberado || equipes.length === 0;
  return (
    <div className={styles.disp}>
      <div className={styles.dispInfo}>
        <b>{atleta.nome}</b>
        <span>
          {atleta.associado ? 'Associado' : 'Convidado'}
          {atleta.saldoEmAberto != null && <> · <span className={styles.selo}>saldo {formatarMoeda(atleta.saldoEmAberto)}</span></>}
        </span>
      </div>
      <select className={styles.select} value={escolhida} disabled={semOpcao} onChange={e => onEscolher(e.target.value)} aria-label={`Equipe de ${atleta.nome}`}>
        {equipes.map(e => <option key={e.id} value={e.id}>{e.nome}</option>)}
      </select>
      <button className={`${styles.btnPrimary} ${styles.btnSm}`} disabled={semOpcao || !escolhida} onClick={() => onAdicionar(escolhida)}>Adicionar</button>
    </div>
  );
}

function FormEquipe({ equipe, nomeCategoria, onSalvar, onFechar }: {
  equipe: EquipeItem | null;
  nomeCategoria: string;
  onSalvar: (d: { nome: string; cor: string }) => Promise<void>;
  onFechar: () => void;
}) {
  const [nome, setNome] = useState(equipe?.nome ?? '');
  const [cor, setCor] = useState(equipe?.cor ?? '#d9622b');
  const [erro, setErro] = useState('');
  const [salvando, setSalvando] = useState(false);

  async function salvar() {
    if (!nome.trim()) { setErro('Informe o nome.'); return; }
    setSalvando(true);
    try {
      await onSalvar({ nome: nome.trim(), cor });
    } catch (e) {
      setErro(e instanceof Error ? e.message : 'Erro ao salvar.');
      setSalvando(false);
    }
  }

  return (
    <div className={styles.overlay} onMouseDown={e => { if (e.target === e.currentTarget) onFechar(); }}>
      <div className={styles.modal}>
        <h2 className={styles.modalTitulo}>{equipe ? 'Editar equipe' : 'Nova equipe'}</h2>
        <div className={styles.field}>
          <label htmlFor="eq-nome">Nome</label>
          <input id="eq-nome" className={styles.input} maxLength={100} placeholder="Ex.: Panteras" autoFocus value={nome}
            onChange={e => { setNome(e.target.value); setErro(''); }} />
        </div>
        <div className={styles.linha2}>
          <div className={styles.field}>
            <label htmlFor="eq-cor">Cor</label>
            <input id="eq-cor" type="color" className={`${styles.input} ${styles.inputCor}`} value={cor} onChange={e => setCor(e.target.value)} />
          </div>
          <div className={styles.field} style={{ flex: 1 }}>
            <label htmlFor="eq-cat">Categoria</label>
            <input id="eq-cat" className={styles.input} value={nomeCategoria} disabled />
          </div>
        </div>
        {erro && <p className={styles.fieldErro}>{erro}</p>}
        <div className={styles.modalFooter}>
          <button className={styles.btnSecondary} onClick={onFechar} disabled={salvando}>Cancelar</button>
          <button className={styles.btnPrimary} onClick={salvar} disabled={salvando}>{salvando ? 'Salvando...' : 'Salvar'}</button>
        </div>
      </div>
    </div>
  );
}

const MOTIVOS_DE_DESLIGAMENTO = ['Saiu do campeonato', 'Lesão', 'Mudança de cidade', 'Outro'];

function DesligarAtletaModal({ atleta, equipe, onConfirmar, onFechar }: {
  atleta: AtletaItem;
  equipe: EquipeItem;
  onConfirmar: (motivo: string, observacao: string) => Promise<void>;
  onFechar: () => void;
}) {
  const [motivo, setMotivo] = useState(MOTIVOS_DE_DESLIGAMENTO[0]);
  const [observacao, setObservacao] = useState('');
  const [erro, setErro] = useState('');
  const [salvando, setSalvando] = useState(false);

  async function confirmar() {
    setSalvando(true);
    try {
      await onConfirmar(motivo, observacao);
    } catch (e) {
      setErro(e instanceof Error ? e.message : 'Erro ao desligar.');
      setSalvando(false);
    }
  }

  return (
    <div className={styles.overlay} onMouseDown={e => { if (e.target === e.currentTarget) onFechar(); }}>
      <div className={styles.modal}>
        <h2 className={styles.modalTitulo}>Desligar {atleta.nome}</h2>
        <p className={styles.modalTexto}>Equipe <b>{equipe.nome}</b></p>
        <ul className={styles.efeitos}>
          <li>Sai das listas de relacionar e do elenco ativo da equipe.</li>
          <li>Os jogos que já fez continuam na súmula, com as estatísticas.</li>
          <li><b>A cobrança e o pagamento não mudam.</b> Para devolver a taxa, estorne o pagamento na ficha.</li>
          <li>Dá para religar depois, se ele voltar.</li>
        </ul>
        <div className={styles.field}>
          <label htmlFor="motivo-desligamento">Motivo</label>
          <select id="motivo-desligamento" className={styles.select} value={motivo} onChange={e => setMotivo(e.target.value)}>
            {MOTIVOS_DE_DESLIGAMENTO.map(m => <option key={m}>{m}</option>)}
          </select>
        </div>
        <div className={styles.field}>
          <label htmlFor="obs-desligamento">Observação (opcional)</label>
          <input id="obs-desligamento" className={styles.input} maxLength={300} value={observacao} onChange={e => setObservacao(e.target.value)}
            placeholder="Ex.: avisou o capitão em 05/12" />
        </div>
        {erro && <p className={styles.fieldErro}>{erro}</p>}
        <div className={styles.modalFooter}>
          <button className={styles.btnSecondary} onClick={onFechar} disabled={salvando}>Cancelar</button>
          <button className={`${styles.btnPrimary} ${styles.btnPerigoSolido}`} onClick={confirmar} disabled={salvando}>{salvando ? 'Desligando...' : 'Desligar atleta'}</button>
        </div>
      </div>
    </div>
  );
}

function ConfirmarExclusao({ equipe, onConfirmar, onFechar }: {
  equipe: EquipeItem;
  onConfirmar: () => Promise<void>;
  onFechar: () => void;
}) {
  const [erro, setErro] = useState('');
  const [salvando, setSalvando] = useState(false);
  const n = equipe.atletas.length;

  async function confirmar() {
    setSalvando(true);
    try {
      await onConfirmar();
    } catch (e) {
      setErro(e instanceof Error ? e.message : 'Erro ao excluir.');
      setSalvando(false);
    }
  }

  return (
    <div className={styles.overlay} onMouseDown={e => { if (e.target === e.currentTarget) onFechar(); }}>
      <div className={styles.modal}>
        <h2 className={styles.modalTitulo}>Excluir equipe</h2>
        <p className={styles.modalTexto}>
          Excluir a equipe “{equipe.nome}”?{n > 0 ? ` O elenco (${n} atleta${n === 1 ? '' : 's'}) voltará para “Sem equipe”.` : ''}
        </p>
        {erro && <p className={styles.fieldErro}>{erro}</p>}
        <div className={styles.modalFooter}>
          <button className={styles.btnSecondary} onClick={onFechar} disabled={salvando}>Cancelar</button>
          <button className={`${styles.btnPrimary} ${styles.btnPerigoSolido}`} onClick={confirmar} disabled={salvando}>{salvando ? 'Excluindo...' : 'Excluir'}</button>
        </div>
      </div>
    </div>
  );
}

function TransferirAtletaModal({ origem, atleta, equipes, onConfirmar, onFechar }: {
  origem: EquipeItem;
  atleta: AtletaItem;
  equipes: EquipeItem[];
  onConfirmar: (equipeDestinoId: string, atletaTrocaId?: string) => Promise<void>;
  onFechar: () => void;
}) {
  const outras = equipes.filter(e => e.id !== origem.id);
  const [destinoId, setDestinoId] = useState(outras[0]?.id ?? '');
  const [modo, setModo] = useState<'simples' | 'troca'>('simples');
  const [trocaId, setTrocaId] = useState('');
  const [erro, setErro] = useState('');
  const [salvando, setSalvando] = useState(false);

  const candidatos = (outras.find(e => e.id === destinoId)?.atletas ?? []).filter(a => a.ativo);
  const troca = modo === 'troca' ? candidatos.find(a => a.id === (trocaId || candidatos[0]?.id)) : undefined;
  const comHistorico = atleta.jogos > 0 || (troca?.jogos ?? 0) > 0;

  async function confirmar() {
    if (!destinoId) { setErro('Escolha a equipe de destino.'); return; }
    if (modo === 'troca' && !troca) { setErro('Escolha o atleta da outra equipe.'); return; }
    setSalvando(true);
    try {
      await onConfirmar(destinoId, troca?.id);
    } catch (e) {
      setErro(e instanceof Error ? e.message : 'Erro ao transferir.');
      setSalvando(false);
    }
  }

  return (
    <div className={styles.overlay} onMouseDown={e => { if (e.target === e.currentTarget) onFechar(); }}>
      <div className={styles.modal}>
        <h2 className={styles.modalTitulo}>Transferir atleta</h2>
        <p className={styles.modalTexto}><b>{atleta.nome}</b> · hoje na equipe <b>{origem.nome}</b></p>
        <div className={styles.field}>
          <label htmlFor="tr-dest">Para a equipe</label>
          <select id="tr-dest" className={styles.select} style={{ maxWidth: 'none' }} value={destinoId}
            onChange={e => { setDestinoId(e.target.value); setTrocaId(''); setErro(''); }}>
            {outras.map(e => <option key={e.id} value={e.id}>{e.nome}</option>)}
          </select>
        </div>
        <label className={`${styles.opcao} ${modo === 'simples' ? styles.opcaoSel : ''}`}>
          <input type="radio" name="modo" checked={modo === 'simples'} onChange={() => setModo('simples')} />
          <span><b>Só mudar de equipe</b><small>Ele sai da equipe atual e entra na escolhida.</small></span>
        </label>
        <label className={`${styles.opcao} ${modo === 'troca' ? styles.opcaoSel : ''}`}>
          <input type="radio" name="modo" checked={modo === 'troca'} onChange={() => setModo('troca')} />
          <span>
            <b>Trocar por um atleta da outra equipe</b>
            <small>Os dois mudam de lado de uma só vez (cada equipe mantém o mesmo número de atletas).</small>
            <select className={styles.select} disabled={modo !== 'troca' || candidatos.length === 0} value={troca?.id ?? ''}
              onChange={e => setTrocaId(e.target.value)} aria-label="Atleta da outra equipe">
              {candidatos.length === 0 ? <option value="">(equipe sem atletas)</option> : candidatos.map(a => <option key={a.id} value={a.id}>{a.nome}</option>)}
            </select>
          </span>
        </label>
        <div className={styles.infoBox}>
          {comHistorico
            ? <><b>Mudança com histórico.</b> Os jogos já feitos continuam na equipe de origem (súmulas e estatísticas não mudam). Dali em diante, o atleta joga pela nova equipe, e o histórico fica visível no elenco.</>
            : <><b>Troca simples.</b> Nenhum jogo foi feito por este atleta; a mudança não deixa histórico.</>}
        </div>
        {erro && <p className={styles.fieldErro}>{erro}</p>}
        <div className={styles.modalFooter}>
          <button className={styles.btnSecondary} onClick={onFechar} disabled={salvando}>Cancelar</button>
          <button className={styles.btnPrimary} onClick={confirmar} disabled={salvando}>{salvando ? 'Transferindo...' : 'Confirmar'}</button>
        </div>
      </div>
    </div>
  );
}
