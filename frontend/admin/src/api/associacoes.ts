import { enviar, enviarComResposta, obter } from './http';
const BASE = import.meta.env.VITE_API_URL ?? '';

export interface Associacao {
  id: string;
  nome: string;
  sigla: string;
  uf: string;
  ativa: boolean;
  totalCampeonatos: number;
}

export interface Campeonato {
  id: string;
  nome: string;
  /** Falso = oculto do site público. */
  ativo?: boolean;
  /** Situação da temporada mais recente (InscricoesAbertas, EmAndamento...), se houver. */
  situacao?: string | null;
}

export interface AssociacaoDetalhe {
  id: string;
  nome: string;
  sigla: string;
  uf: string;
  ativa: boolean;
  campeonatos: Campeonato[];
}

export async function listarAssociacoes(): Promise<Associacao[]> {
  const res = await fetch(`${BASE}/api/associacoes`);
  if (!res.ok) throw new Error('Erro ao carregar associações');
  const json = await res.json();
  return json.data ?? json;
}

export async function criarAssociacao(body: { nome: string; sigla: string; uf: string }): Promise<void> {
  const res = await fetch(`${BASE}/api/associacoes`, {
    method: 'POST',
    headers: { 'Content-Type': 'application/json' },
    body: JSON.stringify(body),
  });
  if (!res.ok) {
    const err = await res.json().catch(() => ({}));
    throw new Error(err?.errors?.[0] ?? 'Erro ao criar associação');
  }
}

export async function alterarStatusAssociacao(id: string, ativa: boolean): Promise<void> {
  // Só o Administrador altera: a recusa (403) volta com a mensagem da API em vez de falhar calada.
  return enviar('PATCH', `/api/associacoes/${id}/status`, { ativa }, 'Erro ao alterar o status da associação');
}

export async function obterAssociacao(id: string): Promise<AssociacaoDetalhe> {
  const res = await fetch(`${BASE}/api/associacoes/${id}`);
  if (!res.ok) throw new Error('Associação não encontrada');
  const json = await res.json();
  return json.data ?? json;
}

export async function editarAssociacao(id: string, body: { nome: string; sigla: string; uf: string }): Promise<void> {
  const res = await fetch(`${BASE}/api/associacoes/${id}`, {
    method: 'PATCH',
    headers: { 'Content-Type': 'application/json' },
    body: JSON.stringify(body),
  });
  if (!res.ok) {
    const err = await res.json().catch(() => ({}));
    throw new Error(err?.errors?.[0] ?? 'Erro ao editar associação');
  }
}

export async function criarCampeonato(associacaoId: string, body: { nome: string }): Promise<void> {
  const res = await fetch(`${BASE}/api/associacoes/${associacaoId}/campeonatos`, {
    method: 'POST',
    headers: { 'Content-Type': 'application/json' },
    body: JSON.stringify(body),
  });
  if (!res.ok) {
    const err = await res.json().catch(() => ({}));
    throw new Error(err?.errors?.[0] ?? 'Erro ao criar campeonato');
  }
}

export interface PaginaPublicaDados {
  missao: string;
  quemSomos: string;
  gestaoDaDiretoria: string;
  whatsapp: string;
  instagram: string;
  email: string;
  ondeJogamos: string;
  /** Dados da controladora que entram na política de privacidade e nos termos de uso do site. */
  cnpj: string;
  endereco: string;
  encarregadoDeDados: string;
  emailPrivacidade: string;
  foroCidade: string;
}

export interface PaginaPublicaApi {
  missao: string | null;
  quemSomos: string | null;
  gestaoDaDiretoria: string | null;
  whatsapp: string | null;
  instagram: string | null;
  email: string | null;
  ondeJogamos: string | null;
  cnpj: string | null;
  endereco: string | null;
  encarregadoDeDados: string | null;
  emailPrivacidade: string | null;
  foroCidade: string | null;
}

/** O conteúdo das páginas "A associação" e "Contato" do site (vazio se ainda não preenchido). */
export function obterPaginaPublica(associacaoId: string): Promise<PaginaPublicaApi> {
  return obter<PaginaPublicaApi>(`/api/associacoes/${associacaoId}/pagina-publica`, 'Erro ao carregar a página pública');
}

/** Grava o conteúdo (substitui o anterior). Administrador ou Administrador da associação. */
export function salvarPaginaPublica(associacaoId: string, d: PaginaPublicaDados): Promise<void> {
  return enviar('PUT', `/api/associacoes/${associacaoId}/pagina-publica`, d, 'Erro ao salvar a página pública');
}

