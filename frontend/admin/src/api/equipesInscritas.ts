import { BASE, enviar, enviarComResposta, lerErro, obter } from './http';
import type { ComprovanteDoPagamento, ComprovanteEnviado, ConfigDoLink, LinkDePagamentoOnline } from './inscricoes';

export type SituacaoEquipeInscrita = 'AguardandoConfirmacoes' | 'EmAnalise' | 'Aprovada' | 'Recusada';
export type StatusConvite = 'Enviado' | 'Confirmado' | 'Recusou' | 'Vencido';

export interface EquipeInscrita {
  id: string;
  protocolo: string;
  nome: string;
  categoria: string | null;
  responsavel: string;
  responsavelEmail: string;
  responsavelTelefone: string | null;
  situacao: SituacaoEquipeInscrita;
  enviadaEm: string;
  confirmados: number;
  emAberto: number;
  equipeId: string | null;
  minimo: number;
}

export interface EquipesInscritasDaTemporada {
  temporada: { id: string; campeonato: string | null; ano: number; taxaInscricao: number | null; aberta: boolean };
  equipes: EquipeInscrita[];
}

export interface AtletaInscrito {
  id: string;
  nome: string;
  email: string;
  ehResponsavel: boolean;
  cpf: string | null;
  nascimento: string | null;
  status: StatusConvite;
  respondidoEm: string | null;
  fichaId: string | null;
  pedidoId: string | null;
  pedido: 'Pendente' | 'AguardandoPagamento' | 'Efetivada' | 'Recusada' | null;
  taxaPaga: boolean;
  naEquipe: boolean;
}

export interface DetalheEquipeInscrita {
  id: string;
  protocolo: string;
  nome: string;
  categoria: string | null;
  taxa: number | null;
  situacao: SituacaoEquipeInscrita;
  motivoRecusa: string | null;
  justificativaExcecao: string | null;
  responsavel: { nome: string; email: string; telefone: string | null };
  minimo: number;
  maximo: number;
  confirmados: number;
  emAberto: number;
  /** Composição de idade exigida pela categoria e o que falta no elenco (nulo = sem exigência). */
  composicao: { exigencias: { idadeMinima: number; quantidade: number }[]; faltas: string[] } | null;
  atletas: AtletaInscrito[];
}

export interface ResultadoDaTaxa { inscricaoId: string; ok: boolean; erro: string | null }

export const listarEquipesInscritas = (temporadaId: string) =>
  obter<EquipesInscritasDaTemporada>(`/api/temporadas/${temporadaId}/equipes-inscritas`, 'Erro ao carregar as equipes inscritas');

export const obterEquipeInscrita = (id: string) =>
  obter<DetalheEquipeInscrita>(`/api/equipes-inscritas/${id}`, 'Erro ao carregar a equipe');

export const aprovarEquipeInscrita = (id: string, justificativaExcecao?: string) =>
  enviar('POST', `/api/equipes-inscritas/${id}/aprovar`, { justificativaExcecao: justificativaExcecao || null }, 'Erro ao aprovar a equipe');

export const recusarEquipeInscrita = (id: string, motivo: string) =>
  enviar('POST', `/api/equipes-inscritas/${id}/recusar`, { motivo }, 'Erro ao recusar a equipe');

/** Guarda o comprovante do pagamento da equipe (um arquivo para vários atletas) e diz se já foi usado antes. */
export async function enviarComprovanteDaEquipe(id: string, arquivo: File): Promise<ComprovanteEnviado> {
  const form = new FormData();
  form.append('arquivo', arquivo);
  const res = await fetch(`${BASE}/api/equipes-inscritas/${id}/comprovantes`, { method: 'POST', body: form });
  if (!res.ok) throw await lerErro(res, 'Erro ao enviar o comprovante');
  return (await res.json()) as ComprovanteEnviado;
}

/** Registra a taxa de vários atletas (a data é ISO AAAA-MM-DD), com um comprovante só. Os que falham voltam com o motivo, sem desfazer os demais. */
export const registrarTaxasDaEquipe = (id: string, dataPagamento: string, inscricaoIds: string[], comprovante?: ComprovanteDoPagamento) =>
  enviarComResposta<{ resultados: ResultadoDaTaxa[] }>('POST', `/api/equipes-inscritas/${id}/taxas`, { dataPagamento, inscricaoIds, ...comprovante }, 'Erro ao registrar as taxas');

/** Links de pagamento que cobrem a taxa dos atletas da equipe (um link pode cobrir vários atletas), mais a configuração da associação. */
export const listarLinksDaEquipe = (id: string) =>
  obter<{ config: ConfigDoLink; links: LinkDePagamentoOnline[] }>(`/api/equipes-inscritas/${id}/links-de-pagamento`, 'Erro ao carregar os links de pagamento');

export const gerarLinkDaEquipe = (id: string, d: { inscricaoIds: string[]; parcelas: number; cartao: boolean; pix: boolean; validadeEmDias: number }) =>
  enviarComResposta<LinkDePagamentoOnline>('POST', `/api/equipes-inscritas/${id}/links-de-pagamento`, d, 'Erro ao gerar o link de pagamento');
