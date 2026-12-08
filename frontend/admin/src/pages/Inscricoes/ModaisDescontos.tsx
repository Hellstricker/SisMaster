import { useState } from 'react';
import type { DadosDoTipoDeDesconto, DescontoDaFicha, Ficha, TipoDeDesconto } from '../../api/inscricoes';
import { formatarMoeda, paraNumero } from '../../utils/formatacao';
import Modal from './Modal';
import styles from './Inscricoes.module.css';

/** "25% (teto R$ 200,00)" ou "R$ 100,00". */
export function descreverRegra(d: { tipo: 'Percentual' | 'Valor'; valor: number; teto: number | null }) {
  const base = d.tipo === 'Percentual' ? `${String(d.valor).replace('.', ',')}%` : formatarMoeda(d.valor);
  return d.teto != null ? `${base} (teto ${formatarMoeda(d.teto)})` : base;
}

function useExecutar() {
  const [erro, setErro] = useState('');
  const [salvando, setSalvando] = useState(false);
  async function executar(fn: () => Promise<void>) {
    setSalvando(true);
    setErro('');
    try { await fn(); } catch (e) { setErro(e instanceof Error ? e.message : 'Erro ao salvar.'); } finally { setSalvando(false); }
  }
  return { erro, setErro, salvando, executar };
}

// ---- Tipos de desconto individual da temporada (dentro de "Taxa e descontos")

export function SecaoTiposDeDesconto({ tipos, onSalvar, onRemover }: {
  tipos: TipoDeDesconto[];
  onSalvar: (id: string | null, dados: DadosDoTipoDeDesconto) => Promise<void>;
  onRemover: (tipo: TipoDeDesconto) => Promise<void>;
}) {
  const [editando, setEditando] = useState<string | null>(null);
  const [nome, setNome] = useState('');
  const [forma, setForma] = useState<'Percentual' | 'Valor'>('Percentual');
  const [valor, setValor] = useState('');
  const [teto, setTeto] = useState('');
  const { erro, setErro, salvando, executar } = useExecutar();

  function limpar() { setEditando(null); setNome(''); setForma('Percentual'); setValor(''); setTeto(''); setErro(''); }

  function editar(t: TipoDeDesconto) {
    setEditando(t.id); setNome(t.nome); setForma(t.tipo);
    setValor(String(t.valor).replace('.', ',')); setTeto(t.teto == null ? '' : String(t.teto).replace('.', ',')); setErro('');
  }

  function salvar() {
    const v = paraNumero(valor);
    const tt = teto.trim() === '' ? null : paraNumero(teto);
    if (nome.trim().length < 2) return setErro('Informe o nome do tipo de desconto.');
    if (Number.isNaN(v) || v <= 0 || (forma === 'Percentual' && v > 100)) return setErro('Valor do desconto inválido.');
    if (tt !== null && (Number.isNaN(tt) || tt <= 0)) return setErro('Teto inválido.');
    void executar(async () => { await onSalvar(editando, { nome: nome.trim(), tipo: forma, valor: v, teto: forma === 'Percentual' ? tt : null }); limpar(); });
  }

  return (
    <div className={styles.fieldset}>
      <span className={styles.legenda}>Tipos de desconto individual (ex.: ABABAS CAMP)</span>
      <p className={styles.mutado} style={{ margin: '4px 0 8px' }}>
        A diretoria aplica um tipo a uma ficha pelo menu <b>Ações ▾ › Descontos…</b>. Incide sobre o total das categorias (já com o desconto por
        combinação) e soma-se aos demais, sem passar do total. Mudar um tipo não altera descontos já dados.
      </p>
      {tipos.length === 0 ? <p className={styles.mutado}>Nenhum tipo cadastrado.</p> : (
        <ul className={styles.descLista}>
          {tipos.map(t => (
            <li key={t.id}>
              <span>{t.nome}</span>
              <span className={styles.descAcoes}>
                <b>{descreverRegra(t)}</b>
                <button type="button" className={`${styles.btnSecondary} ${styles.btnSm}`} onClick={() => editar(t)} disabled={salvando}>Editar</button>
                <button type="button" className={`${styles.btnSecondary} ${styles.btnSm} ${styles.btnPerigo}`} onClick={() => void executar(() => onRemover(t))} disabled={salvando}>Remover</button>
              </span>
            </li>
          ))}
        </ul>
      )}

      <div className={styles.descLinha} style={{ gridTemplateColumns: '2fr 1fr 1fr 1fr auto', marginTop: 8 }}>
        <div className={styles.field}>
          <label htmlFor="td-nome">Nome</label>
          <input id="td-nome" className={styles.input} maxLength={100} value={nome} onChange={e => { setNome(e.target.value); setErro(''); }} />
        </div>
        <div className={styles.field}>
          <label htmlFor="td-forma">Forma</label>
          <select id="td-forma" className={styles.select} value={forma} onChange={e => setForma(e.target.value as 'Percentual' | 'Valor')}>
            <option value="Percentual">Percentual (%)</option>
            <option value="Valor">Valor (R$)</option>
          </select>
        </div>
        <div className={styles.field}>
          <label htmlFor="td-valor">{forma === 'Percentual' ? 'Percentual' : 'Valor (R$)'}</label>
          <input id="td-valor" className={styles.input} inputMode="decimal" value={valor} onChange={e => { setValor(e.target.value); setErro(''); }} />
        </div>
        <div className={styles.field}>
          <label htmlFor="td-teto">Teto (R$)</label>
          <input id="td-teto" className={styles.input} inputMode="decimal" placeholder="sem teto" disabled={forma === 'Valor'} value={teto} onChange={e => { setTeto(e.target.value); setErro(''); }} />
        </div>
        <button type="button" className={styles.btnSecondary} onClick={salvar} disabled={salvando}>{editando ? 'Atualizar' : 'Adicionar'}</button>
      </div>
      {editando && <button type="button" className={`${styles.btnSecondary} ${styles.btnSm}`} onClick={limpar}>Cancelar edição</button>}
      {erro && <p className={styles.fieldErro}>{erro}</p>}
    </div>
  );
}

