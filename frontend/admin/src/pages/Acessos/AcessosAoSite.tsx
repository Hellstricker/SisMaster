import { useEffect, useState } from 'react';
import { listarAssociacoes, type Associacao } from '../../api/associacoes';
import { obterAcessosAoSite, type ResumoDeAcessos } from '../../api/acessosAoSite';
import base from '../Fases/Fases.module.css';
import estilo from './AcessosAoSite.module.css';

const PERIODOS = [7, 30, 90];
const numero = (n: number) => n.toLocaleString('pt-BR');
const dataCurta = (iso: string) => new Date(`${iso}T00:00:00`).toLocaleDateString('pt-BR', { day: '2-digit', month: '2-digit' });

/** Acessos ao site público (só o Administrador): visitas por dia, páginas mais vistas e por associação. Contagem anônima, sem cookie nem IP. */
export default function AcessosAoSite() {
  const [associacoes, setAssociacoes] = useState<Associacao[]>([]);
  const [associacaoId, setAssociacaoId] = useState('');
  const [dias, setDias] = useState(30);
  const [dados, setDados] = useState<ResumoDeAcessos | null>(null);
  const [erro, setErro] = useState('');
  const [carregando, setCarregando] = useState(true);

  useEffect(() => { listarAssociacoes().then(setAssociacoes).catch(() => { /* o filtro só fica sem opções */ }); }, []);
  useEffect(() => {
    let atual = true;
    setCarregando(true);
    setErro('');
    obterAcessosAoSite(dias, associacaoId || undefined)
      .then(r => { if (atual) setDados(r); })
      .catch(e => { if (atual) setErro(e instanceof Error ? e.message : 'Não foi possível carregar os acessos.'); })
      .finally(() => { if (atual) setCarregando(false); });
    return () => { atual = false; };
  }, [dias, associacaoId]);

  const maior = Math.max(1, ...(dados?.serie.map(s => s.visitas) ?? [1]));

  return (
    <div className={base.page}>
      <h1 className={base.titulo}>Acessos ao site</h1>
      <p className={base.sub}>
        Visitas ao site público (não conta a área logada). A contagem é anônima: sem cookie, sem guardar o endereço (IP) e sem identificar a pessoa.
        O visitante é contado por um código que muda todo dia, então ninguém é seguido de um dia para o outro.
      </p>

      <div className={estilo.barra}>
        <label>
          Associação{' '}
          <select value={associacaoId} onChange={e => setAssociacaoId(e.target.value)} aria-label="Associação">
            <option value="">Todas</option>
            {associacoes.map(a => <option key={a.id} value={a.id}>{a.sigla || a.nome}</option>)}
          </select>
        </label>
        <span className={estilo.seg} role="group" aria-label="Período">
          {PERIODOS.map(p => (
            <button key={p} type="button" className={p === dias ? estilo.on : ''} aria-pressed={p === dias} onClick={() => setDias(p)}>{p} dias</button>
          ))}
        </span>
      </div>

      {erro && <p role="alert" style={{ color: 'var(--danger, #b91c1c)' }}>{erro}</p>}
      {carregando && !dados && <p>Carregando…</p>}

      {dados && (
        <div style={{ opacity: carregando ? 0.6 : 1 }}>
          <div className={estilo.kpis}>
            <div className={estilo.kpi}><small>Visitas (páginas abertas)</small><b>{numero(dados.visitas)}</b></div>
            <div className={estilo.kpi}><small>Visitantes por dia (média)</small><b>{numero(dados.visitantesPorDia)}</b></div>
            <div className={estilo.kpi}><small>Visitantes no período</small><b>{numero(dados.visitantesNoPeriodo)}</b><small>soma dos distintos de cada dia</small></div>
            <div className={estilo.kpi}><small>Inscrições feitas no período</small><b>{numero(dados.inscricoes)}</b><small>dados do próprio sistema</small></div>
          </div>

          <div className={estilo.cartao}>
            <h3>Visitas por dia</h3>
            <div className={estilo.grafico} role="img" aria-label="Gráfico de visitas por dia">
              {dados.serie.map(s => (
                <i key={s.dia} style={{ height: `${Math.max(2, (s.visitas / maior) * 100)}%` }} title={`${dataCurta(s.dia)}: ${s.visitas} visita(s), ${s.visitantes} visitante(s)`} />
              ))}
            </div>
            <div className={estilo.eixo}><span>{dataCurta(dados.serie[0].dia)}</span><span>{dataCurta(dados.serie[dados.serie.length - 1].dia)}</span></div>
          </div>

          <div className={estilo.duas}>
            <div className={estilo.cartao}>
              <h3>Páginas mais vistas</h3>
              {dados.paginas.length === 0 ? <p className={base.info}>Nenhuma visita no período.</p> : (
                <table className={estilo.tabela}>
                  <thead><tr><th>Página</th><th className={estilo.n}>Visitas</th></tr></thead>
                  <tbody>{dados.paginas.map(p => <tr key={p.pagina}><td>{p.pagina}</td><td className={estilo.n}>{numero(p.visitas)}</td></tr>)}</tbody>
                </table>
              )}
            </div>
            <div className={estilo.cartao}>
              <h3>Por associação</h3>
              {dados.porAssociacao.length === 0 ? <p className={base.info}>Nenhuma visita no período.</p> : (
                <table className={estilo.tabela}>
                  <thead><tr><th>Associação</th><th className={estilo.n}>Visitas</th><th className={estilo.n}>Visitantes/dia</th><th className={estilo.n}>Inscrições</th></tr></thead>
                  <tbody>
                    {dados.porAssociacao.map(a => (
                      <tr key={a.associacaoId}><td>{a.sigla}</td><td className={estilo.n}>{numero(a.visitas)}</td><td className={estilo.n}>{numero(a.visitantesPorDia)}</td><td className={estilo.n}>{numero(a.inscricoes)}</td></tr>
                    ))}
                  </tbody>
                </table>
              )}
            </div>
          </div>

          <p className={base.info} style={{ marginTop: 14 }}>
            O número nunca é exato: robôs de busca e verificadores conhecidos são descartados pelo tipo de navegador, mas alguns passam, e quem bloqueia a contagem não aparece.
            Os registros com mais de 24 meses são apagados sozinhos. Cada visita guarda só o dia, a associação, a página e o código do dia.
          </p>
        </div>
      )}
    </div>
  );
}
