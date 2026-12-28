import { useCallback, useEffect, useRef, useState } from 'react';
import { useNavigate, useParams } from 'react-router-dom';
import { obterAssociacao } from '../../api/associacoes';
import {
  type AnaliseDeContatos, type CampanhaDados, type CampanhaResumo, type DestinoDoConvite, type PublicoMailchimp,
  type Destinatario, type PeriodoDoCruzamento, type SituacaoDepoisDoClique, type ResultadoEnvioDeContatos, type SituacaoDoDestinatario, type SituacaoMailing,
  analisarContatos, dispararCampanha, enviarContatos, enviarTeste, listarCampanhas, listarPublicos, obterCampanha, obterSituacao,
  atualizarSaidas, listarDestinatarios, obterPrevia, salvarCampanha, salvarConfiguracao,
} from '../../api/mailing';
import { formatarDataHora } from '../../utils/formatacao';
import base from '../Fases/Fases.module.css';

const CAMPANHA_VAZIA: CampanhaDados = { assunto: '', mensagem: '', textoDoBotao: 'Quero me inscrever', destino: 'Campeonatos', enderecoDoDestino: '' };
const pct = (v: number | null) => (v === null ? '—' : `${Math.round(v * 100)}%`);
/** "quantidade (percentual%)". Sem a quantidade do Mailchimp, calcula pelo percentual sobre os enviados. */
const qtdPct = (qtd: number | null, taxa: number | null, enviados: number | null) => {
  if (taxa === null) return qtd === null ? '—' : String(qtd);
  const q = qtd ?? (enviados === null ? null : Math.round(taxa * enviados));
  return q === null ? pct(taxa) : `${q} (${pct(taxa)})`;
};
/** Limites do plano do Mailchimp que a tela confere antes do disparo. 0 = sem limite. */
interface Limites { contatos: number; mes: number; dia: number; enviosNoMes: number; enviosHoje: number }
const limitesDe = (s: SituacaoMailing | null): Limites => ({
  contatos: s?.limiteDeContatos ?? 0, mes: s?.limiteDeEnviosNoMes ?? 0, dia: s?.limiteDeEnviosNoDia ?? 0, enviosNoMes: s?.enviosNoMes ?? 0, enviosHoje: s?.enviosHoje ?? 0,
});
const deLimite = (n: number) => (n > 0 ? ` de ${n}` : '');
/** O que o disparo para `inscritos` pessoas faz com os limites. Só avisa: o Mailchimp é quem recusa (os envios feitos direto nele não aparecem aqui). */
function avisosDoDisparo(l: Limites, inscritos: number): { restamNoMes: number | null; problemas: string[] } {
  const problemas: string[] = [];
  const restamNoMes = l.mes > 0 ? l.mes - l.enviosNoMes : null;
  if (restamNoMes !== null && inscritos > restamNoMes) problemas.push(`Este envio (${inscritos}) passa do que resta dos ${l.mes} e-mails do mês (${Math.max(restamNoMes, 0)}). O Mailchimp pode recusar o disparo ou enviar só uma parte.`);
  if (l.dia > 0 && l.enviosHoje + inscritos > l.dia) problemas.push(`Passa do limite de ${l.dia} e-mails por dia (hoje já saíram ${l.enviosHoje}). O Mailchimp pode recusar o disparo.`);
  if (l.contatos > 0 && inscritos > l.contatos) problemas.push(`A lista tem mais contatos (${inscritos}) que o limite do plano (${l.contatos}).`);
  return { restamNoMes, problemas };
}
const msg = (e: unknown, padrao: string) => (e instanceof Error ? e.message : padrao);