export interface VersaoLegalApi {
  versao: string;
  relevante: boolean;
  resumo: string;
  /** AAAA-MM-DD */
  vigenteDesde: string;
  publicadaPor: string;
  publicadaEm: string;
  temTextoPrivacidade: boolean;
  temTextoTermos: boolean;
  textoPrivacidade: string | null;
  textoTermos: string | null;
}

export interface TextosLegaisApi {
  vigente: string;
  /** Da mais nova à mais antiga. */
  versoes: VersaoLegalApi[];
}

/** O histórico de versões dos textos legais (política de privacidade e termos de uso). */
export function obterTextosLegais(associacaoId: string): Promise<TextosLegaisApi> {
  return obter<TextosLegaisApi>(`/api/associacoes/${associacaoId}/textos-legais`, 'Erro ao carregar os textos legais');
}

/** Publica uma versão nova (nunca edita as anteriores). Texto em branco = texto padrão do sistema. */
export function publicarTextoLegal(
  associacaoId: string,
  d: { relevante: boolean; resumo: string; textoPrivacidade: string; textoTermos: string },
): Promise<{ versao: string }> {
  return enviarComResposta('POST', `/api/associacoes/${associacaoId}/textos-legais`, d, 'Erro ao publicar os textos legais');
}

export type TipoDeChavePix = 'Cnpj' | 'Cpf' | 'Email' | 'Telefone' | 'Aleatoria';

export const ROTULOS_CHAVE_PIX: Record<TipoDeChavePix, string> = {
  Cnpj: 'CNPJ', Cpf: 'CPF', Email: 'E-mail', Telefone: 'Telefone', Aleatoria: 'Chave aleatória',
};

/** Dados para receber a taxa por Pix; usados nas mensagens de pagamento (e-mail e WhatsApp). */
export interface PagamentoDaAssociacao {
  tipo: TipoDeChavePix | null;
  chave: string | null;
  favorecido: string | null;
  banco: string | null;
}

export function obterPagamentoDaAssociacao(associacaoId: string): Promise<PagamentoDaAssociacao> {
  return obter<PagamentoDaAssociacao>(`/api/associacoes/${associacaoId}/pagamento`, 'Erro ao carregar os dados de pagamento');
}

export function salvarPagamentoDaAssociacao(associacaoId: string, d: PagamentoDaAssociacao): Promise<void> {
  return enviar('PUT', `/api/associacoes/${associacaoId}/pagamento`, d, 'Erro ao salvar os dados de pagamento');
}

/** Pagamento online por link (provedor e conta da associação). */
export interface PagamentoOnline {
  habilitado: boolean;
  /** Máximo de parcelas no cartão por tipo de cobrança. Torneio e custos finais são o padrão da associação (cada temporada pode ajustar). */
  parcelasAssociacao: number;
  parcelasTorneio: number;
  parcelasCustosFinais: number;
  validadePadraoEmDias: number;
  pessoaPodeGerar: boolean;
  baixaAutomatica: boolean;
  aceitaCartao: boolean;
  aceitaPix: boolean;
}

export interface PagamentoOnlineConfig extends PagamentoOnline {
  /** A associação tem provedor em uso com credenciais; sem isso o recurso não pode ser ligado. */
  disponivel: boolean;
  provedor: string | null;
  validadeMaximaEmDias: number;
  parcelasMaximas: number;
}

export function obterPagamentoOnline(associacaoId: string): Promise<PagamentoOnlineConfig> {
  return obter<PagamentoOnlineConfig>(`/api/associacoes/${associacaoId}/pagamento-online`, 'Erro ao carregar o pagamento online');
}

export function salvarPagamentoOnline(associacaoId: string, d: PagamentoOnline): Promise<void> {
  return enviar('PUT', `/api/associacoes/${associacaoId}/pagamento-online`, d, 'Erro ao salvar o pagamento online');
}

/** O site mostra o jogo em andamento (bloco "Ao vivo agora", placar e relógio)? Ligado por padrão. */
export function obterAoVivoNoSite(associacaoId: string): Promise<{ habilitado: boolean }> {
  return obter<{ habilitado: boolean }>(`/api/associacoes/${associacaoId}/ao-vivo-no-site`, 'Erro ao carregar a opção do ao vivo');
}

export function salvarAoVivoNoSite(associacaoId: string, habilitado: boolean): Promise<void> {
  return enviar('PUT', `/api/associacoes/${associacaoId}/ao-vivo-no-site`, { habilitado }, 'Erro ao salvar a opção do ao vivo');
}
