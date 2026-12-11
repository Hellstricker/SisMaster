import { obter } from './http';
import type { JogoDoArbitro } from './arbitros';

/** Jogos em andamento e agendados para hoje (perfil Transmissão). */
export function listarJogosParaTransmissao(): Promise<{ jogos: JogoDoArbitro[] }> {
  return obter<{ jogos: JogoDoArbitro[] }>('/api/transmissao/jogos', 'Erro ao carregar os jogos');
}

/** Endereço da faixa de placar para a fonte "Navegador" do OBS: fundo transparente, sem login. O placar usa o id da súmula. */
export const linkDaFaixa = (sumulaId: string) => `${window.location.origin}/arbitros/placar.html?partidaId=${sumulaId}&transmissao=1`;