/** Mailing da associação: conecta a conta dela no Mailchimp, envia a lista de contatos e cria, testa e dispara campanhas. */
export default function MailingAssociacao() {
  const { id } = useParams<{ id: string }>();
  const navigate = useNavigate();
  const [nome, setNome] = useState('');
  const [situacao, setSituacao] = useState<SituacaoMailing | null>(null);
  const [campanhas, setCampanhas] = useState<CampanhaResumo[]>([]);
  const [loading, setLoading] = useState(true);
  const [erro, setErro] = useState('');
  const [aviso, setAviso] = useState('');
  const [editandoConta, setEditandoConta] = useState(false);
  const [atualizando, setAtualizando] = useState(false);
  const [verDestinatarios, setVerDestinatarios] = useState<string | null>(null);

  // fluxo da campanha: 0 = fechado, 1 = lista, 2 = campanha, 3 = teste e envio
  const [passo, setPasso] = useState(0);
  const [campanhaId, setCampanhaId] = useState<string | null>(null);
  const [dados, setDados] = useState<CampanhaDados>(CAMPANHA_VAZIA);

  const carregar = useCallback(async () => {
    if (!id) return;
    try {
      setErro('');
      const [a, s] = await Promise.all([obterAssociacao(id), obterSituacao(id)]);
      setNome(a.nome);
      setSituacao(s);
      if (s.configurado) setCampanhas(await listarCampanhas(id).catch(() => []));
    } catch (e) {
      setErro(msg(e, 'Não foi possível carregar o mailing.'));
    } finally {
      setLoading(false);
    }
  }, [id]);

  useEffect(() => { carregar(); }, [carregar]);

  useEffect(() => {
    if (!aviso) return;
    const t = setTimeout(() => setAviso(''), 4500);
    return () => clearTimeout(t);
  }, [aviso]);

  function novaCampanha() {
    setCampanhaId(null);
    setDados(CAMPANHA_VAZIA);
    setPasso(1);
  }

  async function continuarRascunho(c: CampanhaResumo) {
    if (!id) return;
    try {
      const d = await obterCampanha(id, c.id);
      setCampanhaId(d.id);
      setDados({ assunto: d.assunto, mensagem: d.mensagem, textoDoBotao: d.textoDoBotao, destino: d.destino, enderecoDoDestino: d.enderecoDoDestino ?? '' });
      setPasso(2);
    } catch (e) {
      setErro(msg(e, 'Não foi possível abrir a campanha.'));
    }
  }

  async function atualizarSituacao() {
    if (!id) return;
    setErro('');
    setAtualizando(true);
    try {
      const r = await atualizarSaidas(id);
      const partes = [`${r.descadastros} descadastros novos`, `${r.barrados} e-mails barrados`, `${r.voltaramASeInscrever} voltaram a se inscrever`];
      setAviso(`Situação atualizada: ${partes.join(', ')}.${r.semConferir > 0 ? ` Ainda há ${r.semConferir} a conferir: clique de novo.` : ''}`);
      await carregar();
    } catch (e) {
      setErro(msg(e, 'Não foi possível atualizar a situação dos e-mails.'));
    } finally {
      setAtualizando(false);
    }
  }

  if (loading) return <div className={base.page}><p className={base.info}>Carregando...</p></div>;

  const conectado = !!situacao?.conectado && !!situacao.idDoPublico;
  const mostrarConta = !situacao?.configurado || editandoConta;

  return (
    <div className={base.page}>
      <p className={base.info} style={{ margin: '0 0 6px' }}>
        <button className={base.btnSecondary} onClick={() => navigate(`/associacoes/${id}`)}>‹ {nome || 'Associação'}</button>
      </p>
      <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center', gap: 8, flexWrap: 'wrap' }}>
        <h1 className={base.titulo} style={{ margin: 0 }}>Mailing</h1>
        <button className={base.btnPrimary} disabled={!conectado || passo > 0} onClick={novaCampanha}>Nova campanha</button>
      </div>
      <p className={base.sub}>Convites e comunicados para a lista de e-mails da associação, enviados pelo Mailchimp da própria associação.</p>

      {erro && <p className={base.erroGlobal} role="alert">{erro}</p>}

      {situacao && !mostrarConta && (
        <section className={base.card} style={{ marginBottom: 16 }}>
          {conectado ? (
            <div style={{ display: 'flex', justifyContent: 'space-between', gap: 12, flexWrap: 'wrap', alignItems: 'center' }}>
              <div>
                <strong>Mailchimp conectado</strong> · conta <strong>{situacao.nomeDaConta}</strong> · público <strong>{situacao.nomeDoPublico}</strong>
                {' '}({situacao.inscritos ?? 0} inscritos)
                <div className={base.info} style={{ marginTop: 2 }}>Remetente: {situacao.nomeDoRemetente} &lt;{situacao.emailDoRemetente}&gt;</div>
                <div className={base.info} style={{ marginTop: 2 }}>
                  Plano do Mailchimp · contatos: <b>{situacao.inscritos ?? 0}</b>{deLimite(situacao.limiteDeContatos)}
                  {' '}· e-mails no mês: <b>{situacao.enviosNoMes}</b>{deLimite(situacao.limiteDeEnviosNoMes)}
                  {' '}· hoje: <b>{situacao.enviosHoje}</b>{deLimite(situacao.limiteDeEnviosNoDia)}
                </div>
                {situacao.limiteDeContatos > 0 && (situacao.inscritos ?? 0) >= situacao.limiteDeContatos * 0.8 && (
                  <div className={(situacao.inscritos ?? 0) >= situacao.limiteDeContatos ? base.fieldErro : base.dica} style={{ marginTop: 2 }}>
                    {(situacao.inscritos ?? 0) >= situacao.limiteDeContatos
                      ? `A lista chegou ao limite de ${situacao.limiteDeContatos} contatos do plano grátis: o Mailchimp não aceita mais contatos nem envia sem mudar de plano.`
                      : `A lista está perto do limite de ${situacao.limiteDeContatos} contatos do plano grátis.`}
                  </div>
                )}
                <div className={base.info} style={{ marginTop: 2 }}>
                  Os e-mails do mês contam só o que foi disparado pelo SisMaster; envios feitos direto no Mailchimp não aparecem aqui.
                </div>
                <div className={base.info} style={{ marginTop: 2 }}>
                  Já saíram do mailing: <b>{situacao.saidas}</b>
                  {situacao.saidasAtualizadasEm ? ` · atualizado em ${formatarDataHora(situacao.saidasAtualizadasEm)}` : ' · ainda não atualizado'}
                </div>
              </div>
              <div style={{ display: 'flex', gap: 6, flexWrap: 'wrap' }}>
                <button className={`${base.btnSecondary} ${base.btnSm}`} onClick={atualizarSituacao} disabled={atualizando}>{atualizando ? 'Atualizando…' : 'Atualizar situação dos e-mails'}</button>
                <button className={`${base.btnSecondary} ${base.btnSm}`} onClick={() => setEditandoConta(true)}>Alterar</button>
              </div>
            </div>
          ) : (
            <div style={{ display: 'flex', justifyContent: 'space-between', gap: 12, flexWrap: 'wrap', alignItems: 'center' }}>
              <div>
                <strong>O Mailchimp não está respondendo.</strong>
                <div className={base.erroGlobal} style={{ margin: '6px 0 0' }}>{situacao.erro ?? 'Escolha o público que recebe os contatos.'}</div>
              </div>
              <button className={`${base.btnSecondary} ${base.btnSm}`} onClick={() => setEditandoConta(true)}>Corrigir a conexão</button>
            </div>
          )}
        </section>
      )}

      {situacao && mostrarConta && id && (
        <FormularioDaConta
          associacaoId={id} situacao={situacao} podeCancelar={situacao.configurado}
          onCancelar={() => setEditandoConta(false)}
          onSalvo={async () => { setEditandoConta(false); setAviso('Conta do Mailchimp conectada.'); await carregar(); }}
        />
      )}

      {conectado && id && passo === 1 && (
        <PassoLista associacaoId={id} onAvancar={() => setPasso(2)} onCancelar={() => setPasso(0)} onAviso={setAviso} />
      )}
      {conectado && id && passo === 2 && (
        <PassoCampanha
          associacaoId={id} campanhaId={campanhaId} dados={dados}
          onCancelar={() => { setPasso(0); carregar(); }}
          onSalva={(novoId, d) => { setCampanhaId(novoId); setDados(d); setPasso(3); }}
        />
      )}
      {conectado && id && passo === 3 && campanhaId && (
        <PassoEnvio
          associacaoId={id} campanhaId={campanhaId} assunto={dados.assunto} inscritos={situacao?.inscritos ?? 0} limites={limitesDe(situacao)}
          onVoltar={() => setPasso(2)} onCancelar={() => { setPasso(0); carregar(); }}
          onDisparada={async () => { setPasso(0); setAviso('Campanha disparada. O Mailchimp está enviando.'); await carregar(); }}
        />
      )}

      {situacao?.configurado && (
        <>
          <h2 style={{ margin: '20px 0 8px', fontSize: 16 }}>Campanhas</h2>
          {campanhas.length === 0 ? (
            <p className={base.vazio}>Nenhuma campanha ainda. Clique em “Nova campanha” para começar.</p>
          ) : campanhas.map(c => (
            <section key={c.id} className={base.card} style={{ marginBottom: 10 }}>
              <div style={{ display: 'flex', justifyContent: 'space-between', gap: 12, flexWrap: 'wrap', alignItems: 'center' }}>
                <div style={{ flex: '1 1 260px', minWidth: 0 }}>
                  <strong>{c.assunto}</strong>
                  <div className={base.info} style={{ marginTop: 2 }}>
                    <span className={`${base.status} ${c.situacao === 'Rascunho' ? base.stPlanejada : base.stEmAndamento}`}>
                      {c.situacao === 'Rascunho' ? 'Rascunho' : c.situacao === 'Enviando' ? 'Enviando' : 'Enviada'}
                    </span>
                    {' '}{c.disparadaEm ? `em ${formatarDataHora(c.disparadaEm)}${c.disparadaPor ? ` por ${c.disparadaPor}` : ''}` : `criada em ${formatarDataHora(c.criadaEm)}`}
                  </div>
                  {c.situacao !== 'Rascunho' && (
                    <div className={base.info} style={{ marginTop: 4 }}>
                      {c.totaisIndisponiveis ? 'Totais indisponíveis no momento.' : (
                        <>Enviados: <b>{c.enviados ?? c.destinatarios ?? '—'}</b> · Abertos: <b>{qtdPct(c.aberturas, c.taxaDeAbertura, c.enviados ?? c.destinatarios)}</b> · Cliques: <b>{qtdPct(c.cliques, c.taxaDeCliques, c.enviados ?? c.destinatarios)}</b> · Saíram: <b>{c.descadastros ?? 0}</b></>
                      )}
                    </div>
                  )}
                </div>
                {c.situacao === 'Rascunho' && passo === 0 && conectado && (
                  <button className={`${base.btnSecondary} ${base.btnSm}`} onClick={() => continuarRascunho(c)}>Continuar</button>
                )}
                {c.situacao !== 'Rascunho' && conectado && (
                  <button className={`${base.btnSecondary} ${base.btnSm}`} aria-expanded={verDestinatarios === c.id}
                    onClick={() => setVerDestinatarios(verDestinatarios === c.id ? null : c.id)}>
                    {verDestinatarios === c.id ? 'Ocultar destinatários' : 'Ver destinatários'}
                  </button>
                )}
              </div>
              {verDestinatarios === c.id && id && <DestinatariosDaCampanha associacaoId={id} campanhaId={c.id} />}
            </section>
          ))}
          <p className={base.info}>Os totais vêm do Mailchimp. A abertura é uma estimativa: alguns programas de e-mail bloqueiam a contagem.</p>
        </>
      )}

      {aviso && <div className={base.toast} role="status">{aviso}</div>}
    </div>
  );
}

