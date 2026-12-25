import type { Sexo } from './categorias';
import { BASE, enviar, enviarComResposta, lerErro, obter } from './http';

export type StatusInscricao = 'Pendente' | 'AguardandoPagamento' | 'Efetivada' | 'Recusada';

export interface PagamentoInscricao {
  id: string;
  tipo: 'Taxa' | 'Saldo';
  valor: number;
  data: string;
  /** Estornado: continua no histórico, mas não conta no total pago. */
  estornado: boolean;
  /** Comprovante guardado deste pagamento (só a diretoria o vê). */
  comprovanteId: string | null;
  comprovanteNome: string | null;
  estornadoEm: string | null;
  motivoEstorno: string | null;
  /** Valor que o provedor recebeu além do devido na baixa do link: a devolver ou compensar. */
  excedenteRecebido: number;
  excedenteEmAberto: boolean;
  excedenteResolvido: boolean;
  excedenteNota: string | null;
}

export interface PlanoIndividualDaFicha {
  /** Mês da primeira parcela, aaaa-mm. */
  primeiraParcela: string;
  numeroParcelas: number;
  diaVencimento: number;
  motivo: string;
  por: string | null;
  em: string | null;
}

export interface ParcelaDaFicha {
  numero: number;
  vencimento: string;
  valor: number;
  pago: number;
  situacao: 'Paga' | 'Parcial' | 'AVencer' | 'Atrasada';
  diasEmAtraso: number;
}

/** Conta financeira da ficha (compartilhada por todas as categorias do mesmo envio). */
export interface Financeiro {
  taxaPaga: boolean;
  /** Pago pela inscrição no torneio (taxa e saldo): a anuidade do período não entra aqui, porque não abate o valor final. */
  totalPago: number;
  totalAnuidadePaga?: number;
  /** O que falta para efetivar: anuidade do período (de quem ainda não é associado nele) + taxa do torneio. Nulo fora da listagem da temporada. */
  taxaDevida?: number | null;
  anuidadeDevida?: number | null;
  taxaDoTorneio?: number | null;
  jaAssociadoNoPeriodo?: boolean | null;
  cobrancaGerada: boolean;
  valorTotal: number | null;
  valorDesconto: number | null;
  /** Parte do desconto que veio de indicações (o resto é o desconto por combinação de categorias). */
  valorDescontoIndicacao: number | null;
  /** Parte do desconto que veio dos descontos individuais (ex.: ABABAS CAMP). */
  valorDescontoIndividual: number | null;
  valorFinal: number | null;
  saldo: number | null;
  /** Parcelas da cobrança final (vazio sem plano na temporada e sem plano individual). */
  parcelas: ParcelaDaFicha[] | null;
  /** Plano de parcelas só desta ficha; nulo quando ela segue o plano da temporada. */
  planoIndividual?: PlanoIndividualDaFicha | null;
  pagamentos: PagamentoInscricao[];
}

/** Indicação da ficha (só em temporada com desconto por indicação). */
export interface Indicacao {
  /** O que a pessoa digitou no site como "quem indicou". */
  indicadoPorTexto: string | null;
  /** Ficha de quem indicou, depois que a diretoria confere e vincula. */
  indicadoPorInscricaoId: string | null;
  indicadoPorNome: string | null;
  /** Indicações já válidas desta pessoa (o indicado pagou a taxa). */
  validas: number;
  /** Desconto por indicação que as válidas dão (%, já com o teto). */
  percentual: number;
  /** Fichas que esta pessoa indicou; `conta` = já vale (taxa paga). */
  indicados: { id: string; nome: string; conta: boolean }[] | null;
}

/** Desconto individual dado a uma ficha (guarda a regra do momento em que foi dado). */
export interface DescontoDaFicha {
  id: string;
  nome: string;
  tipo: 'Percentual' | 'Valor';
  valor: number;
  teto: number | null;
  observacao: string | null;
  criadoEm: string;
}

/** Tipo de desconto individual oferecido pela temporada (ex.: ABABAS CAMP, 25% com teto de R$ 200,00). */
export interface TipoDeDesconto {
  id: string;
  nome: string;
  tipo: 'Percentual' | 'Valor';
  valor: number;
  teto: number | null;
}

