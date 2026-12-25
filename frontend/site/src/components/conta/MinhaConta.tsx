'use client';

import Link from 'next/link';
import { useCallback, useEffect, useState } from 'react';
import { isoParaBr } from '@/lib/inscricao';
import { dataEHora } from '@/lib/detalhe';
import { chamarApi, iniciarSessao, lerSessao, sair, type SessaoDoSite } from '@/lib/sessao';
import CampoSenha, { senhaValida } from './CampoSenha';
import DadosPessoais, { type PessoaDaConta } from './DadosPessoais';
import ParcelasDaConta from './ParcelasDaConta';

interface DadosDaConta {
  pessoa: PessoaDaConta | null;
  periodos: { periodoId: string; periodo: string; inicio: string; fim: string; associacao: string; situacao: 'Associado' | 'EmAndamento' | 'SemVinculo'; desde: string | null }[];
  autorizacoes: { protocolo: string | null; campeonato: string | null; ano: number | null; dados: string; imagem: string | null; versao: string | null }[];
}

type Aba = 'dados' | 'senha' | 'associacao' | 'parcelas' | 'autorizacoes';
const ABAS: { id: Aba; nome: string }[] = [{ id: 'dados', nome: 'Dados pessoais' }, { id: 'senha', nome: 'Senha' }, { id: 'associacao', nome: 'Associação' }, { id: 'parcelas', nome: 'Parcelas' }, { id: 'autorizacoes', nome: 'Autorizações' }];
const ROTULO_SITUACAO = { Associado: 'Associado', EmAndamento: 'Em andamento', SemVinculo: 'Sem vínculo' } as const;
const CLASSE_SITUACAO = { Associado: 'st-Efetivada', EmAndamento: 'st-Pendente', SemVinculo: 'st-Recusada' } as const;