/** Conecta (ou troca) a conta do Mailchimp: chave de API, remetente e público. A chave nunca volta da API. */
function FormularioDaConta({ associacaoId, situacao, podeCancelar, onCancelar, onSalvo }: {
  associacaoId: string; situacao: SituacaoMailing; podeCancelar: boolean; onCancelar: () => void; onSalvo: () => Promise<void>;
}) {
  const [chave, setChave] = useState('');
  const [remetente, setRemetente] = useState(situacao.nomeDoRemetente ?? '');
  const [email, setEmail] = useState(situacao.emailDoRemetente ?? '');
  const [publicoId, setPublicoId] = useState(situacao.idDoPublico ?? '');
  const [publicos, setPublicos] = useState<PublicoMailchimp[]>([]);
  const [salvando, setSalvando] = useState(false);
  const [erro, setErro] = useState('');

  useEffect(() => {
    if (!situacao.configurado) return;
    listarPublicos(associacaoId).then(setPublicos).catch(() => setPublicos([]));
  }, [associacaoId, situacao.configurado]);

  const precisaChave = !situacao.configurado;
  const ok = (precisaChave ? chave.trim() !== '' : true) && remetente.trim() !== '' && email.trim() !== '';

  async function salvar() {
    setErro('');
    setSalvando(true);
    try {
      const r = await salvarConfiguracao(associacaoId, { chaveApi: chave.trim(), idDoPublico: publicoId, nomeDoRemetente: remetente, emailDoRemetente: email });
      if (r.precisaEscolherPublico) {
        // A conta tem mais de um público: a chave foi aceita, falta escolher qual recebe os contatos.
        setChave('');
        setPublicos(await listarPublicos(associacaoId));
        setErro('A chave foi aceita. Escolha abaixo o público que recebe os contatos e salve de novo.');
        return;
      }
      await onSalvo();
    } catch (e) {
      setErro(msg(e, 'Não foi possível conectar o Mailchimp.'));
    } finally {
      setSalvando(false);
    }
  }

  return (
    <section className={base.card} style={{ marginBottom: 16 }}>
      <h2 style={{ fontSize: 16, margin: '0 0 8px' }}>Conectar o Mailchimp da associação</h2>
      {!situacao.protecaoDisponivel && (
        <p className={base.erroGlobal} role="alert">Este recurso ainda não foi habilitado no servidor, então não é possível conectar o Mailchimp agora. Fale com o suporte do sistema.</p>
      )}
      <p className={base.dica} style={{ marginBottom: 12 }}>
        Crie a chave em Mailchimp › Extras › Chaves de API. Ela fica guardada <b>criptografada</b> e nunca é mostrada de novo.
      </p>
      <div className={base.field}>
        <label htmlFor="mc-chave">Chave de API {situacao.configurado && <span className={base.dica}>(deixe em branco para manter a atual, do servidor {situacao.servidor})</span>}</label>
        <input id="mc-chave" className={base.input} type="password" autoComplete="off" spellCheck={false}
          placeholder={situacao.configurado ? `chave guardada (…-${situacao.servidor ?? ''})` : '32 letras e números, hífen e o servidor (…-us14)'}
          value={chave} onChange={e => setChave(e.target.value)} />
      </div>
      <div className={base.linha2}>
        <div className={base.field}>
          <label htmlFor="mc-nome">Nome do remetente</label>
          <input id="mc-nome" className={base.input} maxLength={100} value={remetente} onChange={e => setRemetente(e.target.value)} placeholder="Ex.: ABABAS" />
        </div>
        <div className={base.field}>
          <label htmlFor="mc-email">E-mail do remetente (e de resposta)</label>
          <input id="mc-email" className={base.input} type="email" value={email} onChange={e => setEmail(e.target.value)} placeholder="contato@seudominio.com.br" />
        </div>
      </div>
      <p className={base.dica} style={{ marginTop: 0 }}>O domínio do e-mail precisa estar autenticado no Mailchimp (Configurações › Domínios).</p>
      {publicos.length > 1 && (
        <div className={base.field}>
          <label htmlFor="mc-publico">Público que recebe os contatos</label>
          <select id="mc-publico" className={base.select} value={publicoId} onChange={e => setPublicoId(e.target.value)}>
            <option value="">Escolha…</option>
            {publicos.map(p => <option key={p.id} value={p.id}>{p.nome} ({p.inscritos} inscritos)</option>)}
          </select>
        </div>
      )}
      {erro && <p className={base.fieldErro} role="alert">{erro}</p>}
      <div className={base.modalFooter} style={{ justifyContent: 'flex-start' }}>
        <button className={base.btnPrimary} disabled={!ok || salvando || !situacao.protecaoDisponivel} onClick={salvar}>{salvando ? 'Conectando…' : 'Conectar'}</button>
        {podeCancelar && <button className={base.btnSecondary} onClick={onCancelar} disabled={salvando}>Cancelar</button>}
      </div>
    </section>
  );
}