/** Pedido de uma categoria dentro da ficha (cada um segue o seu fluxo). */
export interface CategoriaPedida {
  id: string;
  temporadaCategoriaId: string;
  nome: string;
  status: StatusInscricao;
  justificativaExcecao: string | null;
  recusadaEm: string | null;
  motivoRecusa: string | null;
  foraDoEsperado: string[];
  /** Pedido "virtual" de uma ficha só de associação (sem categoria): o id é o da ficha e as ações usam as rotas da associação. */
  ehAssociacao?: boolean;
}

/** Valor de `temporadaCategoriaId` do pedido virtual de associação (serve ao filtro de categoria da lista). */
export const ID_ASSOCIACAO = '__associacao';

/** Ficha de um envio: a pessoa, seus dados, a conta financeira e as categorias pedidas. */
export interface Ficha {
  id: string;
  pessoa: {
    id: string;
    nome: string;
    cpf: string;
    nascimento: string;
    idade: number;
    sexo: Sexo;
    /** Associado no período da temporada (vem das fichas efetivadas; não é gravado na pessoa). */
    associado: boolean;
    email: string;
    telefone: string | null;
    /** O telefone é WhatsApp: só assim a pessoa recebe avisos por WhatsApp. */
    telefoneWhatsapp: boolean;
    apelido: string | null;
  };
  dados: {
    alturaCm: number | null;
    pesoKg: number | null;
    posicao: string | null;
    possuiPlanoSaude: boolean;
    nomePlanoSaude: string | null;
  };
  dataEnvio: string;
  /** Número do pedido feito pelo site (ex.: 2027-0142); nulo nas fichas feitas pela diretoria. */
  protocolo: string | null;
  origem: 'Site' | 'Diretoria';
  /** O cadastro está ligado a uma conta do site. */
  contaLigada: boolean;
  autorizacoes: { dados: string; imagem: string | null; versaoTermos: string | null };
  /** E-mail da conta do site cuja ligação com este cadastro a diretoria autorizou (some depois de usada). */
  ligacaoAutorizadaPara: string | null;
  /** Associado é por temporada: tem pedido efetivado (taxa paga) nesta temporada. */
  associadoNaTemporada: boolean;
  /** A temporada é um torneio aberto: participar não cria vínculo de associado. */
  torneioAberto: boolean;
  financeiro: Financeiro;
  /** Comprovantes que a pessoa enviou pelo site e a diretoria ainda não ligou a um pagamento. */
  comprovantesAConferir: number;
  /** O provedor devolveu a taxa no cartão, mas o lançamento de taxa continua ativo na ficha: a diretoria precisa acertar. */
  estornoNoCartaoAAcertar: boolean;
  /** Nulo quando a temporada não tem desconto por indicação. */
  indicacao: Indicacao | null;
  /** Descontos individuais dados a esta ficha. */
  descontos: DescontoDaFicha[];
  /** Ficha só de associação: sem categoria; o processo termina ao pagar a taxa. A lista traz um pedido virtual ("Só associação") em `categorias`. */
  soAssociacao: boolean;
  /** Link de pagamento (plataforma externa) só desta ficha; entra nas mensagens de pagamento. */
  linkDePagamento: string | null;
  categorias: CategoriaPedida[];
}

export interface NovaInscricao {
  temporadaId: string;
  nome: string;
  cpf: string;
  nascimento: string; // ISO yyyy-MM-dd
  sexo: Sexo;
  email: string;
  telefone?: string;
  telefoneWhatsapp?: boolean;
  apelido?: string;
  alturaCm?: number;
  pesoKg?: number;
  posicao?: string;
  possuiPlanoSaude: boolean;
  nomePlanoSaude?: string;
  consentimentoLgpd: boolean;
  temporadaCategoriaIds: string[];
  /** Só associação: sem categoria (a pessoa vira associada na temporada ao pagar a taxa). */
  soAssociacao?: boolean;
  /** Nome de quem indicou (só vale em temporada com desconto por indicação). */
  indicadoPorTexto?: string;
  /** RG, Instagram, endereço, tipo sanguíneo e contato de emergência (todos opcionais; em pessoa já cadastrada só entra o que faltava). */
  complementares?: Partial<DadosComplementares>;
  ultimoAnoBasquete?: number;
}

