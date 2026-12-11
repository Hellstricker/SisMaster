/** Domínios de e-mail comuns no Brasil e a detecção de erro de digitação (gmial.com, hotmal.com…). Espelha DominiosDeEmail.cs da Identidade. */
const COMUNS = ['gmail.com', 'hotmail.com', 'outlook.com', 'yahoo.com', 'yahoo.com.br', 'icloud.com', 'uol.com.br', 'bol.com.br', 'terra.com.br', 'live.com', 'msn.com', 'ig.com.br', 'globo.com'];

function distancia(a: string, b: string): number {
  const d = Array.from({ length: a.length + 1 }, (_, i) => [i, ...Array<number>(b.length).fill(0)]);
  for (let j = 0; j <= b.length; j++) d[0][j] = j;
  for (let i = 1; i <= a.length; i++)
    for (let j = 1; j <= b.length; j++)
      d[i][j] = Math.min(d[i - 1][j] + 1, d[i][j - 1] + 1, d[i - 1][j - 1] + (a[i - 1] === b[j - 1] ? 0 : 1));
  return d[a.length][b.length];
}

/** Se o domínio não é um dos comuns mas está a até 2 letras de um, devolve o e-mail com o domínio corrigido; senão, null. */
export function sugerirCorrecaoDeEmail(email: string): string | null {
  const arroba = email.lastIndexOf('@');
  if (arroba <= 0 || arroba === email.length - 1) return null;
  const dominio = email.slice(arroba + 1).trim().toLowerCase();
  if (COMUNS.includes(dominio)) return null;
  const melhor = COMUNS.map(c => ({ c, d: distancia(dominio, c) })).filter(x => x.d <= 2).sort((a, b) => a.d - b.d)[0];
  return melhor ? email.slice(0, arroba + 1) + melhor.c : null;
}
