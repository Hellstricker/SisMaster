import { BASE, lerErro } from '../api/http';
import { AREA_ARBITROS } from '../utils/area';

/**
 * Sessão do usuário: o token que a Identidade emite fica no localStorage, para ser lido também pelas telas estáticas
 * da mesa (/arbitros/*.html), que são outras páginas da mesma origem.
 */
const CHAVE = 'sismaster.sessao';
const EVENTO = 'sismaster:sessao';

export type Perfil = 'Administrador' | 'AdministradorDeAssociacao' | 'Arbitro' | 'Transmissao';

export const ROTULO_PERFIL: Record<Perfil, string> = {
  Administrador: 'Administrador',
  AdministradorDeAssociacao: 'Administrador de associação',
  Arbitro: 'Árbitro',
  Transmissao: 'Transmissão',
};

export interface Usuario {
  id: string;
  email: string;
  nome: string;
  perfil: Perfil;
  /** Perfis entre os quais a pessoa pode trocar sem digitar a senha (os da área em que entrou). Com mais de um aparece "Trocar perfil". */
  perfisDaArea?: Perfil[];
  associacoes: string[];
  /** Verdadeiro enquanto a pessoa usa uma senha temporária: precisa trocá-la antes de qualquer outra coisa. */
  trocarSenha: boolean;
}

export interface Sessao {
  accessToken: string;
  /** Momento (ms) em que o token vence. */
  expiraEm: number;
  /** Momento (ms) em que foi emitido. */
  emitidoEm: number;
  usuario: Usuario;
}

interface RespostaLogin {
  accessToken: string;
  expiresIn: number;
  userToken: Usuario;
}

export function lerSessao(): Sessao | null {
  try {
    const bruto = localStorage.getItem(CHAVE);
    if (!bruto) return null;
    const s = JSON.parse(bruto) as Sessao;
    return Date.now() < s.expiraEm ? s : null;
  } catch {
    return null;
  }
}

function salvar(s: Sessao | null) {
  try {
    if (s) localStorage.setItem(CHAVE, JSON.stringify(s));
    else localStorage.removeItem(CHAVE);
  } catch { /* navegador sem armazenamento: a sessão vale só até recarregar */ }
  window.dispatchEvent(new Event(EVENTO));
}

/** Avisa quando a sessão muda (nesta aba ou em outra). Devolve a função que cancela. */
export function aoMudarSessao(fn: () => void): () => void {
  const deOutraAba = (e: StorageEvent) => { if (e.key === CHAVE) fn(); };
  window.addEventListener(EVENTO, fn);
  window.addEventListener('storage', deOutraAba);
  return () => { window.removeEventListener(EVENTO, fn); window.removeEventListener('storage', deOutraAba); };
}

function dessa(r: RespostaLogin): Sessao {
  const agora = Date.now();
  return { accessToken: r.accessToken, emitidoEm: agora, expiraEm: agora + r.expiresIn * 1000, usuario: r.userToken };
}

async function receber(res: Response, erroPadrao: string): Promise<Sessao> {
  if (!res.ok) throw await lerErro(res, erroPadrao);
  return aceitar(await res.json() as RespostaLogin);
}

function aceitar(resposta: RespostaLogin): Sessao {
  // Conta do público (participante) não usa a gestão nem a mesa: não guarda sessão aqui e orienta a entrar pelo site.
  if ((resposta.userToken.perfil as string | null) === 'Participante')
    throw new Error('Esta conta é do site público. Entre pelo endereço /entrar do site (não pela gestão).');
  const sessao = dessa(resposta);
  salvar(sessao);
  return sessao;
}

const JSON_HEADERS = { 'Content-Type': 'application/json' };

/** A porta em que esta tela está: define com quais perfis a conta pode entrar (a gestão e a área de árbitros têm perfis diferentes). */
const AREA = AREA_ARBITROS ? 'arbitros' : 'gestao';

/**
 * Entra com e-mail e senha. Se a conta tem mais de um perfil nesta área, a primeira resposta devolve a lista para a pessoa escolher
 * (nenhum token sai); a tela chama de novo com o perfil escolhido.
 */
export async function entrar(email: string, senha: string, perfil?: Perfil): Promise<Sessao | { escolher: Perfil[] }> {
  const res = await fetch(`${BASE}/api/identidade/autenticar`, {
    method: 'POST', headers: JSON_HEADERS, body: JSON.stringify({ email, password: senha, area: AREA, perfil }),
  });
  if (!res.ok) throw await lerErro(res, 'Não foi possível entrar. Tente de novo.');
  const corpo = await res.json() as RespostaLogin & { escolherPerfil?: boolean; perfis?: Perfil[] };
  if (corpo.escolherPerfil && corpo.perfis) return { escolher: corpo.perfis };
  return aceitar(corpo);
}

/** Troca o perfil da sessão por outro da mesma área, sem pedir a senha de novo. O servidor confere se a conta tem o perfil. */
export async function trocarPerfil(perfil: Perfil): Promise<Sessao> {
  const res = await fetch(`${BASE}/api/identidade/trocar-perfil`, {
    method: 'POST', headers: JSON_HEADERS, body: JSON.stringify({ perfil }),
  });
  return receber(res, 'Não foi possível trocar de perfil.');
}

/** Define a nova senha com o link recebido por e-mail (e-mail + código). Não inicia sessão: a pessoa entra em seguida. */
export async function redefinirSenha(link: { usuario: string; email: string }, token: string, novaSenha: string, primeiro = false): Promise<void> {
  const res = await fetch(`${BASE}/api/identidade/redefinir-senha`, {
    method: 'POST', headers: JSON_HEADERS, body: JSON.stringify({ usuario: link.usuario || undefined, email: link.email || undefined, token, novaSenha, primeiro }),
  });
  if (!res.ok) throw await lerErro(res, 'Não foi possível definir a nova senha. Tente de novo.');
}

/** Pede o link de redefinição de senha por e-mail. A resposta é a mesma exista ou não a conta (a API não revela quais e-mails têm conta). */
export async function esqueciSenha(email: string): Promise<void> {
  const res = await fetch(`${BASE}/api/identidade/esqueci-senha`, {
    method: 'POST', headers: JSON_HEADERS, body: JSON.stringify({ email }),
  });
  if (!res.ok) throw await lerErro(res, 'Não foi possível enviar o pedido. Tente de novo.');
}

/** Troca o token por um novo (o fetch interceptado já manda o atual). Usado enquanto a pessoa está usando o sistema. */
export async function renovarSessao(): Promise<void> {
  const res = await fetch(`${BASE}/api/identidade/renovar`, { method: 'POST' });
  if (res.ok) await receber(res, '');
}

export async function trocarSenha(senhaAtual: string, novaSenha: string): Promise<Sessao> {
  const res = await fetch(`${BASE}/api/identidade/trocar-senha`, {
    method: 'POST', headers: JSON_HEADERS, body: JSON.stringify({ senhaAtual, novaSenha }),
  });
  return receber(res, 'Não foi possível trocar a senha.');
}

export function sair() {
  salvar(null);
}

/** Para onde cada perfil vai depois de entrar. */
export function homeDoPerfil(perfil: Perfil): string {
  return perfil === 'Arbitro' || perfil === 'Transmissao' ? '/arbitros/' : '/admin/';
}