/** Passo 1: lê o CSV, mostra o resumo e envia os contatos ao público do Mailchimp (com a declaração de base legal). */
function PassoLista({ associacaoId, onAvancar, onCancelar, onAviso }: {
  associacaoId: string; onAvancar: () => void; onCancelar: () => void; onAviso: (t: string) => void;
}) {
  const entrada = useRef<HTMLInputElement>(null);
  const [arquivo, setArquivo] = useState<File | null>(null);
  const [analise, setAnalise] = useState<AnaliseDeContatos | null>(null);
  const [resultado, setResultado] = useState<ResultadoEnvioDeContatos | null>(null);
  const [baseLegal, setBaseLegal] = useState(false);
  const [verInvalidos, setVerInvalidos] = useState(false);
  const [ocupado, setOcupado] = useState(false);
  const [erro, setErro] = useState('');

  async function escolher(f: File | undefined) {
    if (!f) return;
    setErro(''); setAnalise(null); setResultado(null); setBaseLegal(false); setArquivo(f); setOcupado(true);
    try { setAnalise(await analisarContatos(associacaoId, f)); }
    catch (e) { setArquivo(null); setErro(msg(e, 'Não foi possível ler o arquivo.')); }
    finally { setOcupado(false); if (entrada.current) entrada.current.value = ''; }
  }

  async function enviar() {
    if (!arquivo) return;
    setErro(''); setOcupado(true);
    try {
      const r = await enviarContatos(associacaoId, arquivo);
      setResultado(r);
      onAviso(`${r.mailchimp.novos} contatos novos no Mailchimp.`);
    } catch (e) { setErro(msg(e, 'Não foi possível enviar os contatos.')); }
    finally { setOcupado(false); }
  }

  return (
    <section className={base.card} style={{ marginBottom: 16 }}>
      <h2 style={{ fontSize: 16, margin: '0 0 8px' }}>1. Lista de contatos</h2>
      <input ref={entrada} type="file" accept=".csv,text/csv" style={{ display: 'none' }} onChange={e => escolher(e.target.files?.[0])} />
      {!resultado && (
        <p className={base.dica} style={{ margin: '0 0 10px' }}>
          Arquivo CSV com a coluna <b>e-mail</b> (obrigatória) e, se quiser, <b>nome</b>. Aceita separador vírgula ou ponto e vírgula. Até 5.000 contatos por envio.
        </p>
      )}
      {!resultado && (
        <div style={{ display: 'flex', gap: 8, flexWrap: 'wrap', alignItems: 'center' }}>
          <button className={base.btnSecondary} onClick={() => entrada.current?.click()} disabled={ocupado}>{arquivo ? 'Trocar arquivo' : 'Escolher arquivo CSV'}</button>
          {arquivo && <span className={base.info}>{arquivo.name}</span>}
        </div>
      )}
      {erro && <p className={base.fieldErro} role="alert">{erro}</p>}

      {analise && !resultado && (
        <div style={{ marginTop: 12 }}>
          <p style={{ margin: '0 0 6px' }}>
            <b>{analise.validos}</b> e-mails válidos de {analise.linhasNoArquivo} linhas · {analise.duplicados} repetidos · {analise.invalidos} inválidos · {analise.jaSairam} já saíram (não serão enviados)
            {analise.invalidos > 0 && <> · <button className={`${base.btnSecondary} ${base.btnSm}`} onClick={() => setVerInvalidos(v => !v)}>{verInvalidos ? 'Esconder' : 'Ver quais'}</button></>}
          </p>
          {verInvalidos && (
            <ul className={base.info} style={{ margin: '4px 0 10px', paddingLeft: 18 }}>
              {analise.exemplosDeInvalidos.map(l => <li key={l.linha}>Linha {l.linha}: <code>{l.valor}</code> ({l.motivo})</li>)}
              {analise.invalidos > analise.exemplosDeInvalidos.length && <li>… e mais {analise.invalidos - analise.exemplosDeInvalidos.length}</li>}
            </ul>
          )}
          <p className={base.dica}>Quem já saiu da lista no Mailchimp <b>nunca é reinscrito</b>: o Mailchimp recusa esses contatos e eles aparecem no resultado.</p>
          <label style={{ display: 'flex', gap: 8, alignItems: 'flex-start', margin: '10px 0', fontSize: 13 }}>
            <input type="checkbox" checked={baseLegal} onChange={e => setBaseLegal(e.target.checked)} style={{ marginTop: 3 }} />
            <span><b>Declaro que esta lista tem base legal para receber convites da associação</b> (por exemplo, pessoas que já participaram dos eventos ou pediram para ser avisadas). Fica registrado quem declarou e quando.</span>
          </label>
          <button className={base.btnPrimary} disabled={!baseLegal || ocupado || analise.validos === 0} onClick={enviar}>
            {ocupado ? 'Enviando…' : `Enviar ${analise.validos} contatos ao Mailchimp`}
          </button>
        </div>
      )}

      {resultado && (
        <div style={{ marginTop: 6 }}>
          <p style={{ margin: '0 0 6px' }}>
            Enviados {resultado.enviados} contatos: <b>{resultado.mailchimp.novos}</b> novos · {resultado.mailchimp.jaExistiam} já estavam no público ·
            {' '}{resultado.mailchimp.descadastrados + resultado.jaSairam} não reinscritos (já saíram) · {resultado.mailchimp.recusados} recusados.
          </p>
          {resultado.mailchimp.exemplosDeRecusa.length > 0 && (
            <p className={base.info}>Motivo das recusas: {resultado.mailchimp.exemplosDeRecusa.join('; ')}</p>
          )}
        </div>
      )}

      <div className={base.modalFooter} style={{ justifyContent: 'flex-start' }}>
        <button className={base.btnPrimary} onClick={onAvancar} disabled={ocupado || (!!analise && !resultado)}>
          {resultado ? 'Continuar para a campanha' : 'A lista já está no Mailchimp: ir para a campanha'}
        </button>
        <button className={base.btnSecondary} onClick={onCancelar} disabled={ocupado}>Cancelar</button>
      </div>
    </section>
  );
}

