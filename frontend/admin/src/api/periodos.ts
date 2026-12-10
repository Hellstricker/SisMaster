import { enviar, enviarComResposta, obter } from './http';

export type SituacaoDoPeriodo = 'Futuro' | 'EmAndamento' | 'Encerrado';

/** O ano da associação: a ele pertencem o quadro de associados, a anuidade e as temporadas (campeonato no período). */
export interface PeriodoDaAssociacao {
  id: string;
  nome: string;
  /** AAAA-MM-DD */
  inicio: string;
  fim: string;
  /** Taxa de associação do período, paga uma vez por pessoa. Nulo = sem anuidade. */
  anuidade: number | null;
  temporadas: number;
  associados: number;
  situacao: SituacaoDoPeriodo;
}

export interface DadosDoPeriodo {
  nome: string;
  inicio: string;
  fim: string;
  anuidade: number | null;
}

export const listarPeriodos = (associacaoId: string) =>
  obter<PeriodoDaAssociacao[]>(`/api/associacoes/${associacaoId}/periodos`, 'Erro ao carregar os períodos');

export const criarPeriodo = (associacaoId: string, d: DadosDoPeriodo) =>
  enviarComResposta<{ id: string }>('POST', `/api/associacoes/${associacaoId}/periodos`, d, 'Erro ao criar o período');

export const atualizarPeriodo = (associacaoId: string, periodoId: string, d: DadosDoPeriodo) =>
  enviar('PUT', `/api/associacoes/${associacaoId}/periodos/${periodoId}`, d, 'Erro ao salvar o período');

export interface AssociadoDoPeriodo {
  pessoaId: string;
  nome: string;
  cpf: string;
  /** AAAA-MM-DD: o primeiro pagamento da taxa; nulo quando se associou sem ter o que pagar. */
  desde: string | null;
  /** Campeonatos de associados do período em que a pessoa participou. */
  origem: string;
  pago: number;
  inscricaoIds: string[];
}

export interface QuadroDoPeriodo {
  periodo: { id: string; nome: string; inicio: string; fim: string; anuidade: number | null };
  associados: AssociadoDoPeriodo[];
}

export const obterQuadroDoPeriodo = (associacaoId: string, periodoId: string) =>
  obter<QuadroDoPeriodo>(`/api/associacoes/${associacaoId}/periodos/${periodoId}/associados`, 'Erro ao carregar os associados do período');
