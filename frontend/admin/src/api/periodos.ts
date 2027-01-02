import { BASE, enviar, enviarComResposta, lerErro, obter } from './http';

export type SituacaoDoPeriodo = 'Futuro' | 'EmAndamento' | 'Encerrado';

/** O ano da associação: a ele pertencem o quadro de associados, a anuidade e as temporadas (campeonato no período). */
export interface PeriodoDaAssociacao {
  id: string;
  nome: string;
  /** AAAA-MM-DD */
  inicio: string;
  fim: string;
  /** Taxa de associação do período, paga uma vez por pessoa. Nulo = sem anuidade. */
  anuidade: number | null;
  temporadas: number;
  associados: number;
  /** Pedidos de associação sem campeonato esperando a análise da diretoria. */
  pedidosDeAssociacaoPendentes: number;
  situacao: SituacaoDoPeriodo;
  /** Contas fechadas pela gestão: despesas, comprovantes e o período não mudam até reabrir. */
  contasFechadas: boolean;
  contasFechadasEm: string | null;
  /** Gestão (mandato) do período; nulo = gestão ainda não definida. */
  mandatoId: string | null;
  mandatoNome: string | null;
  /** Escondido da página "Associe-se" do site (quem já tem pedido continua vendo a situação). */
  ocultoNoAssocieSe: boolean;
}

export interface DadosDoPeriodo {
  nome: string;
  inicio: string;
  fim: string;
  anuidade: number | null;
  mandatoId?: string | null;
  ocultoNoAssocieSe?: boolean;
}

export const listarPeriodos = (associacaoId: string) =>
  obter<PeriodoDaAssociacao[]>(`/api/associacoes/${associacaoId}/periodos`, 'Erro ao carregar os períodos');

export const criarPeriodo = (associacaoId: string, d: DadosDoPeriodo) =>
  enviarComResposta<{ id: string }>('POST', `/api/associacoes/${associacaoId}/periodos`, d, 'Erro ao criar o período');

export const atualizarPeriodo = (associacaoId: string, periodoId: string, d: DadosDoPeriodo) =>
  enviar('PUT', `/api/associacoes/${associacaoId}/periodos/${periodoId}`, d, 'Erro ao salvar o período');

export interface AssociadoDoPeriodo {
  pessoaId: string;
  nome: string;
  cpf: string;
  /** AAAA-MM-DD: o primeiro pagamento da taxa; nulo quando se associou sem ter o que pagar. */
  desde: string | null;
  /** Campeonatos de associados do período em que a pessoa participou. */
  origem: string;
  pago: number;
  inscricaoIds: string[];
  /** Nome do primeiro período em que a pessoa foi associada (antiguidade). */
  primeiroPeriodo: string;
  /** Já era associada em período anterior a este. */
  renovou: boolean;
}

export interface AssociadoARenovar { pessoaId: string; nome: string; cpf: string; email: string | null; telefone: string | null }

export interface QuadroDoPeriodo {
  periodo: { id: string; nome: string; inicio: string; fim: string; anuidade: number | null };
  associados: AssociadoDoPeriodo[];
  /** Quem era associado no período anterior com quadro e ainda não está neste. */
  aRenovar: { periodoAnterior: string; pessoas: AssociadoARenovar[] } | null;
}

export const obterQuadroDoPeriodo = (associacaoId: string, periodoId: string) =>
  obter<QuadroDoPeriodo>(`/api/associacoes/${associacaoId}/periodos/${periodoId}/associados`, 'Erro ao carregar os associados do período');

/** Baixa o CSV do quadro de associados do período (CPF e contato só se pedidos; o servidor registra a exportação). */
export async function exportarAssociadosDoPeriodo(associacaoId: string, periodoId: string, opcoes: { cpf: boolean; contato: boolean }, nomeDoArquivo: string): Promise<void> {
  const q = new URLSearchParams({ cpf: String(opcoes.cpf), contato: String(opcoes.contato) });
  const res = await fetch(`${BASE}/api/associacoes/${associacaoId}/periodos/${periodoId}/associados/exportar?${q}`);
  if (!res.ok) throw await lerErro(res, 'Não foi possível exportar a lista');
  const url = URL.createObjectURL(await res.blob());
  const a = document.createElement('a');
  a.href = url;
  a.download = nomeDoArquivo;
  document.body.appendChild(a);
  a.click();
  a.remove();
  URL.revokeObjectURL(url);
}

