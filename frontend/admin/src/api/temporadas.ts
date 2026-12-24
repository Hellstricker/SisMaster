import type { Sexo } from './categorias';
import { enviar, obter } from './http';

export type TipoDesconto = 'Percentual' | 'Valor';

export interface TemporadaCategoria {
  id: string;
  categoriaId: string;
  nome: string;
  idadeMinima: number;
  sexo: Sexo | null;
  aceitaAbaixoIdadeMinima: boolean;
  minimoPeriodosEmQuadra: number;
  minimoPeriodosForaQuadra: number;
  /** Composição de idade exigida de cada equipe (vazia = sem exigência). */
  exigenciasDeIdade: { idadeMinima: number; quantidade: number }[];
  valor: number | null;
}

/** Desconto de quem joga exatamente esta combinação de categorias da temporada. */
export interface Desconto {
  id: string;
  temporadaCategoriaIds: string[];
  /** Nomes das categorias da combinação (calculado pela API). */
  categorias: string[];
  tipo: TipoDesconto;
  valor: number;
}

export interface DadosDesconto {
  temporadaCategoriaIds: string[];
  tipo: TipoDesconto;
  valor: number;
}

export interface TemporadaDetalhe {
  id: string;
  campeonatoId: string;
  /** Nome do campeonato (para a trilha de navegação e o título da aba). */
  campeonatoNome?: string;
  associacaoId: string;
  ano: number;
  /** Nome da temporada: período + edição (se houver). */
  rotulo?: string;
  edicao?: string | null;
  /** Data em que se mede a idade dos atletas (AAAA-MM-DD). */
  dataDeReferenciaDaIdade?: string;
  /** Período da associação a que a temporada pertence (o ano dela). */
  periodoId: string | null;
  periodoNome: string | null;
  /** Anuidade do período: cobrada uma vez por pessoa, só em campeonato de associados. */
  periodoAnuidade: number | null;
  status: string;
  dataInicioInscricoes: string;
  dataFimInscricoes: string;
  dataInicioCompeticao: string | null;
  dataFimCompeticao: string | null;
  inscricoesHabilitadas: boolean;
  valorBonificacaoPorAtleta: number;
  taxaInscricao: number | null;
  /** Último dia para pagar a taxa (aaaa-mm-dd); limita os links de pagamento da taxa. */
  dataLimiteDaTaxa: string | null;
  /** Plano de parcelas da cobrança final: mês da 1ª parcela (aaaa-mm), quantidade e dia do vencimento; nulos = sem plano. */
  planoPrimeiraParcela: string | null;
  planoNumeroParcelas: number | null;
  planoDiaVencimento: number | null;
  /** Máximo de parcelas no cartão (link de pagamento) só desta temporada; nulo = usa o padrão da associação. */
  parcelasNoCartaoTorneio: number | null;
  parcelasNoCartaoCustosFinais: number | null;
  padraoParcelasNoCartaoAssociacao: number;
  padraoParcelasNoCartaoTorneio: number;
  padraoParcelasNoCartaoCustosFinais: number;
  /** Aviso da diretoria, nos jogos, de atleta com parcela atrasada. */
  avisoDeAtrasoNosJogos: boolean;
  avisoDeAtrasoDias: number;
  /** Desconto por indicação (% por indicação e teto); nulos = desligado. */
  indicacaoPercentual: number | null;
  indicacaoLimitePercentual: number | null;
  duracaoDoQuartoMinutos: number;
  duracaoDaProrrogacaoMinutos: number;
  minimoAtletasPorEquipe: number;
  maximoAtletasPorEquipe: number;
  /** Jogador coringa (cesta de campo vale +1): a coluna do coringa na súmula só aparece quando ligado. */
  usaCoringa: boolean;
  /** Só associados (padrão) ou aberto a qualquer pessoa: em aberto, participar não cria vínculo de associado. */
  publico: 'Associados' | 'Aberto';
  descontos: Desconto[];
  categorias: TemporadaCategoria[];
}

export function obterTemporada(id: string): Promise<TemporadaDetalhe> {
  return obter<TemporadaDetalhe>(`/api/temporadas/${id}`, 'Erro ao carregar temporada');
}

export function adicionarCategoria(temporadaId: string, data: { categoriaId: string }): Promise<void> {
  return enviar('POST', `/api/temporadas/${temporadaId}/categorias`, data, 'Erro ao adicionar categoria');
}

export function removerCategoria(temporadaId: string, categoriaId: string): Promise<void> {
  return enviar('DELETE', `/api/temporadas/${temporadaId}/categorias/${categoriaId}`, undefined, 'Erro ao remover categoria');
}

export function definirValorCategoria(temporadaId: string, categoriaId: string, valor: number | null): Promise<void> {
  return enviar('PATCH', `/api/temporadas/${temporadaId}/categorias/${categoriaId}/valor`, { valor }, 'Erro ao definir valor');
}

export function definirPublico(temporadaId: string, publico: 'Associados' | 'Aberto'): Promise<void> {
  return enviar('PATCH', `/api/temporadas/${temporadaId}/publico`, { publico }, 'Erro ao definir o público da temporada');
}

export function definirRegrasDeJogo(temporadaId: string, duracaoDoQuartoMinutos: number, duracaoDaProrrogacaoMinutos: number, minimoAtletasPorEquipe: number, maximoAtletasPorEquipe: number, usaCoringa: boolean): Promise<void> {
  return enviar('PATCH', `/api/temporadas/${temporadaId}/regras-de-jogo`, { duracaoDoQuartoMinutos, duracaoDaProrrogacaoMinutos, minimoAtletasPorEquipe, maximoAtletasPorEquipe, usaCoringa }, 'Erro ao salvar as regras de jogo');
}

