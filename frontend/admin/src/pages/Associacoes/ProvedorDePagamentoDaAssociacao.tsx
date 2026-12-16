import { useCallback, useEffect, useState } from 'react';
import {
  type ContaDoProvedor, type NomeDoProvedor, type SituacaoDosPagamentos,
  definirProvedorEmUso, obterPagamentos, salvarConta, testarConta,
} from '../../api/pagamentos';
import base from '../Fases/Fases.module.css';

const SEM_PROVEDOR = '';

function situacaoDaConta(c: ContaDoProvedor): { texto: string; ok: boolean } {
  if (!c.salvo) return { texto: 'Não configurado', ok: false };
  if (c.ilegivel) return { texto: 'Digite as chaves de novo', ok: false };
  if (c.testeOk === null) return { texto: 'Salvo, ainda não testado', ok: false };
  if (!c.testeOk) return { texto: 'Falhou no teste', ok: false };
  return c.producao ? { texto: 'Conexão testada', ok: true } : { texto: 'Testado só no simulador', ok: false };
}

const dataBr = (iso: string | null) => (iso ? iso.split('-').reverse().join('/') : '');

/**
 * A conta da associação em cada provedor de link de pagamento e qual deles gera os novos links. O dinheiro cai direto na conta da
 * associação. As chaves ficam criptografadas e nunca voltam para a tela; trocar o provedor em uso não apaga as chaves do outro, porque
 * os links que ainda estão abertos nele continuam sendo acompanhados.
 */