/** Dados da pessoa que não mudam por temporada. Tipo sanguíneo e contato de emergência são dados de saúde: só a gestão lê. */
export interface DadosComplementares {
  rg: string | null;
  /** Só o usuário, sem @. */
  instagram: string | null;
  /** Só os 8 dígitos. */
  cep: string | null;
  logradouro: string | null;
  numero: string | null;
  complemento: string | null;
  bairro: string | null;
  cidade: string | null;
  uf: string | null;
  /** A+, A-, B+, B-, AB+, AB-, O+, O- ou NaoSei. */
  tipoSanguineo: string | null;
  contatoEmergenciaNome: string | null;
  contatoEmergenciaTelefone: string | null;
}

export interface ComplementaresDaFicha {
  complementares: DadosComplementares;
  ultimoAnoBasquete: number | null;
}

/** Lê (e registra na auditoria) os dados complementares da ficha. */
export function obterDadosComplementares(inscricaoId: string): Promise<ComplementaresDaFicha> {
  return obter<ComplementaresDaFicha>(`/api/inscricoes/${inscricaoId}/dados-complementares`, 'Erro ao carregar os dados complementares');
}

/** Corrige os dados complementares: o que vai vazio apaga. */
export function salvarDadosComplementares(inscricaoId: string, d: ComplementaresDaFicha): Promise<void> {
  return enviar('PUT', `/api/inscricoes/${inscricaoId}/dados-complementares`, d, 'Erro ao salvar os dados complementares');
}

interface FichaDoServidor extends Omit<Ficha, 'categorias'> {
  categorias: CategoriaPedida[];
  associacao: { status: StatusInscricao; motivo: string | null; recusadaEm: string | null } | null;
}

/** A ficha só de associação ganha um pedido virtual, para entrar nos mesmos filtros, contagens e ações dos pedidos de categoria. */
export async function listarFichasDaTemporada(temporadaId: string): Promise<Ficha[]> {
  const fichas = await obter<FichaDoServidor[]>(`/api/temporadas/${temporadaId}/inscricoes`, 'Erro ao carregar inscrições');
  return fichas.map(({ associacao, ...f }) => (!f.soAssociacao || !associacao ? f : {
    ...f,
    categorias: [{
      id: f.id,
      temporadaCategoriaId: ID_ASSOCIACAO,
      nome: 'Só associação',
      status: associacao.status,
      justificativaExcecao: null,
      recusadaEm: associacao.recusadaEm,
      motivoRecusa: associacao.motivo,
      foraDoEsperado: [],
      ehAssociacao: true,
    }],
  }));
}

export function enviarInscricao(dados: NovaInscricao): Promise<void> {
  return enviar('POST', '/api/inscricoes', dados, 'Erro ao enviar inscrição');
}

export function aprovarInscricao(id: string, justificativaExcecao?: string, avisarPorEmail = false, linkDePagamento?: string): Promise<void> {
  return enviar('PATCH', `/api/inscricoes-categorias/${id}/aprovar`, { justificativaExcecao, avisarPorEmail, linkDePagamento }, 'Erro ao aprovar inscrição');
}

export function recusarInscricao(id: string, motivo: string, avisarPorEmail = false): Promise<void> {
  return enviar('PATCH', `/api/inscricoes-categorias/${id}/recusar`, { motivo, avisarPorEmail }, 'Erro ao recusar inscrição');
}

// ---- Ficha só de associação (a taxa usa o mesmo registro de pagamento)

export function aprovarAssociacao(inscricaoId: string, avisarPorEmail = false, linkDePagamento?: string): Promise<void> {
  return enviar('POST', `/api/inscricoes/${inscricaoId}/associacao/aprovar`, { avisarPorEmail, linkDePagamento }, 'Erro ao aprovar a associação');
}

