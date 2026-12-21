import { BASE, enviarComResposta, lerErro } from './http';
import type { Perfil } from '../auth/sessao';

export type SituacaoUsuario = 'Ativo' | 'Desativado' | 'Bloqueado';

export interface UsuarioResumo {
  id: string;
  nome: string;
  email: string;
  /** O perfil de equipe mais forte da conta. */
  perfil: Perfil | null;
  /** Todos os perfis de equipe da conta (uma conta pode ter vários). */
  perfis: Perfil[];
  /** A conta também é de Jogador no site (a própria pessoa soma esse perfil). */
  jogador: boolean;
  associacoes: string[];
  situacao: SituacaoUsuario;
  senhaTemporaria: boolean;
  /** Último login ou renovação de sessão; nulo se ainda não houve acesso depois desta função existir. */
  ultimoAcesso: string | null;
}

export interface DadosUsuario {
  nome: string;
  perfis: Perfil[];
  associacoes: string[];
}

const RAIZ = '/api/identidade/usuarios';

export async function listarUsuarios(): Promise<UsuarioResumo[]> {
  const res = await fetch(`${BASE}${RAIZ}`);
  if (!res.ok) throw await lerErro(res, 'Não foi possível carregar os usuários.');
  return (await res.json()) as UsuarioResumo[];
}

/** O e-mail já é de uma conta (em geral a do site): só se pergunta, nada foi alterado. */
export interface ContaExistente { contaExistente: true; jogador: boolean }

/** Cria o usuário. Se o e-mail já é de uma conta, devolve a pergunta; com `somarAContaExistente` soma os perfis a ela. */
export const criarUsuario = (dados: DadosUsuario & { email: string; somarAContaExistente?: boolean }) =>
  enviarComResposta<UsuarioResumo | ContaExistente>('POST', RAIZ, dados, 'Não foi possível criar o usuário.');

export const editarUsuario = (id: string, dados: DadosUsuario) =>
  enviarComResposta<UsuarioResumo>('PUT', `${RAIZ}/${id}`, dados, 'Não foi possível salvar o usuário.');

export type AcaoUsuario = 'desativar' | 'reativar' | 'desbloquear' | 'redefinir-senha';

export const acaoNoUsuario = (id: string, acao: AcaoUsuario) =>
  enviarComResposta<UsuarioResumo>('POST', `${RAIZ}/${id}/${acao}`, undefined, 'Não foi possível concluir a ação.');