export default function ProvedorDePagamentoDaAssociacao({ associacaoId, aoMudar }: { associacaoId: string; aoMudar: () => void }) {
  const [situ, setSitu] = useState<SituacaoDosPagamentos | null>(null);
  const [erro, setErro] = useState('');
  const [aviso, setAviso] = useState('');
  const [escolha, setEscolha] = useState<string>(SEM_PROVEDOR);
  const [trocando, setTrocando] = useState(false);
  const [perguntar, setPerguntar] = useState(false);
  const [cancelar, setCancelar] = useState(false);

  const carregar = useCallback(async () => {
    try {
      const s = await obterPagamentos(associacaoId);
      setSitu(s);
      setEscolha(s.provedorEscolhido ?? SEM_PROVEDOR);
    } catch (e) { setErro(e instanceof Error ? e.message : 'Não foi possível carregar.'); }
  }, [associacaoId]);

  useEffect(() => { carregar(); }, [carregar]);
  useEffect(() => {
    if (!aviso) return;
    const t = setTimeout(() => setAviso(''), 6000);
    return () => clearTimeout(t);
  }, [aviso]);

  if (!situ) return erro ? <p className={base.erroGlobal} role="alert">{erro}</p> : null;

  const atual = situ.provedores.find(p => p.provedor === situ.provedorEscolhido);
  const alvo = situ.provedores.find(p => p.provedor === escolha);
  const abertosNoAtual = atual?.linksAbertos ?? 0;
  const mudou = escolha !== (situ.provedorEscolhido ?? SEM_PROVEDOR);
  const semConta = escolha !== SEM_PROVEDOR && !alvo?.salvo;

  async function trocar(cancelarLinks: boolean) {
    setTrocando(true);
    setErro('');
    try {
      const r = await definirProvedorEmUso(associacaoId, escolha === SEM_PROVEDOR ? null : (escolha as NomeDoProvedor), cancelarLinks);
      setPerguntar(false);
      setAviso(
        r.linksCancelados > 0 || r.linksQueNaoCancelaram > 0
          ? `Provedor trocado. ${r.linksCancelados} link(s) cancelado(s)` + (r.linksQueNaoCancelaram > 0 ? `; ${r.linksQueNaoCancelaram} não puderam ser cancelados e vencem sozinhos.` : '.')
          : 'Provedor trocado.');
      await carregar();
      aoMudar();
    } catch (e) { setErro(e instanceof Error ? e.message : 'Não foi possível trocar.'); }
    finally { setTrocando(false); }
  }

  function aplicar() {
    if (!mudou || semConta) return;
    if (abertosNoAtual > 0) { setCancelar(false); setPerguntar(true); } else void trocar(false);
  }

  return (
    <>
      <h2 className={base.titulo} style={{ fontSize: 18, marginTop: 24 }}>Provedor de pagamento (conta da associação)</h2>
      <p className={base.sub}>
        Cada associação recebe na própria conta, na Rede ou na Stone. As chaves ficam guardadas criptografadas e não voltam para a tela.
      </p>
      {!situ.protecaoDisponivel && (
        <p className={base.erroGlobal} role="alert">
          O servidor ainda não tem a chave de proteção de segredos (SEGREDOS_CHAVE). Peça a quem administra o servidor: sem ela não dá para guardar as chaves.
        </p>
      )}
      {situ.ambienteDeTestes && !situ.provedorEscolhido && (
        <p className={base.info}>Este é um ambiente de testes: sem provedor escolhido, os links saem pelo provedor de mentira.</p>
      )}
      {erro && <p className={base.erroGlobal} role="alert">{erro}</p>}

      <section className={base.card}>
        <div className={base.field}>
          <label htmlFor="pv-uso">Provedor em uso <small>(gera os novos links)</small></label>
          <select id="pv-uso" className={base.select} value={escolha} onChange={e => { setEscolha(e.target.value); setErro(''); }}>
            {situ.provedores.map(p => <option key={p.provedor} value={p.provedor}>{p.rotulo}</option>)}
            <option value={SEM_PROVEDOR}>Nenhum (desligar o pagamento online)</option>
          </select>
        </div>
        {semConta && <p className={base.fieldErro}>Salve as chaves deste provedor abaixo antes de usá-lo.</p>}
        {!semConta && mudou && alvo && situacaoDaConta(alvo).ok === false && alvo.salvo && (
          <p className={base.dica}>{alvo.producao ? 'Teste a conexão deste provedor antes de usá-lo.' : 'Este provedor só foi configurado no simulador: o dinheiro não é de verdade. Para valer, use o ambiente Produção e teste a conexão.'}</p>
        )}
        {mudou && escolha === SEM_PROVEDOR && (
          <p className={base.dica}>Sem provedor, ninguém mais gera link de pagamento. Os links abertos continuam valendo e sendo acompanhados.</p>
        )}
        <button className={base.btnPrimary} type="button" onClick={aplicar} disabled={!mudou || semConta || trocando}>
          {trocando ? 'Trocando...' : 'Usar este provedor'}
        </button>
      </section>

      <div style={{ display: 'grid', gridTemplateColumns: 'repeat(auto-fit, minmax(320px, 1fr))', gap: 14 }}>
        {situ.provedores.map(c => (
          <CartaoDoProvedor key={c.provedor} conta={c} emUso={c.provedor === situ.provedorEmUso} bloqueado={!situ.protecaoDisponivel}
            associacaoId={associacaoId} aoMudar={async m => { setAviso(m); await carregar(); aoMudar(); }} />
        ))}
      </div>

      {perguntar && (
        <div className={base.overlay} role="presentation">
          <div className={base.modal} role="dialog" aria-modal="true" aria-labelledby="pv-troca-t">
            <div className={base.modalTitulo} id="pv-troca-t">Trocar para {alvo ? alvo.rotulo : 'nenhum provedor'}?</div>
            <p className={base.modalTexto}>
              Há {abertosNoAtual} link{abertosNoAtual > 1 ? 's' : ''} aberto{abertosNoAtual > 1 ? 's' : ''} na {atual?.rotulo}
              {atual?.ultimoVencimento ? ` (o último vence em ${dataBr(atual.ultimoVencimento)})` : ''}. O que fazer com {abertosNoAtual > 1 ? 'eles' : 'ele'}?
            </p>
            <label style={{ display: 'flex', gap: 8, alignItems: 'flex-start', marginBottom: 10 }}>
              <input type="radio" name="pv-acao" checked={!cancelar} onChange={() => setCancelar(false)} />
              <span><b>Deixar vencerem sozinhos (recomendado)</b><br /><small>Quem já recebeu o link ainda consegue pagar. O sistema segue acompanhando na {atual?.rotulo} até o último vencer.</small></span>
            </label>
            <label style={{ display: 'flex', gap: 8, alignItems: 'flex-start' }}>
              <input type="radio" name="pv-acao" checked={cancelar} onChange={() => setCancelar(true)} />
              <span><b>Cancelar agora</b><br /><small>Os links deixam de funcionar. Quem deve pode gerar um novo, já pelo provedor escolhido.</small></span>
            </label>
            <div className={base.modalFooter}>
              <button className={base.btnSecondary} type="button" onClick={() => setPerguntar(false)} disabled={trocando}>Voltar</button>
              <button className={base.btnPrimary} type="button" onClick={() => trocar(cancelar)} disabled={trocando}>{trocando ? 'Trocando...' : 'Trocar'}</button>
            </div>
          </div>
        </div>
      )}
      {aviso && <div className={base.toast} role="status">{aviso}</div>}
    </>
  );
}