export function recusarAssociacao(inscricaoId: string, motivo: string, avisarPorEmail = false): Promise<void> {
  return enviar('POST', `/api/inscricoes/${inscricaoId}/associacao/recusar`, { motivo, avisarPorEmail }, 'Erro ao recusar a associação');
}

export function desfazerAprovacaoDeAssociacao(inscricaoId: string, motivo: string): Promise<void> {
  return enviar('POST', `/api/inscricoes/${inscricaoId}/associacao/desfazer-aprovacao`, { motivo }, 'Erro ao desfazer a aprovação');
}

export function reabrirAssociacao(inscricaoId: string): Promise<void> {
  return enviar('POST', `/api/inscricoes/${inscricaoId}/associacao/reabrir`, undefined, 'Erro ao reabrir a associação');
}

export interface InclusaoEmCategoria {
  temporadaCategoriaId: string;
  alturaCm?: number;
  pesoKg?: number;
  posicao?: string;
  possuiPlanoSaude: boolean;
  nomePlanoSaude?: string;
}

/** A diretoria passa o associado a participar do campeonato: a ficha ganha a categoria (pedido pendente). */
export function incluirEmCategoria(inscricaoId: string, dados: InclusaoEmCategoria): Promise<void> {
  return enviar('POST', `/api/inscricoes/${inscricaoId}/incluir-em-categoria`, dados, 'Erro ao incluir na categoria');
}

/** Comprovante já enviado, para ligar ao pagamento que está sendo registrado. */
export interface ComprovanteDoPagamento {
  comprovanteId: string;
  /** Obrigatório quando o arquivo já foi usado em outro pagamento. */
  motivoDeReuso?: string;
}

export interface ComprovanteEnviado {
  id: string;
  nome: string;
  tamanho: number;
  tipoDoArquivo: string;
  /** Pagamentos que já usam um arquivo igual (vazio = arquivo novo). */
  usadoAntes: { pessoa: string; tipo: 'Taxa' | 'Saldo'; valor: number; data: string; estornado: boolean }[];
}

/** Guarda o arquivo (JPG, PNG ou PDF, até 5 MB) e diz se ele já foi usado. Só se liga ao pagamento ao registrá-lo. */
export async function enviarComprovante(inscricaoId: string, arquivo: File): Promise<ComprovanteEnviado> {
  const form = new FormData();
  form.append('arquivo', arquivo);
  // Sem Content-Type: o navegador monta o multipart com o limite certo.
  const res = await fetch(`${BASE}/api/inscricoes/${inscricaoId}/comprovantes`, { method: 'POST', body: form });
  if (!res.ok) throw await lerErro(res, 'Erro ao enviar o comprovante');
  return (await res.json()) as ComprovanteEnviado;
}

/** Comprovante que a própria pessoa enviou pelo site e que espera a diretoria registrar o pagamento. */
export interface ComprovanteAConferir extends ComprovanteEnviado {
  enviadoEm: string | null;
  valorInformado: number | null;
}

export function listarComprovantesAConferir(inscricaoId: string): Promise<ComprovanteAConferir[]> {
  return obter<ComprovanteAConferir[]>(`/api/inscricoes/${inscricaoId}/comprovantes/a-conferir`, "Erro ao buscar os comprovantes enviados pela pessoa");
}

/** Abre o comprovante numa aba nova (a API exige o login, então o arquivo é baixado e aberto daqui). */
export async function abrirComprovante(inscricaoId: string, comprovanteId: string): Promise<void> {
  const res = await fetch(`${BASE}/api/inscricoes/${inscricaoId}/comprovantes/${comprovanteId}`);
  if (!res.ok) throw await lerErro(res, 'Erro ao abrir o comprovante');
  const url = URL.createObjectURL(await res.blob());
  window.open(url, '_blank', 'noopener');
  setTimeout(() => URL.revokeObjectURL(url), 60_000);
}

export function registrarPagamentoTaxa(inscricaoId: string, dataPagamento: string, avisarPorEmail = false, comprovante?: ComprovanteDoPagamento): Promise<void> {
  return enviar('POST', `/api/inscricoes/${inscricaoId}/pagamentos/taxa`, { dataPagamento, avisarPorEmail, ...comprovante }, 'Erro ao registrar a taxa');
}

