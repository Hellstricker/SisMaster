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
