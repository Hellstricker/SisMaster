'use client';

import Link from 'next/link';
import { useEffect, useState } from 'react';
import { chamarApi, lerSessao, type SessaoDoSite } from '@/lib/sessao';
import { isoParaBr } from '@/lib/inscricao';

interface MinhaAssociacao { status: 'Pendente' | 'AguardandoPagamento' | 'Efetivada' | 'Recusada'; origem: string; direta: boolean; desde: string | null; motivoRecusa: string | null; pago: number; podeGerarLink: boolean; link: { url: string; expiraEm: string; valor: number } | null }
interface PeriodoParaAssociar {
  periodoId: string; periodo: string; associacao: string; inicio: string; fim: string; anuidade: number | null; podePedir: boolean; minha: MinhaAssociacao | null;
}
interface Dados { vinculada: boolean; periodos: PeriodoParaAssociar[] }

const moeda = (v: number) => v.toLocaleString('pt-BR', { style: 'currency', currency: 'BRL' });
const ROTULO = { Pendente: 'Em análise', AguardandoPagamento: 'Aprovado, aguardando pagamento', Efetivada: 'Associado(a)', Recusada: 'Recusado' } as const;
const CLASSE = { Pendente: 'st-Pendente', AguardandoPagamento: 'st-Pendente', Efetivada: 'st-Efetivada', Recusada: 'st-Recusada' } as const;

/** Associe-se: pedir a associação do período sem participar de campeonato e acompanhar a situação do pedido. */
export default function Associese() {
  const [sessao, setSessao] = useState<SessaoDoSite | null | undefined>(undefined);
  const [dados, setDados] = useState<Dados | null>(null);
  const [erro, setErro] = useState('');
  const [aviso, setAviso] = useState('');
  const [aceite, setAceite] = useState<Record<string, boolean>>({});
  const [enviando, setEnviando] = useState('');

  const carregar = () => chamarApi<Dados>('GET', '/api/participante/associacao/periodos').then(r => {
    if (r.ok) setDados(r.dados); else { setErro(r.erro); if (r.expirou) setSessao(null); }
  });

  useEffect(() => {
    const s = lerSessao();
    setSessao(s);
    if (s) void carregar();
  }, []);

  const pagar = async (periodoId: string) => {
    setAviso(''); setEnviando(periodoId);
    const r = await chamarApi<{ url: string }>('POST', `/api/participante/associacao/periodos/${periodoId}/link`, {});
    setEnviando('');
    if (!r.ok) { setAviso(r.erro); return; }
    window.location.href = r.dados.url;
  };

  const pedir = async (periodoId: string) => {
    setAviso(''); setEnviando(periodoId);
    const r = await chamarApi('POST', `/api/participante/associacao/periodos/${periodoId}/pedido`, { aceiteDados: !!aceite[periodoId] });
    setEnviando('');
    if (!r.ok) { setAviso(r.erro); return; }
    setAviso('Pedido enviado. A diretoria vai analisar e você acompanha por aqui.');
    await carregar();
  };

  if (sessao === undefined) return <div className="card conta centro"><p>Carregando…</p></div>;
  if (!sessao) {
    return (
      <div className="card conta centro">
        <h1>Associe-se</h1>
        <p className="muted">Entre na sua conta para pedir a associação.</p>
        <Link className="btn primary block" href={`/entrar?voltar=${encodeURIComponent('/associe-se')}`}>Entrar ou criar conta</Link>
      </div>
    );
  }
  if (erro) return <div className="card conta"><p className="aviso bad" role="alert">{erro}</p></div>;
  if (!dados) return <div className="card conta centro"><p>Carregando…</p></div>;

  return (
    <>
      <h1>Associe-se</h1>
      <p className="muted">Peça a associação do período sem precisar participar de um campeonato. A diretoria analisa o pedido e combina com você o pagamento da anuidade.</p>
      {aviso && <p className="aviso warn" role="status">{aviso}</p>}
      {!dados.vinculada && (
        <p className="aviso warn" role="status">
          Seu cadastro ainda não está completo. Ele é feito na primeira inscrição; se preferir, <Link href="/contato">fale com a diretoria</Link>.
        </p>
      )}
      {dados.periodos.length === 0 && <div className="card"><p className="muted">Nenhum período aberto para associação no momento.</p></div>}
      {dados.periodos.map(p => (
        <section className="card ficha" key={p.periodoId} data-testid="periodo-para-associar">
          <div className="linha entre">
            <div>
              <h3>{p.associacao} · {p.periodo}</h3>
              <div className="muted small">{isoParaBr(p.inicio)} a {isoParaBr(p.fim)} · anuidade {p.anuidade ? moeda(p.anuidade) : 'ainda não definida'}</div>
            </div>
            {p.minha && <span className={`badge ${CLASSE[p.minha.status]}`}>{ROTULO[p.minha.status]}</span>}
          </div>
          {p.minha?.status === 'AguardandoPagamento' && (
            <>
              <p className="small">
                Seu pedido foi aprovado. {p.minha.link || p.minha.podeGerarLink
                  ? `Pague a anuidade de ${moeda(p.anuidade ?? 0)} pelo link seguro; a confirmação é automática.`
                  : `Combine o pagamento de ${moeda(p.anuidade ?? 0)} com a diretoria; assim que ela registrar, você fica associado(a).`}
              </p>
              {p.minha.link && <a className="btn primary" href={p.minha.link.url}>Pagar agora</a>}
              {!p.minha.link && p.minha.podeGerarLink && <button className="btn primary" disabled={enviando === p.periodoId} onClick={() => void pagar(p.periodoId)}>Pagar agora</button>}
            </>
          )}
          {p.minha?.status === 'Efetivada' && <p className="small">Você é associado(a) neste período{p.minha.desde ? ` desde ${isoParaBr(p.minha.desde)}` : ''}.</p>}
          {p.minha?.status === 'Recusada' && <p className="small">Pedido recusado{p.minha.motivoRecusa ? `: ${p.minha.motivoRecusa}` : ''}. Em caso de dúvida, fale com a diretoria.</p>}
          {p.minha?.status === 'Pendente' && <p className="small">Seu pedido está em análise pela diretoria.</p>}
          {p.podePedir && dados.vinculada && (
            <>
              <label className="small" style={{ display: 'block', margin: '8px 0' }}>
                <input type="checkbox" checked={!!aceite[p.periodoId]} onChange={e => setAceite({ ...aceite, [p.periodoId]: e.target.checked })} /> Autorizo o tratamento dos meus dados pessoais para a associação (<Link href="/privacidade">política de privacidade</Link>)
              </label>
              <button className="btn primary" disabled={!aceite[p.periodoId] || enviando === p.periodoId} onClick={() => void pedir(p.periodoId)}>Pedir associação</button>
            </>
          )}
        </section>
      ))}
    </>
  );
}