/** Minha conta (I8): dados do cadastro (contato e endereço mudam na hora; nome, nascimento e sexo por pedido), troca de senha e as autorizações dadas em cada inscrição. */
export default function MinhaConta() {
  const [sessao, setSessao] = useState<SessaoDoSite | null | undefined>(undefined);
  const [dados, setDados] = useState<DadosDaConta | null>(null);
  const [erroCarga, setErroCarga] = useState('');
  const [aba, setAba] = useState<Aba>('dados');

  const [atual, setAtual] = useState('');
  const [nova, setNova] = useState('');
  const [repete, setRepete] = useState('');
  const [msgSenha, setMsgSenha] = useState<{ ok: boolean; texto: string } | null>(null);
  const [ocupado, setOcupado] = useState(false);

  const carregar = useCallback(async () => {
    const r = await chamarApi<DadosDaConta>('GET', '/api/participante/conta');
    if (!r.ok) { setErroCarga(r.erro); if (r.expirou) setSessao(null); return; }
    setDados(r.dados);
  }, []);

  useEffect(() => {
    const s = lerSessao();
    setSessao(s);
    if (s) void carregar();
    const doEndereco = window.location.hash.slice(1) as Aba;
    if (ABAS.some(a => a.id === doEndereco)) setAba(doEndereco);
  }, [carregar]);

  // Estando na página, o menu da conta só troca o "#" do endereço: a aba acompanha (sem "#" = Dados pessoais).
  useEffect(() => {
    const seguir = () => {
      const id = window.location.hash.slice(1) as Aba;
      setAba(ABAS.some(a => a.id === id) ? id : 'dados');
      setMsgSenha(null);
    };
    window.addEventListener('hashchange', seguir);
    return () => window.removeEventListener('hashchange', seguir);
  }, []);

  if (sessao === undefined) return <div className="card conta centro"><p>Carregando…</p></div>;
  if (!sessao) {
    return (
      <div className="card conta centro">
        <h1>Minha conta</h1>
        <p className="muted">Entre na sua conta para ver os seus dados.</p>
        <Link className="btn primary block" href={`/entrar?voltar=${encodeURIComponent('/minha-conta')}`}>Entrar ou criar conta</Link>
      </div>
    );
  }
  if (erroCarga) return <div className="card conta"><p className="aviso bad" role="alert">{erroCarga}</p></div>;
  if (!dados) return <div className="card conta centro"><p>Carregando…</p></div>;

  const p = dados.pessoa;

  async function trocarSenha() {
    setMsgSenha(null);
    if (!atual) return setMsgSenha({ ok: false, texto: 'Informe a senha atual.' });
    if (!senhaValida(nova)) return setMsgSenha({ ok: false, texto: 'A nova senha precisa de 8 caracteres ou mais, com letra e número.' });
    if (nova !== repete) return setMsgSenha({ ok: false, texto: 'As duas senhas novas não são iguais.' });
    setOcupado(true);
    const r = await chamarApi<Parameters<typeof iniciarSessao>[0]>('POST', '/api/identidade/trocar-senha', { senhaAtual: atual, novaSenha: nova });
    setOcupado(false);
    if (!r.ok) return setMsgSenha({ ok: false, texto: r.erro });
    iniciarSessao(r.dados);   // o servidor devolve um token novo
    setAtual(''); setNova(''); setRepete('');
    setMsgSenha({ ok: true, texto: 'Senha alterada.' });
  }

  return (
    <div className="caixa-conta">
      <h1>Minha conta</h1>
      <p className="muted">Seus dados, sua senha e as autorizações que você deu.</p>

      <div className="abas" role="tablist">
        {ABAS.map(a => (
          <button key={a.id} role="tab" aria-selected={aba === a.id} className={aba === a.id ? 'on' : ''} onClick={() => { setAba(a.id); setMsgSenha(null); }}>{a.nome}</button>
        ))}
      </div>

      {aba === 'dados' && (
        <section className="card" aria-label="Dados pessoais">
          <h2>Dados pessoais</h2>
          {!p ? (
            <p className="muted">Você ainda não tem cadastro. Ele é criado quando você faz a primeira inscrição. <Link href="/#ins">Ver inscrições abertas</Link></p>
          ) : (
            <DadosPessoais pessoa={{ ...p, email: sessao.usuario.email }} aoSalvar={() => void carregar()} />
          )}
        </section>
      )}

      {aba === 'senha' && (
        <section className="card" aria-label="Alterar senha">
          <h2>Alterar senha</h2>
          <CampoSenha id="mc-atual" rotulo="Senha atual" valor={atual} aoMudar={setAtual} />
          <CampoSenha id="mc-nova" rotulo="Nova senha" valor={nova} aoMudar={setNova} nova />
          <CampoSenha id="mc-repete" rotulo="Repita a nova senha" valor={repete} aoMudar={setRepete} autoComplete="new-password" />
          {msgSenha && <p className={`aviso ${msgSenha.ok ? 'ok' : 'bad'}`} role="status">{msgSenha.texto}</p>}
          <button className="btn primary" type="button" disabled={ocupado} onClick={trocarSenha}>Alterar senha</button>
        </section>
      )}

      {aba === 'associacao' && (
        <section className="card" aria-label="Associação">
          <h2>Associação</h2>
          <p className="muted">Você se associa por <b>período</b> (em geral, o ano da associação) e a taxa de associação é paga <b>uma vez por período</b>: dentro dele, você joga quantos campeonatos de associados quiser. Em <b>torneios abertos</b> você participa sem se associar.</p>
          {dados.periodos.length === 0 ? (
            <p className="muted">Você ainda não tem inscrições em campeonatos de associados. <Link href="/#ins">Ver inscrições abertas</Link></p>
          ) : (
            <>
              <h3>Associado em</h3>
              <div className="tabela-rolavel">
                <table>
                  <thead><tr><th>Período</th><th>Situação</th></tr></thead>
                  <tbody>
                    {dados.periodos.map(p => (
                      <tr key={p.periodoId}>
                        <td><b>{p.periodo}</b><div className="small muted">{p.associacao} · {isoParaBr(p.inicio)} a {isoParaBr(p.fim)}</div></td>
                        <td>
                          <span className={`badge ${CLASSE_SITUACAO[p.situacao]}`}>{ROTULO_SITUACAO[p.situacao]}</span>
                          {p.desde && <div className="small muted">desde {isoParaBr(p.desde)}</div>}
                          {p.situacao === 'EmAndamento' && <div className="small muted">taxa ainda não paga ou inscrição em análise</div>}
                        </td>
                      </tr>
                    ))}
                  </tbody>
                </table>
              </div>
            </>
          )}
          <p className="small muted">Para encerrar um vínculo ou tirar uma dúvida sobre ele, fale com a diretoria: <Link href="/contato">contato</Link>.</p>
        </section>
      )}

      {aba === 'parcelas' && <ParcelasDaConta />}

      {aba === 'autorizacoes' && (
        <section className="card" aria-label="Autorizações">
          <h2>Autorizações</h2>
          {dados.autorizacoes.length === 0 ? (
            <p className="muted">Você ainda não deu nenhuma autorização: elas são pedidas a cada inscrição.</p>
          ) : (
            <div className="tabela-rolavel">
              <table>
                <thead><tr><th>Inscrição</th><th>Autorização</th><th>Quando</th><th>Termo</th></tr></thead>
                <tbody>
                  {dados.autorizacoes.flatMap((a, k) => {
                    const origem = <><b>{a.campeonato} · {a.ano}</b>{a.protocolo && <div className="small muted">#{a.protocolo}</div>}</>;
                    const termo = a.versao ? `v${a.versao}` : '—';
                    const linhas = [<tr key={`${k}d`}><td>{origem}</td><td>Tratamento de dados pessoais (LGPD)</td><td>{dataEHora(a.dados)}</td><td>{termo}</td></tr>];
                    if (a.imagem) linhas.push(<tr key={`${k}i`}><td>{origem}</td><td>Uso de imagem e dados para divulgação</td><td>{dataEHora(a.imagem)}</td><td>{termo}</td></tr>);
                    return linhas;
                  })}
                </tbody>
              </table>
            </div>
          )}
          <p className="small muted">Para revogar uma autorização, ou pedir cópia ou eliminação dos seus dados, fale com a diretoria: <Link href="/privacidade">política de privacidade</Link> e <Link href="/contato">contato</Link>.</p>
        </section>
      )}

      <p><button className="btn" type="button" onClick={() => sair()}>Sair da conta</button></p>
    </div>
  );
}
