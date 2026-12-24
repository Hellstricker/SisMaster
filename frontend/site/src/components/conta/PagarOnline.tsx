'use client';

import { useCallback, useEffect, useState } from 'react';
import { chamarApi } from '@/lib/sessao';

interface Link {
  id: string; url: string | null; valor: number; parcelas: number; expiraEm: string; status: string; ativa: boolean;
  itens: { tipo: 'Taxa' | 'Saldo' }[];
}
interface Config {
  disponivel: boolean; pagamentoOnlinePessoaPodeGerar?: boolean; maximoDeParcelasDaTaxa?: number; maximoDeParcelasDosCustosFinais?: number; aceitaCartao?: boolean; aceitaPix?: boolean;
  validadePadraoEmDias?: number; dataLimiteDaTaxa?: string | null;
}

const moeda = (v: number) => v.toLocaleString('pt-BR', { style: 'currency', currency: 'BRL' });
const dataBr = (iso: string) => iso.split('-').reverse().join('/');

/**
 * "Pagar online" de uma ficha: a pessoa gera o link de pagamento da taxa ou do saldo e paga na página do provedor (os dados do cartão
 * nunca passam por aqui). Some quando o recurso está desligado ou a associação deixa só a diretoria gerar. O pagamento é confirmado
 * sozinho; a tela só precisa ser recarregada para ver a baixa.
 */
export default function PagarOnline({ inscricaoId, tipo, saldo, aoMudar }: { inscricaoId: string; tipo: 'Taxa' | 'Saldo'; saldo?: number; aoMudar?: () => void }) {
  const [config, setConfig] = useState<Config | null>(null);
  const [links, setLinks] = useState<Link[]>([]);
  const [parcelaEscolhida, setParcelaEscolhida] = useState<number | null>(null);   // nulo = o máximo permitido para o que está sendo pago
  const [valor, setValor] = useState(saldo != null && saldo > 0 ? String(saldo).replace('.', ',') : '');
  const [ocupado, setOcupado] = useState(false);
  const [erro, setErro] = useState('');

  const carregar = useCallback(async () => {
    const r = await chamarApi<{ config: Config; links: Link[] }>('GET', `/api/participante/inscricoes/${inscricaoId}/links-de-pagamento`);
    if (r.ok) { setConfig(r.dados.config); setLinks(r.dados.links); }
  }, [inscricaoId]);

  useEffect(() => { void carregar(); }, [carregar]);

  if (!config?.disponivel || !config.pagamentoOnlinePessoaPodeGerar) return null;
  const ativo = links.find(l => l.ativa && l.itens.some(i => i.tipo === tipo));
  const pago = links.find(l => l.status === 'Paga' && l.itens.some(i => i.tipo === tipo));
  const maximo = (tipo === 'Saldo' ? config.maximoDeParcelasDosCustosFinais : config.maximoDeParcelasDaTaxa) ?? 1;
  const parcelas = Math.min(parcelaEscolhida ?? maximo, maximo);

  async function gerar() {
    setErro('');
    let v: number | null = null;
    if (tipo === 'Saldo') {
      v = Number(valor.replace(/\./g, '').replace(',', '.'));
      if (!Number.isFinite(v) || v <= 0) return setErro('Informe o valor que você vai pagar.');
      if (saldo != null && v > saldo + 0.001) return setErro(`O valor passa do saldo em aberto (${moeda(saldo)}).`);
    }
    setOcupado(true);
    const r = await chamarApi<Link>('POST', `/api/participante/inscricoes/${inscricaoId}/links-de-pagamento`, {
      tipo, valor: v, parcelas: config?.aceitaCartao ? parcelas : 1, cartao: config?.aceitaCartao ?? true, pix: config?.aceitaPix ?? true,
    });
    setOcupado(false);
    if (!r.ok) return setErro(r.erro);
    await carregar();
    if (r.dados.url) window.open(r.dados.url, '_blank', 'noopener');
  }

  return (
    <div className="envio-comprovante" data-testid={`pagar-online-${tipo.toLowerCase()}`}>
      <h3>Pagar online</h3>
      {pago && !ativo && <p className="aviso ok">Pagamento confirmado. Se a tela ainda não mostra, atualize a página.</p>}
      {ativo ? (
        <>
          <p className="small muted">Seu link de {moeda(ativo.valor)} vale até {dataBr(ativo.expiraEm)}. Pague com cartão{config.aceitaPix ? ' ou Pix' : ''} na página segura da operadora. Depois de pagar, envie o comprovante para a diretoria da associação.</p>
          <p>
            <a className="btn primary" href={ativo.url ?? '#'} target="_blank" rel="noopener noreferrer">Pagar agora</a>{' '}
            <button className="btn" type="button" onClick={() => { void carregar(); aoMudar?.(); }}>Já paguei: atualizar</button>
          </p>
        </>
      ) : (
        <>
          <p className="small muted">
            Você paga na página segura da operadora (cartão{config.aceitaPix ? ' ou Pix' : ''}); seus dados de cartão não passam por este site. Depois de pagar, envie o comprovante para a diretoria da associação.
            {tipo === 'Taxa' && config.dataLimiteDaTaxa ? ` Prazo da taxa: ${dataBr(config.dataLimiteDaTaxa)}.` : ''}
          </p>
          {tipo === 'Saldo' && (
            <div className="f">
              <label htmlFor={`po-valor-${inscricaoId}`}>Valor a pagar (R$)</label>
              <input id={`po-valor-${inscricaoId}`} type="text" inputMode="decimal" value={valor} onChange={e => setValor(e.target.value)} />
            </div>
          )}
          {config.aceitaCartao && maximo > 1 && (
            <div className="f">
              <label htmlFor={`po-parc-${inscricaoId}`}>Parcelas no cartão</label>
              <select id={`po-parc-${inscricaoId}`} value={parcelas} onChange={e => setParcelaEscolhida(Number(e.target.value))}>
                {Array.from({ length: maximo }, (_, i) => i + 1).map(n => <option key={n} value={n}>{n === 1 ? 'À vista' : `Até ${n}x`}</option>)}
              </select>
            </div>
          )}
          {erro && <p className="aviso bad" role="alert">{erro}</p>}
          <button className="btn primary" type="button" disabled={ocupado} onClick={gerar}>{ocupado ? 'Gerando…' : 'Gerar link e pagar'}</button>
        </>
      )}
    </div>
  );
}
