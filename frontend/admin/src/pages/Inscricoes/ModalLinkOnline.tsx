import { useCallback, useEffect, useState } from 'react';
import {
  type ConfigDoLink, type Ficha, type LinkDePagamentoOnline, type StatusDoLink,
  atualizarLinkDePagamento, cancelarLinkDePagamento, estornarLinkDePagamento, gerarLinkDePagamento, listarLinksDePagamento,
} from '../../api/inscricoes';
import { formatarMoeda, paraNumero } from '../../utils/formatacao';
import { useDialogo } from '../../components/Dialogo/Dialogo';
import Modal from './Modal';
import styles from './Inscricoes.module.css';

const ROTULO: Record<StatusDoLink, string> = {
  Criada: 'Aguardando pagamento', Paga: 'Pago', Cancelada: 'Cancelado', Rejeitada: 'Recusado pela operadora', Estornada: 'Estornado', Expirada: 'Expirado',
};

const dataBr = (iso: string) => iso.split('-').reverse().join('/');

/**
 * Links de pagamento online da ficha (provedor e conta da associação). Convive com o Pix e o link manual: a diretoria gera, copia, consulta e cancela.
 * Pago pelo link, o sistema dá baixa sozinho (se a associação deixar), sem precisar de comprovante.
 */
export function ModalLinkOnline({ ficha, taxa, onMudou, onFechar }: { ficha: Ficha; taxa: number | null; onMudou: () => void; onFechar: () => void }) {
  const [config, setConfig] = useState<ConfigDoLink | null>(null);
  const [links, setLinks] = useState<LinkDePagamentoOnline[]>([]);
  const [erro, setErro] = useState('');
  const [ocupado, setOcupado] = useState(false);
  const [copiado, setCopiado] = useState<string | null>(null);

  const fin = ficha.financeiro;
  const taxaPendente = !fin.taxaPaga && taxa != null && taxa > 0;
  const saldo = fin.cobrancaGerada ? Math.max(0, fin.saldo ?? 0) : 0;
  const [tipo, setTipo] = useState<'Taxa' | 'Saldo'>(taxaPendente ? 'Taxa' : 'Saldo');
  const [valor, setValor] = useState(saldo > 0 ? String(saldo).replace('.', ',') : '');
  const [parcelaEscolhida, setParcelaEscolhida] = useState<number | null>(null);   // nulo = o máximo permitido para o que está sendo cobrado
  const [cartao, setCartao] = useState(true);
  const [pix, setPix] = useState(true);
  const [dias, setDias] = useState(7);
  const [avisar, setAvisar] = useState(true);

  const carregar = useCallback(async () => {
    try {
      const r = await listarLinksDePagamento(ficha.id);
      setConfig(r.config);
      setLinks(r.links);
      if (r.config.validadePadraoEmDias) setDias(r.config.validadePadraoEmDias);
      setCartao(r.config.aceitaCartao ?? true);
      setPix(r.config.aceitaPix ?? true);
    } catch (e) { setErro(e instanceof Error ? e.message : 'Não foi possível carregar os links.'); }
  }, [ficha.id]);

  useEffect(() => { carregar(); }, [carregar]);

  const { pedirTexto } = useDialogo();

  async function estornar(l: LinkDePagamentoOnline) {
    const motivo = await pedirTexto({ titulo: 'Estornar no cartão', mensagem: `Estornar ${formatarMoeda(l.valor)} (todas as parcelas) no cartão da pessoa? O dinheiro volta para ela e não dá para desfazer. ${l.itens.some(i => i.tipo === 'Taxa') ? 'Como é taxa, o lançamento na ficha NÃO sai sozinho: depois, estorne-o em Ver / estornar pagamentos, se for o caso.' : 'Quando a Asaas confirmar, o pagamento sai do financeiro.'} Por que estornar? O motivo fica na auditoria.`, rotulo: 'Motivo', confirmar: 'Estornar agora' });
    if (motivo === null || !motivo.trim()) return;
    await acao(() => estornarLinkDePagamento(ficha.id, l.id, motivo.trim()));
  }

  async function acao(fn: () => Promise<unknown>) {
    setOcupado(true); setErro('');
    try { await fn(); await carregar(); onMudou(); } catch (e) { setErro(e instanceof Error ? e.message : 'Erro.'); } finally { setOcupado(false); }
  }

  function gerar() {
    const v = tipo === 'Saldo' ? paraNumero(valor) : null;
    if (tipo === 'Saldo' && (v == null || Number.isNaN(v) || v <= 0)) { setErro('Informe o valor a cobrar.'); return; }
    if (!cartao && !pix) { setErro('Escolha cartão, Pix ou os dois.'); return; }
    acao(() => gerarLinkDePagamento(ficha.id, { tipo, valor: v, parcelas: cartao ? parcelas : 1, cartao, pix, validadeEmDias: dias, avisarPorEmail: avisar }));
  }

  async function copiar(l: LinkDePagamentoOnline) {
    if (!l.url) return;
    try { await navigator.clipboard.writeText(l.url); setCopiado(l.id); setTimeout(() => setCopiado(null), 2500); } catch { setErro('Não foi possível copiar. Selecione o endereço e copie.'); }
  }

  const maxParcelas = (tipo === 'Saldo' ? config?.maximoDeParcelasDosCustosFinais : config?.maximoDeParcelasDaTaxa) ?? 1;
  const parcelas = Math.min(parcelaEscolhida ?? maxParcelas, maxParcelas);
  const maxDias = config?.validadeMaximaEmDias ?? 15;
  const limite = config?.dataLimiteDaTaxa ?? null;
  const taxaAtiva = links.some(l => l.ativa && l.itens.some(i => i.tipo === 'Taxa'));

  return (
    <Modal titulo="Link de pagamento online" largo erro={erro} salvando={ocupado} rotuloConfirmar="Concluir" onConfirmar={onFechar} onFechar={onFechar}>
      <p className={styles.modalTexto}><b>{ficha.pessoa.nome}</b></p>
      {config && !config.disponivel && (
        <p className={styles.mutado}>O pagamento online está desligado nesta associação (ou o ambiente ainda não tem provedor). Quem liga é a configuração de pagamento da associação.</p>
      )}

      {config?.disponivel && !taxaPendente && saldo <= 0 && (
        <p className={styles.mutado}>Não há nada a cobrar nesta ficha agora: a taxa já está paga e não há saldo em aberto (a cobrança final é gerada depois do fim das inscrições).</p>
      )}

      {config?.disponivel && (taxaPendente || saldo > 0) && (
        <div className={styles.fieldset}>
          <span className={styles.legenda}>Gerar um link novo</span>
          <div className={styles.field}>
            <label htmlFor="lo-tipo">O que cobrar</label>
            <select id="lo-tipo" className={styles.input} value={tipo} onChange={e => { setTipo(e.target.value as 'Taxa' | 'Saldo'); setErro(''); }}>
              <option value="Taxa" disabled={!taxaPendente}>Taxa de inscrição{taxa != null ? ` (${formatarMoeda(taxa)})` : ''}{!taxaPendente ? ' — não há taxa a pagar' : ''}</option>
              <option value="Saldo" disabled={saldo <= 0}>Saldo da cobrança{saldo > 0 ? ` (em aberto ${formatarMoeda(saldo)})` : ' — sem saldo'}</option>
            </select>
          </div>
          {tipo === 'Taxa' && taxaAtiva && <p className={styles.mutado}>Já existe um link ativo da taxa: ele será reaproveitado.</p>}
          {tipo === 'Taxa' && limite && <p className={styles.mutado}>A taxa vale até {dataBr(limite)} (data limite da temporada): o link nunca passa dessa data.</p>}
          {tipo === 'Saldo' && (
            <div className={styles.field}>
              <label htmlFor="lo-valor">Valor a cobrar (R$)</label>
              <input id="lo-valor" className={styles.input} inputMode="decimal" value={valor} onChange={e => { setValor(e.target.value); setErro(''); }} />
            </div>
          )}
          <div className={styles.field}>
            <span>Formas de pagamento</span>
            <label><input type="checkbox" checked={cartao} disabled={!config.aceitaCartao} onChange={e => setCartao(e.target.checked)} /> Cartão</label>{' '}
            <label><input type="checkbox" checked={pix} disabled={!config.aceitaPix} onChange={e => setPix(e.target.checked)} /> Pix</label>
          </div>
          {cartao && (
            <div className={styles.field}>
              <label htmlFor="lo-parc">Parcelas no cartão</label>
              <select id="lo-parc" className={styles.input} value={parcelas} onChange={e => setParcelaEscolhida(Number(e.target.value))}>
                {Array.from({ length: maxParcelas }, (_, i) => i + 1).map(n => <option key={n} value={n}>{n === 1 ? 'À vista' : `Até ${n}x`}</option>)}
              </select>
            </div>
          )}
          <div className={styles.field}>
            <label htmlFor="lo-dias">Validade do link</label>
            <select id="lo-dias" className={styles.input} value={dias} onChange={e => setDias(Number(e.target.value))}>
              {Array.from({ length: maxDias }, (_, i) => i + 1).map(n => <option key={n} value={n}>{n} {n === 1 ? 'dia' : 'dias'}</option>)}
            </select>
          </div>
          <label><input type="checkbox" checked={avisar} onChange={e => setAvisar(e.target.checked)} /> Avisar a pessoa por e-mail quando o pagamento for confirmado</label>
          <p><button type="button" className={styles.btnPrimary} onClick={gerar} disabled={ocupado}>{ocupado ? 'Gerando...' : 'Gerar link'}</button></p>
        </div>
      )}

      <div className={styles.fieldset}>
        <span className={styles.legenda}>Links gerados</span>
        {links.length === 0 ? <p className={styles.mutado}>Nenhum link gerado para esta ficha.</p> : (
          <ul className={styles.descLista} style={{ display: 'grid', gap: 10 }}>
            {links.map(l => (
              <li key={l.id} style={{ display: 'block', borderBottom: '1px dashed var(--border)', paddingBottom: 8 }}>
                <div><b>{l.descricao}</b> — {formatarMoeda(l.valor)} <span className={styles.selo}>{ROTULO[l.status]}</span></div>
                <div className={styles.mutado}>
                  {l.parcelas > 1 ? `até ${l.parcelas}x · ` : ''}criado em {new Date(l.criadaEm).toLocaleDateString('pt-BR')}
                  {l.status === 'Criada' ? ` · vale até ${dataBr(l.expiraEm)}` : ''}
                  {l.pagaEm ? ` · pago em ${new Date(l.pagaEm).toLocaleDateString('pt-BR')}` : ''}
                </div>
                {l.origemDaBaixa && <div className={styles.mutado}>Baixa feita por {l.origemDaBaixa}</div>}
                {l.origemDoEstorno && <div className={styles.mutado}>Estorno conhecido por {l.origemDoEstorno}</div>}
                {l.atencao && <div className={styles.fieldErro}>{l.atencao}</div>}
                <div className={styles.descAcoes} style={{ marginTop: 6 }}>
                  {l.ativa && l.url && (
                    <>
                      <button type="button" className={`${styles.btnSecondary} ${styles.btnSm}`} onClick={() => copiar(l)}>{copiado === l.id ? 'Copiado ✓' : 'Copiar link'}</button>
                      <a className={`${styles.btnSecondary} ${styles.btnSm}`} href={l.url} target="_blank" rel="noreferrer">Abrir</a>
                    </>
                  )}
                  {(l.status === 'Criada' || l.status === 'Paga') && (
                    <button type="button" className={`${styles.btnSecondary} ${styles.btnSm}`} onClick={() => acao(() => atualizarLinkDePagamento(ficha.id, l.id))} disabled={ocupado}>Consultar pagamento</button>
                  )}
                  {l.status === 'Criada' && (
                    <button type="button" className={`${styles.btnSecondary} ${styles.btnSm} ${styles.btnPerigo}`} onClick={() => acao(() => cancelarLinkDePagamento(ficha.id, l.id))} disabled={ocupado}>Cancelar</button>
                  )}
                  {l.status === 'Paga' && l.provedor === 'Asaas' && (
                    <button type="button" className={`${styles.btnSecondary} ${styles.btnSm} ${styles.btnPerigo}`} onClick={() => void estornar(l)} disabled={ocupado}>Estornar no cartão…</button>
                  )}
                </div>
              </li>
            ))}
          </ul>
        )}
      </div>
    </Modal>
  );
}