/** Passo 2: assunto, mensagem, botão e destino; mostra a prévia do e-mail, montada pelo servidor com o mesmo HTML do envio. */
function PassoCampanha({ associacaoId, campanhaId, dados, onSalva, onCancelar }: {
  associacaoId: string; campanhaId: string | null; dados: CampanhaDados;
  onSalva: (id: string, d: CampanhaDados) => void; onCancelar: () => void;
}) {
  const [d, setD] = useState<CampanhaDados>(dados);
  const [salvando, setSalvando] = useState(false);
  const [erro, setErro] = useState('');
  const muda = <K extends keyof CampanhaDados>(k: K, v: CampanhaDados[K]) => setD(x => ({ ...x, [k]: v }));
  const [previa, setPrevia] = useState('');
  const [previaErro, setPreviaErro] = useState(false);
  const [alturaDaPrevia, setAlturaDaPrevia] = useState(520);

  // A prévia é o HTML que o servidor monta para o envio; espera o fim da digitação para não chamar a cada tecla.
  useEffect(() => {
    let atual = true;
    const t = setTimeout(() => {
      obterPrevia(associacaoId, d).then(h => { if (atual) { setPrevia(h); setPreviaErro(false); } }).catch(() => { if (atual) setPreviaErro(true); });
    }, 400);
    return () => { atual = false; clearTimeout(t); };
  }, [associacaoId, d]);

  async function salvar() {
    setErro(''); setSalvando(true);
    try { onSalva(await salvarCampanha(associacaoId, campanhaId, d), d); }
    catch (e) { setErro(msg(e, 'Não foi possível salvar a campanha.')); }
    finally { setSalvando(false); }
  }

  const pronto = d.assunto.trim() && d.mensagem.trim() && d.textoDoBotao.trim() && (d.destino !== 'Outro' || d.enderecoDoDestino.trim());

  return (
    <section className={base.card} style={{ marginBottom: 16 }}>
      <h2 style={{ fontSize: 16, margin: '0 0 8px' }}>2. Campanha</h2>
      <div className={base.field}>
        <label htmlFor="cp-assunto">Assunto</label>
        <input id="cp-assunto" className={base.input} maxLength={150} value={d.assunto} onChange={e => muda('assunto', e.target.value)} />
        <span className={base.dica}>Evite MAIÚSCULAS e muitos pontos de exclamação: levam o e-mail para o spam.</span>
      </div>
      <div className={base.field}>
        <label htmlFor="cp-msg">Mensagem</label>
        <textarea id="cp-msg" className={base.input} style={{ height: 150, padding: 10, resize: 'vertical' }} maxLength={5000} value={d.mensagem} onChange={e => muda('mensagem', e.target.value)} />
        <span className={base.dica}>Texto simples. Uma linha em branco separa os parágrafos.</span>
      </div>
      <div className={base.linha2}>
        <div className={base.field}>
          <label htmlFor="cp-botao">Texto do botão</label>
          <input id="cp-botao" className={base.input} maxLength={40} value={d.textoDoBotao} onChange={e => muda('textoDoBotao', e.target.value)} />
        </div>
        <div className={base.field}>
          <label htmlFor="cp-destino">Para onde o botão leva</label>
          <select id="cp-destino" className={base.select} value={d.destino} onChange={e => muda('destino', e.target.value as DestinoDoConvite)}>
            <option value="Campeonatos">Página de campeonatos do site</option>
            <option value="Entrar">Entrar / criar conta</option>
            <option value="Outro">Outro endereço…</option>
          </select>
        </div>
      </div>
      {d.destino === 'Outro' && (
        <div className={base.field}>
          <label htmlFor="cp-url">Endereço</label>
          <input id="cp-url" className={base.input} placeholder="https://" value={d.enderecoDoDestino} onChange={e => muda('enderecoDoDestino', e.target.value)} />
        </div>
      )}
      <p className={base.dica}>O sistema acrescenta <code>utm_source=mailchimp</code> ao link, para medir os cadastros que vieram do e-mail.</p>

      <h3 style={{ fontSize: 13, margin: '12px 0 6px' }}>Prévia</h3>
      {previaErro && <p className={base.dica}>Não foi possível atualizar a prévia agora.</p>}
      <iframe
        title="Prévia do e-mail"
        srcDoc={previa}
        sandbox="allow-same-origin"
        onLoad={e => { const h = e.currentTarget.contentDocument?.documentElement.scrollHeight; if (h) setAlturaDaPrevia(h + 4); }}
        style={{ width: '100%', maxWidth: 640, height: alturaDaPrevia, border: '1px solid var(--border)', borderRadius: 8, background: '#fff', display: 'block' }}
      />
      <p className={base.dica}>É o mesmo e-mail que será enviado. O Mailchimp preenche o endereço da associação e o link de cancelar a inscrição.</p>

      {erro && <p className={base.fieldErro} role="alert">{erro}</p>}
      <div className={base.modalFooter} style={{ justifyContent: 'flex-start' }}>
        <button className={base.btnPrimary} disabled={!pronto || salvando} onClick={salvar}>{salvando ? 'Salvando…' : 'Salvar e continuar'}</button>
        <button className={base.btnSecondary} onClick={onCancelar} disabled={salvando}>Fechar</button>
      </div>
    </section>
  );
}

/** Passo 3: teste para o e-mail de quem está conferindo e, só depois, o disparo (com confirmação digitada). */
function PassoEnvio({ associacaoId, campanhaId, assunto, inscritos, limites, onVoltar, onCancelar, onDisparada }: {
  associacaoId: string; campanhaId: string; assunto: string; inscritos: number; limites: Limites;
  onVoltar: () => void; onCancelar: () => void; onDisparada: () => Promise<void>;
}) {
  const [email, setEmail] = useState('');
  const [testado, setTestado] = useState('');
  const [ocupado, setOcupado] = useState(false);
  const [erro, setErro] = useState('');
  const [confirmar, setConfirmar] = useState(false);
  const [digitado, setDigitado] = useState('');
  const { restamNoMes, problemas } = avisosDoDisparo(limites, inscritos);

  async function testar() {
    setErro(''); setOcupado(true);
    try { await enviarTeste(associacaoId, campanhaId, email); setTestado(email.trim()); }
    catch (e) { setErro(msg(e, 'Não foi possível enviar o teste.')); }
    finally { setOcupado(false); }
  }

  async function disparar() {
    setErro(''); setOcupado(true);
    try { await dispararCampanha(associacaoId, campanhaId, digitado); setConfirmar(false); await onDisparada(); }
    catch (e) { setErro(msg(e, 'Não foi possível disparar.')); setConfirmar(false); }
    finally { setOcupado(false); }
  }

  return (
    <section className={base.card} style={{ marginBottom: 16 }}>
      <h2 style={{ fontSize: 16, margin: '0 0 8px' }}>3. Teste e envio</h2>
      <div className={base.field} style={{ maxWidth: 420 }}>
        <label htmlFor="cp-teste">Enviar um teste para</label>
        <input id="cp-teste" className={base.input} type="email" value={email} onChange={e => setEmail(e.target.value)} placeholder="seu e-mail" />
        <span className={base.dica}>Confira no e-mail, inclusive na pasta de spam, antes de disparar.</span>
      </div>
      <button className={base.btnSecondary} disabled={!email.trim() || ocupado} onClick={testar}>{ocupado && !confirmar ? 'Enviando…' : 'Enviar teste'}</button>
      {testado && <span className={base.info} style={{ marginLeft: 10 }}>✔ Teste enviado para {testado}</span>}
      {erro && <p className={base.fieldErro} role="alert">{erro}</p>}
      <hr style={{ border: 0, borderTop: '1px solid var(--border)', margin: '16px 0' }} />
      <p className={base.dica} style={{ margin: '0 0 10px' }}>O disparo é <b>imediato e não pode ser desfeito</b>. Vai para os <b>{inscritos}</b> inscritos do público.</p>
      {restamNoMes !== null && (
        <p className={base.dica} style={{ margin: '0 0 10px' }}>
          Este envio usa <b>{inscritos}</b> dos <b>{limites.mes}</b> e-mails do mês: já saíram {limites.enviosNoMes} e restam {Math.max(restamNoMes, 0)}
          {restamNoMes - inscritos >= 0 ? <>; depois dele, <b>{restamNoMes - inscritos}</b>.</> : '.'}
        </p>
      )}
      {problemas.map(p => <p key={p} className={base.fieldErro} role="alert" style={{ margin: '0 0 10px' }}>{p}</p>)}
      <div className={base.modalFooter} style={{ justifyContent: 'flex-start' }}>
        <button className={base.btnPrimary} disabled={!testado || ocupado || inscritos === 0} onClick={() => { setDigitado(''); setConfirmar(true); }}>Disparar campanha…</button>
        <button className={base.btnSecondary} onClick={onVoltar} disabled={ocupado}>Editar a mensagem</button>
        <button className={base.btnSecondary} onClick={onCancelar} disabled={ocupado}>Fechar (fica como rascunho)</button>
      </div>
      {!testado && <p className={base.dica}>Envie o teste primeiro para liberar o disparo.</p>}

      {confirmar && (
        <div className={base.overlay} onMouseDown={e => { if (e.target === e.currentTarget && !ocupado) setConfirmar(false); }}>
          <div className={base.modal} style={{ maxWidth: 460 }}>
            <h2 className={base.modalTitulo}>Confirmar disparo</h2>
            <p className={base.modalTexto}>Você vai enviar “{assunto}” para <b>{inscritos} pessoas</b>, agora.</p>
            {problemas.map(p => <p key={p} className={base.fieldErro} style={{ margin: '0 0 10px' }}>{p}</p>)}
            <div className={base.field}>
              <label htmlFor="cp-conf">Digite ENVIAR para confirmar</label>
              <input id="cp-conf" className={base.input} autoComplete="off" value={digitado} onChange={e => setDigitado(e.target.value)} />
            </div>
            <div className={base.modalFooter}>
              <button className={base.btnSecondary} onClick={() => setConfirmar(false)} disabled={ocupado}>Cancelar</button>
              <button className={base.btnPrimary} disabled={digitado.trim() !== 'ENVIAR' || ocupado} onClick={disparar}>{ocupado ? 'Disparando…' : 'Disparar agora'}</button>
            </div>
          </div>
        </div>
      )}
    </section>
  );
}

