import { useCallback, useEffect, useState } from 'react';
import { type PagamentoOnlineConfig, obterPagamentoOnline, salvarPagamentoOnline } from '../../api/associacoes';
import base from '../Fases/Fases.module.css';

/**
 * Pagamento online por link (provedor e conta da própria associação, configurados acima). Convive com o Pix e o link manual: quem prefere continua enviando
 * o comprovante. Desligado por padrão; só liga se o ambiente tem o provedor configurado.
 */
export default function PagamentoOnlineDaAssociacao({ associacaoId }: { associacaoId: string }) {
  const [cfg, setCfg] = useState<PagamentoOnlineConfig | null>(null);
  const [erro, setErro] = useState('');
  const [aviso, setAviso] = useState('');
  const [salvando, setSalvando] = useState(false);

  const carregar = useCallback(async () => {
    try { setCfg(await obterPagamentoOnline(associacaoId)); }
    catch (e) { setErro(e instanceof Error ? e.message : 'Não foi possível carregar.'); }
  }, [associacaoId]);

  useEffect(() => { carregar(); }, [carregar]);
  useEffect(() => {
    if (!aviso) return;
    const t = setTimeout(() => setAviso(''), 5000);
    return () => clearTimeout(t);
  }, [aviso]);

  if (!cfg) return erro ? <p className={base.erroGlobal} role="alert">{erro}</p> : null;

  const mudar = (parcial: Partial<PagamentoOnlineConfig>) => { setCfg({ ...cfg, ...parcial }); setErro(''); };

  async function salvar() {
    if (!cfg) return;
    setSalvando(true);
    setErro('');
    try {
      await salvarPagamentoOnline(associacaoId, cfg);
      setAviso(cfg.habilitado ? 'Pagamento online ligado.' : 'Pagamento online desligado.');
    } catch (e) {
      setErro(e instanceof Error ? e.message : 'Não foi possível salvar.');
    } finally {
      setSalvando(false);
    }
  }

  const parcelas = Array.from({ length: cfg.parcelasMaximas }, (_, i) => i + 1);
  const dias = Array.from({ length: cfg.validadeMaximaEmDias }, (_, i) => i + 1);

  return (
    <>
      <h2 className={base.titulo} style={{ fontSize: 18, marginTop: 24 }}>Pagamento online (link)</h2>
      <p className={base.sub}>
        A diretoria (e, se permitir, a própria pessoa) gera um link de pagamento por cartão ou Pix; a baixa pode ser automática.
        O Pix manual e o envio de comprovante continuam funcionando.
      </p>
      {!cfg.disponivel && (
        <p className={base.info}>Esta associação ainda não tem provedor de pagamento em uso. Configure a conta dela na Rede, na Stone ou na Asaas, acima: o recurso só liga depois disso.</p>
      )}
      {erro && <p className={base.erroGlobal} role="alert">{erro}</p>}
      <section className={base.card}>
        <label style={{ display: 'flex', gap: 8, alignItems: 'center', marginBottom: 12 }}>
          <input type="checkbox" checked={cfg.habilitado} disabled={!cfg.disponivel && !cfg.habilitado} onChange={e => mudar({ habilitado: e.target.checked })} />
          <strong>Ligar o pagamento online</strong> {cfg.provedor && <small>(provedor: {cfg.provedor})</small>}
        </label>
        <div style={{ opacity: cfg.habilitado ? 1 : 0.5 }}>
          <div className={base.field}>
            <span>Formas de pagamento no link</span>
            <label style={{ display: 'flex', gap: 8, alignItems: 'center' }}>
              <input type="checkbox" checked={cfg.aceitaCartao} onChange={e => mudar({ aceitaCartao: e.target.checked })} /> Cartão
            </label>
            <label style={{ display: 'flex', gap: 8, alignItems: 'center' }}>
              <input type="checkbox" checked={cfg.aceitaPix} onChange={e => mudar({ aceitaPix: e.target.checked })} /> Pix
            </label>
          </div>
          <div className={base.field}>
            <span>Máximo de parcelas no cartão, por tipo de cobrança</span>
            <label htmlFor="po-parc-assoc">Taxa de associação (anuidade do período)</label>
            <select id="po-parc-assoc" className={base.input} value={cfg.parcelasAssociacao} onChange={e => mudar({ parcelasAssociacao: Number(e.target.value) })}>
              {parcelas.map(n => <option key={n} value={n}>{n}x</option>)}
            </select>
            <label htmlFor="po-parc-torneio">Taxa de torneio (padrão; cada temporada pode ajustar)</label>
            <select id="po-parc-torneio" className={base.input} value={cfg.parcelasTorneio} onChange={e => mudar({ parcelasTorneio: Number(e.target.value) })}>
              {parcelas.map(n => <option key={n} value={n}>{n}x</option>)}
            </select>
            <label htmlFor="po-parc-custos">Custos finais (padrão; cada temporada pode ajustar)</label>
            <select id="po-parc-custos" className={base.input} value={cfg.parcelasCustosFinais} onChange={e => mudar({ parcelasCustosFinais: Number(e.target.value) })}>
              {parcelas.map(n => <option key={n} value={n}>{n}x</option>)}
            </select>
            <p className={base.dica}>
              Quando um link junta mais de um tipo (por exemplo, associação e torneio na mesma inscrição), vale o menor máximo.
              {cfg.provedor === 'Asaas' && ' No link da Asaas, a página de pagamento abre com o máximo já marcado: quem não trocar paga no máximo.'}
            </p>
          </div>
          <div className={base.field}>
            <label htmlFor="po-dias">Validade padrão do link</label>
            <select id="po-dias" className={base.input} value={cfg.validadePadraoEmDias} onChange={e => mudar({ validadePadraoEmDias: Number(e.target.value) })}>
              {dias.map(n => <option key={n} value={n}>{n} {n === 1 ? 'dia' : 'dias'}</option>)}
            </select>
            <p className={base.dica}>Na taxa de inscrição, vale a menor entre a validade e a data limite da temporada.</p>
          </div>
          <label style={{ display: 'flex', gap: 8, alignItems: 'center', margin: '8px 0' }}>
            <input type="checkbox" checked={cfg.pessoaPodeGerar} onChange={e => mudar({ pessoaPodeGerar: e.target.checked })} />
            A própria pessoa pode gerar o link no site (desmarcado: só a diretoria gera)
          </label>
          <label style={{ display: 'flex', gap: 8, alignItems: 'center', margin: '8px 0' }}>
            <input type="checkbox" checked={cfg.baixaAutomatica} onChange={e => mudar({ baixaAutomatica: e.target.checked })} />
            Dar baixa sozinho quando o pagamento for confirmado (desmarcado: a diretoria registra)
          </label>
        </div>
        <button className={base.btnPrimary} onClick={salvar} disabled={salvando} type="button">{salvando ? 'Salvando...' : 'Gravar a configuração do link'}</button>
      </section>
      {aviso && <div className={base.toast} role="status">{aviso}</div>}
    </>
  );
}