export function registrarPagamentoSaldo(inscricaoId: string, valor: number, dataPagamento: string, comprovante?: ComprovanteDoPagamento): Promise<void> {
  return enviar('POST', `/api/inscricoes/${inscricaoId}/pagamentos/saldo`, { valor, dataPagamento, ...comprovante }, 'Erro ao registrar o pagamento');
}

/** O que a cobrança de uma ficha seria hoje, comparada com a que ela já tem. */
export interface PreviaDaCobrancaDaFicha {
  inscricaoId: string;
  pessoa: string;
  jaTemCobranca: boolean;
  pago: number;
  atual: { total: number; desconto: number; final: number; saldo: number } | null;
  nova: { total: number; porCombinacao: number; porIndicacao: number; individual: number; final: number } | null;
  muda: boolean;
  /** Por que não pode gerar/recalcular agora; nulo = pode. */
  motivo: string | null;
}

export function obterPreviaDaCobranca(inscricaoId: string): Promise<PreviaDaCobrancaDaFicha> {
  return obter<PreviaDaCobrancaDaFicha>(`/api/inscricoes/${inscricaoId}/cobranca/previa`, 'Erro ao calcular a cobrança da ficha');
}

/** Gera a cobrança só desta ficha (ou a recalcula, se já tinha). */
export function gerarCobrancaDaFicha(inscricaoId: string): Promise<void> {
  return enviar('POST', `/api/inscricoes/${inscricaoId}/cobranca`, undefined, 'Erro ao gerar a cobrança da ficha');
}

/** Define (ou troca) o plano de parcelas só desta ficha. Não altera nenhum pagamento. */
export function definirPlanoIndividual(inscricaoId: string, plano: { primeiraParcela: string; numeroParcelas: number; diaVencimento: number; motivo: string }): Promise<void> {
  return enviar('PUT', `/api/inscricoes/${inscricaoId}/plano-individual`, plano, 'Erro ao salvar o plano individual');
}

/** A ficha volta a seguir o plano da temporada. */
export function removerPlanoIndividual(inscricaoId: string): Promise<void> {
  return enviar('DELETE', `/api/inscricoes/${inscricaoId}/plano-individual`, undefined, 'Erro ao voltar ao plano da temporada');
}

/** Liga esta ficha à de quem indicou; sem id, desfaz o vínculo. Vale nas cobranças geradas depois. */
export function definirIndicador(inscricaoId: string, indicadorInscricaoId: string | null): Promise<void> {
  return enviar('PUT', `/api/inscricoes/${inscricaoId}/indicador`, { indicadorInscricaoId }, 'Erro ao salvar a indicação');
}

// ---- Descontos individuais

export function listarTiposDeDesconto(temporadaId: string): Promise<TipoDeDesconto[]> {
  return obter<TipoDeDesconto[]>(`/api/temporadas/${temporadaId}/tipos-de-desconto`, 'Erro ao carregar os tipos de desconto');
}

export type DadosDoTipoDeDesconto = Omit<TipoDeDesconto, 'id'>;

export function criarTipoDeDesconto(temporadaId: string, dados: DadosDoTipoDeDesconto): Promise<void> {
  return enviar('POST', `/api/temporadas/${temporadaId}/tipos-de-desconto`, dados, 'Erro ao criar o tipo de desconto');
}

export function atualizarTipoDeDesconto(temporadaId: string, tipoId: string, dados: DadosDoTipoDeDesconto): Promise<void> {
  return enviar('PUT', `/api/temporadas/${temporadaId}/tipos-de-desconto/${tipoId}`, dados, 'Erro ao salvar o tipo de desconto');
}

export function removerTipoDeDesconto(temporadaId: string, tipoId: string): Promise<void> {
  return enviar('DELETE', `/api/temporadas/${temporadaId}/tipos-de-desconto/${tipoId}`, undefined, 'Erro ao remover o tipo de desconto');
}