function CartaoDoProvedor({ conta, emUso, bloqueado, associacaoId, aoMudar }: {
  conta: ContaDoProvedor; emUso: boolean; bloqueado: boolean; associacaoId: string; aoMudar: (mensagem: string) => Promise<void>;
}) {
  const ehRede = conta.provedor === 'Rede';
  const [producao, setProducao] = useState(conta.producao);
  const [clientId, setClientId] = useState('');
  const [clientSecret, setClientSecret] = useState('');
  const [pv, setPv] = useState(conta.pv ?? '');
  const [chave, setChave] = useState('');
  const [descritor, setDescritor] = useState(conta.descritorNaFatura ?? '');
  const [ocupado, setOcupado] = useState<'salvar' | 'testar' | null>(null);
  const [erro, setErro] = useState('');
  const [resultado, setResultado] = useState('');

  const sujo = producao !== conta.producao || clientId !== '' || clientSecret !== '' || chave !== ''
    || (ehRede ? pv !== (conta.pv ?? '') : descritor !== (conta.descritorNaFatura ?? ''));
  const sit = situacaoDaConta(conta);
  const dica = (valor: string | null) => (conta.salvo && valor ? `Salvo: ${valor} (deixe em branco para manter)` : '');

  async function salvar() {
    setOcupado('salvar'); setErro(''); setResultado('');
    try {
      await salvarConta(associacaoId, conta.provedor, ehRede
        ? { producao, clientId, clientSecret, pv }
        : { producao, chaveSecreta: chave, descritorNaFatura: descritor });
      setClientId(''); setClientSecret(''); setChave('');
      await aoMudar(`Chaves da ${conta.rotulo} salvas. Agora teste a conexão.`);
    } catch (e) { setErro(e instanceof Error ? e.message : 'Não foi possível salvar.'); }
    finally { setOcupado(null); }
  }

  async function testar() {
    setOcupado('testar'); setErro(''); setResultado('');
    try {
      const r = await testarConta(associacaoId, conta.provedor);
      if (r.ok) setResultado(r.producao ? 'A conexão funcionou.' : 'A conexão funcionou (no simulador).');
      else setErro(r.erro ?? 'A conexão falhou.');
      await aoMudar(r.ok ? 'Conexão testada.' : 'O teste de conexão falhou.');
    } catch (e) { setErro(e instanceof Error ? e.message : 'Não foi possível testar.'); }
    finally { setOcupado(null); }
  }

  return (
    <section className={base.card} style={emUso ? { borderColor: 'var(--accent)', borderWidth: 2 } : undefined} aria-label={conta.rotulo}>
      <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center', gap: 8, marginBottom: 6 }}>
        <strong>{conta.rotulo}</strong>
        <span className={base.chip} style={sit.ok ? { background: 'var(--pill-active-bg)', color: 'var(--pill-active-text)' } : undefined}>{sit.texto}</span>
      </div>
      <p className={base.meta} style={{ marginTop: 0 }}>{emUso ? 'Em uso: gera os novos links.' : 'Guardado, mas não gera novos links.'}</p>
      {conta.linksAbertos > 0 && <p className={base.dica}>{conta.linksAbertos} link{conta.linksAbertos > 1 ? 's' : ''} aberto{conta.linksAbertos > 1 ? 's' : ''} aqui (o último vence em {dataBr(conta.ultimoVencimento)}). Mantenha as chaves enquanto houver links abertos.</p>}
      {conta.testeOk === false && conta.testeErro && <p className={base.fieldErro}>{conta.testeErro}</p>}

      {ehRede ? (
        <>
          <div className={base.field}>
            <label htmlFor={`rd-id-${conta.provedor}`}>Client ID</label>
            <input id={`rd-id-${conta.provedor}`} className={base.input} autoComplete="off" value={clientId} onChange={e => setClientId(e.target.value)} placeholder={dica(conta.clientId)} />
          </div>
          <div className={base.field}>
            <label htmlFor={`rd-sec-${conta.provedor}`}>Client secret</label>
            <input id={`rd-sec-${conta.provedor}`} className={base.input} type="password" autoComplete="new-password" value={clientSecret} onChange={e => setClientSecret(e.target.value)} placeholder={dica(conta.clientSecret)} />
          </div>
          <div className={base.field}>
            <label htmlFor={`rd-pv-${conta.provedor}`}>PV (número de filiação)</label>
            <input id={`rd-pv-${conta.provedor}`} className={base.input} inputMode="numeric" value={pv} onChange={e => setPv(e.target.value)} />
          </div>
        </>
      ) : (
        <>
          <div className={base.field}>
            <label htmlFor={`st-chave-${conta.provedor}`}>Chave secreta</label>
            <input id={`st-chave-${conta.provedor}`} className={base.input} type="password" autoComplete="new-password" value={chave} onChange={e => setChave(e.target.value)} placeholder={dica(conta.chaveSecreta)} />
            <p className={base.dica}>No simulador a chave começa com sk_test_.</p>
          </div>
          <div className={base.field}>
            <label htmlFor={`st-desc-${conta.provedor}`}>Texto na fatura do cartão <small>(até 13 letras, opcional)</small></label>
            <input id={`st-desc-${conta.provedor}`} className={base.input} maxLength={13} value={descritor} onChange={e => setDescritor(e.target.value)} />
          </div>
        </>
      )}
      <div className={base.field}>
        <label htmlFor={`amb-${conta.provedor}`}>Ambiente</label>
        <select id={`amb-${conta.provedor}`} className={base.select} value={producao ? 'p' : 's'} onChange={e => setProducao(e.target.value === 'p')}>
          <option value="s">Simulador (testes, sem dinheiro de verdade)</option>
          <option value="p">Produção (dinheiro de verdade)</option>
        </select>
      </div>

      {erro && <p className={base.fieldErro} role="alert">{erro}</p>}
      {resultado && <p className={base.dica} role="status">{resultado}</p>}
      <div style={{ display: 'flex', gap: 8, marginTop: 10, flexWrap: 'wrap' }}>
        <button className={base.btnPrimary} type="button" onClick={salvar} disabled={bloqueado || !sujo || ocupado !== null}>{ocupado === 'salvar' ? 'Salvando...' : 'Salvar chaves'}</button>
        <button className={base.btnSecondary} type="button" onClick={testar} disabled={bloqueado || !conta.salvo || sujo || ocupado !== null}
          title={sujo ? 'Salve as chaves antes de testar' : undefined}>{ocupado === 'testar' ? 'Testando...' : 'Testar conexão'}</button>
      </div>
    </section>
  );
}
