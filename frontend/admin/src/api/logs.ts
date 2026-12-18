import { BASE, lerErro } from './http';

export type GravidadeDoErro = 'Aviso' | 'Erro';

export interface GrupoDeErro {
  id: string;
  ultima: string;
  primeira: string;
  gravidade: GravidadeDoErro;
  origem: string;
  associacaoId: string | null;
  associacao: string | null;
  mensagem: string;
  detalhe: string | null;
  vezes: number;
  orientacao: string | null;
}
export interface ListaDeErros {
  grupos: GrupoDeErro[];
  totalDeGrupos: number;
  totalDeOcorrencias: number;
  erros: number;
  origens: string[];
  retencao: number;
}
export interface FiltroDeErros { de?: string; ate?: string; gravidade?: string; origem?: string; associacaoId?: string; busca?: string }

export interface RegistroDeAuditoria { id: string; em: string; usuarioId: string | null; acao: string; entidade: string; entidadeId: string | null; detalhe: string }
export interface ListaDeAuditoria { itens: RegistroDeAuditoria[]; total: number; pagina: number; tamanhoDaPagina: number; acoes: string[]; entidades: string[] }
export interface FiltroDeAuditoria { de?: string; ate?: string; usuarioId?: string; acao?: string; entidade?: string; busca?: string; pagina?: number }

export interface ChamadaDePagamento {
  id: string; em: string; provedor: string; operacao: string; metodo: string; url: string;
  statusHttp: number | null; duracaoEmMs: number; sucesso: boolean; associacaoId: string | null; associacao: string | null;
}
export interface ListaDeChamadas {
  itens: ChamadaDePagamento[]; total: number; mostrando: number; provedores: string[]; operacoes: string[]; retencao: number; retencaoDasFalhas: number;
}
export interface DetalheDaChamada {
  id: string; em: string; provedor: string; operacao: string; metodo: string; url: string;
  statusHttp: number | null; duracaoEmMs: number; sucesso: boolean; requisicao: string; resposta: string;
}
export interface FiltroDeChamadas { de?: string; ate?: string; provedor?: string; resultado?: string; operacao?: string; associacaoId?: string; busca?: string }

function consulta(filtro: object): string {
  const p = new URLSearchParams();
  for (const [k, v] of Object.entries(filtro)) if (v !== undefined && v !== '' && v !== null) p.set(k, String(v));
  const s = p.toString();
  return s ? `?${s}` : '';
}

async function ler<T>(caminho: string, erro: string): Promise<T> {
  const res = await fetch(`${BASE}${caminho}`);
  if (!res.ok) throw await lerErro(res, erro);
  return (await res.json()) as T;
}

export const listarErros = (f: FiltroDeErros) => ler<ListaDeErros>(`/api/logs/erros${consulta(f)}`, 'Não foi possível carregar os erros do sistema.');
export const listarChamadas = (f: FiltroDeChamadas) => ler<ListaDeChamadas>(`/api/logs/chamadas${consulta(f)}`, 'Não foi possível carregar as chamadas de pagamento.');
export const obterChamada = (id: string) => ler<DetalheDaChamada>(`/api/logs/chamadas/${encodeURIComponent(id)}`, 'Não foi possível carregar a chamada.');
export const listarAuditoria =(f: FiltroDeAuditoria) => ler<ListaDeAuditoria>(`/api/logs/auditoria${consulta(f)}`, 'Não foi possível carregar a auditoria.');

/** "CustoDoSistemaCriado" -> "Custo do sistema criado". */
export function rotuloDaAcao(acao: string): string {
  const t = acao.replace(/([a-z0-9])([A-Z])/g, '$1 $2').toLowerCase();
  return t.charAt(0).toUpperCase() + t.slice(1);
}