/** Aplica um tipo cadastrado ou, sem `tipoDeDescontoId`, um desconto de valor livre ("Outro") com `tipo` e `valor`. */
export function aplicarDescontoIndividual(
  inscricaoId: string,
  dados: { tipoDeDescontoId?: string; tipo?: 'Percentual' | 'Valor'; valor?: number; observacao?: string },
): Promise<void> {
  return enviar('POST', `/api/inscricoes/${inscricaoId}/descontos`, dados, 'Erro ao aplicar o desconto');
}

export function removerDescontoIndividual(inscricaoId: string, descontoId: string): Promise<void> {
  return enviar('DELETE', `/api/inscricoes/${inscricaoId}/descontos/${descontoId}`, undefined, 'Erro ao remover o desconto');
}

// ---- G7: correções, exportação e importação

export interface DadosDaFicha {
  alturaCm: number | null;
  pesoKg: number | null;
  posicao: string | null;
  possuiPlanoSaude: boolean;
  nomePlanoSaude: string | null;
  email: string;
  telefone: string | null;
  telefoneWhatsapp?: boolean;
  /** Apelido da pessoa; vazio apaga. */
  apelido?: string | null;
}

export function editarDadosDaFicha(inscricaoId: string, dados: DadosDaFicha): Promise<void> {
  return enviar('PATCH', `/api/inscricoes/${inscricaoId}/dados`, dados, 'Erro ao salvar os dados da ficha');
}

export function resolverExcedente(inscricaoId: string, pagamentoId: string, nota: string): Promise<void> {
  return enviar('POST', `/api/inscricoes/${inscricaoId}/pagamentos/${pagamentoId}/excedente-resolvido`, { nota }, 'Erro ao marcar como resolvido');
}

export function estornarPagamento(inscricaoId: string, pagamentoId: string, motivo: string): Promise<void> {
  return enviar('POST', `/api/inscricoes/${inscricaoId}/pagamentos/${pagamentoId}/estornar`, { motivo }, 'Erro ao estornar o pagamento');
}

export function desfazerAprovacao(inscricaoCategoriaId: string, motivo: string): Promise<void> {
  return enviar('PATCH', `/api/inscricoes-categorias/${inscricaoCategoriaId}/desfazer-aprovacao`, { motivo }, 'Erro ao desfazer a aprovação');
}

export function reabrirPedido(inscricaoCategoriaId: string): Promise<void> {
  return enviar('PATCH', `/api/inscricoes-categorias/${inscricaoCategoriaId}/reabrir`, undefined, 'Erro ao reabrir o pedido');
}

export interface Identificacao {
  nome: string;
  cpf: string;
  nascimento: string; // ISO yyyy-MM-dd
  sexo: Sexo;
}

/** Só o Administrador: nome, CPF, nascimento e sexo definem a elegibilidade. */
export function corrigirIdentificacao(pessoaId: string, dados: Identificacao): Promise<void> {
  return enviar('PATCH', `/api/pessoas/${pessoaId}/identificacao`, dados, 'Erro ao corrigir a identificação');
}

/** Só o Administrador: autoriza a ligação deste cadastro com a conta do site de outro e-mail (vazio cancela). */
export function autorizarLigacaoDeConta(pessoaId: string, email: string): Promise<void> {
  return enviar('POST', `/api/pessoas/${pessoaId}/autorizar-conta`, { email }, 'Erro ao autorizar a ligação com a conta');
}

/** Só o Administrador: passa as fichas (e a conta do site) do cadastro duplicado, achado pelo CPF, para este cadastro e apaga o duplicado. */
export function unirCadastros(pessoaId: string, cpfDuplicada: string): Promise<void> {
  return enviar('POST', `/api/pessoas/${pessoaId}/unir`, { cpfDuplicada }, 'Erro ao unir os cadastros');
}

export interface FiltroDeExportacao {
  status: StatusInscricao | 'Todas';
  categoriaId: string; // 'todas' ou id da categoria da temporada
  busca: string;
  cpf: boolean;
  contato: boolean;
  ficha: boolean;
}

