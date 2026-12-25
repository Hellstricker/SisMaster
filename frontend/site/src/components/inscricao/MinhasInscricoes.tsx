'use client';

import Link from 'next/link';
import { useEffect, useState } from 'react';
import { type MinhaInscricao, type MinhasInscricoes as Dados, type SituacaoNoPeriodo, ROTULO_FICHA, ROTULO_PEDIDO, dataCurta, isoParaBr } from '@/lib/inscricao';
import { type MinhaEquipeItem, CLASSE_EQUIPE, ROTULO_EQUIPE } from '@/lib/equipe';
import { chamarApi, lerSessao, type SessaoDoSite } from '@/lib/sessao';

const ROTULO_PERIODO = { Associado: 'Associado', EmAndamento: 'Associação em andamento', SemVinculo: 'Sem vínculo' } as const;
const CLASSE_PERIODO = { Associado: 'st-Efetivada', EmAndamento: 'st-Pendente', SemVinculo: 'st-Recusada' } as const;

/** A lista das inscrições da conta, agrupada por período (o ano da associação) e, dentro dele, categoria por categoria (I6). */
export default function MinhasInscricoes() {
  const [sessao, setSessao] = useState<SessaoDoSite | null | undefined>(undefined);
  const [dados, setDados] = useState<Dados | null>(null);
  const [erro, setErro] = useState('');
  const [equipes, setEquipes] = useState<MinhaEquipeItem[]>([]);

  useEffect(() => {
    const s = lerSessao();
    setSessao(s);
    if (!s) return;
    void chamarApi<Dados>('GET', '/api/participante/inscricoes').then(r => {
      if (r.ok) setDados(r.dados);
      else { setErro(r.erro); if (r.expirou) setSessao(null); }
    });
    void chamarApi<{ equipes: MinhaEquipeItem[] }>('GET', '/api/participante/equipes').then(r => { if (r.ok) setEquipes(r.dados.equipes); });
  }, []);

  if (sessao === undefined) return <div className="card conta centro"><p>Carregando…</p></div>;
  if (!sessao) {
    return (
      <div className="card conta centro">
        <h1>Minhas inscrições</h1>
        <p className="muted">Entre na sua conta para ver as suas inscrições.</p>
        <Link className="btn primary block" href={`/entrar?voltar=${encodeURIComponent('/minhas-inscricoes')}`}>Entrar ou criar conta</Link>
      </div>
    );
  }
  if (erro) return <div className="card conta"><p className="aviso bad" role="alert">{erro}</p></div>;
  if (!dados) return <div className="card conta centro"><p>Carregando…</p></div>;

  const aguardando = dados.inscricoes.filter(i => i.situacao === 'AguardandoPagamento');

  // Cada ficha de campeonato de associados fica no período dela; torneio aberto não cria vínculo e vai num grupo à parte.
  const doPeriodo = (p: SituacaoNoPeriodo) => dados.inscricoes.filter(i => !i.aberta && i.periodoId === p.periodoId);
  const abertas = dados.inscricoes.filter(i => i.aberta);

  const cartao = (i: MinhaInscricao) => (
    <Link className={`card ficha${i.situacao === 'AguardandoPagamento' ? ' acao' : ''}`} key={i.id} href={`/minhas-inscricoes/${i.id}`} data-protocolo={i.protocolo ?? ''}>
      <div className="linha entre">
        <div>
          <h3>{i.soAssociacao ? `Associação ${i.periodo ?? i.ano}` : i.campeonato}</h3>
          <div className="muted small">
            {i.soAssociacao ? 'só associação, sem campeonato · ' : `Temporada ${i.ano} · `}
            {i.protocolo ? `protocolo #${i.protocolo} · ` : ''}enviada em {dataCurta(i.enviadaEm)}{i.origem === 'Diretoria' ? ' · feita pela diretoria' : ''}
          </div>
        </div>
        <div style={{ textAlign: 'right' }}>
          <span className={`badge st-${i.situacao}`}>{ROTULO_FICHA[i.situacao]}</span>
          <div className="ir small">{i.situacao === 'AguardandoPagamento' ? 'Pagar a taxa ›' : 'Ver detalhes ›'}</div>
        </div>
      </div>
      {!i.soAssociacao && (
        <div className="cats">
          {i.categorias.map(c => <span key={c.id}>{c.nome} <b className={`badge st-${c.status}`}>{ROTULO_PEDIDO[c.status]}</b></span>)}
        </div>
      )}
    </Link>
  );

  return (
    <>
      <div className="linha entre">
        <div><h1>Minhas inscrições</h1><p className="muted">Acompanhe cada pedido, categoria por categoria.</p></div>
        <Link className="btn primary" href="/#ins">Nova inscrição</Link>
      </div>

      {aguardando.length > 0 && (
        <p className="aviso warn" role="status">
          <b>Falta pagar a taxa</b> {aguardando.length === 1 ? 'da inscrição em ' : 'das inscrições em '}
          {aguardando.map((i, n) => (
            <span key={i.id}>{n > 0 && (n === aguardando.length - 1 ? ' e ' : ', ')}<Link href={`/minhas-inscricoes/${i.id}`}><b>{i.soAssociacao ? `Associação ${i.periodo ?? i.ano}` : `${i.campeonato} · ${i.ano}`}</b></Link></span>
          ))}
          . Abra a inscrição para ver como pagar.
        </p>
      )}

      {equipes.length === 0 && dados.inscricoes.length > 0 && <h2 className="sr">Inscrições individuais</h2>}
      {equipes.length > 0 && (
        <>
          <h2>Minhas equipes</h2>
          {equipes.map(e => (
            <Link className="card ficha" key={e.id} href={`/minhas-inscricoes/equipes/${e.id}`} data-equipe={e.nome}>
              <div className="linha entre">
                <div>
                  <h3>{e.nome}</h3>
                  <div className="muted small">{e.campeonato} · {e.ano} · {e.categoria} · protocolo #{e.protocolo} · enviada em {dataCurta(e.enviadaEm)}</div>
                </div>
                <span className={`badge ${CLASSE_EQUIPE[e.situacao]}`}>{ROTULO_EQUIPE[e.situacao]}</span>
              </div>
              <div className="linha entre"><span className="muted small">{e.confirmados} de {e.convidados} atletas confirmaram</span><span className="ir small">Ver detalhes ›</span></div>
            </Link>
          ))}
          {dados.inscricoes.length > 0 && <h2>Minhas inscrições individuais</h2>}
        </>
      )}

      {dados.inscricoes.length === 0 && equipes.length > 0 ? null : dados.inscricoes.length === 0 ? (
        <div className="card vazio">
          <p><b>Você ainda não fez nenhuma inscrição.</b></p>
          <p className="muted">Veja as temporadas com inscrições abertas.</p>
          <Link className="btn primary" href="/#ins">Ver inscrições abertas</Link>
        </div>
      ) : (
        <>
          {dados.periodos.map(p => (
            <section key={p.periodoId} aria-label={`Período ${p.periodo}`}>
              <div className="linha entre periodo">
                <h2>{p.periodo} <span className="muted small">· {p.associacao} · {isoParaBr(p.inicio)} a {isoParaBr(p.fim)}</span></h2>
                <span className={`badge ${CLASSE_PERIODO[p.situacao]}`}>{ROTULO_PERIODO[p.situacao]}{p.situacao === 'Associado' && p.desde ? ` desde ${isoParaBr(p.desde)}` : ''}</span>
              </div>
              {doPeriodo(p).map(cartao)}
            </section>
          ))}
          {abertas.length > 0 && (
            <section aria-label="Torneios abertos">
              <div className="linha entre periodo"><h2>Torneios abertos <span className="muted small">· participar não associa</span></h2></div>
              {abertas.map(cartao)}
            </section>
          )}
        </>
      )}
    </>
  );
}
