import { BASE } from './http';

export interface ContadoresDaGestao {
  /** Pedidos de inscrição esperando análise (temporadas não encerradas, nas associações da pessoa). */
  inicio: number;
  /** Erros das últimas 24 horas; só o Administrador recebe (null para os demais). */
  logs: number | null;
}

/** Números do menu lateral. Falha em silêncio: o menu funciona sem eles. */
export async function obterContadores(): Promise<ContadoresDaGestao | null> {
  try {
    const res = await fetch(`${BASE}/api/gestao/contadores`);
    if (!res.ok) return null;
    const corpo = await res.json();
    const dados = corpo?.data ?? corpo;
    return { inicio: Number(dados.inicio ?? 0), logs: dados.logs == null ? null : Number(dados.logs) };
  } catch {
    return null;
  }
}