/** Baixa o CSV (o servidor aplica o filtro, só inclui CPF/contato se pedidos e registra a exportação). */
export async function exportarCsv(temporadaId: string, filtro: FiltroDeExportacao, nomeDoArquivo: string): Promise<void> {
  const q = new URLSearchParams();
  if (filtro.status !== 'Todas') q.set('status', filtro.status);
  if (filtro.categoriaId === ID_ASSOCIACAO) q.set('soAssociacao', 'true');
  else if (filtro.categoriaId !== 'todas') q.set('categoriaId', filtro.categoriaId);
  if (filtro.busca.trim()) q.set('busca', filtro.busca.trim());
  q.set('cpf', String(filtro.cpf));
  q.set('contato', String(filtro.contato));
  q.set('ficha', String(filtro.ficha));
  const res = await fetch(`${BASE}/api/temporadas/${temporadaId}/inscricoes/exportar?${q}`);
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

export interface LinhaDaImportacao {
  linha: number;
  nome: string;
  resultado: 'Criar' | 'Ignorar' | 'Erro';
  mensagens: string[];
  avisos: string[];
}

export interface PreviaDaImportacao {
  total: number;
  aContar: number;
  ignoradas: number;
  comErro: number;
  linhas: LinhaDaImportacao[];
}

export interface ResultadoDaImportacao {
  criadas: number;
  ignoradas: number;
  comErro: number;
  linhas: LinhaDaImportacao[];
}

export function previaDaImportacao(temporadaId: string, csv: string): Promise<PreviaDaImportacao> {
  return enviarComResposta('POST', `/api/temporadas/${temporadaId}/inscricoes/importacao/previa`, { csv }, 'Não foi possível conferir a planilha');
}

export function importarPlanilha(temporadaId: string, csv: string): Promise<ResultadoDaImportacao> {
  return enviarComResposta('POST', `/api/temporadas/${temporadaId}/inscricoes/importacao`, { csv, consentimentoConfirmado: true }, 'Não foi possível importar a planilha');
}

// ---- Aviso de pagamento (link individual, mensagem pronta, e-mail e WhatsApp)

export type TipoDeAviso = 'Aprovacao' | 'LembreteDeTaxa' | 'Cobranca' | 'TaxaConfirmada' | 'Recusa' | 'InscricaoRecebida';

export const ROTULOS_AVISO: Record<TipoDeAviso, string> = {
  Aprovacao: 'Aprovação e dados de pagamento',
  LembreteDeTaxa: 'Lembrete de taxa pendente',
  Cobranca: 'Cobrança do saldo',
  TaxaConfirmada: 'Taxa confirmada',
  Recusa: 'Inscrição recusada',
  InscricaoRecebida: 'Inscrição recebida (protocolo)',
};

export interface AvisoMontado {
  tipo: TipoDeAviso;
  assunto: string;
  texto: string;
  email: string;
  telefone: string | null;
  telefoneWhatsapp: boolean;
  /** Endereço do wa.me já com o texto; nulo quando o telefone não é WhatsApp ou não é válido. */
  urlWhatsapp: string | null;
}

export function definirLinkDePagamento(inscricaoId: string, link: string): Promise<void> {
  return enviar('PUT', `/api/inscricoes/${inscricaoId}/link-de-pagamento`, { link }, 'Erro ao salvar o link de pagamento');
}

/** Mensagem pronta; a API recusa quando o aviso não se aplica à situação da ficha (ex.: lembrete de taxa já paga). */
export function montarAviso(inscricaoId: string, tipo: TipoDeAviso): Promise<AvisoMontado> {
  return obter<AvisoMontado>(`/api/inscricoes/${inscricaoId}/aviso?tipo=${tipo}`, 'Erro ao montar o aviso');
}

export function registrarAvisoPorWhatsapp(inscricaoId: string, tipo: TipoDeAviso): Promise<void> {
  return enviar('POST', `/api/inscricoes/${inscricaoId}/aviso/whatsapp`, { tipo }, 'Erro ao registrar o aviso');
}

export function enviarAvisoPorEmail(inscricaoId: string, tipo: TipoDeAviso): Promise<void> {
  return enviar('POST', `/api/inscricoes/${inscricaoId}/aviso/email`, { tipo }, 'Erro ao enviar o e-mail');
}

/** Do que a janela de pagamento devolve para o que a API espera (sem comprovante = nada). */
export function comprovanteDe(c: { comprovanteId?: string; motivoDeReuso?: string }): ComprovanteDoPagamento | undefined {
  return c.comprovanteId ? { comprovanteId: c.comprovanteId, motivoDeReuso: c.motivoDeReuso } : undefined;
}

// ---- Links de pagamento online (provedor e conta da associação)

export type StatusDoLink = 'Criada' | 'Paga' | 'Cancelada' | 'Rejeitada' | 'Estornada' | 'Expirada';

export interface LinkDePagamentoOnline {
  id: string;
  provedor: string;
  url: string | null;
  valor: number;
  parcelas: number;
  formas: string;
  descricao: string;
  expiraEm: string;
  status: StatusDoLink;
  ativa: boolean;
  criadaEm: string;
  pagaEm: string | null;
  criadaPor: string | null;
  /** Algo que a diretoria precisa olhar (ex.: pago, mas a baixa não coube na ficha). */
  atencao: string | null;
  /** De onde veio a baixa: "aviso da Asaas (PAYMENT_CONFIRMED)", "consulta automática" ou "consulta manual". */
  origemDaBaixa: string | null;
  /** De onde veio a notícia do estorno (mesmas origens). */
  origemDoEstorno: string | null;
  itens: { inscricaoId: string; tipo: 'Taxa' | 'Saldo'; valor: number }[];
}

export interface ConfigDoLink {
  disponivel: boolean;
  provedor?: string | null;
  /** Máximo de parcelas no cartão: o da taxa já considera o que a ficha deve (anuidade e/ou torneio) e o teto do provedor. */
  maximoDeParcelasDaTaxa?: number;
  maximoDeParcelasDosCustosFinais?: number;
  validadePadraoEmDias?: number;
  validadeMaximaEmDias?: number;
  aceitaCartao?: boolean;
  aceitaPix?: boolean;
  pagamentoOnlineBaixaAutomatica?: boolean;
  dataLimiteDaTaxa?: string | null;
}

export interface DadosDoLink {
  tipo: 'Taxa' | 'Saldo';
  valor: number | null;
  parcelas: number;
  cartao: boolean;
  pix: boolean;
  validadeEmDias: number;
  avisarPorEmail: boolean;
}

export function listarLinksDePagamento(inscricaoId: string): Promise<{ config: ConfigDoLink; links: LinkDePagamentoOnline[] }> {
  return obter(`/api/inscricoes/${inscricaoId}/links-de-pagamento`, 'Erro ao carregar os links de pagamento');
}

export function gerarLinkDePagamento(inscricaoId: string, d: DadosDoLink): Promise<LinkDePagamentoOnline> {
  return enviarComResposta<LinkDePagamentoOnline>('POST', `/api/inscricoes/${inscricaoId}/links-de-pagamento`, d, 'Erro ao gerar o link de pagamento');
}

export function atualizarLinkDePagamento(inscricaoId: string, cobrancaId: string): Promise<LinkDePagamentoOnline> {
  return enviarComResposta<LinkDePagamentoOnline>('POST', `/api/inscricoes/${inscricaoId}/links-de-pagamento/${cobrancaId}/atualizar`, undefined, 'Erro ao consultar o link');
}

/** Pede ao provedor o estorno integral de um link pago (todas as parcelas do cartão). A baixa na ficha é desfeita quando o provedor confirma. */
export function estornarLinkDePagamento(inscricaoId: string, cobrancaId: string, motivo: string): Promise<void> {
  return enviar('POST', `/api/inscricoes/${inscricaoId}/links-de-pagamento/${cobrancaId}/estornar`, { motivo }, 'Erro ao estornar o pagamento do link');
}

export function cancelarLinkDePagamento(inscricaoId: string, cobrancaId: string): Promise<void> {
  return enviar('POST', `/api/inscricoes/${inscricaoId}/links-de-pagamento/${cobrancaId}/cancelar`, undefined, 'Erro ao cancelar o link');
}
