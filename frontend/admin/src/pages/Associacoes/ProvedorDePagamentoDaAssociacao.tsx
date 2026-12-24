import { useCallback, useEffect, useState } from 'react';
import {
  type AmbienteDoProvedor, type ContaDoProvedor, type NomeDoProvedor, type SituacaoDosPagamentos,
  cancelarLinksAbertos, definirProvedorEmUso, obterPagamentos, obterWebhookDaAsaas, salvarConta, testarConta,
} from '../../api/pagamentos';
import base from '../Fases/Fases.module.css';

const SEM_PROVEDOR = '';
const nomeDoAmbiente = (producao: boolean) => (producao ? 'Produção' : 'Simulador');

function situacaoDoAmbiente(a: AmbienteDoProvedor): { texto: string; ok: boolean } {
  if (!a.salvo) return { texto: 'Não configurado', ok: false };
  if (a.ilegivel) return { texto: 'Digite as chaves de novo', ok: false };
  if (a.testeOk === null) return { texto: 'Salvo, ainda não testado', ok: false };
  if (!a.testeOk) return { texto: 'Falhou no teste', ok: false };
  return { texto: 'Conexão testada', ok: true };
}

const dataBr = (iso: string | null) => (iso ? iso.split('-').reverse().join('/') : '');
const ambienteDe = (c: ContaDoProvedor | undefined, producao: boolean) => c?.ambientes.find(a => a.producao === producao);

/**
 * A conta da associação em cada provedor de link de pagamento, com as chaves do simulador e as de produção guardadas juntas, e qual
 * provedor e ambiente gera os novos links. O dinheiro cai direto na conta da associação. As chaves ficam criptografadas e nunca voltam
 * para a tela; trocar o que está em uso não apaga nenhum conjunto, porque os links abertos continuam sendo acompanhados no provedor
 * e no ambiente em que nasceram.
 */
