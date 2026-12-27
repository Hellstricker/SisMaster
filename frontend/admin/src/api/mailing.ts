import { BASE, enviar, enviarComResposta, lerErro, obter } from './http';

export interface SituacaoMailing {
  /** O servidor tem a chave que criptografa as chaves do Mailchimp (SEGREDOS_CHAVE). Sem ela não dá para conectar a conta. */
  protecaoDisponivel: boolean;
  configurado: boolean;
  nomeDoRemetente: string | null;
  emailDoRemetente: string | null;
  servidor: string | null;
  idDoPublico: string | null;
  conectado: boolean;
  nomeDaConta: string | null;
  nomeDoPublico: string | null;
  inscritos: number | null;
  erro: string | null;
  /** Quantos e-mails já saíram do mailing (descadastrados ou barrados) e quando foram atualizados pela última vez. */
  saidas: number;
  saidasAtualizadasEm: string | null;
  /** Limites do plano do Mailchimp (padrão: plano grátis). 0 = sem limite. */
  limiteDeContatos: number;
  limiteDeEnviosNoMes: number;
  limiteDeEnviosNoDia: number;
  /** E-mails de campanha que o SisMaster já disparou neste mês e hoje (envios feitos direto no Mailchimp não entram). */
  enviosNoMes: number;
  enviosHoje: number;
}

export interface PublicoMailchimp { id: string; nome: string; inscritos: number }

export interface ConfiguracaoDados { chaveApi: string; idDoPublico: string; nomeDoRemetente: string; emailDoRemetente: string }

export interface LinhaInvalida { linha: number; valor: string; motivo: string }

export interface AnaliseDeContatos {
  linhasNoArquivo: number;
  validos: number;
  duplicados: number;
  /** Válidos que já saíram do mailing: não são enviados. */
  jaSairam: number;
  invalidos: number;
  exemplosDeInvalidos: LinhaInvalida[];
}

export interface ResultadoEnvioDeContatos {
  linhasNoArquivo: number;
  enviados: number;
  duplicados: number;
  invalidos: number;
  jaSairam: number;
  mailchimp: { novos: number; jaExistiam: number; descadastrados: number; recusados: number; exemplosDeRecusa: string[] };
}

export type DestinoDoConvite = 'Campeonatos' | 'Entrar' | 'Outro';

export interface CampanhaDados { assunto: string; mensagem: string; textoDoBotao: string; destino: DestinoDoConvite; enderecoDoDestino: string }

export interface CampanhaDetalhe extends CampanhaDados { id: string; situacao: string; testeEnviadoEm: string | null }

export interface CampanhaResumo {
  id: string;
  assunto: string;
  situacao: 'Rascunho' | 'Enviando' | 'Enviada';
  criadaEm: string;
  testeEnviadoEm: string | null;
  disparadaEm: string | null;
  disparadaPor: string | null;
  destinatarios: number | null;
  enviados: number | null;
  taxaDeAbertura: number | null;
  taxaDeCliques: number | null;
  /** Pessoas que abriram e que clicaram (únicas); nulo enquanto o relatório do Mailchimp não existe. */
  aberturas: number | null;
  cliques: number | null;
  descadastros: number | null;
  totaisIndisponiveis: boolean;
}

export interface ResultadoDaAtualizacao { descadastros: number; barrados: number; voltaramASeInscrever: number; totalDeSaidas: number; semConferir: number }

const raiz = (associacaoId: string) => `/api/associacoes/${associacaoId}/mailing`;

export const obterSituacao = (a: string) => obter<SituacaoMailing>(`${raiz(a)}/situacao`, 'Erro ao carregar o mailing');
export const listarPublicos = (a: string) => obter<PublicoMailchimp[]>(`${raiz(a)}/publicos`, 'Erro ao listar os públicos do Mailchimp');
export const listarCampanhas = (a: string) => obter<CampanhaResumo[]>(`${raiz(a)}/campanhas`, 'Erro ao carregar as campanhas');
export const obterCampanha = (a: string, id: string) => obter<CampanhaDetalhe>(`${raiz(a)}/campanhas/${id}`, 'Erro ao carregar a campanha');

