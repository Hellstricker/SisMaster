import { useEffect, useState } from 'react';
import type { DadosDesconto, Desconto, TemporadaCategoria, TipoDesconto } from '../../api/temporadas';
import DataInput, { dataValida, ddmmParaIso, hojeDdmm } from '../../components/DataInput/DataInput';
import { formatarMoeda, paraNumero } from '../../utils/formatacao';
import { listarLinksDePagamento, type ComprovanteAConferir, type ComprovanteEnviado, type DadosDoTipoDeDesconto, type TipoDeDesconto } from '../../api/inscricoes';
import Modal from './Modal';
import { SecaoTiposDeDesconto } from './ModaisDescontos';
import styles from './Inscricoes.module.css';

type Confirmar<T> = (valor: T) => Promise<void>;

function useSalvar<T>(onConfirmar: Confirmar<T>) {
  const [erro, setErro] = useState('');
  const [salvando, setSalvando] = useState(false);
  async function salvar(valor: T) {
    setSalvando(true);
    setErro('');
    try {
      await onConfirmar(valor);
    } catch (e) {
      setErro(e instanceof Error ? e.message : 'Erro ao salvar.');
    } finally {
      setSalvando(false);
    }
  }
  return { erro, setErro, salvando, salvar };
}

// ---- Aprovar (com justificativa de exceção quando idade/sexo fogem do esperado)

