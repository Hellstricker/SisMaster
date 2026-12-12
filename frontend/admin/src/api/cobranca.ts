import { enviar, enviarComResposta, obter } from './http';

export type CategoriaDeCusto = 'Hospedagem' | 'Dominio' | 'Email' | 'Desenvolvimento' | 'Suporte' | 'Outros';
export type PeriodicidadeDoCusto = 'Mensal' | 'Anual' | 'Unico';
export type FormaDePagamentoDoSistema = 'Pix' | 'Transferencia' | 'Dinheiro' | 'Outra';
export type SituacaoDaCobranca = 'SemCobranca' | 'Cobrada' | 'PagaParcialmente' | 'Paga';

export const ROTULO_CATEGORIA: Record<CategoriaDeCusto, string> = {
  Hospedagem: 'Hospedagem', Dominio: 'Domínio', Email: 'E-mail', Desenvolvimento: 'Desenvolvimento', Suporte: 'Suporte', Outros: 'Outros',
};
export const ROTULO_PERIODICIDADE: Record<PeriodicidadeDoCusto, string> = { Mensal: 'Mensal', Anual: 'Anual', Unico: 'Único' };
export const ROTULO_FORMA: Record<FormaDePagamentoDoSistema, string> = { Pix: 'Pix', Transferencia: 'Transferência', Dinheiro: 'Dinheiro', Outra: 'Outra' };
export const ROTULO_SITUACAO: Record<SituacaoDaCobranca, string> = { SemCobranca: 'Sem cobrança', Cobrada: 'Cobrada', PagaParcialmente: 'Paga parcialmente', Paga: 'Paga' };

export interface Custo {
  id: string;
  descricao: string;
  categoria: CategoriaDeCusto;
  periodicidade: PeriodicidadeDoCusto;
  valor: number;
  /** Quando foi pago (só registro; não define o período). */
  dataDoPagamento: string | null;
  /** A que período o custo se refere. */
  competenciaInicio: string;
  competenciaFim: string | null;
  observacao: string | null;
  noPeriodo: number | null;
}
export interface ListaDeCustos { custos: Custo[]; totalNoPeriodo: number | null }
export interface DadosDoCusto {
  descricao: string; categoria: CategoriaDeCusto; periodicidade: PeriodicidadeDoCusto; valor: number; dataDoPagamento: string | null; competenciaInicio: string; competenciaFim: string | null; observacao: string | null;
}

export interface LinhaDaVisaoGeral {
  periodoId: string; periodo: string; associacaoId: string; associacao: string; associados: number;
  valorBase: number | null; valorCobrado: number | null; cobrado: number; pago: number; saldo: number; situacao: SituacaoDaCobranca;
}
export interface VisaoGeral { totalCobrado: number; totalPago: number; emAberto: number; periodos: LinhaDaVisaoGeral[] }

export interface CobrancaGerada {
  id: string; numero: number; complementar: boolean; geradaEm: string | null; geradaPor: string | null; custoDoPeriodo: number; associadosUsados: number;
  margemPercentual: number; valorBase: number; valorCobrado: number; quantidade: number; total: number; observacao: string | null;
}
export interface PagamentoDaCobranca {
  id: string; data: string; forma: FormaDePagamentoDoSistema; valor: number; observacao: string | null; registradoPor: string | null;
  ativo: boolean; estornadoEm: string | null; motivoEstorno: string | null;
}
export interface DetalheDoPeriodo {
  periodo: { id: string; nome: string; inicio: string; fim: string; associacaoId: string; associacao: string };
  parametros: { margemPercentual: number; associadosPrevistos: number | null };
  apuracao: { custoDoPeriodo: number; associadosApurados: number; associadosUsados: number; custoPorAssociado: number; margemPorAssociado: number; valorBase: number | null };
  associadosJaCobrados: number;
  associadosACobrar: number;
  cobrancas: CobrancaGerada[];
  pagamentos: PagamentoDaCobranca[];
  resumo: { cobrado: number; pago: number; saldo: number; situacao: SituacaoDaCobranca };
}

const R = '/api/cobranca-sistema';

export const obterVisaoGeral = () => obter<VisaoGeral>(`${R}/visao-geral`, 'Erro ao carregar a cobrança do sistema');
export const listarCustos = (periodoId?: string) =>
  obter<ListaDeCustos>(`${R}/custos${periodoId ? `?periodoId=${periodoId}` : ''}`, 'Erro ao carregar os custos');
export const criarCusto = (d: DadosDoCusto) => enviarComResposta<{ id: string }>('POST', `${R}/custos`, d, 'Erro ao salvar o custo');
export const atualizarCusto = (id: string, d: DadosDoCusto) => enviar('PUT', `${R}/custos/${id}`, d, 'Erro ao salvar o custo');
export const excluirCusto = (id: string) => enviar('DELETE', `${R}/custos/${id}`, undefined, 'Erro ao excluir o custo');

export const obterPeriodoDaCobranca = (periodoId: string) => obter<DetalheDoPeriodo>(`${R}/periodos/${periodoId}`, 'Erro ao carregar o período');
export const salvarParametros = (periodoId: string, margemPercentual: number, associadosPrevistos: number | null) =>
  enviar('PUT', `${R}/periodos/${periodoId}/parametros`, { margemPercentual, associadosPrevistos }, 'Erro ao salvar os parâmetros');
export const gerarCobranca = (periodoId: string, valorCobrado: number, observacao: string | null) =>
  enviarComResposta<{ id: string; numero: number }>('POST', `${R}/periodos/${periodoId}/cobrancas`, { valorCobrado, observacao }, 'Erro ao gerar a cobrança');
export const registrarPagamentoDaCobranca = (periodoId: string, d: { data: string; forma: FormaDePagamentoDoSistema; valor: number; observacao: string | null }) =>
  enviarComResposta<{ id: string }>('POST', `${R}/periodos/${periodoId}/pagamentos`, d, 'Erro ao registrar o pagamento');
export const estornarPagamentoDaCobranca = (pagamentoId: string, motivo: string) =>
  enviar('POST', `${R}/pagamentos/${pagamentoId}/estornar`, { motivo }, 'Erro ao estornar o pagamento');
