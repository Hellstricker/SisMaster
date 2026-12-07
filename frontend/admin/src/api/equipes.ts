import type { PerfilPessoa } from './inscricoes';
import { enviar, obter } from './http';

export interface AtletaItem {
  /** Id do vínculo com a equipe; vazio (Guid.Empty) quando ainda não está em equipe. */
  id: string;
  inscricaoCategoriaId: string;
  nome: string;
  perfil: PerfilPessoa;
  /** Saldo em aberto da cobrança final (aviso, não bloqueia). */
  saldoEmAberto: number | null;
  /** Jogos já iniciados em que foi relacionado (quem já jogou não pode ser removido, só transferido). */
  jogos: number;
  /** Equipes pelas quais jogou antes da atual, com o número de jogos em cada uma. */
  equipesAnteriores: { equipeId: string; equipeNome: string; jogos: number }[];
  /** Falso quando o atleta foi desligado (saiu do campeonato): não conta no elenco nem aparece para o mesário. */
  ativo: boolean;
  desligadoEm: string | null;
  motivoDoDesligamento: string | null;
  observacaoDoDesligamento: string | null;
}

export interface EquipeItem {
  id: string;
  nome: string;
  cor: string | null;
  atletas: AtletaItem[];
}

export interface CategoriaEquipes {
  temporadaCategoriaId: string;
  nome: string;
  equipes: EquipeItem[];
  semEquipe: AtletaItem[];
}

export interface EquipesDaTemporada {
  id: string;
  ano: number;
  status: string;
  permiteFormarEquipes: boolean;
  categorias: CategoriaEquipes[];
}

export function obterEquipesDaTemporada(temporadaId: string): Promise<EquipesDaTemporada> {
  return obter<EquipesDaTemporada>(`/api/temporadas/${temporadaId}/equipes`, 'Erro ao carregar as equipes');
}

export function criarEquipe(temporadaId: string, dados: { temporadaCategoriaId: string; nome: string; cor: string }): Promise<void> {
  return enviar('POST', `/api/temporadas/${temporadaId}/equipes`, dados, 'Erro ao criar equipe');
}

export function editarEquipe(equipeId: string, dados: { nome: string; cor: string }): Promise<void> {
  return enviar('PATCH', `/api/equipes/${equipeId}`, dados, 'Erro ao editar equipe');
}

export function excluirEquipe(equipeId: string): Promise<void> {
  return enviar('DELETE', `/api/equipes/${equipeId}`, undefined, 'Erro ao excluir equipe');
}

export function adicionarAtleta(equipeId: string, inscricaoCategoriaId: string): Promise<void> {
  return enviar('POST', `/api/equipes/${equipeId}/atletas`, { inscricaoCategoriaId }, 'Erro ao adicionar atleta');
}

export function removerAtleta(equipeId: string, atletaId: string): Promise<void> {
  return enviar('DELETE', `/api/equipes/${equipeId}/atletas/${atletaId}`, undefined, 'Erro ao remover atleta');
}

export function desligarAtleta(equipeId: string, atletaId: string, motivo: string, observacao: string): Promise<void> {
  return enviar('POST', `/api/equipes/${equipeId}/atletas/${atletaId}/desligar`, { motivo, observacao: observacao.trim() || null }, 'Erro ao desligar atleta');
}

export function religarAtleta(equipeId: string, atletaId: string): Promise<void> {
  return enviar('POST', `/api/equipes/${equipeId}/atletas/${atletaId}/religar`, undefined, 'Erro ao religar atleta');
}

/** Passa o atleta para outra equipe da categoria; com atletaTrocaId, troca por um atleta da outra equipe. */
export function transferirAtleta(equipeId: string, atletaId: string, equipeDestinoId: string, atletaTrocaId?: string): Promise<void> {
  return enviar('POST', `/api/equipes/${equipeId}/atletas/${atletaId}/transferir`, { equipeDestinoId, atletaTrocaId: atletaTrocaId ?? null }, 'Erro ao transferir atleta');
}