// ---- mandatos e diretoria

/** A gestão eleita, de duração livre. A diretoria é dela; os períodos dela são seguidos e ficam dentro das suas datas. */
export interface Mandato {
  id: string;
  nome: string;
  inicio: string;
  fim: string;
  periodos: string[];
  cargos: number;
  situacao: SituacaoDoPeriodo;
}

export interface DadosDoMandato { nome: string; inicio: string; fim: string }

export const listarMandatos = (associacaoId: string) =>
  obter<Mandato[]>(`/api/associacoes/${associacaoId}/mandatos`, 'Erro ao carregar os mandatos');

export const criarMandato = (associacaoId: string, d: DadosDoMandato) =>
  enviarComResposta<{ id: string }>('POST', `/api/associacoes/${associacaoId}/mandatos`, d, 'Erro ao criar o mandato');

export const atualizarMandato = (associacaoId: string, mandatoId: string, d: DadosDoMandato) =>
  enviar('PUT', `/api/associacoes/${associacaoId}/mandatos/${mandatoId}`, d, 'Erro ao salvar o mandato');

export const excluirMandato = (associacaoId: string, mandatoId: string) =>
  enviar('DELETE', `/api/associacoes/${associacaoId}/mandatos/${mandatoId}`, undefined, 'Erro ao excluir o mandato');

export interface CargoDaDiretoria {
  cargo: string;
  pessoaId: string | null;
  nome: string | null;
  /** AAAA-MM-DD; em branco no envio = a data do mandato. */
  inicio?: string;
  fim?: string;
  /** Só um aviso: quem está na diretoria não precisa ser associado. */
  associadoNoMandato?: boolean;
}

export interface DiretoriaDoMandato {
  mandato: { id: string; nome: string; inicio: string; fim: string };
  /** Pessoas associadas em algum período do mandato (para escolher na lista). */
  associados: { pessoaId: string; nome: string }[];
  cargos: CargoDaDiretoria[];
}

export const obterDiretoriaDoMandato = (associacaoId: string, mandatoId: string) =>
  obter<DiretoriaDoMandato>(`/api/associacoes/${associacaoId}/mandatos/${mandatoId}/diretoria`, 'Erro ao carregar a diretoria');

export const modeloDaDiretoria = (associacaoId: string, mandatoId: string) =>
  obter<CargoDaDiretoria[]>(`/api/associacoes/${associacaoId}/mandatos/${mandatoId}/diretoria/modelo`, 'Erro ao buscar o modelo da diretoria');

export const salvarDiretoriaDoMandato = (associacaoId: string, mandatoId: string, cargos: CargoDaDiretoria[]) =>
  enviar('PUT', `/api/associacoes/${associacaoId}/mandatos/${mandatoId}/diretoria`,
    { cargos: cargos.map(c => ({ cargo: c.cargo, pessoaId: c.pessoaId, nome: c.nome, inicio: c.inicio, fim: c.fim })) }, 'Erro ao salvar a diretoria');

// ---- balanço do período

export type CategoriaDeDespesa = 'Quadra' | 'Arbitragem' | 'Material' | 'Outros';
export const ROTULOS_DESPESA: Record<CategoriaDeDespesa, string> = {
  Quadra: 'Quadra / ginásio', Arbitragem: 'Arbitragem e mesa', Material: 'Material e uniformes', Outros: 'Outros',
};

export interface DespesaDoPeriodo {
  id: string;
  temporadaId: string | null;
  campeonato: string | null;
  data: string;
  descricao: string;
  categoria: CategoriaDeDespesa;
  valor: number;
  referencia: string | null;
  comprovantes: ComprovanteDeDespesa[];
}

export interface ComprovanteDeDespesa { id: string; nome: string; tamanho: number; tipoDoArquivo: string }

