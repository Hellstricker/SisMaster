import { useEffect, useState } from 'react';
import { Link } from 'react-router-dom';
import { obterAssociacao } from '../../api/associacoes';
import { obterCampeonato } from '../../api/campeonatos';
import { listarFichasDaTemporada } from '../../api/inscricoes';
import { listarPedidosDeCorrecao } from '../../api/pedidosDeCorrecao';
import { obterResumo } from '../../api/temporadas';
import styles from './PainelHoje.module.css';

interface Item { chave: string; numero: number; texto: string; para: string; acao: string }

/**
 * "Hoje": o que precisa de ação da diretoria, no topo do início. Junta o que já existe nas telas (pedidos pendentes, comprovantes
 * a conferir, correções de dados, parcelas atrasadas) das temporadas em andamento ou com inscrições abertas.
 */
export default function PainelHoje({ associacaoId, nome }: { associacaoId: string; nome: string }) {
  const [itens, setItens] = useState<Item[] | null>(null);
  const [falhou, setFalhou] = useState(false);

  useEffect(() => {
    let vivo = true;
    (async () => {
      try {
        const assoc = await obterAssociacao(associacaoId);
        const lista: Item[] = [];
        let comprovantes = 0, atrasadas = 0, paraFinanceiro = '';
        const abertos = assoc.campeonatos.filter(c => c.situacao && c.situacao !== 'Encerrada');
        for (const c of abertos) {
          const camp = await obterCampeonato(c.id);
          for (const t of camp.temporadas.filter(x => x.status !== 'Encerrada')) {
            const [resumo, fichas] = await Promise.all([obterResumo(t.id), listarFichasDaTemporada(t.id)]);
            if (resumo.pedidosPendentes > 0) {
              lista.push({
                chave: `pend-${t.id}`, numero: resumo.pedidosPendentes, para: `/temporadas/${t.id}/inscricoes`, acao: 'Analisar inscrições ›',
                texto: `${resumo.pedidosPendentes === 1 ? 'pedido esperando' : 'pedidos esperando'} análise — ${camp.nome} ${t.ano}`,
              });
            }
            const comp = fichas.reduce((s, f) => s + (f.comprovantesAConferir ?? 0), 0);
            const atr = fichas.filter(f => (f.financeiro.parcelas ?? []).some(p => p.situacao === 'Atrasada')).length;
            if ((comp > 0 || atr > 0) && !paraFinanceiro) paraFinanceiro = `/temporadas/${t.id}/financeiro`;
            comprovantes += comp; atrasadas += atr;
          }
        }
        const correcoes = (await listarPedidosDeCorrecao(associacaoId, 'EmAnalise')).contagem.emAnalise;
        if (comprovantes > 0) lista.push({ chave: 'comp', numero: comprovantes, para: paraFinanceiro, acao: 'Ver financeiro ›', texto: comprovantes === 1 ? 'comprovante de pagamento a conferir' : 'comprovantes de pagamento a conferir' });
        if (correcoes > 0) lista.push({ chave: 'corr', numero: correcoes, para: `/associacoes/${associacaoId}/pedidos-de-correcao`, acao: 'Ver pedidos ›', texto: correcoes === 1 ? 'pedido de correção de dados' : 'pedidos de correção de dados' });
        if (atrasadas > 0) lista.push({ chave: 'atr', numero: atrasadas, para: paraFinanceiro, acao: 'Ver financeiro ›', texto: atrasadas === 1 ? 'ficha com parcela atrasada' : 'fichas com parcela atrasada' });
        if (vivo) setItens(lista);
      } catch {
        if (vivo) setFalhou(true);
      }
    })();
    return () => { vivo = false; };
  }, [associacaoId]);

  return (
    <section className={styles.painel} aria-labelledby="hoje-titulo" data-testid="painel-hoje">
      <h2 id="hoje-titulo" className={styles.titulo}>Hoje <span className={styles.sub}>· {nome}</span></h2>
      {falhou && <p className={styles.vazio}>Não foi possível montar o resumo agora. As listas abaixo continuam funcionando.</p>}
      {!falhou && itens === null && <p className={styles.vazio}>Verificando o que precisa de você…</p>}
      {itens && itens.length === 0 && <p className={styles.tudoCerto}>Nada esperando por você: sem pedidos para analisar, comprovantes a conferir, correções ou parcelas atrasadas.</p>}
      {itens && itens.length > 0 && (
        <div className={styles.grade}>
          {itens.map(i => (
            <Link key={i.chave} to={i.para} className={styles.cartao}>
              <b>{i.numero}</b>
              <span>{i.texto}</span>
              <em>{i.acao}</em>
            </Link>
          ))}
        </div>
      )}
    </section>
  );
}
