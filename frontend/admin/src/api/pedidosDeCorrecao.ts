import { enviar, obter } from './http';

export type CampoDoPedido = 'Nome' | 'Nascimento' | 'Sexo';
export type SituacaoDoPedido = 'EmAnalise' | 'Aprovado' | 'Recusado';

export interface PedidoDeCorrecao {
  id: string;
  pessoaId: string;
  pessoa: string;
  cpfMascarado: string;
  campo: CampoDoPedido;
  valorAtual: string;
  valorNovo: string;
  motivo: string;
  criadoEm: string | null;
  situacao: SituacaoDoPedido;
  decididoEm: string | null;
  decididoPor: string | null;
  motivoDaDecisao: string | null;
  impacto: string[];
  foraDeCategoria: boolean;
}

export interface FilaDePedidos {
  contagem: { emAnalise: number; aprovados: number; recusados: number };
  pedidos: PedidoDeCorrecao[];
}

export const listarPedidosDeCorrecao = (associacaoId: string, situacao: SituacaoDoPedido) =>
  obter<FilaDePedidos>(`/api/associacoes/${associacaoId}/pedidos-de-correcao?situacao=${situacao}`, 'Erro ao carregar os pedidos de correção');

export const aprovarPedidoDeCorrecao = (associacaoId: string, pedidoId: string, confirmarImpacto: boolean) =>
  enviar('POST', `/api/associacoes/${associacaoId}/pedidos-de-correcao/${pedidoId}/aprovar`, { confirmarImpacto }, 'Erro ao aprovar o pedido');

export const recusarPedidoDeCorrecao = (associacaoId: string, pedidoId: string, motivo: string) =>
  enviar('POST', `/api/associacoes/${associacaoId}/pedidos-de-correcao/${pedidoId}/recusar`, { motivo }, 'Erro ao recusar o pedido');