export function ModalAprovar({ nome, fichaId, foraDoEsperado, avisoDaDiretoria = false, linkAtual = null, onConfirmar, onFechar }: {
  nome: string; fichaId: string; foraDoEsperado: string[]; avisoDaDiretoria?: boolean; linkAtual?: string | null;
  onConfirmar: Confirmar<{ justificativa?: string; avisar: boolean; link: string }>; onFechar: () => void;
}) {
  const [justificativa, setJustificativa] = useState('');
  const [link, setLink] = useState(linkAtual ?? '');
  const [avisar, setAvisar] = useState(false);
  // Com o pagamento online da associação ligado, o sistema gera o link da taxa sozinho; um link manual aqui o impediria. null = ainda consultando.
  const [linkAutomatico, setLinkAutomatico] = useState<boolean | null>(null);
  const { erro, setErro, salvando, salvar } = useSalvar(onConfirmar);
  const excecao = foraDoEsperado.length > 0;

  useEffect(() => {
    let ativo = true;
    listarLinksDePagamento(fichaId).then(r => { if (ativo) setLinkAutomatico(r.config.disponivel); }, () => { if (ativo) setLinkAutomatico(false); });
    return () => { ativo = false; };
  }, [fichaId]);

  // Se a ficha já tem um link manual, o campo continua aparecendo para ele poder ser trocado ou apagado.
  const mostrarLink = linkAutomatico === false || (linkAutomatico === true && !!linkAtual);

  function confirmar() {
    if (excecao && !justificativa.trim()) { setErro('Informe a justificativa para aprovar mesmo assim.'); return; }
    salvar({ justificativa: excecao ? justificativa.trim() : undefined, avisar, link: link.trim() });
  }

  return (
    <Modal titulo={excecao ? 'Aprovar com exceção' : 'Aprovar inscrição'} erro={erro} salvando={salvando}
      rotuloConfirmar={excecao ? 'Aprovar mesmo assim' : 'Aprovar'} onConfirmar={confirmar} onFechar={onFechar}>
      <p className={styles.modalTexto}>{nome}</p>
      {excecao ? (
        <>
          <div className={styles.aviso}>Fora do esperado: {foraDoEsperado.join('; ')}.</div>
          <div className={styles.field}>
            <label htmlFor="just">Justificativa da diretoria</label>
            <textarea id="just" className={styles.textarea} rows={3} maxLength={500} value={justificativa}
              onChange={e => { setJustificativa(e.target.value); setErro(''); }} />
          </div>
        </>
      ) : (
        <p className={styles.modalTexto}>A pessoa seguirá para o pagamento da taxa de inscrição.</p>
      )}
      {linkAutomatico === true && !linkAtual && (
        <p className={styles.modalTexto}>O link de pagamento online será gerado sozinho na mensagem de pagamento desta ficha.</p>
      )}
      {mostrarLink && (
      <div className={styles.field}>
        <label htmlFor="link-aprovar">Link de pagamento <small>(opcional · plataforma externa, só https:// · vai na mensagem de pagamento desta ficha)</small></label>
        <input id="link-aprovar" className={styles.input} maxLength={500} placeholder="https://" value={link}
          onChange={e => { setLink(e.target.value); setErro(''); }} />
      </div>
      )}
      {avisoDaDiretoria && (
        <label className={styles.check}>
          <input id="av-aprovar" type="checkbox" checked={avisar} onChange={e => setAvisar(e.target.checked)} /> Avisar a pessoa por e-mail <small>(ficha feita pela diretoria: o e-mail do cadastro pode estar desatualizado)</small>
        </label>
      )}
    </Modal>
  );
}

// ---- Recusar (definitivo; o registro é mantido como histórico)

export function ModalRecusar({ nome, avisoDaDiretoria = false, onConfirmar, onFechar }: {
  nome: string; avisoDaDiretoria?: boolean; onConfirmar: Confirmar<{ motivo: string; avisar: boolean }>; onFechar: () => void;
}) {
  const [motivo, setMotivo] = useState('');
  const [avisar, setAvisar] = useState(false);
  const { erro, setErro, salvando, salvar } = useSalvar(onConfirmar);

  function confirmar() {
    if (!motivo.trim()) { setErro('Informe o motivo da recusa.'); return; }
    salvar({ motivo: motivo.trim(), avisar });
  }

  return (
    <Modal titulo="Recusar inscrição" erro={erro} salvando={salvando} rotuloConfirmar="Recusar" onConfirmar={confirmar} onFechar={onFechar}>
      <p className={styles.modalTexto}>
        {nome}. A recusa é definitiva e fica no histórico; a pessoa poderá enviar uma nova inscrição.
      </p>
      <div className={styles.field}>
        <label htmlFor="motivo">Motivo da recusa <small>(a pessoa lê este texto no e-mail: escreva de forma clara e respeitosa)</small></label>
        <textarea id="motivo" className={styles.textarea} rows={3} maxLength={500} value={motivo}
          onChange={e => { setMotivo(e.target.value); setErro(''); }} />
      </div>
      {avisoDaDiretoria && (
        <label className={styles.check}>
          <input id="av-recusar" type="checkbox" checked={avisar} onChange={e => setAvisar(e.target.checked)} /> Avisar a pessoa por e-mail <small>(ficha feita pela diretoria: o e-mail do cadastro pode estar desatualizado)</small>
        </label>
      )}
    </Modal>
  );
}

// ---- Valores das categorias da temporada (definidos depois do fim das inscrições)

export function ModalValoresCategorias({ categorias, onSalvar, onFechar }: {
  categorias: TemporadaCategoria[];
  onSalvar: (categoriaId: string, valor: number) => Promise<void>;
  onFechar: () => void;
}) {
  const [valores, setValores] = useState<Record<string, string>>(
    () => Object.fromEntries(categorias.map(c => [c.id, c.valor == null ? '' : String(c.valor).replace('.', ',')])));
  const [erro, setErro] = useState('');
  const [salvandoId, setSalvandoId] = useState<string | null>(null);

  async function salvar(c: TemporadaCategoria) {
    const n = paraNumero(valores[c.id] ?? '');
    if (Number.isNaN(n) || n < 0) { setErro(`Valor inválido para ${c.nome}.`); return; }
    setSalvandoId(c.id);
    setErro('');
    try { await onSalvar(c.categoriaId, n); } catch (e) { setErro(e instanceof Error ? e.message : 'Erro ao salvar.'); } finally { setSalvandoId(null); }
  }

  return (
    <Modal titulo="Valores das categorias" erro={erro} rotuloConfirmar="Concluir" onConfirmar={onFechar} onFechar={onFechar}>
      <p className={styles.modalTexto}>Definidos depois do fim das inscrições; usados na cobrança final de cada ficha.</p>
      {categorias.length === 0 && <p className={styles.mutado}>Nenhuma categoria na temporada.</p>}
      {categorias.map(c => (
        <div key={c.id} className={styles.valLinha}>
          <span className={styles.valNome}>{c.nome}</span>
          <div className={styles.field}>
            <label htmlFor={`val-${c.id}`}>Valor (R$)</label>
            <input id={`val-${c.id}`} className={styles.input} inputMode="decimal" value={valores[c.id] ?? ''}
              onChange={e => { setValores(p => ({ ...p, [c.id]: e.target.value })); setErro(''); }} />
          </div>
          <button type="button" className={`${styles.btnSecondary} ${styles.btnSm}`} disabled={salvandoId === c.id} onClick={() => salvar(c)}>
            {salvandoId === c.id ? '...' : 'Salvar'}
          </button>
        </div>
      ))}
    </Modal>
  );
}

// ---- Cobrança da temporada: taxa fixa + descontos por combinação de categorias

export function ModalCobranca({ taxaAtual, dataLimiteAtual, onSalvarDataLimite, descontos, categorias, tipos, onSalvarTipo, onRemoverTipo, onSalvarTaxa, onSalvarDesconto, onRemoverDesconto, onFechar }: {
  taxaAtual: number | null;
  /** Último dia para pagar a taxa, em aaaa-mm-dd. */
  dataLimiteAtual: string | null;
  onSalvarDataLimite: Confirmar<string | null>;
  descontos: Desconto[];
  categorias: TemporadaCategoria[];
  tipos: TipoDeDesconto[];
  onSalvarTipo: (id: string | null, dados: DadosDoTipoDeDesconto) => Promise<void>;
  onRemoverTipo: Confirmar<TipoDeDesconto>;
  onSalvarTaxa: Confirmar<number | null>;
  onSalvarDesconto: Confirmar<DadosDesconto>;
  onRemoverDesconto: Confirmar<Desconto>;
  onFechar: () => void;
}) {
  const [taxa, setTaxa] = useState(taxaAtual == null ? '' : String(taxaAtual).replace('.', ','));
  const [limite, setLimite] = useState(() => (dataLimiteAtual ? dataLimiteAtual.split('-').reverse().join('/') : ''));
  const [escolhidas, setEscolhidas] = useState<string[]>([]);
  const [tipo, setTipo] = useState<TipoDesconto>('Percentual');
  const [valor, setValor] = useState('');
  const [erro, setErro] = useState('');
  const [salvando, setSalvando] = useState(false);

  async function executar(fn: () => Promise<void>) {
    setSalvando(true);
    setErro('');
    try { await fn(); } catch (e) { setErro(e instanceof Error ? e.message : 'Erro ao salvar.'); } finally { setSalvando(false); }
  }

  function salvarTaxa() {
    const n = taxa.trim() === '' ? null : paraNumero(taxa);
    if (n !== null && (Number.isNaN(n) || n < 0)) { setErro('Taxa inválida.'); return; }
    executar(() => onSalvarTaxa(n));
  }

  function salvarLimite() {
    if (limite.trim() !== '' && !dataValida(limite)) { setErro('Data limite inválida.'); return; }
    executar(() => onSalvarDataLimite(limite.trim() === '' ? null : ddmmParaIso(limite)));
  }

  function alternar(id: string) {
    setEscolhidas(p => (p.includes(id) ? p.filter(x => x !== id) : [...p, id]));
    setErro('');
  }

  // Combinação já configurada: carregar os valores atuais para editar.
  const existente = descontos.find(d => d.temporadaCategoriaIds.length === escolhidas.length && escolhidas.every(id => d.temporadaCategoriaIds.includes(id)));

  function salvarDesconto() {
    const v = paraNumero(valor);
    if (escolhidas.length < 2) { setErro('Escolha ao menos 2 categorias para a combinação.'); return; }
    if (Number.isNaN(v) || v < 0 || (tipo === 'Percentual' && v > 100)) { setErro('Valor do desconto inválido.'); return; }
    executar(async () => { await onSalvarDesconto({ temporadaCategoriaIds: escolhidas, tipo, valor: v }); setEscolhidas([]); setValor(''); });
  }

  function editar(d: Desconto) {
    setEscolhidas(d.temporadaCategoriaIds);
    setTipo(d.tipo);
    setValor(String(d.valor).replace('.', ','));
    setErro('');
  }

  return (
    <Modal titulo="Cobrança da temporada" largo erro={erro} salvando={salvando} rotuloConfirmar="Concluir" onConfirmar={onFechar} onFechar={onFechar}>
      <p className={styles.modalTexto}>
        A taxa é fixa, paga uma vez por ficha ao ter a inscrição aceita. O desconto depende de <b>quais categorias</b> a pessoa joga:
        cada combinação tem o seu (ex.: M40+ e M55+ é diferente de M30+, M40+ e M55+). Combinação sem desconto cadastrado não recebe desconto.
      </p>

      <div className={styles.descLinha} style={{ gridTemplateColumns: '1fr auto' }}>
        <div className={styles.field}>
          <label htmlFor="taxa">Taxa de inscrição (R$)</label>
          <input id="taxa" className={styles.input} inputMode="decimal" placeholder="a definir" value={taxa}
            onChange={e => { setTaxa(e.target.value); setErro(''); }} />
        </div>
        <button type="button" className={styles.btnSecondary} onClick={salvarTaxa} disabled={salvando}>Salvar taxa</button>
      </div>

      <div className={styles.descLinha} style={{ gridTemplateColumns: '1fr auto' }}>
        <div className={styles.field}>
          <label htmlFor="taxa-limite">Data limite para pagar a taxa <small>(opcional)</small></label>
          <DataInput id="taxa-limite" anoMin={2000} anoMax={2100} value={limite} onChange={v => { setLimite(v); setErro(''); }} />
          <small className={styles.mutado}>Os links de pagamento online da taxa nunca valem além desta data, e depois dela o sistema não gera link novo. A diretoria ainda pode registrar o pagamento à mão.</small>
        </div>
        <button type="button" className={styles.btnSecondary} onClick={salvarLimite} disabled={salvando}>Salvar data</button>
      </div>

      <div className={styles.fieldset}>
        <span className={styles.legenda}>Descontos por combinação de categorias</span>
        {descontos.length === 0 ? (
          <p className={styles.mutado}>Nenhum desconto configurado.</p>
        ) : (
          <ul className={styles.descLista}>
            {descontos.map(d => (
              <li key={d.id}>
                <span>{d.categorias.join(' + ')}</span>
                <span className={styles.descAcoes}>
                  <b>{d.tipo === 'Percentual' ? `−${d.valor}%` : `−${formatarMoeda(d.valor)}`}</b>
                  <button type="button" className={`${styles.btnSecondary} ${styles.btnSm}`} onClick={() => editar(d)} disabled={salvando}>Editar</button>
                  <button type="button" className={`${styles.btnSecondary} ${styles.btnSm} ${styles.btnPerigo}`} onClick={() => executar(() => onRemoverDesconto(d))} disabled={salvando}>Remover</button>
                </span>
              </li>
            ))}
          </ul>
        )}

        <span className={styles.legenda} style={{ display: 'block', marginTop: 8 }}>Combinação (marque as categorias)</span>
        {categorias.length < 2 && <p className={styles.mutado}>Esta temporada tem {categorias.length === 1 ? 'só 1 categoria' : 'nenhuma categoria'}: para configurar descontos, vincule ao menos 2 categorias à temporada.</p>}
        <div className={styles.combo}>
          {categorias.map(c => (
            <label key={c.id} className={styles.check}>
              <input type="checkbox" checked={escolhidas.includes(c.id)} onChange={() => alternar(c.id)} /> {c.nome}
            </label>
          ))}
        </div>
        {existente && <p className={styles.mutado}>Esta combinação já tem desconto ({existente.tipo === 'Percentual' ? `${existente.valor}%` : formatarMoeda(existente.valor)}): salvar atualiza.</p>}

        <div className={styles.descLinha} style={{ gridTemplateColumns: '1fr 1fr auto' }}>
          <div className={styles.field}>
            <label htmlFor="d-tipo">Tipo</label>
            <select id="d-tipo" className={styles.select} value={tipo} onChange={e => setTipo(e.target.value as TipoDesconto)}>
              <option value="Percentual">Percentual (%)</option>
              <option value="Valor">Valor (R$)</option>
            </select>
          </div>
          <div className={styles.field}>
            <label htmlFor="d-valor">Desconto</label>
            <input id="d-valor" className={styles.input} inputMode="decimal" value={valor}
              onChange={e => { setValor(e.target.value); setErro(''); }} />
          </div>
          <button type="button" className={styles.btnSecondary} onClick={salvarDesconto} disabled={salvando || categorias.length < 2}>Salvar</button>
        </div>
      </div>

      <SecaoTiposDeDesconto tipos={tipos} onSalvar={onSalvarTipo} onRemover={onRemoverTipo} />
    </Modal>
  );
}

// ---- Comprovante (compartilhado entre a janela de um atleta e a de uma equipe)

/** Estado do campo de comprovante: envia o arquivo, guarda se já foi usado e exige o motivo para repetir. */
export function useComprovante(enviarArquivo: ((arquivo: File) => Promise<ComprovanteEnviado>) | undefined, setErro: (m: string) => void, buscarAConferir?: () => Promise<ComprovanteAConferir[]>) {
  const [aConferir, setAConferir] = useState<ComprovanteAConferir[]>([]);
  useEffect(() => { void buscarAConferir?.().then(setAConferir).catch(() => setAConferir([])); // eslint-disable-next-line react-hooks/exhaustive-deps
  }, []);
  const [comprovante, setComprovante] = useState<ComprovanteEnviado | null>(null);
  const [enviando, setEnviando] = useState(false);
  const [motivoDeReuso, setMotivoDeReuso] = useState('');

  async function escolher(arquivo: File | undefined) {
    setComprovante(null);
    setMotivoDeReuso('');
    if (!arquivo || !enviarArquivo) return;
    setEnviando(true);
    setErro('');
    try { setComprovante(await enviarArquivo(arquivo)); } catch (e) { setErro(e instanceof Error ? e.message : 'Erro ao enviar o comprovante.'); } finally { setEnviando(false); }
  }

  /** O que vai junto com o pagamento; nulo (com a mensagem no setErro) se falta o motivo de repetir o arquivo. */
  function extra(): { comprovanteId?: string; motivoDeReuso?: string } | null {
    const reuso = (comprovante?.usadoAntes.length ?? 0) > 0;
    if (reuso && motivoDeReuso.trim().length < 5) { setErro('Este comprovante já foi usado em outro pagamento. Explique o motivo para registrar mesmo assim.'); return null; }
    return comprovante ? { comprovanteId: comprovante.id, motivoDeReuso: reuso ? motivoDeReuso.trim() : undefined } : {};
  }

  /** Usa o arquivo que a própria pessoa enviou pelo site (já guardado), no lugar de escolher outro. */
  function usarEnviadoPelaPessoa(c: ComprovanteAConferir) { setComprovante(c); setMotivoDeReuso(""); setErro(""); }

  return { comprovante, enviando, motivoDeReuso, setMotivoDeReuso, escolher, extra, aConferir, usarEnviadoPelaPessoa };
}

export function CampoComprovante({ c, setErro, exemplo = 'Ex.: mesmo Pix pagou a taxa de dois irmãos' }: { c: ReturnType<typeof useComprovante>; setErro: (m: string) => void; exemplo?: string }) {
  const { comprovante, enviando, motivoDeReuso, setMotivoDeReuso, escolher, aConferir, usarEnviadoPelaPessoa } = c;
  return (
    <div className={styles.field}>
      {aConferir.length > 0 && (
        <div className={styles.banner}>
          <span><b>Enviado pela pessoa pelo site, a conferir:</b> escolha um para usar neste pagamento (ou envie outro arquivo abaixo).</span>
          {aConferir.map(a => (
            <button key={a.id} type="button" className={styles.btnSecondary} aria-pressed={comprovante?.id === a.id} onClick={() => usarEnviadoPelaPessoa(a)}>
              📎 {a.nome}{a.valorInformado != null ? ` · informou ${formatarMoeda(a.valorInformado)}` : ""}{a.enviadoEm ? ` · ${new Date(a.enviadoEm).toLocaleDateString("pt-BR")}` : ""}{comprovante?.id === a.id ? " ✓" : ""}
            </button>
          ))}
        </div>
      )}
      <label htmlFor="pg-comprovante">Comprovante <small>(opcional · JPG, PNG ou PDF até 5 MB · só a diretoria vê)</small></label>
      <input id="pg-comprovante" type="file" accept=".jpg,.jpeg,.png,.pdf,image/jpeg,image/png,application/pdf"
        onChange={e => void escolher(e.target.files?.[0])} />
      {enviando && <span className={styles.mutado}>Enviando o arquivo…</span>}
      {comprovante && comprovante.usadoAntes.length === 0 && (
        <span className={styles.mutado}>📎 {comprovante.nome} · {Math.max(1, Math.round(comprovante.tamanho / 1024))} KB · arquivo novo, nunca usado antes</span>
      )}
      {comprovante && comprovante.usadoAntes.length > 0 && (
        <div className={styles.banner}>
          <span>
            <b>Este arquivo já foi usado.</b>{' '}
            {comprovante.usadoAntes.map(u => `${u.pessoa} (${u.tipo === 'Taxa' ? 'taxa' : 'pagamento'} de ${formatarMoeda(u.valor)}${u.estornado ? ', estornado' : ''})`).join('; ')}.
            Para registrar mesmo assim (por exemplo, um Pix que cobre duas pessoas), explique o motivo:
          </span>
          <input id="pg-motivo-reuso" className={styles.input} maxLength={200} value={motivoDeReuso} placeholder={exemplo}
            aria-label="Motivo de usar o mesmo comprovante" onChange={e => { setMotivoDeReuso(e.target.value); setErro(''); }} />
        </div>
      )}
    </div>
  );
}

// ---- Pagamento (taxa ou saldo)

export function ModalPagamento({ tipo, nome, saldo, taxa, avisoDaDiretoria = false, enviarComprovante, buscarAConferir, onConfirmar, onFechar }: {
  tipo: 'taxa' | 'saldo';
  nome: string;
  saldo?: number;
  taxa?: number | null;
  avisoDaDiretoria?: boolean;
  /** Guarda o arquivo no servidor e devolve se ele já foi usado em outro pagamento. Sem isto, o campo de comprovante não aparece. */
  enviarComprovante?: (arquivo: File) => Promise<ComprovanteEnviado>;
  /** Comprovantes que a pessoa enviou pelo site para esta ficha (a conferir). */
  buscarAConferir?: () => Promise<ComprovanteAConferir[]>;
  onConfirmar: Confirmar<{ valor?: number; dataIso: string; avisar: boolean; comprovanteId?: string; motivoDeReuso?: string }>;
  onFechar: () => void;
}) {
  const [data, setData] = useState(hojeDdmm());
  const [avisar, setAvisar] = useState(false);
  const [valor, setValor] = useState(saldo != null ? String(saldo.toFixed(2)).replace('.', ',') : '');
  const { erro, setErro, salvando, salvar } = useSalvar(onConfirmar);
  const comp = useComprovante(enviarComprovante, setErro, buscarAConferir);

  function confirmar() {
    if (comp.enviando) return;
    if (!dataValida(data)) { setErro('Informe uma data válida.'); return; }
    const extra = comp.extra();
    if (extra === null) return;
    if (tipo === 'saldo') {
      const n = paraNumero(valor);
      if (Number.isNaN(n) || n <= 0) { setErro('Informe um valor válido.'); return; }
      if (saldo != null && n > saldo + 0.001) { setErro(`Valor maior que o saldo em aberto (${formatarMoeda(saldo)}).`); return; }
      salvar({ valor: n, dataIso: ddmmParaIso(data), avisar, ...extra });
    } else {
      salvar({ dataIso: ddmmParaIso(data), avisar, ...extra });
    }
  }

  return (
    <Modal titulo={tipo === 'taxa' ? 'Registrar taxa de inscrição' : 'Registrar pagamento do saldo'} erro={erro} salvando={salvando}
      rotuloConfirmar="Registrar" onConfirmar={confirmar} onFechar={onFechar}>
      <p className={styles.modalTexto}>
        {nome}
        {tipo === 'taxa'
          ? taxa != null ? ` — taxa fixa de ${formatarMoeda(taxa)}. As categorias aprovadas da ficha serão efetivadas.` : ''
          : saldo != null ? ` — saldo em aberto ${formatarMoeda(saldo)}.` : ''}
      </p>
      {tipo === 'saldo' && (
        <div className={styles.field}>
          <label htmlFor="pg-valor">Valor pago (R$)</label>
          <input id="pg-valor" className={styles.input} inputMode="decimal" value={valor}
            onChange={e => { setValor(e.target.value); setErro(''); }} />
        </div>
      )}
      <div className={styles.field}>
        <label htmlFor="pg-data">Data do pagamento</label>
        <DataInput id="pg-data" value={data} onChange={v => { setData(v); setErro(''); }} anoMin={2000} anoMax={2100} />
      </div>
      {enviarComprovante && <CampoComprovante c={comp} setErro={setErro} />}
      {avisoDaDiretoria && tipo === 'taxa' && (
        <label className={styles.check}>
          <input id="av-pagamento" type="checkbox" checked={avisar} onChange={e => setAvisar(e.target.checked)} /> Avisar a pessoa por e-mail <small>(ficha feita pela diretoria: o e-mail do cadastro pode estar desatualizado)</small>
        </label>
      )}
    </Modal>
  );
}