export interface BalancoDoPeriodo {
  periodo: { id: string; nome: string; inicio: string; fim: string; contasFechadas: boolean; contasFechadasEm: string | null; contasFechadasPor: string | null };
  temporadas: { id: string; nome: string }[];
  temporadaId: string | null;
  totalReceitas: number;
  /** Recebido a mais pelo provedor e ainda não devolvido nem compensado (não é receita). */
  aDevolver: number;
  totalDespesas: number;
  resultado: number;
  aReceber: number;
  aReceberDetalhe: { taxas: number; anuidades: number; cobrancaFinal: number; fichas: number };
  receitas: { origem: string; pagamentos: number; valor: number }[];
  despesasPorCategoria: { categoria: CategoriaDeDespesa; lancamentos: number; valor: number }[];
  despesas: DespesaDoPeriodo[];
}

export interface DadosDaDespesa {
  temporadaId: string | null;
  data: string;
  descricao: string;
  categoria: CategoriaDeDespesa;
  valor: number;
  referencia: string | null;
}

export const obterBalancoDoPeriodo = (associacaoId: string, periodoId: string, temporadaId: string | null) =>
  obter<BalancoDoPeriodo>(`/api/associacoes/${associacaoId}/periodos/${periodoId}/balanco${temporadaId ? `?temporadaId=${temporadaId}` : ''}`, 'Erro ao carregar o balanço');

export const criarDespesa = (associacaoId: string, periodoId: string, d: DadosDaDespesa) =>
  enviarComResposta<{ id: string }>('POST', `/api/associacoes/${associacaoId}/periodos/${periodoId}/despesas`, d, 'Erro ao lançar a despesa');

export const atualizarDespesa = (associacaoId: string, periodoId: string, despesaId: string, d: DadosDaDespesa) =>
  enviar('PUT', `/api/associacoes/${associacaoId}/periodos/${periodoId}/despesas/${despesaId}`, d, 'Erro ao salvar a despesa');

export const excluirDespesa = (associacaoId: string, periodoId: string, despesaId: string) =>
  enviar('DELETE', `/api/associacoes/${associacaoId}/periodos/${periodoId}/despesas/${despesaId}`, undefined, 'Erro ao excluir a despesa');

const rotaDaDespesa = (associacaoId: string, periodoId: string, despesaId: string) => `${BASE}/api/associacoes/${associacaoId}/periodos/${periodoId}/despesas/${despesaId}/comprovantes`;

/** Anexa um comprovante (JPG, PNG ou PDF, até 5 MB; até 5 por despesa). */
export async function enviarComprovanteDeDespesa(associacaoId: string, periodoId: string, despesaId: string, arquivo: File): Promise<ComprovanteDeDespesa> {
  const form = new FormData();
  form.append('arquivo', arquivo);
  // Sem Content-Type: o navegador monta o multipart com o limite certo.
  const res = await fetch(rotaDaDespesa(associacaoId, periodoId, despesaId), { method: 'POST', body: form });
  if (!res.ok) throw await lerErro(res, 'Erro ao enviar o comprovante');
  const corpo = await res.json();
  return (corpo?.data ?? corpo) as ComprovanteDeDespesa;
}

/** Abre o comprovante numa aba nova (a API exige o login, então o arquivo é baixado e aberto daqui). */
export async function abrirComprovanteDeDespesa(associacaoId: string, periodoId: string, despesaId: string, comprovanteId: string): Promise<void> {
  const res = await fetch(`${rotaDaDespesa(associacaoId, periodoId, despesaId)}/${comprovanteId}`);
  if (!res.ok) throw await lerErro(res, 'Erro ao abrir o comprovante');
  const url = URL.createObjectURL(await res.blob());
  window.open(url, '_blank', 'noopener');
  setTimeout(() => URL.revokeObjectURL(url), 60_000);
}

export function excluirComprovanteDeDespesa(associacaoId: string, periodoId: string, despesaId: string, comprovanteId: string): Promise<void> {
  return enviar('DELETE', `/api/associacoes/${associacaoId}/periodos/${periodoId}/despesas/${despesaId}/comprovantes/${comprovanteId}`, undefined, 'Erro ao excluir o comprovante');
}

export const fecharContasDoPeriodo = (associacaoId: string, periodoId: string) =>
  enviar('POST', `/api/associacoes/${associacaoId}/periodos/${periodoId}/fechar-contas`, {}, 'Erro ao fechar as contas');