const SITUACOES: Record<SituacaoDoDestinatario, { rotulo: string; grupo: 'receberam' | 'nao' | 'saiu'; cor: string; fundo: string; dica: string }> = {
  AbriuOEmail: { rotulo: 'Recebeu e abriu', grupo: 'receberam', cor: '#15803d', fundo: '#dcfce7', dica: '—' },
  NaoAbriu: { rotulo: 'Recebeu, não abriu', grupo: 'receberam', cor: '#475569', fundo: '#e2e8f0', dica: '—' },
  EnderecoInexistente: { rotulo: 'Endereço não existe', grupo: 'nao', cor: '#b91c1c', fundo: '#fee2e2', dica: 'Corrija o endereço; o Mailchimp não tenta mais' },
  NaoEntregue: { rotulo: 'Não entregue (temporário)', grupo: 'nao', cor: '#b45309', fundo: '#fef3c7', dica: 'Pode tentar de novo' },
  Recusado: { rotulo: 'Recusado pelo Mailchimp', grupo: 'nao', cor: '#b91c1c', fundo: '#fee2e2', dica: 'Endereço barrado antes do envio' },
  Cancelou: { rotulo: 'Cancelou a inscrição', grupo: 'saiu', cor: '#4338ca', fundo: '#e0e7ff', dica: 'Não enviar mais (já está na lista de saídas)' },
};
type Grupo = 'todos' | 'receberam' | 'abriram' | 'clicaram' | 'solicitaram' | 'naosolicitaram' | 'nao' | 'saiu';

const SOLICITOU = ['Associado', 'AguardandoPagamento', 'EmAnalise', 'Recusada'];
const DEPOIS_DO_CLIQUE: Record<SituacaoDepoisDoClique, { rotulo: string; cor: string; fundo: string }> = {
  Associado: { rotulo: 'Associado no período', cor: '#15803d', fundo: '#dcfce7' },
  AguardandoPagamento: { rotulo: 'Solicitou · aguardando pagamento', cor: '#b45309', fundo: '#fef3c7' },
  EmAnalise: { rotulo: 'Solicitou · em análise', cor: '#c2410c', fundo: '#ffedd5' },
  Recusada: { rotulo: 'Solicitou · recusada', cor: '#b91c1c', fundo: '#fee2e2' },
  JaEraAssociado: { rotulo: 'Já era associado antes', cor: '#4338ca', fundo: '#e0e7ff' },
  NaoSolicitou: { rotulo: 'Não solicitou', cor: '#475569', fundo: '#e2e8f0' },
};

/** “11 min depois”, “2 h depois”, “1 dia depois”: o intervalo entre o primeiro clique e o pedido. */
function depoisDe(clique: string, pedido: string): string {
  const min = Math.max(0, Math.round((new Date(pedido).getTime() - new Date(clique).getTime()) / 60000));
  if (min < 60) return `${min} min depois do clique`;
  if (min < 1440) return `${Math.round(min / 60)} h depois do clique`;
  const dias = Math.round(min / 1440);
  return `${dias} ${dias === 1 ? 'dia' : 'dias'} depois do clique`;
}
/** Detalhe de quem voltou: quantas devoluções, quando foi a última e o que o Mailchimp faz com o endereço. */
function detalheDaDevolucao(d: Destinatario): { resumo: string; curta: string; longa: string } | null {
  if (d.situacao !== 'NaoEntregue' && d.situacao !== 'EnderecoInexistente') return null;
  const partes: string[] = [];
  if (d.tentativas) partes.push(`${d.tentativas} ${d.tentativas === 1 ? 'devolução' : 'devoluções'}`);
  if (d.devolvidoEm) partes.push(`última em ${formatarDataHora(d.devolvidoEm)}`);
  const resumo = partes.join(' · ');
  if (d.noPublico === 'cleaned') return { resumo, curta: 'Mailchimp parou de enviar', longa: 'O Mailchimp já barrou este endereço e não envia mais. Corrija o e-mail e reimporte como contato novo.' };
  if (d.noPublico === 'unsubscribed') return { resumo, curta: 'Saiu da lista: não reenviar', longa: 'A pessoa saiu da lista. Não reenviar.' };
  if (d.situacao === 'EnderecoInexistente') return { resumo, curta: 'Peça o e-mail certo', longa: 'O endereço não existe. Peça à pessoa o e-mail certo, corrija no cadastro e reimporte como contato novo.' };
  return { resumo, curta: 'Pode tentar de novo', longa: 'Devolução temporária (caixa cheia, caixa inativa ou servidor fora do ar): o Mailchimp ainda pode tentar nas próximas campanhas. Se repetir, peça outro e-mail.' };
}

/** Nome curto do link clicado: o último pedaço do endereço, sem parâmetros. */
function nomeDoLink(url: string): string {
  try { const u = new URL(url); const parte = u.pathname.split('/').filter(Boolean).pop(); return decodeURIComponent(parte ?? u.hostname); } catch { return url; }
}

const GRUPOS: [Grupo, string][] = [['todos', 'Todos'], ['receberam', 'Receberam'], ['abriram', 'Abriram'], ['clicaram', 'Clicaram'], ['solicitaram', 'Clicaram e solicitaram'], ['naosolicitaram', 'Clicaram e não solicitaram'], ['nao', 'Não receberam'], ['saiu', 'Cancelaram a inscrição']];
const POR_PAGINA = 15;

