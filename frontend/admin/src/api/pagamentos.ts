import { enviar, enviarComResposta, obter } from './http';

export type NomeDoProvedor = 'Rede' | 'Stone';

export interface ContaDoProvedor {
  provedor: NomeDoProvedor;
  rotulo: string;
  /** Há credenciais guardadas (criptografadas). */
  salvo: boolean;
  /** As credenciais guardadas não abrem (a chave de proteção do servidor mudou): digite de novo. */
  ilegivel: boolean;
  producao: boolean;
  testeEm: string | null;
  /** Nulo = as credenciais atuais ainda não foram testadas. */
  testeOk: boolean | null;
  testeErro: string | null;
  /** Só uma dica ("••••" e os 4 últimos caracteres): o segredo nunca volta da API. */
  clientId: string | null;
  clientSecret: string | null;
  pv: string | null;
  chaveSecreta: string | null;
  descritorNaFatura: string | null;
  /** Links que ainda esperam pagamento neste provedor. */
  linksAbertos: number;
  ultimoVencimento: string | null;
}

export interface SituacaoDosPagamentos {
  /** O servidor tem a chave que criptografa as credenciais (SEGREDOS_CHAVE). Sem ela não dá para guardá-las. */
  protecaoDisponivel: boolean;
  /** Ambiente de desenvolvimento ou de teste com links de mentira ligados. */
  ambienteDeTestes: boolean;
  provedorEscolhido: string | null;
  provedorEmUso: string | null;
  provedores: ContaDoProvedor[];
}

export interface DadosDaConta {
  producao: boolean;
  clientId?: string;
  clientSecret?: string;
  pv?: string;
  chaveSecreta?: string;
  descritorNaFatura?: string;
}

export interface ResultadoDoTeste { ok: boolean; erro: string | null; producao: boolean }
export interface ResultadoDaTroca { linksCancelados: number; linksQueNaoCancelaram: number }

const raiz = (associacaoId: string) => `/api/associacoes/${associacaoId}/pagamentos`;

export function obterPagamentos(associacaoId: string): Promise<SituacaoDosPagamentos> {
  return obter<SituacaoDosPagamentos>(raiz(associacaoId), 'Erro ao carregar os provedores de pagamento');
}

export function salvarConta(associacaoId: string, provedor: NomeDoProvedor, d: DadosDaConta): Promise<void> {
  return enviar('PUT', `${raiz(associacaoId)}/provedores/${provedor}`, d, 'Erro ao salvar as credenciais');
}

export function testarConta(associacaoId: string, provedor: NomeDoProvedor): Promise<ResultadoDoTeste> {
  return enviarComResposta<ResultadoDoTeste>('POST', `${raiz(associacaoId)}/provedores/${provedor}/testar`, undefined, 'Erro ao testar a conexão');
}

export function definirProvedorEmUso(associacaoId: string, provedor: NomeDoProvedor | null, cancelarLinksAbertos: boolean): Promise<ResultadoDaTroca> {
  return enviarComResposta<ResultadoDaTroca>('PUT', `${raiz(associacaoId)}/provedor-em-uso`, { provedor, cancelarLinksAbertos }, 'Erro ao trocar o provedor');
}
