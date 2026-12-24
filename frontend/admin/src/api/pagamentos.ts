import { enviar, enviarComResposta, obter } from './http';

export type NomeDoProvedor = 'Rede' | 'Stone' | 'Asaas';

/** As chaves de um provedor em um ambiente. Cada provedor guarda o simulador e a produção separados. */
export interface AmbienteDoProvedor {
  /** Falso = simulador (testes); verdadeiro = produção (dinheiro de verdade). */
  producao: boolean;
  /** Há credenciais guardadas (criptografadas). */
  salvo: boolean;
  /** As credenciais guardadas não abrem (a chave de proteção do servidor mudou): digite de novo. */
  ilegivel: boolean;
  testeEm: string | null;
  /** Nulo = as credenciais atuais ainda não foram testadas. */
  testeOk: boolean | null;
  testeErro: string | null;
  /** Só uma dica ("••••" e os 4 últimos caracteres): o segredo nunca volta da API. */
  clientId: string | null;
  clientSecret: string | null;
  pv: string | null;
  chaveSecreta: string | null;
  /** Chave de API da Asaas (só a dica). */
  chaveDeApi: string | null;
  descritorNaFatura: string | null;
  /** Links que ainda esperam pagamento neste provedor e ambiente. */
  linksAbertos: number;
  ultimoVencimento: string | null;
}

export interface ContaDoProvedor {
  provedor: NomeDoProvedor;
  rotulo: string;
  /** Sempre dois: o simulador e a produção. */
  ambientes: AmbienteDoProvedor[];
}

export interface SituacaoDosPagamentos {
  /** O servidor tem a chave que criptografa as credenciais (SEGREDOS_CHAVE). Sem ela não dá para guardá-las. */
  protecaoDisponivel: boolean;
  /** Ambiente de desenvolvimento ou de teste com links de mentira ligados. */
  ambienteDeTestes: boolean;
  provedorEscolhido: string | null;
  producaoEscolhida: boolean;
  provedorEmUso: string | null;
  producaoEmUso: boolean;
  provedores: ContaDoProvedor[];
}

export interface DadosDaConta {
  producao: boolean;
  clientId?: string;
  clientSecret?: string;
  pv?: string;
  chaveSecreta?: string;
  chaveDeApi?: string;
  descritorNaFatura?: string;
}

/** O que a diretoria cola no painel da Asaas (Integrações > Webhooks): o token é segredo e cada consulta é auditada. */
export interface DadosDoWebhook { url: string; token: string }

export interface ResultadoDoTeste { ok: boolean; erro: string | null; producao: boolean }
export interface ResultadoDaTroca { linksCancelados: number; linksQueNaoCancelaram: number }

const raiz = (associacaoId: string) => `/api/associacoes/${associacaoId}/pagamentos`;

export function obterPagamentos(associacaoId: string): Promise<SituacaoDosPagamentos> {
  return obter<SituacaoDosPagamentos>(raiz(associacaoId), 'Erro ao carregar os provedores de pagamento');
}

export function salvarConta(associacaoId: string, provedor: NomeDoProvedor, d: DadosDaConta): Promise<void> {
  return enviar('PUT', `${raiz(associacaoId)}/provedores/${provedor}`, d, 'Erro ao salvar as credenciais');
}

export function testarConta(associacaoId: string, provedor: NomeDoProvedor, producao: boolean): Promise<ResultadoDoTeste> {
  return enviarComResposta<ResultadoDoTeste>('POST', `${raiz(associacaoId)}/provedores/${provedor}/testar?producao=${producao}`, undefined, 'Erro ao testar a conexão');
}

export function obterWebhookDaAsaas(associacaoId: string, producao: boolean): Promise<DadosDoWebhook> {
  return obter<DadosDoWebhook>(`${raiz(associacaoId)}/provedores/Asaas/webhook?producao=${producao}`, 'Erro ao buscar os dados dos avisos da Asaas');
}

export function definirProvedorEmUso(associacaoId: string, provedor: NomeDoProvedor | null, producao: boolean, cancelarLinksAbertos: boolean): Promise<ResultadoDaTroca> {
  return enviarComResposta<ResultadoDaTroca>('PUT', `${raiz(associacaoId)}/provedor-em-uso`, { provedor, producao, cancelarLinksAbertos }, 'Erro ao trocar o provedor');
}

/** Cancela, no provedor, os links abertos de um ambiente que não está em uso. */
export function cancelarLinksAbertos(associacaoId: string, provedor: NomeDoProvedor, producao: boolean): Promise<ResultadoDaTroca> {
  return enviarComResposta<ResultadoDaTroca>('POST', `${raiz(associacaoId)}/provedores/${provedor}/cancelar-links?producao=${producao}`, undefined, 'Erro ao cancelar os links abertos');
}
