import type { Metadata } from 'next';
import Link from 'next/link';
import BotaoInscrever from '@/components/inscricao/BotaoInscrever';
import { obterCampeonatos, rotuloDaSituacao, type TemporadaItem } from '@/lib/api';

export const metadata: Metadata = { title: 'Campeonatos' };

const br = (iso?: string | null) => (iso ? iso.split('-').reverse().join('/') : '');
const plural = (n: number, um: string, varios: string) => `${n} ${n === 1 ? um : varios}`;

/** Em qual grupo a temporada aparece: o que dá para fazer agora vem primeiro; o histórico fica por ano. */
function grupoDe(t: TemporadaItem): 'abertas' | 'andamento' | 'proximos' | 'anteriores' {
  if (t.status === 'Encerrada') return 'anteriores';
  if (t.status === 'EmAndamento') return 'andamento';
  if (t.status === 'InscricoesAbertas' && t.inscricoesAbertasAgora !== false) return 'abertas';
  return 'proximos';
}

function resumo(t: TemporadaItem, grupo: string): string {
  const partes: string[] = [];
  if (t.categorias) partes.push(plural(t.categorias, 'categoria', 'categorias'));
  if (grupo === 'abertas' && t.fimInscricoes) partes.push(`inscrições até ${br(t.fimInscricoes)}`);
  if (grupo === 'andamento' && t.fimCompeticao) partes.push(`termina em ${br(t.fimCompeticao).slice(0, 5)}`);
  if (grupo === 'proximos') partes.push(t.status === 'InscricoesAbertas' ? `inscrições a partir de ${br(t.inicioInscricoes)}` : rotuloDaSituacao(t.status, t.inscricoesAbertasAgora));
  return partes.join(' · ');
}

function Cartao({ t, grupo }: { t: TemporadaItem; grupo: 'abertas' | 'andamento' | 'proximos' | 'anteriores' }) {
  const info = resumo(t, grupo);
  return (
    <div className={`card camp${grupo === 'abertas' ? ' acao' : ''}`} data-temporada={t.id}>
      <div>
        <Link href={`/campeonatos/${t.id}`} className="tit"><h3>{t.campeonato} <span className="muted">· {t.ano}</span></h3></Link>
        {info && <div className="muted small">{info}</div>}
      </div>
      {grupo === 'abertas' && <BotaoInscrever temporadaId={t.id} />}
      {grupo === 'andamento' && <Link className="ir small" href={`/campeonatos/${t.id}`}>Ver jogos ›</Link>}
      {grupo === 'proximos' && <Link className="ir small" href={`/campeonatos/${t.id}`}>Ver ›</Link>}
      {grupo === 'anteriores' && <span className="badge">{rotuloDaSituacao(t.status, t.inscricoesAbertasAgora)}</span>}
    </div>
  );
}

export default async function Campeonatos() {
  const temporadas = await obterCampeonatos();
  const por = (g: ReturnType<typeof grupoDe>) => (temporadas ?? []).filter(t => grupoDe(t) === g);
  const abertas = por('abertas'), andamento = por('andamento'), proximos = por('proximos'), anteriores = por('anteriores');
  const anos = [...new Set(anteriores.map(t => t.ano))].sort((a, b) => b - a);
  return (
    <main className="wrap">
      <h1>Campeonatos</h1>
      <p className="sub">Jogos, classificação e equipes de cada temporada.</p>
      {temporadas === null && <p className="aviso" role="status">Não foi possível carregar os campeonatos agora. Tente de novo em instantes.</p>}
      {temporadas && temporadas.length === 0 && <p className="muted">Ainda não há campeonatos publicados.</p>}
      {abertas.length > 0 && <><h2 className="grp">Inscrições abertas</h2>{abertas.map(t => <Cartao key={t.id} t={t} grupo="abertas" />)}</>}
      {andamento.length > 0 && <><h2 className="grp">Em andamento</h2>{andamento.map(t => <Cartao key={t.id} t={t} grupo="andamento" />)}</>}
      {proximos.length > 0 && <><h2 className="grp">Próximos</h2>{proximos.map(t => <Cartao key={t.id} t={t} grupo="proximos" />)}</>}
      {anos.length > 0 && (
        <>
          <h2 className="grp">Anteriores</h2>
          {anos.map((ano, i) => {
            const doAno = anteriores.filter(t => t.ano === ano);
            return (
              <details className="ano" key={ano} open={i === 0}>
                <summary>{ano} <span className="muted small">· {plural(doAno.length, 'campeonato', 'campeonatos')}</span></summary>
                {doAno.map(t => <Cartao key={t.id} t={t} grupo="anteriores" />)}
              </details>
            );
          })}
        </>
      )}
    </main>
  );
}
