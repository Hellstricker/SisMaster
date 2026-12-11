import { BASE, enviar, lerErro } from './http';

export interface ContaDoSite {
  id: string;
  nome: string;
  /** Com o meio escondido (m***@dominio.com). */
  email: string;
  confirmada: boolean;
  criadaEm: string | null;
  ultimoLink: string | null;
  ultimoAcesso: string | null;
  apagadaEm: string | null;
  termosVersao: string | null;
  desativada: boolean;
  dominioSuspeito: boolean;
}

export interface ContasDoSite {
  resumo: { semConfirmar: number; maisDeUmDia: number; vencemEmBreve: number };
  contas: ContaDoSite[];
}

const RAIZ = '/api/identidade/contas-do-site';

export async function listarContasDoSite(semConfirmar: boolean): Promise<ContasDoSite> {
  const res = await fetch(`${BASE}${RAIZ}?semConfirmar=${semConfirmar}`);
  if (!res.ok) throw await lerErro(res, 'Não foi possível carregar as contas do site.');
  const json = await res.json();
  return (json.data ?? json) as ContasDoSite;
}

/** Quais destas contas já têm cadastro (ficha de pessoa) ligado. */
export async function contasComFicha(ids: string[]): Promise<Set<string>> {
  if (ids.length === 0) return new Set();
  const res = await fetch(`${BASE}/api/contas-do-site/com-ficha`, { method: 'POST', headers: { 'Content-Type': 'application/json' }, body: JSON.stringify({ ids }) });
  if (!res.ok) return new Set();
  const json = await res.json();
  return new Set((json.data ?? json) as string[]);
}

export const reenviarConfirmacao = (id: string) =>
  enviar('POST', `${RAIZ}/${id}/reenviar-confirmacao`, undefined, 'Não foi possível reenviar o link.');

export const corrigirEmailDaConta = (id: string, email: string) =>
  enviar('POST', `${RAIZ}/${id}/corrigir-email`, { email }, 'Não foi possível corrigir o e-mail.');