export const salvarConfiguracao = (a: string, d: ConfiguracaoDados) =>
  enviarComResposta<{ precisaEscolherPublico: boolean }>('PUT', `${raiz(a)}/configuracao`, d, 'Erro ao conectar o Mailchimp');

async function enviarArquivo<T>(caminho: string, arquivo: File, extras: Record<string, string>, erroPadrao: string): Promise<T> {
  const form = new FormData();
  form.append('arquivo', arquivo);
  for (const [k, v] of Object.entries(extras)) form.append(k, v);
  // Sem Content-Type: o navegador monta o multipart com o limite certo.
  const res = await fetch(`${BASE}${caminho}`, { method: 'POST', body: form });
  if (!res.ok) throw await lerErro(res, erroPadrao);
  return (await res.json()) as T;
}

export const analisarContatos = (a: string, arquivo: File) =>
  enviarArquivo<AnaliseDeContatos>(`${raiz(a)}/contatos/analisar`, arquivo, {}, 'Erro ao ler o arquivo');

export const enviarContatos = (a: string, arquivo: File) =>
  enviarArquivo<ResultadoEnvioDeContatos>(`${raiz(a)}/contatos/enviar`, arquivo, { baseLegal: 'true' }, 'Erro ao enviar os contatos ao Mailchimp');

export const atualizarSaidas = (a: string) =>
  enviarComResposta<ResultadoDaAtualizacao>('POST', `${raiz(a)}/saidas/atualizar`, undefined, 'Erro ao atualizar a situação dos e-mails');

export async function salvarCampanha(a: string, id: string | null, d: CampanhaDados): Promise<string> {
  const r = await enviarComResposta<{ id: string }>(id ? 'PUT' : 'POST', id ? `${raiz(a)}/campanhas/${id}` : `${raiz(a)}/campanhas`, d, 'Erro ao salvar a campanha');
  return r.id;
}

export const enviarTeste = (a: string, id: string, email: string) =>
  enviar('POST', `${raiz(a)}/campanhas/${id}/teste`, { email }, 'Erro ao enviar o teste');

export const dispararCampanha = (a: string, id: string, confirmacao: string) =>
  enviar('POST', `${raiz(a)}/campanhas/${id}/disparar`, { confirmacao }, 'Erro ao disparar a campanha');

export async function obterPrevia(a: string, d: CampanhaDados): Promise<string> {
  const r = await enviarComResposta<{ html: string }>('POST', `${raiz(a)}/previa`, d, 'Erro ao montar a prévia');
  return r.html;
}

export type SituacaoDoDestinatario = 'AbriuOEmail' | 'NaoAbriu' | 'EnderecoInexistente' | 'NaoEntregue' | 'Recusado' | 'Cancelou';
export type SituacaoDepoisDoClique = 'Associado' | 'AguardandoPagamento' | 'EmAnalise' | 'Recusada' | 'JaEraAssociado' | 'NaoSolicitou';
export interface DepoisDoClique { codigo: SituacaoDepoisDoClique; pediuEm?: string | null; associadoDesde?: string | null }
export interface Destinatario {
  email: string; nome: string; situacao: SituacaoDoDestinatario; aberturas: number; devolvidoEm?: string | null; tentativas?: number; noPublico?: string | null;
  cliques?: number; primeiroClique?: string | null; ultimoClique?: string | null; links?: string[]; cliqueSuspeito?: boolean; depoisDoClique?: DepoisDoClique | null;
}
export interface PeriodoDoCruzamento { id: string; nome: string; emVigor: boolean }
export interface DestinatariosDaCampanha { id: string; assunto: string; lidoEm: string; periodoId?: string | null; periodos: PeriodoDoCruzamento[]; destinatarios: Destinatario[] }

export const listarDestinatarios = (a: string, id: string, periodoId?: string) =>
  obter<DestinatariosDaCampanha>(`${raiz(a)}/campanhas/${id}/destinatarios${periodoId ? `?periodoId=${periodoId}` : ''}`, 'Erro ao ler os destinatários');