/** Quem recebeu a campanha e a situação de cada um, lida do Mailchimp na hora (relatório de envio da campanha). */
function DestinatariosDaCampanha({ associacaoId, campanhaId }: { associacaoId: string; campanhaId: string }) {
  const [lista, setLista] = useState<Destinatario[] | null>(null);
  const [lidoEm, setLidoEm] = useState('');
  const [erro, setErro] = useState('');
  const [carregando, setCarregando] = useState(false);
  const [grupo, setGrupo] = useState<Grupo>('todos');
  const [busca, setBusca] = useState('');
  const [pagina, setPagina] = useState(0);
  const [periodos, setPeriodos] = useState<PeriodoDoCruzamento[]>([]);
  const [periodoId, setPeriodoId] = useState<string | undefined>(undefined);

  const carregar = useCallback(async (periodo?: string) => {
    setCarregando(true); setErro('');
    try {
      const r = await listarDestinatarios(associacaoId, campanhaId, periodo);
      setLista(r.destinatarios); setLidoEm(r.lidoEm); setPeriodos(r.periodos ?? []); setPeriodoId(r.periodoId ?? undefined);
    } catch (e) { setErro(msg(e, 'Não foi possível ler os destinatários no Mailchimp.')); }
    finally { setCarregando(false); }
  }, [associacaoId, campanhaId]);
  useEffect(() => { carregar(); }, [carregar]);

  if (erro) return <p className={base.erroGlobal} role="alert">{erro}</p>;
  if (!lista) return <p className={base.info} style={{ marginTop: 10 }}>Lendo os destinatários no Mailchimp…</p>;

  const q = busca.trim().toLowerCase();
  const clicou = (d: Destinatario) => (d.cliques ?? 0) > 0;
  const solicitou = (d: Destinatario) => !!d.depoisDoClique && SOLICITOU.includes(d.depoisDoClique.codigo);
  const doGrupo = (d: Destinatario, g: Grupo) => {
    if (g === 'todos') return true;
    if (g === 'abriram') return d.situacao === 'AbriuOEmail';
    if (g === 'clicaram') return clicou(d);
    if (g === 'solicitaram') return clicou(d) && solicitou(d);
    if (g === 'naosolicitaram') return clicou(d) && !solicitou(d);
    return SITUACOES[d.situacao].grupo === g;
  };
  const visiveis = lista.filter(d => doGrupo(d, grupo) && (!q || d.email.includes(q) || d.nome.toLowerCase().includes(q)));
  const ini = pagina * POR_PAGINA;
  const pagina_ = visiveis.slice(ini, ini + POR_PAGINA);
  const receberam = lista.filter(d => SITUACOES[d.situacao].grupo === 'receberam');
  const abriram = lista.filter(d => d.situacao === 'AbriuOEmail').length;
  const clicaram = lista.filter(clicou).length;
  const solicitaram = lista.filter(d => clicou(d) && solicitou(d)).length;
  const associados = lista.filter(d => clicou(d) && d.depoisDoClique?.codigo === 'Associado').length;
  const jaEram = lista.filter(d => d.depoisDoClique?.codigo === 'JaEraAssociado').length;
  const pct = (a: number, b: number) => (b ? `${Math.round((a / b) * 100)}%` : '—');

  function baixar() {
    const linhas = [['email', 'nome', 'situacao', 'aberturas', 'cliques', 'ultimo clique', 'links', 'clique suspeito', 'depois do clique', 'pediu em', 'devolucoes', 'ultima devolucao', 'no publico'], ...visiveis.map(d => [d.email, d.nome, SITUACOES[d.situacao].rotulo, String(d.aberturas), String(d.cliques ?? 0), d.ultimoClique ?? '', (d.links ?? []).join(' | '), d.cliqueSuspeito ? 'sim' : '', d.depoisDoClique ? DEPOIS_DO_CLIQUE[d.depoisDoClique.codigo].rotulo : '', d.depoisDoClique?.pediuEm ?? '', String(d.tentativas ?? 0), d.devolvidoEm ?? '', d.noPublico ?? ''])];
    const csv = '\ufeff' + linhas.map(l => l.map(x => `"${x.replace(/"/g, '""')}"`).join(';')).join('\r\n');
    const a = document.createElement('a');
    a.href = URL.createObjectURL(new Blob([csv], { type: 'text/csv;charset=utf-8' }));
    a.download = 'destinatarios.csv'; a.click(); URL.revokeObjectURL(a.href);
  }

  return (
    <div style={{ marginTop: 12, borderTop: '1px solid var(--border)', paddingTop: 12 }}>
      <div className={base.chips}>
        <span className={base.chip}>Enviados a <b>{lista.length}</b></span>
        <span className={base.chip}>Receberam <b>{receberam.length}</b></span>
        <span className={base.chip}>Não receberam <b>{lista.filter(d => SITUACOES[d.situacao].grupo === 'nao').length}</b></span>
        <span className={base.chip}>Cancelaram <b>{lista.filter(d => SITUACOES[d.situacao].grupo === 'saiu').length}</b></span>
        <span className={base.chip}>Abriram <b>{abriram} ({receberam.length ? Math.round((abriram / receberam.length) * 100) : 0}%)</b></span>
      </div>
      <div style={{ display: 'flex', gap: 8, flexWrap: 'wrap', margin: '10px 0' }} aria-label="Funil da campanha">
        {[
          { n: lista.length, r: 'Enviados', s: '', d: false },
          { n: abriram, r: 'Abriram', s: pct(abriram, receberam.length), d: false },
          { n: clicaram, r: 'Clicaram', s: `${pct(clicaram, lista.length)} dos enviados`, d: false },
          { n: solicitaram, r: 'Solicitaram depois de clicar', s: `${pct(solicitaram, clicaram)} de quem clicou`, d: true },
          { n: associados, r: 'Já são associados no período', s: `${solicitaram - associados} em análise, aguardando pagamento ou recusadas${jaEram ? ` · +${jaEram} já eram associados` : ''}`, d: true },
        ].map(e => (
          <div key={e.r} style={{ flex: 1, minWidth: 140, border: `1px solid ${e.d ? '#f97316' : 'var(--border)'}`, background: e.d ? 'rgba(249, 115, 22, 0.12)' : 'var(--bg-card)', color: 'var(--text-primary)', borderRadius: 10, padding: '10px 12px' }}>
            <b style={{ display: 'block', fontSize: 24, color: 'var(--text-primary)' }}>{e.n}</b>
            <span style={{ fontSize: 12, color: 'var(--text-primary)' }}>{e.r}</span>
            {e.s ? <small style={{ display: 'block', fontSize: 11, color: 'var(--text-secondary)', fontWeight: 600, marginTop: 2 }}>{e.s}</small> : null}
          </div>
        ))}
      </div>
      <p className={base.dica} style={{ marginBottom: 10 }}>
        “Receberam” quer dizer que o Mailchimp entregou ao servidor do destinatário; se caiu no spam, ele não vê. “Não abriu” não prova que a pessoa não leu: muitos programas de e-mail bloqueiam a contagem. O motivo exato de uma devolução (caixa cheia, inativa…) só aparece no Mailchimp, em Recipient activity.
      </p>
      <div role="group" aria-label="Filtrar por situação" style={{ display: 'flex', gap: 6, flexWrap: 'wrap', marginBottom: 10 }}>
        {GRUPOS.map(([g, rotulo]) => (
          <button key={g} aria-pressed={grupo === g} className={grupo === g ? base.btnPrimary : base.btnSecondary}
            style={{ height: 28, padding: '0 12px', fontSize: 13, borderRadius: 999 }}
            onClick={() => { setGrupo(g); setPagina(0); }}>
            {rotulo} <small>{lista.filter(d => doGrupo(d, g)).length}</small>
          </button>
        ))}
      </div>
      <div style={{ display: 'flex', gap: 8, flexWrap: 'wrap', justifyContent: 'space-between', alignItems: 'center', marginBottom: 8 }}>
        <input className={base.input} style={{ maxWidth: 320 }} type="search" placeholder="Buscar por nome ou e-mail" aria-label="Buscar destinatário"
          value={busca} onChange={e => { setBusca(e.target.value); setPagina(0); }} />
        <div style={{ display: 'flex', gap: 6, alignItems: 'center', flexWrap: 'wrap' }}>
          {periodos.length > 0 ? (
            <>
              <label className={base.info} style={{ fontSize: 12 }} htmlFor="cruz-periodo">Cruzar com o período</label>
              <select id="cruz-periodo" className={base.input} style={{ maxWidth: 170 }} value={periodoId ?? ''} disabled={carregando}
                onChange={e => { setPagina(0); carregar(e.target.value); }}>
                {periodos.map(p => <option key={p.id} value={p.id}>{p.nome}{p.emVigor ? ' (em vigor)' : ''}</option>)}
              </select>
            </>
          ) : null}
          <span className={base.info} style={{ fontSize: 12 }}>Lida do Mailchimp em {formatarDataHora(lidoEm)}</span>
          <button className={`${base.btnSecondary} ${base.btnSm}`} onClick={() => carregar(periodoId)} disabled={carregando}>{carregando ? 'Atualizando…' : 'Atualizar lista'}</button>
          <button className={`${base.btnSecondary} ${base.btnSm}`} onClick={baixar} disabled={visiveis.length === 0}>Baixar CSV (o que está na tela)</button>
        </div>
      </div>
      {visiveis.length === 0 ? (
        <p className={base.vazio}>Ninguém nesta situação.</p>
      ) : (
        <div style={{ overflowX: 'auto' }}>
          <table style={{ width: '100%', borderCollapse: 'collapse', fontSize: 13 }}>
            <thead>
              <tr style={{ textAlign: 'left', color: 'var(--text-secondary)' }}>
                <th style={{ padding: '6px 8px' }}>E-mail</th><th style={{ padding: '6px 8px' }}>Nome</th>
                <th style={{ padding: '6px 8px' }}>Situação</th><th style={{ padding: '6px 8px' }}>Aberturas</th><th style={{ padding: '6px 8px' }}>Cliques</th><th style={{ padding: '6px 8px' }}>Depois do clique</th><th style={{ padding: '6px 8px' }}>O que fazer</th>
              </tr>
            </thead>
            <tbody>
              {pagina_.map(d => {
                const s = SITUACOES[d.situacao];
                const det = detalheDaDevolucao(d);
                return (
                  <tr key={d.email} style={{ borderTop: '1px solid var(--border)' }}>
                    <td style={{ padding: '7px 8px', overflowWrap: 'anywhere' }}>{d.email}</td>
                    <td style={{ padding: '7px 8px' }}>{d.nome || '—'}</td>
                    <td style={{ padding: '7px 8px' }}>
                      <span style={{ background: s.fundo, color: s.cor, borderRadius: 999, padding: '2px 10px', fontSize: 12, fontWeight: 600, whiteSpace: 'nowrap' }}>{s.rotulo}</span>
                    </td>
                    <td style={{ padding: '7px 8px' }}>{d.aberturas || '—'}</td>
                    <td style={{ padding: '7px 8px', minWidth: 150 }}>
                      {clicou(d) ? (
                        <>
                          <b>{d.cliques} {d.cliques === 1 ? 'clique' : 'cliques'}</b>
                          <div style={{ color: 'var(--text-secondary)', fontSize: 12 }}>
                            {d.ultimoClique ? `${d.cliques === 1 ? '' : 'último em '}${formatarDataHora(d.ultimoClique)}` : ''}
                            {d.links && d.links.length > 0 ? <><br />{d.links.length === 1 ? 'Link: ' : 'Links: '}<span style={{ overflowWrap: 'anywhere' }}>{d.links.map(l => nomeDoLink(l)).join(', ')}</span></> : null}
                          </div>
                          {d.cliqueSuspeito ? <div style={{ fontSize: 12, color: '#b45309' }} title="Clique logo depois de abrir, ou em vários links de uma vez: pode ser verificação automática do provedor de e-mail">Possível clique automático</div> : null}
                        </>
                      ) : '—'}
                    </td>
                    <td style={{ padding: '7px 8px', minWidth: 170 }}>
                      {d.depoisDoClique ? (() => {
                        const x = DEPOIS_DO_CLIQUE[d.depoisDoClique.codigo];
                        return (
                          <>
                            <span style={{ background: x.fundo, color: x.cor, borderRadius: 999, padding: '2px 10px', fontSize: 12, fontWeight: 600, whiteSpace: 'nowrap' }}>{x.rotulo}</span>
                            <div style={{ color: 'var(--text-secondary)', fontSize: 12, marginTop: 2 }}>
                              {d.depoisDoClique.pediuEm && d.primeiroClique ? `Pediu em ${formatarDataHora(d.depoisDoClique.pediuEm)} (${depoisDe(d.primeiroClique, d.depoisDoClique.pediuEm)})`
                                : d.depoisDoClique.codigo === 'JaEraAssociado' ? `Vínculo desde ${d.depoisDoClique.associadoDesde?.split('-').reverse().join('/') ?? ''}, antes do clique`
                                : d.depoisDoClique.codigo === 'NaoSolicitou' ? 'Nenhum pedido com este e-mail depois do clique' : ''}
                            </div>
                          </>
                        );
                      })() : '—'}
                    </td>
                    <td style={{ padding: '7px 8px', color: 'var(--text-secondary)', maxWidth: 230 }}>
                      {det ? (
                        <>
                          {det.resumo ? <div style={{ color: 'var(--text-primary)', fontWeight: 600 }}>{det.resumo}</div> : null}
                          <div>{det.curta}</div>
                          <details style={{ fontSize: 12 }}><summary style={{ cursor: 'pointer' }}>Saiba mais</summary><div style={{ marginTop: 2 }}>{det.longa}</div></details>
                        </>
                      ) : s.dica}
                    </td>
                  </tr>
                );
              })}
            </tbody>
          </table>
        </div>
      )}
      <div style={{ display: 'flex', gap: 8, alignItems: 'center', justifyContent: 'flex-end', marginTop: 8 }}>
        <span className={base.info} style={{ fontSize: 13 }}>{visiveis.length ? `${ini + 1}–${ini + pagina_.length} de ${visiveis.length}` : ''}</span>
        <button className={`${base.btnSecondary} ${base.btnSm}`} aria-label="Página anterior" disabled={pagina === 0} onClick={() => setPagina(pagina - 1)}>‹</button>
        <button className={`${base.btnSecondary} ${base.btnSm}`} aria-label="Próxima página" disabled={ini + POR_PAGINA >= visiveis.length} onClick={() => setPagina(pagina + 1)}>›</button>
      </div>
    </div>
  );
}