export function definirComposicaoPorIdade(temporadaId: string, categoriaId: string, exigencias: { idadeMinima: number; quantidade: number }[]): Promise<void> {
  return enviar('PUT', `/api/temporadas/${temporadaId}/categorias/${categoriaId}/composicao-por-idade`, { exigencias }, 'Erro ao salvar a composição de idade');
}

export function definirDataLimiteDaTaxa(temporadaId: string, data: string | null): Promise<void> {
  return enviar('PATCH', `/api/temporadas/${temporadaId}/data-limite-da-taxa`, { data }, 'Erro ao definir a data limite da taxa');
}

export function definirTaxaInscricao(temporadaId: string, taxa: number | null): Promise<void> {
  return enviar('PATCH', `/api/temporadas/${temporadaId}/taxa-inscricao`, { taxa }, 'Erro ao definir a taxa');
}

/** Liga (percentual e teto) ou desliga (percentual vazio) o desconto por indicação da temporada. */
export function configurarIndicacao(temporadaId: string, percentual: number | null, limite: number | null): Promise<void> {
  return enviar('PATCH', `/api/temporadas/${temporadaId}/indicacao`, { percentual, limite }, 'Erro ao salvar o desconto por indicação');
}

export function definirDesconto(temporadaId: string, desconto: DadosDesconto): Promise<void> {
  return enviar('PUT', `/api/temporadas/${temporadaId}/descontos`, desconto, 'Erro ao definir desconto');
}

export function removerDesconto(temporadaId: string, descontoId: string): Promise<void> {
  return enviar('DELETE', `/api/temporadas/${temporadaId}/descontos/${descontoId}`, undefined, 'Erro ao remover desconto');
}

export function gerarCobrancas(temporadaId: string, apenasSemCobranca = false): Promise<void> {
  return enviar('POST', `/api/temporadas/${temporadaId}/gerar-cobrancas${apenasSemCobranca ? '?apenasSemCobranca=true' : ''}`, undefined, 'Erro ao gerar cobranças');
}

export function alterarInscricoesHabilitadas(campeonatoId: string, temporadaId: string, habilitadas: boolean): Promise<void> {
  return enviar(
    'PATCH',
    `/api/campeonatos/${campeonatoId}/temporadas/${temporadaId}/inscricoes-habilitadas`,
    { habilitadas },
    'Erro ao alterar as inscrições',
  );
}

/** Números da temporada para a tela de detalhe (GET /api/temporadas/:id/resumo). */
export interface ResumoTemporada {
  fichas: number;
  pedidosPendentes: number;
  /** Por categoria da temporada (id da TemporadaCategoria): pedidos (inclusive recusados) e quantos estão pendentes. */
  categorias: Record<string, { pedidos: number; pendentes: number }>;
  equipesPorCategoria: Record<string, number>;
  fasesPorCategoria: Record<string, number>;
  equipes: number;
  fases: number;
  jogosTotal: number;
  jogosEmAberto: number;
  cobranca: {
    geradaEm: string | null;
    fichasComCobranca: number;
    fichasSemCobranca: number;
    previsto: number;
    recebido: number;
  };
}

export function obterResumo(temporadaId: string): Promise<ResumoTemporada> {
  return obter<ResumoTemporada>(`/api/temporadas/${temporadaId}/resumo`, 'Erro ao carregar o resumo da temporada');
}

export interface DatasDaTemporada {
  dataInicioInscricoes: string;
  dataFimInscricoes: string;
  dataInicioCompeticao?: string;
  dataFimCompeticao?: string;
  /** Data em que se mede a idade (AAAA-MM-DD); omitida = não muda. */
  dataDeReferenciaDaIdade?: string;
  /** Confirma mudanças que deixam pedidos fora da idade esperada. */
  confirmar?: boolean;
}

export function alterarDatas(temporadaId: string, datas: DatasDaTemporada): Promise<void> {
  return enviar('PATCH', `/api/temporadas/${temporadaId}/datas`, datas, 'Erro ao salvar as datas');
}

export function configurarBonificacao(campeonatoId: string, temporadaId: string, valorPorAtleta: number): Promise<void> {
  return enviar(
    'PATCH',
    `/api/campeonatos/${campeonatoId}/temporadas/${temporadaId}/bonificacao`,
    { valorPorAtleta },
    'Erro ao salvar a bonificação',
  );
}

/** Define o plano de parcelas da cobrança final; tudo nulo remove o plano. */
export function definirPlanoDePagamento(temporadaId: string, plano: { primeiraParcela: string | null; numeroParcelas: number | null; diaVencimento: number | null }): Promise<void> {
  return enviar('PATCH', `/api/temporadas/${temporadaId}/plano-de-pagamento`, plano, 'Erro ao salvar o plano de pagamento');
}

/** Ajusta, só nesta temporada, o máximo de parcelas no cartão da taxa de torneio e dos custos finais; nulo usa o padrão da associação. */
export function definirParcelasNoCartao(temporadaId: string, parcelas: { torneio: number | null; custosFinais: number | null }): Promise<void> {
  return enviar('PATCH', `/api/temporadas/${temporadaId}/parcelas-no-cartao`, parcelas, 'Erro ao salvar as parcelas no cartão');
}

/** Liga/desliga o aviso, aos diretores, de atleta com parcela atrasada e define a partir de quantos dias. */
export function definirRegrasDeAtraso(temporadaId: string, regras: { avisoDeAtrasoNosJogos: boolean; avisoDeAtrasoDias: number }): Promise<void> {
  return enviar('PATCH', `/api/temporadas/${temporadaId}/regras-de-atraso`, regras, 'Erro ao salvar o aviso de atraso');
}