export default function ProvedorDePagamentoDaAssociacao({ associacaoId, aoMudar }: { associacaoId: string; aoMudar: () => void }) {
  const [situ, setSitu] = useState<SituacaoDosPagamentos | null>(null);
  const [erro, setErro] = useState('');
  const [aviso, setAviso] = useState('');
  const [escolha, setEscolha] = useState<string>(SEM_PROVEDOR);
  const [producao, setProducao] = useState(false);
  const [trocando, setTrocando] = useState(false);
  const [perguntar, setPerguntar] = useState(false);
  const [cancelar, setCancelar] = useState(false);
  const [entendi, setEntendi] = useState(false);

  const carregar = useCallback(async () => {
    try {
      const s = await obterPagamentos(associacaoId);
      setSitu(s);
      setEscolha(s.provedorEscolhido ?? SEM_PROVEDOR);
      setProducao(s.provedorEscolhido ? s.producaoEscolhida : false);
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
  const ambAtual = ambienteDe(atual, situ.producaoEscolhida);
  const alvo = situ.provedores.find(p => p.provedor === escolha);
  const ambAlvo = ambienteDe(alvo, producao);
  const abertosNoAtual = ambAtual?.linksAbertos ?? 0;
  const mudou = escolha !== (situ.provedorEscolhido ?? SEM_PROVEDOR) || (escolha !== SEM_PROVEDOR && producao !== situ.producaoEscolhida);
  const semChaves = escolha !== SEM_PROVEDOR && !ambAlvo?.salvo;
  const semTeste = escolha !== SEM_PROVEDOR && !!ambAlvo?.salvo && ambAlvo.testeOk !== true;
  const ligaProducao = escolha !== SEM_PROVEDOR && producao && mudou;

  async function trocar(cancelarLinks: boolean) {
    setTrocando(true);
    setErro('');
    try {
      const r = await definirProvedorEmUso(associacaoId, escolha === SEM_PROVEDOR ? null : (escolha as NomeDoProvedor), producao, cancelarLinks);
      setPerguntar(false);
      setAviso(
        r.linksCancelados > 0 || r.linksQueNaoCancelaram > 0
          ? `Troca feita. ${r.linksCancelados} link(s) cancelado(s)` + (r.linksQueNaoCancelaram > 0 ? `; ${r.linksQueNaoCancelaram} não puderam ser cancelados e vencem sozinhos.` : '.')
          : 'Troca feita.');
      await carregar();
      aoMudar();
    } catch (e) { setErro(e instanceof Error ? e.message : 'Não foi possível trocar.'); }
    finally { setTrocando(false); }
  }

  function aplicar() {
    if (!mudou || semChaves || semTeste) return;
    if (abertosNoAtual > 0 || ligaProducao) { setCancelar(false); setEntendi(false); setPerguntar(true); } else void trocar(false);
  }

  async function cancelarDoAmbiente(c: ContaDoProvedor, a: AmbienteDoProvedor) {
    setErro('');
    try {
      const r = await cancelarLinksAbertos(associacaoId, c.provedor, a.producao);
      setAviso(`${r.linksCancelados} link(s) cancelado(s)` + (r.linksQueNaoCancelaram > 0 ? `; ${r.linksQueNaoCancelaram} não puderam ser cancelados e vencem sozinhos.` : '.'));
      await carregar();
      aoMudar();
    } catch (e) { setErro(e instanceof Error ? e.message : 'Não foi possível cancelar.'); }
  }

  const emUsoAgora = (p: ContaDoProvedor, a: AmbienteDoProvedor) => p.provedor === situ.provedorEmUso && a.producao === situ.producaoEmUso;
  const abertos = situ.provedores.flatMap(p => p.ambientes.filter(a => a.linksAbertos > 0).map(a => ({ p, a })));

  return (
    <>
      <h2 className={base.titulo} style={{ fontSize: 18, marginTop: 24 }}>Provedor de pagamento (conta da associação)</h2>
      <p className={base.sub}>
        Cada associação recebe na própria conta, na Rede, na Stone ou na Asaas. Cada provedor guarda as chaves do <b>simulador</b> e as de <b>produção</b>
        separadas: dá para alternar sem digitar de novo. As chaves ficam criptografadas e não voltam para a tela.
      </p>
      {!situ.protecaoDisponivel && (
        <p className={base.erroGlobal} role="alert">
          A guarda segura das chaves ainda não foi habilitada no servidor, então não é possível salvar chaves agora. Fale com o suporte do sistema.
        </p>
      )}
      {situ.ambienteDeTestes && !situ.provedorEscolhido && (
        <p className={base.info}>Este é um ambiente de testes: sem provedor escolhido, os links saem pelo provedor de mentira.</p>
      )}
      {erro && <p className={base.erroGlobal} role="alert">{erro}</p>}

      <section className={base.card} aria-label="Em uso agora">
        <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center', gap: 8, marginBottom: 6 }}>
          <strong>Em uso agora</strong>
          {situ.provedorEmUso && atual
            ? <span className={base.chip} style={situ.producaoEmUso ? { background: 'var(--bad-bg, #fde8e8)', color: 'var(--bad, #b42318)' } : undefined}>{atual.rotulo} · {nomeDoAmbiente(situ.producaoEmUso)}</span>
            : <span className={base.chip}>Nenhum</span>}
        </div>
        <p className={base.meta} style={{ marginTop: 0 }}>
          Os novos links saem pelo provedor e ambiente escolhidos. Os links que já existem continuam sendo acompanhados no provedor e no ambiente em que nasceram.
        </p>
        <div style={{ display: 'flex', gap: 10, flexWrap: 'wrap' }}>
          <div className={base.field} style={{ minWidth: 220 }}>
            <label htmlFor="pv-uso">Provedor em uso <small>(gera os novos links)</small></label>
            <select id="pv-uso" className={base.select} value={escolha} onChange={e => { setEscolha(e.target.value); setErro(''); }}>
              {situ.provedores.map(p => <option key={p.provedor} value={p.provedor}>{p.rotulo}</option>)}
              <option value={SEM_PROVEDOR}>Nenhum (desligar o pagamento online)</option>
            </select>
          </div>
          <div className={base.field} style={{ minWidth: 260 }}>
            <label htmlFor="pv-amb">Ambiente em uso</label>
            <select id="pv-amb" className={base.select} value={producao ? 'p' : 's'} disabled={escolha === SEM_PROVEDOR} onChange={e => { setProducao(e.target.value === 'p'); setErro(''); }}>
              <option value="s">Simulador (testes)</option>
              <option value="p">Produção (dinheiro de verdade)</option>
            </select>
          </div>
        </div>
        {semChaves && <p className={base.fieldErro}>Salve as chaves de {nomeDoAmbiente(producao).toLowerCase()} da {alvo?.rotulo} abaixo antes de usar.</p>}
        {semTeste && mudou && <p className={base.dica}>Teste a conexão de {nomeDoAmbiente(producao).toLowerCase()} da {alvo?.rotulo} abaixo antes de usar.</p>}
        {!semChaves && !semTeste && ligaProducao && <p className={base.dica}>Produção: os links cobram de verdade. Será pedida uma confirmação.</p>}
        {mudou && escolha === SEM_PROVEDOR && (
          <p className={base.dica}>Sem provedor, ninguém mais gera link de pagamento. Os links abertos continuam valendo e sendo acompanhados.</p>
        )}
        <button className={base.btnPrimary} type="button" onClick={aplicar} disabled={!mudou || semChaves || semTeste || trocando}>
          {trocando ? 'Trocando...' : 'Usar este provedor'}
        </button>
      </section>

      <p className={base.info}>
        <b>Asaas: só cartão de crédito.</b> O sistema gera um link de pagamento para cada cobrança e a pessoa paga no cartão, na página da Asaas. O Pix continua direto com a associação,
        sem passar pela Asaas. A página da Asaas abre com o <b>máximo de parcelas já marcado</b> (o teto de cada tipo, definido no pagamento online da associação), e o dinheiro das parcelas cai mês a mês na conta.
      </p>
      <div style={{ display: 'grid', gridTemplateColumns: 'repeat(auto-fit, minmax(340px, 1fr))', gap: 14 }}>
        {situ.provedores.map(c => (
          <section key={c.provedor} className={base.card} aria-label={c.rotulo}>
            <strong>{c.rotulo}</strong>
            {c.ambientes.map(a => (
              <BlocoDoAmbiente key={String(a.producao)} conta={c} ambiente={a} emUso={emUsoAgora(c, a)} bloqueado={!situ.protecaoDisponivel}
                associacaoId={associacaoId} aoMudar={async m => { setAviso(m); await carregar(); aoMudar(); }} />
            ))}
          </section>
        ))}
      </div>

      <section className={base.card} aria-label="Links abertos">
        <strong>Links abertos</strong>
        {abertos.length === 0 ? <p className={base.meta}>Nenhum link aberto.</p> : (
          <table style={{ width: '100%', borderCollapse: 'collapse', fontSize: 13, marginTop: 8 }}>
            <thead><tr style={{ textAlign: 'left', color: 'var(--text-secondary)' }}><th>Provedor</th><th>Ambiente</th><th>Links abertos</th><th>Vence o último em</th><th /></tr></thead>
            <tbody>
              {abertos.map(({ p, a }) => (
                <tr key={`${p.provedor}-${a.producao}`} style={{ borderTop: '1px solid var(--border)' }}>
                  <td>{p.rotulo}</td><td>{nomeDoAmbiente(a.producao)}</td><td>{a.linksAbertos}</td><td>{dataBr(a.ultimoVencimento)}</td>
                  <td>{!emUsoAgora(p, a) && <button className={base.btnSecondary} type="button" onClick={() => cancelarDoAmbiente(p, a)}>Cancelar estes links</button>}</td>
                </tr>
              ))}
            </tbody>
          </table>
        )}
      </section>

      {perguntar && (
        <div className={base.overlay} role="presentation">
          <div className={base.modal} role="dialog" aria-modal="true" aria-labelledby="pv-troca-t">
            <div className={base.modalTitulo} id="pv-troca-t">Trocar para {alvo ? `${alvo.rotulo} · ${nomeDoAmbiente(producao)}` : 'nenhum provedor'}?</div>
            {abertosNoAtual > 0 && (
              <>
                <p className={base.modalTexto}>
                  Há {abertosNoAtual} link{abertosNoAtual > 1 ? 's' : ''} aberto{abertosNoAtual > 1 ? 's' : ''} na {atual?.rotulo} ({nomeDoAmbiente(situ.producaoEscolhida)})
                  {ambAtual?.ultimoVencimento ? ` (o último vence em ${dataBr(ambAtual.ultimoVencimento)})` : ''}. O que fazer com {abertosNoAtual > 1 ? 'eles' : 'ele'}?
                </p>
                <label style={{ display: 'flex', gap: 8, alignItems: 'flex-start', marginBottom: 10 }}>
                  <input type="radio" name="pv-acao" checked={!cancelar} onChange={() => setCancelar(false)} />
                  <span><b>Deixar vencerem sozinhos (recomendado)</b><br /><small>Quem já recebeu o link ainda consegue pagar. O sistema segue acompanhando no provedor e ambiente de origem até o último vencer.</small></span>
                </label>
                <label style={{ display: 'flex', gap: 8, alignItems: 'flex-start' }}>
                  <input type="radio" name="pv-acao" checked={cancelar} onChange={() => setCancelar(true)} />
                  <span><b>Cancelar agora</b><br /><small>Os links deixam de funcionar. Quem deve pode gerar um novo, já pelo provedor escolhido.</small></span>
                </label>
              </>
            )}
            {ligaProducao && (
              <div className={base.erroGlobal} style={{ marginTop: 10 }}>
                <b>A partir daqui os links cobram de verdade.</b> Cartões serão cobrados e o dinheiro cai na conta da associação.
                <label style={{ display: 'flex', gap: 8, alignItems: 'center', marginTop: 8 }}>
                  <input type="checkbox" checked={entendi} onChange={e => setEntendi(e.target.checked)} /> Entendi, quero usar a produção
                </label>
              </div>
            )}
            <div className={base.modalFooter}>
              <button className={base.btnSecondary} type="button" onClick={() => setPerguntar(false)} disabled={trocando}>Voltar</button>
              <button className={base.btnPrimary} type="button" onClick={() => trocar(cancelar)} disabled={trocando || (ligaProducao && !entendi)}>{trocando ? 'Trocando...' : 'Trocar'}</button>
            </div>
          </div>
        </div>
      )}
      {aviso && <div className={base.toast} role="status">{aviso}</div>}
    </>
  );
}

function BlocoDoAmbiente({ conta, ambiente, emUso, bloqueado, associacaoId, aoMudar }: {
  conta: ContaDoProvedor; ambiente: AmbienteDoProvedor; emUso: boolean; bloqueado: boolean; associacaoId: string; aoMudar: (mensagem: string) => Promise<void>;
}) {
  const ehRede = conta.provedor === 'Rede';
  const ehAsaas = conta.provedor === 'Asaas';
  const producao = ambiente.producao;
  const nome = nomeDoAmbiente(producao);
  const sufixo = `${conta.provedor}-${producao ? 'p' : 's'}`;
  const [clientId, setClientId] = useState('');
  const [clientSecret, setClientSecret] = useState('');
  const [pv, setPv] = useState(ambiente.pv ?? '');
  const [chave, setChave] = useState('');
  const [descritor, setDescritor] = useState(ambiente.descritorNaFatura ?? '');
  const [ocupado, setOcupado] = useState<'salvar' | 'testar' | null>(null);
  const [erro, setErro] = useState('');
  const [resultado, setResultado] = useState('');

  const sujo = clientId !== '' || clientSecret !== '' || chave !== ''
    || (ehRede ? pv !== (ambiente.pv ?? '') : !ehAsaas && descritor !== (ambiente.descritorNaFatura ?? ''));
  const sit = situacaoDoAmbiente(ambiente);
  const dica = (valor: string | null) => (ambiente.salvo && valor ? `Salvo: ${valor} (deixe em branco para manter)` : '');

  async function salvar() {
    setOcupado('salvar'); setErro(''); setResultado('');
    try {
      await salvarConta(associacaoId, conta.provedor, ehRede
        ? { producao, clientId, clientSecret, pv }
        : ehAsaas ? { producao, chaveDeApi: chave } : { producao, chaveSecreta: chave, descritorNaFatura: descritor });
      setClientId(''); setClientSecret(''); setChave('');
      await aoMudar(`Chaves da ${conta.rotulo} (${nome.toLowerCase()}) salvas. Agora teste a conexão.`);
    } catch (e) { setErro(e instanceof Error ? e.message : 'Não foi possível salvar.'); }
    finally { setOcupado(null); }
  }

  async function testar() {
    setOcupado('testar'); setErro(''); setResultado('');
    try {
      const r = await testarConta(associacaoId, conta.provedor, producao);
      if (r.ok) setResultado('A conexão funcionou.');
      else setErro(r.erro ?? 'A conexão falhou.');
      await aoMudar(r.ok ? 'Conexão testada.' : 'O teste de conexão falhou.');
    } catch (e) { setErro(e instanceof Error ? e.message : 'Não foi possível testar.'); }
    finally { setOcupado(null); }
  }

  return (
    <div role="group" aria-label={`${conta.rotulo} — ${nome}`}
      style={{ border: `${emUso ? 2 : 1}px solid ${emUso ? 'var(--accent)' : 'var(--border)'}`, borderRadius: 8, padding: 10, marginTop: 10 }}>
      <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center', gap: 8, marginBottom: 6 }}>
        <strong style={{ fontSize: 13 }}>{nome}{emUso ? ' · em uso' : ''}</strong>
        <span className={base.chip} style={sit.ok ? { background: 'var(--pill-active-bg)', color: 'var(--pill-active-text)' } : undefined}>{sit.texto}</span>
      </div>
      {ambiente.linksAbertos > 0 && (
        <p className={base.dica}>{ambiente.linksAbertos} link{ambiente.linksAbertos > 1 ? 's' : ''} aberto{ambiente.linksAbertos > 1 ? 's' : ''} aqui (o último vence em {dataBr(ambiente.ultimoVencimento)}). Mantenha as chaves enquanto houver links abertos.</p>
      )}
      {ambiente.testeOk === false && ambiente.testeErro && <p className={base.fieldErro}>{ambiente.testeErro}</p>}

      {ehRede ? (
        <>
          <div className={base.field}>
            <label htmlFor={`rd-id-${sufixo}`}>Client ID <small>({nome.toLowerCase()})</small></label>
            <input id={`rd-id-${sufixo}`} className={base.input} autoComplete="off" value={clientId} onChange={e => setClientId(e.target.value)} placeholder={dica(ambiente.clientId)} />
          </div>
          <div className={base.field}>
            <label htmlFor={`rd-sec-${sufixo}`}>Client secret <small>({nome.toLowerCase()})</small></label>
            <input id={`rd-sec-${sufixo}`} className={base.input} type="password" autoComplete="new-password" value={clientSecret} onChange={e => setClientSecret(e.target.value)} placeholder={dica(ambiente.clientSecret)} />
          </div>
          <div className={base.field}>
            <label htmlFor={`rd-pv-${sufixo}`}>PV (número de filiação) <small>({nome.toLowerCase()})</small></label>
            <input id={`rd-pv-${sufixo}`} className={base.input} inputMode="numeric" value={pv} onChange={e => setPv(e.target.value)} />
          </div>
        </>
      ) : ehAsaas ? (
        <>
          <div className={base.field}>
            <label htmlFor={`as-chave-${sufixo}`}>Chave de API <small>({nome.toLowerCase()})</small></label>
            <input id={`as-chave-${sufixo}`} className={base.input} type="password" autoComplete="new-password" value={chave} onChange={e => setChave(e.target.value)} placeholder={dica(ambiente.chaveDeApi)} />
            <p className={base.dica}>{producao ? 'Em produção a chave começa com $aact_prod_.' : 'No simulador a chave começa com $aact_hmlg_.'} Permissões necessárias: links de pagamento e cobranças (consulta e estorno). A Asaas desativa a chave depois de 3 meses sem uso.</p>
          </div>
          <AvisosDaAsaas associacaoId={associacaoId} producao={producao} nome={nome} salvo={ambiente.salvo} ilegivel={ambiente.ilegivel} />
        </>
      ) : (
        <>
          <div className={base.field}>
            <label htmlFor={`st-chave-${sufixo}`}>Chave secreta <small>({nome.toLowerCase()})</small></label>
            <input id={`st-chave-${sufixo}`} className={base.input} type="password" autoComplete="new-password" value={chave} onChange={e => setChave(e.target.value)} placeholder={dica(ambiente.chaveSecreta)} />
            <p className={base.dica}>{producao ? 'Em produção a chave começa com sk_.' : 'No simulador a chave começa com sk_test_.'}</p>
          </div>
          <div className={base.field}>
            <label htmlFor={`st-desc-${sufixo}`}>Texto na fatura do cartão <small>(até 13 letras, opcional)</small></label>
            <input id={`st-desc-${sufixo}`} className={base.input} maxLength={13} value={descritor} onChange={e => setDescritor(e.target.value)} />
          </div>
        </>
      )}

      {erro && <p className={base.fieldErro} role="alert">{erro}</p>}
      {resultado && <p className={base.dica} role="status">{resultado}</p>}
      <div style={{ display: 'flex', gap: 8, marginTop: 10, flexWrap: 'wrap' }}>
        <button className={base.btnPrimary} type="button" onClick={salvar} disabled={bloqueado || !sujo || ocupado !== null}>{ocupado === 'salvar' ? 'Salvando...' : 'Salvar chaves'}</button>
        <button className={base.btnSecondary} type="button" onClick={testar} disabled={bloqueado || !ambiente.salvo || sujo || ocupado !== null}
          title={sujo ? 'Salve as chaves antes de testar' : undefined}>{ocupado === 'testar' ? 'Testando...' : 'Testar conexão'}</button>
      </div>
    </div>
  );
}

/**
 * Endereço e token que a diretoria cola em Integrações > Webhooks, no painel da Asaas do mesmo ambiente (simulador e produção são contas separadas,
 * cada uma com o seu token). É por esse aviso que o cartão aprovado vira baixa sozinho. O token é segredo e cada consulta é auditada: por isso os
 * dados só são buscados quando a pessoa pede, e o token fica oculto até ela mostrar ou copiar.
 */
function AvisosDaAsaas({ associacaoId, producao, nome, salvo, ilegivel }: { associacaoId: string; producao: boolean; nome: string; salvo: boolean; ilegivel: boolean }) {
  const [dados, setDados] = useState<{ url: string; token: string } | null>(null);
  const [mostrar, setMostrar] = useState(false);
  const [buscando, setBuscando] = useState(false);
  const [erro, setErro] = useState('');
  const [copiado, setCopiado] = useState('');
  const sufixo = producao ? 'p' : 's';
  const liberado = salvo && !ilegivel;

  async function buscar() {
    setBuscando(true); setErro('');
    try { setDados(await obterWebhookDaAsaas(associacaoId, producao)); }
    catch (e) { setErro(e instanceof Error ? e.message : 'Não foi possível buscar os dados dos avisos.'); }
    finally { setBuscando(false); }
  }

  async function copiar(qual: 'url' | 'token') {
    if (!dados) return;
    try { await navigator.clipboard.writeText(qual === 'url' ? dados.url : dados.token); setCopiado(qual === 'url' ? 'Endereço copiado.' : 'Token copiado.'); }
    catch { setCopiado('Não foi possível copiar: selecione o texto e copie à mão.'); }
  }

  return (
    <div role="group" aria-label={`Avisos de pagamento da Asaas — ${nome}`} style={{ border: '1px solid var(--border)', borderRadius: 8, padding: 10, marginTop: 8 }}>
      <strong style={{ fontSize: 13 }}>Avisos de pagamento (webhook) · {nome}</strong>
      <p className={base.dica}>
        É por aqui que a Asaas avisa o sistema que o cartão foi aprovado, para dar baixa sozinho. Cole o endereço e o token em <b>Integrações › Webhooks</b> do painel da Asaas
        de <b>{nome.toLowerCase()}</b> (o do simulador e o de produção são contas separadas, cada uma com o seu token), em <b>Cobranças</b>, marcando os eventos de pagamento confirmado, recusado e estornado.
      </p>
      {!liberado && <p className={base.dica}>{ilegivel ? 'Digite a chave de API de novo para liberar os dados dos avisos.' : 'Os dados dos avisos aparecem depois de salvar a chave de API.'}</p>}
      {liberado && !dados && (
        <button className={base.btnSecondary} type="button" onClick={buscar} disabled={buscando}>{buscando ? 'Buscando...' : 'Mostrar endereço e token dos avisos'}</button>
      )}
      {dados && (
        <>
          <div className={base.field}>
            <label htmlFor={`as-url-${sufixo}`}>Endereço (URL)</label>
            <div style={{ display: 'flex', gap: 6 }}>
              <input id={`as-url-${sufixo}`} className={base.input} readOnly value={dados.url} />
              <button className={base.btnSecondary} type="button" onClick={() => copiar('url')}>Copiar</button>
            </div>
          </div>
          <div className={base.field}>
            <label htmlFor={`as-token-${sufixo}`}>Token de autenticação <small>(segredo)</small></label>
            <div style={{ display: 'flex', gap: 6 }}>
              <input id={`as-token-${sufixo}`} className={base.input} readOnly type={mostrar ? 'text' : 'password'} value={dados.token} autoComplete="off" />
              <button className={base.btnSecondary} type="button" onClick={() => setMostrar(m => !m)}>{mostrar ? 'Ocultar' : 'Mostrar'}</button>
              <button className={base.btnSecondary} type="button" onClick={() => copiar('token')}>Copiar</button>
            </div>
          </div>
          <p className={base.dica}>Cada consulta do token fica registrada na auditoria. Salvar outra chave de API <b>não troca</b> o token.</p>
          {copiado && <p className={base.dica} role="status">{copiado}</p>}
        </>
      )}
      {erro && <p className={base.fieldErro} role="alert">{erro}</p>}
    </div>
  );
}