// ---- Descontos de uma ficha

const OUTRO = 'outro';

export function ModalDescontosDaFicha({ ficha, tipos, somenteLeitura, onAplicar, onRemover, onFechar }: {
  ficha: Ficha;
  tipos: TipoDeDesconto[];
  somenteLeitura: boolean;
  onAplicar: (dados: { tipoDeDescontoId?: string; tipo?: 'Percentual' | 'Valor'; valor?: number; observacao?: string }) => Promise<void>;
  onRemover: (desconto: DescontoDaFicha) => Promise<void>;
  onFechar: () => void;
}) {
  const [escolha, setEscolha] = useState(tipos[0]?.id ?? OUTRO);
  const [forma, setForma] = useState<'Percentual' | 'Valor'>('Valor');
  const [valor, setValor] = useState('');
  const [obs, setObs] = useState('');
  const { erro, setErro, salvando, executar } = useExecutar();
  const fin = ficha.financeiro;
  const livre = escolha === OUTRO;

  function aplicar() {
    if (livre) {
      const v = paraNumero(valor);
      if (Number.isNaN(v) || v <= 0 || (forma === 'Percentual' && v > 100)) return setErro('Informe o valor do desconto.');
      void executar(async () => { await onAplicar({ tipo: forma, valor: v, observacao: obs.trim() || undefined }); setValor(''); setObs(''); });
    } else {
      void executar(async () => { await onAplicar({ tipoDeDescontoId: escolha, observacao: obs.trim() || undefined }); setObs(''); });
    }
  }

  const linha = (rotulo: string, v: number | null | undefined, negativo = true) =>
    v != null && v > 0 ? <div className={styles.contaLinha}><span>{rotulo}</span><span>{negativo ? '−' : ''}{formatarMoeda(v)}</span></div> : null;
  const porCombinacao = (fin.valorDesconto ?? 0) - (fin.valorDescontoIndicacao ?? 0) - (fin.valorDescontoIndividual ?? 0);

  return (
    <Modal titulo="Descontos da ficha" largo erro={erro} salvando={salvando} rotuloConfirmar="Concluir" onConfirmar={onFechar} onFechar={onFechar}>
      <p className={styles.modalTexto}>{ficha.pessoa.nome}</p>

      {ficha.descontos.length === 0 ? <p className={styles.modalTexto}>Nenhum desconto individual aplicado.</p> : (
        <ul className={styles.descLista}>
          {ficha.descontos.map(d => (
            <li key={d.id}>
              <span><b>{d.nome}</b> <span className={styles.mutado}>{descreverRegra(d)}{d.observacao ? ` · ${d.observacao}` : ''}</span></span>
              {!somenteLeitura && (
                <button type="button" className={`${styles.btnSecondary} ${styles.btnSm} ${styles.btnPerigo}`} disabled={salvando} onClick={() => void executar(() => onRemover(d))}>Remover</button>
              )}
            </li>
          ))}
        </ul>
      )}

      {!somenteLeitura && (
        <div className={styles.fieldset}>
          <span className={styles.legenda}>Aplicar desconto</span>
          <div className={styles.grid}>
            <div className={styles.field}>
              <label htmlFor="dd-tipo">Tipo</label>
              <select id="dd-tipo" className={styles.select} value={escolha} onChange={e => { setEscolha(e.target.value); setErro(''); }}>
                {tipos.map(t => <option key={t.id} value={t.id}>{t.nome} — {descreverRegra(t)}</option>)}
                <option value={OUTRO}>Outro (valor livre)</option>
              </select>
            </div>
            <div className={styles.field}>
              <label htmlFor="dd-obs">Observação <small>(opcional)</small></label>
              <input id="dd-obs" className={styles.input} maxLength={200} placeholder="Ex.: cidade do atleta" value={obs} onChange={e => setObs(e.target.value)} />
            </div>
            {livre && (
              <>
                <div className={styles.field}>
                  <label htmlFor="dd-forma">Forma</label>
                  <select id="dd-forma" className={styles.select} value={forma} onChange={e => setForma(e.target.value as 'Percentual' | 'Valor')}>
                    <option value="Valor">Valor (R$)</option>
                    <option value="Percentual">Percentual (%)</option>
                  </select>
                </div>
                <div className={styles.field}>
                  <label htmlFor="dd-valor">{forma === 'Percentual' ? 'Percentual' : 'Valor (R$)'}</label>
                  <input id="dd-valor" className={styles.input} inputMode="decimal" value={valor} onChange={e => { setValor(e.target.value); setErro(''); }} />
                </div>
              </>
            )}
          </div>
          <button type="button" className={styles.btnPrimary} onClick={aplicar} disabled={salvando}>Aplicar desconto</button>
        </div>
      )}

      {fin.cobrancaGerada ? (
        <div className={styles.conta}>
          {linha('Categorias', fin.valorTotal, false)}
          {linha('Desconto por combinação de categorias', porCombinacao)}
          {linha('Desconto por indicação', fin.valorDescontoIndicacao)}
          {linha('Descontos individuais', fin.valorDescontoIndividual)}
          <div className={`${styles.contaLinha} ${styles.contaTotal}`}><span>Valor final</span><span>{formatarMoeda(fin.valorFinal ?? 0)}</span></div>
        </div>
      ) : (
        <p className={styles.mutado}>A cobrança ainda não foi gerada: os descontos ficam guardados e entram no cálculo ao gerar as cobranças.</p>
      )}
      {fin.cobrancaGerada && <p className={styles.mutado}>Ao aplicar ou remover um desconto, a cobrança desta ficha é recalculada na hora.</p>}
    </Modal>
  );
}
