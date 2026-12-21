import { BASE, lerErro } from './http';

export interface DiaDeAcessos { dia: string; visitas: number; visitantes: number }
export interface PaginaMaisVista { pagina: string; visitas: number }
export interface AcessosDaAssociacao { associacaoId: string; sigla: string; visitas: number; visitantesPorDia: number; inscricoes: number }
export interface ResumoDeAcessos {
  dias: number;
  visitas: number;
  visitantesPorDia: number;
  visitantesNoPeriodo: number;
  inscricoes: number;
  serie: DiaDeAcessos[];
  paginas: PaginaMaisVista[];
  porAssociacao: AcessosDaAssociacao[];
}

export async function obterAcessosAoSite(dias: number, associacaoId?: string): Promise<ResumoDeAcessos> {
  const q = new URLSearchParams({ dias: String(dias) });
  if (associacaoId) q.set('associacaoId', associacaoId);
  const res = await fetch(`${BASE}/api/acessos-ao-site?${q}`);
  if (!res.ok) throw await lerErro(res, 'Não foi possível carregar os acessos ao site.');
  return (await res.json()) as ResumoDeAcessos;
}