export const reabrirContasDoPeriodo = (associacaoId: string, periodoId: string, motivo: string) =>
  enviar('POST', `/api/associacoes/${associacaoId}/periodos/${periodoId}/reabrir-contas`, { motivo }, 'Erro ao reabrir as contas');

/** Associação de uma pessoa no período. Quem pediu só a associação (direta) é gerida na tela; as demais seguem na ficha da inscrição. */
export interface PagamentoDaAssociacaoDoPeriodo { id: string; valor: number; data: string; ativo: boolean; motivoEstorno: string | null }
export interface AssociacaoDoPeriodo {
  id: string; pessoaId: string; nome: string; cpf: string;
  status: 'Pendente' | 'AguardandoPagamento' | 'Efetivada' | 'Recusada';
  origem: 'PedidoDireto' | 'Inscricao';
  direta: boolean;
  desde: string | null;
  motivoRecusa: string | null;
  pago: number;
  pagamentos: PagamentoDaAssociacaoDoPeriodo[];
  /** Pagamento online ligado e pedido aprovado aguardando o pagamento. */
  podeGerarLink: boolean;
  /** Link de pagamento online aberto (aguardando o pagamento). */
  link: { id: string; url: string; expiraEm: string; valor: number } | null;
}
export interface AssociacoesDoPeriodo { periodo: { id: string; nome: string; anuidade: number | null }; associacoes: AssociacaoDoPeriodo[] }

export interface NovoPedidoDeAssociacao {
  nome: string; cpf: string; nascimento: string; sexo: 'Masculino' | 'Feminino'; email: string; telefone: string; telefoneWhatsapp: boolean; consentimentoLgpd: boolean;
}

const rotaAssociacoes = (a: string, p: string) => `/api/associacoes/${a}/periodos/${p}/associacoes`;

export const listarAssociacoesDoPeriodo = (a: string, p: string) =>
  obter<AssociacoesDoPeriodo>(rotaAssociacoes(a, p), 'Erro ao carregar os pedidos de associação');
export const criarPedidoDeAssociacao = (a: string, p: string, d: NovoPedidoDeAssociacao) =>
  enviar('POST', rotaAssociacoes(a, p), d, 'Erro ao cadastrar o pedido');
export const aprovarAssociacao = (a: string, p: string, id: string) =>
  enviar('POST', `${rotaAssociacoes(a, p)}/${id}/aprovar`, {}, 'Erro ao aprovar');
export const recusarAssociacao = (a: string, p: string, id: string, motivo: string) =>
  enviar('POST', `${rotaAssociacoes(a, p)}/${id}/recusar`, { motivo }, 'Erro ao recusar');
export const reabrirAssociacao = (a: string, p: string, id: string) =>
  enviar('POST', `${rotaAssociacoes(a, p)}/${id}/reabrir`, {}, 'Erro ao reabrir');
export const desfazerAprovacaoDaAssociacao = (a: string, p: string, id: string, motivo: string) =>
  enviar('POST', `${rotaAssociacoes(a, p)}/${id}/desfazer-aprovacao`, { motivo }, 'Erro ao desfazer a aprovação');
export const registrarPagamentoDaAssociacao = (a: string, p: string, id: string, data: string) =>
  enviar('POST', `${rotaAssociacoes(a, p)}/${id}/pagamentos`, { data }, 'Erro ao registrar o pagamento');
export const gerarLinkDaAssociacao = (a: string, p: string, id: string) =>
  enviarComResposta<{ id: string; url: string; expiraEm: string; valor: number }>('POST', `${rotaAssociacoes(a, p)}/${id}/link`, {}, 'Erro ao gerar o link de pagamento');
export const cancelarLinkDaAssociacao = (a: string, p: string, id: string, cobrancaId: string) =>
  enviar('POST', `${rotaAssociacoes(a, p)}/${id}/link/${cobrancaId}/cancelar`, {}, 'Erro ao cancelar o link');
export const estornarPagamentoDaAssociacao = (a: string, p: string, id: string, pagamentoId: string, motivo: string) =>
  enviar('POST', `${rotaAssociacoes(a, p)}/${id}/pagamentos/${pagamentoId}/estornar`, { motivo }, 'Erro ao estornar o pagamento');
