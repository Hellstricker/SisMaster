using SisMaster.WebApps.WebApi.Domain;
using SisMaster.Core.DomainObjects;
using SisMaster.WebApps.WebApi.Domain.Associacao;

namespace SisMaster.WebApps.WebApi.Domain.Participantes;

/// <summary>
/// A ficha de um envio: dados compartilhados por todas as categorias pretendidas naquele envio, e
/// também a conta financeira da pessoa na temporada:
///  1. taxa fixa da temporada, paga uma vez (efetiva as categorias aprovadas);
///  2. após o fim das inscrições, a cobrança final = total das categorias − desconto por quantidade;
///  3. saldo = valor final − tudo que já foi pago.
/// Cada solicitação (inclusive nova após recusa) é uma nova Inscricao.
/// </summary>
public class Inscricao : Entity, IAggregateRoot
{
    public Guid PessoaId { get; private set; }
    public Guid TemporadaId { get; private set; }
    public int? AlturaCm { get; private set; }
    public int? PesoKg { get; private set; }
    public string? Posicao { get; private set; }
    public bool PossuiPlanoSaude { get; private set; }
    /// <summary>Último ano em que a pessoa jogou basquete (opcional).</summary>
    public int? UltimoAnoBasquete { get; private set; }
    public string? NomePlanoSaude { get; private set; }
    public DateTime DataEnvio { get; private set; }

    /// <summary>Consentimento LGPD: guarda o instante exato, não só um booleano.</summary>
    public DateTime ConsentimentoLgpdEm { get; private set; }

    /// <summary>Autorização de uso de imagem e dados para divulgação (separada da LGPD). Nulo nas inscrições antigas e nas feitas pela diretoria.</summary>
    public DateTime? ConsentimentoImagemEm { get; private set; }

    /// <summary>Versão dos Termos e da Política vigentes quando as autorizações foram dadas.</summary>
    public string? VersaoTermos { get; private set; }

    /// <summary>Protocolo da inscrição feita pelo site (ex.: 2027-0142: ano da temporada e sequencial dela). Nulo nas feitas pela diretoria.</summary>
    public string? Protocolo { get; private set; }

    public OrigemDaInscricao Origem { get; private set; } = OrigemDaInscricao.Diretoria;

    /// <summary>Código gerado pela tela ao abrir o formulário: reenviar o mesmo envio (duplo clique, recarregar) não cria outra inscrição.</summary>
    public Guid? CodigoDeEnvio { get; private set; }

    // Cobrança final: não é guardada na ficha, é lida do razão (LancamentosDaFicha); fica nula até a diretoria gerar as cobranças da temporada.
    private readonly List<LancamentoDaFicha> _lancamentos = [];

    /// <summary>Razão da ficha: débitos e descontos de cada geração da cobrança final, mais os pagamentos e estornos (histórico completo).</summary>
    public IReadOnlyCollection<LancamentoDaFicha> Lancamentos => _lancamentos.AsReadOnly();

    // Geração 0 = movimento de dinheiro (pagamento/estorno); da 1 em diante = cobrança final.
    private IEnumerable<LancamentoDaFicha> LancamentosDaCobranca => _lancamentos.Where(l => l.Geracao > 0);

    private int GeracaoAtual => _lancamentos.Count == 0 ? 0 : _lancamentos.Max(l => l.Geracao);

    private decimal Somar(params NaturezaDoLancamento[] naturezas) => _lancamentos.Where(l => naturezas.Contains(l.Natureza)).Sum(l => l.Valor);

    private decimal SomaDaCobranca(NaturezaDoLancamento natureza)
    {
        var g = GeracaoAtual;
        return _lancamentos.Where(l => l.Geracao == g && l.Natureza == natureza).Sum(l => l.Valor);
    }

    public DateTime? CobrancaGeradaEm => LancamentosDaCobranca.Any() ? LancamentosDaCobranca.Max(l => l.LancadoEm) : null;

    /// <summary>Total dos pedidos de categoria da cobrança vigente.</summary>
    public decimal? ValorTotal => CobrancaGerada ? SomaDaCobranca(NaturezaDoLancamento.Categorias) : null;

    /// <summary>Soma dos descontos da cobrança vigente, sem passar do total.</summary>
    public decimal? ValorDesconto => !CobrancaGerada ? null : Math.Min(
        SomaDaCobranca(NaturezaDoLancamento.DescontoPorCombinacao) + SomaDaCobranca(NaturezaDoLancamento.DescontoPorIndicacao) + SomaDaCobranca(NaturezaDoLancamento.DescontoIndividual),
        SomaDaCobranca(NaturezaDoLancamento.Categorias));

    /// <summary>Parte de <see cref="ValorDesconto"/> que veio de indicações (o resto é o desconto por combinação de categorias).</summary>
    public decimal? ValorDescontoIndicacao => CobrancaGerada ? SomaDaCobranca(NaturezaDoLancamento.DescontoPorIndicacao) : null;

    /// <summary>Parte de <see cref="ValorDesconto"/> que veio dos descontos individuais (ex.: ABABAS CAMP).</summary>
    public decimal? ValorDescontoIndividual => CobrancaGerada ? SomaDaCobranca(NaturezaDoLancamento.DescontoIndividual) : null;

    // Indicação: quem indicou esta pessoa. O texto é o que ela digitou no site; o vínculo é feito (ou corrigido) pela diretoria.
    public Guid? IndicadoPorInscricaoId { get; private set; }
    public string? IndicadoPorTexto { get; private set; }

    public const int TamanhoMaximoDoTextoDeIndicacao = 150;

    /// <summary>Link de pagamento de uma plataforma externa, individual da ficha: entra nas mensagens de pagamento (e-mail e WhatsApp) até ser trocado.</summary>
    public string? LinkDePagamento { get; private set; }

    public const int TamanhoMaximoDoLinkDePagamento = 500;

    // ---- Plano de parcelas individual (exceção ao plano da temporada)

    /// <summary>Mês da primeira parcela do plano próprio desta ficha (dia 1). Nulo junto com os demais campos quando a ficha segue o plano da temporada.</summary>
    public DateOnly? PlanoPrimeiraParcela { get; private set; }
    public int? PlanoNumeroParcelas { get; private set; }
    public int? PlanoDiaVencimento { get; private set; }
    public string? PlanoMotivo { get; private set; }
    public string? PlanoDefinidoPor { get; private set; }
    public DateTime? PlanoDefinidoEm { get; private set; }

    public const int TamanhoMaximoDoMotivoDoPlano = 300;

    public bool TemPlanoIndividual => PlanoPrimeiraParcela is not null && PlanoNumeroParcelas is not null && PlanoDiaVencimento is not null;

    /// <summary>
    /// Plano de parcelas só desta ficha: outro mês de início, outra quantidade ou outro dia de vencimento (valor sempre dividido em parcelas iguais).
    /// Não mexe em nenhum pagamento: o que já foi pago continua quitando as parcelas em ordem no plano novo.
    /// </summary>
    public void DefinirPlanoIndividual(DateOnly primeiraParcela, int numeroParcelas, int diaVencimento, string? motivo, string? usuario, DateTime agoraUtc)
    {
        if (!CobrancaGerada) throw new DomainException("Gere a cobrança final da ficha antes de definir um plano de parcelas");
        if (numeroParcelas is < 1 or > Temporada.MaximoDeParcelas)
            throw new DomainException($"O número de parcelas deve ficar entre 1 e {Temporada.MaximoDeParcelas}");
        if (diaVencimento is < 1 or > 28) throw new DomainException("O dia do vencimento deve ficar entre 1 e 28");
        var m = string.IsNullOrWhiteSpace(motivo) ? null : motivo.Trim();
        if (m is null || m.Length < 5) throw new DomainException("Informe o motivo do plano individual (pelo menos 5 caracteres)");
        if (m.Length > TamanhoMaximoDoMotivoDoPlano) throw new DomainException($"O motivo deve ter no máximo {TamanhoMaximoDoMotivoDoPlano} caracteres");
        PlanoPrimeiraParcela = new DateOnly(primeiraParcela.Year, primeiraParcela.Month, 1);
        PlanoNumeroParcelas = numeroParcelas;
        PlanoDiaVencimento = diaVencimento;
        PlanoMotivo = m;
        PlanoDefinidoPor = usuario;
        PlanoDefinidoEm = agoraUtc;
    }

    /// <summary>A ficha volta a seguir o plano da temporada.</summary>
    public void RemoverPlanoIndividual()
    {
        PlanoPrimeiraParcela = null; PlanoNumeroParcelas = null; PlanoDiaVencimento = null;
        PlanoMotivo = null; PlanoDefinidoPor = null; PlanoDefinidoEm = null;
    }

    /// <summary>
    /// Pedido de associação do período (ficha só de associação: a pessoa quer ser associada sem jogar; não tem categoria e o processo termina ao pagar a taxa).
    /// Nulo nas fichas que nunca foram só de associação. O andamento e a recusa moram na adesão.
    /// </summary>
    public Adesao? Adesao { get; private set; }

    public bool SoAssociacao => Adesao?.SemCategoria ?? false;

    /// <summary>Andamento da associação (Pendente → AguardandoPagamento → Efetivada, ou Recusada). Só vale para ficha que é ou foi só de associação.</summary>
    public StatusInscricaoCategoria StatusAssociacao => Adesao?.Status ?? StatusInscricaoCategoria.Pendente;

    public DateTime? AssociacaoRecusadaEm => Adesao?.RecusadaEm;
    public string? MotivoRecusaAssociacao => Adesao?.MotivoRecusa;

    public Pessoa Pessoa { get; private set; } = null!;

    /// <summary>A temporada da ficha (só leitura; carregada quando a consulta pede). Uma ficha só de associação não tem categoria que a ligue à temporada.</summary>
    public Temporada? Temporada { get; private set; }

    private readonly List<InscricaoCategoria> _categorias = [];
    public IReadOnlyCollection<InscricaoCategoria> Categorias => _categorias.AsReadOnly();

    private readonly List<PagamentoInscricao> _pagamentos = [];
    public IReadOnlyCollection<PagamentoInscricao> Pagamentos => _pagamentos.AsReadOnly();

    protected Inscricao() { }

    public Inscricao(Guid pessoaId, Guid temporadaId, int? alturaCm, int? pesoKg, string? posicao,
        bool possuiPlanoSaude, string? nomePlanoSaude, bool consentimentoLgpd)
    {
        Validacoes.ValidarSeFalso(consentimentoLgpd, "O consentimento LGPD é obrigatório");
        if (alturaCm is not null)
            Validacoes.ValidarMinimoMaximo(alturaCm.Value, 100, 260, "Altura deve estar entre 100 e 260 cm");
        if (pesoKg is not null)
            Validacoes.ValidarMinimoMaximo(pesoKg.Value, 30, 250, "Peso deve estar entre 30 e 250 kg");
        if (possuiPlanoSaude)
            Validacoes.ValidarSeVazio(nomePlanoSaude ?? string.Empty, "Informe o nome do plano de saúde");

        PessoaId = pessoaId;
        TemporadaId = temporadaId;
        AlturaCm = alturaCm;
        PesoKg = pesoKg;
        Posicao = string.IsNullOrWhiteSpace(posicao) ? null : posicao.Trim();
        PossuiPlanoSaude = possuiPlanoSaude;
        NomePlanoSaude = possuiPlanoSaude ? nomePlanoSaude!.Trim() : null;
        DataEnvio = Relogio.UtcAgora;
        ConsentimentoLgpdEm = DataEnvio;
    }

    /// <summary>Passa a ficha para outra pessoa (união de cadastros duplicados, feita pelo Administrador).</summary>
    public void ReatribuirPara(Guid pessoaId)
    {
        Validacoes.ValidarSeVerdadeiro(pessoaId == Guid.Empty, "Pessoa inválida");
        PessoaId = pessoaId;
    }

    /// <summary>Marca a ficha como enviada pelo site: protocolo, as duas autorizações com a versão do texto e o código de envio.</summary>
    public void RegistrarEnvioPeloSite(string protocolo, DateTime consentimentoImagemEm, string versaoTermos, Guid codigoDeEnvio, OrigemDaInscricao origem = OrigemDaInscricao.Site)
    {
        Validacoes.ValidarSeVazio(protocolo, "Protocolo inválido");
        Protocolo = protocolo;
        ConsentimentoImagemEm = consentimentoImagemEm;
        VersaoTermos = string.IsNullOrWhiteSpace(versaoTermos) ? "?" : versaoTermos.Trim();
        CodigoDeEnvio = codigoDeEnvio;
        Origem = origem;
    }

    /// <summary>Veio do site (pessoa) ou do convite de uma equipe: nos dois casos quem se inscreveu é avisado por e-mail.</summary>
    public bool VeioDoSite => Origem is OrigemDaInscricao.Site or OrigemDaInscricao.Equipe;

    // ---- Situação financeira

    // Pagamentos estornados continuam no histórico, mas não contam.
    public bool TaxaPaga => _pagamentos.Any(p => p.Ativo && p.Tipo == TipoPagamento.Taxa);
    /// <summary>O que foi pago pela inscrição no torneio (taxa e saldo). A anuidade do período fica de fora: ela não abate o valor final.</summary>
    public decimal TotalPago => Somar(NaturezaDoLancamento.PagamentoDaTaxa, NaturezaDoLancamento.PagamentoDoSaldo)
        - Somar(NaturezaDoLancamento.EstornoDaTaxa, NaturezaDoLancamento.EstornoDoSaldo);
    public decimal TotalAnuidadePaga => Somar(NaturezaDoLancamento.PagamentoDaAnuidade) - Somar(NaturezaDoLancamento.EstornoDaAnuidade);
    public bool CobrancaGerada => LancamentosDaCobranca.Any();

    /// <summary>Total das categorias menos o desconto. Nulo até a cobrança ser gerada.</summary>
    public decimal? ValorFinal => CobrancaGerada ? ValorTotal - ValorDesconto : null;

    /// <summary>Valor final − já pago (a taxa é abatida). Negativo = pagou a mais. Nulo até gerar a cobrança.</summary>
    public decimal? Saldo => ValorFinal - TotalPago;

    /// <summary>Guarda (ou, vazio, remove) o link de pagamento. Só aceita endereço https:// completo, sem espaços.</summary>
    public void DefinirLinkDePagamento(string? link)
    {
        var l = string.IsNullOrWhiteSpace(link) ? null : link.Trim();
        if (l is not null)
        {
            if (l.Length > TamanhoMaximoDoLinkDePagamento)
                throw new DomainException($"O link deve ter no máximo {TamanhoMaximoDoLinkDePagamento} caracteres");
            if (l.Any(char.IsWhiteSpace) || !Uri.TryCreate(l, UriKind.Absolute, out var uri) || uri.Scheme != Uri.UriSchemeHttps || string.IsNullOrEmpty(uri.Host))
                throw new DomainException("Informe um link completo que comece com https://");
        }
        LinkDePagamento = l;
    }

    // ---- Associação sem categoria

    private Adesao ExigirSoAssociacao()
    {
        if (Adesao is not { SemCategoria: true } adesao) throw new DomainException("Esta inscrição não é só de associação");
        return adesao;
    }

    /// <summary>Marca a ficha recém-criada como só de associação (sem categoria): abre a adesão da pessoa no período.</summary>
    public void MarcarSoAssociacao(Guid periodoId)
    {
        if (_categorias.Count > 0)
            throw new DomainException("Uma inscrição só de associação não tem categoria");
        Adesao = new Adesao(Id, PessoaId, periodoId);
    }

    /// <summary>A taxa desta ficha efetivou a associação da pessoa (quando a ficha foi só de associação).</summary>
    public bool AssociacaoEfetivada => StatusAssociacao == StatusInscricaoCategoria.Efetivada;

    /// <param name="nadaADever">Não há nada a pagar nesta ficha (já é associado no período e o torneio não tem taxa): aprovar já efetiva.</param>
    public void AprovarAssociacao(bool nadaADever = false)
    {
        ExigirSoAssociacao().Aprovar(TaxaPaga, nadaADever);
    }

    public void RecusarAssociacao(string motivo)
    {
        ExigirSoAssociacao().Recusar(motivo);
    }

    public void DesfazerAprovacaoAssociacao()
    {
        ExigirSoAssociacao().DesfazerAprovacao();
    }

    public void ReabrirAssociacao()
    {
        ExigirSoAssociacao().Reabrir();
    }

    /// <summary>
    /// A diretoria passa a pessoa a participar do campeonato: a ficha ganha a categoria e deixa de ser "só associação".
    /// A taxa já paga é aproveitada (a categoria aprovada já nasce efetivada).
    /// </summary>
    public InscricaoCategoria IncluirEmCategoria(Guid temporadaCategoriaId)
    {
        var adesao = ExigirSoAssociacao();
        if (adesao.Status == StatusInscricaoCategoria.Recusada)
            throw new DomainException("A associação foi recusada: reabra-a antes de incluir em uma categoria");
        var ic = AdicionarCategoria(temporadaCategoriaId);
        adesao.DeixarDeSerSoAssociacao();
        return ic;
    }

    // ---- Categorias

    public InscricaoCategoria AdicionarCategoria(Guid temporadaCategoriaId)
    {
        if (_categorias.Any(c => c.TemporadaCategoriaId == temporadaCategoriaId))
            throw new DomainException("Categoria já incluída nesta inscrição");

        var ic = new InscricaoCategoria(Id, temporadaCategoriaId);
        _categorias.Add(ic);
        return ic;
    }

    /// <summary>
    /// Aprova o pedido. Se a taxa da ficha já foi paga, o pedido aprovado já é efetivado
    /// (a taxa é paga uma vez por ficha, não por categoria).
    /// </summary>
    /// <param name="nadaADever">Não há nada a pagar nesta ficha (já é associado no período e o torneio não tem taxa): aprovar já efetiva.</param>
    public void AprovarCategoria(Guid inscricaoCategoriaId, string? justificativaExcecao, bool foraDoEsperado, bool nadaADever = false)
    {
        var ic = ObterCategoria(inscricaoCategoriaId);
        ic.Aprovar(justificativaExcecao, foraDoEsperado);
        if (TaxaPaga || nadaADever) ic.Efetivar();
    }

    public void DesfazerAprovacao(Guid inscricaoCategoriaId) => ObterCategoria(inscricaoCategoriaId).DesfazerAprovacao();

    public void ReabrirPedido(Guid inscricaoCategoriaId) => ObterCategoria(inscricaoCategoriaId).Reabrir();

    public void InformarUltimoAnoBasquete(int? ano)
    {
        if (ano is not null)
            Validacoes.ValidarMinimoMaximo(ano.Value, 1930, Relogio.Hoje.Year, $"O último ano em que jogou basquete deve ficar entre 1930 e {Relogio.Hoje.Year}");
        UltimoAnoBasquete = ano;
    }

    /// <summary>Corrige os dados da ficha (altura, peso, posição e plano de saúde) com as mesmas regras do envio.</summary>
    public void AtualizarDados(int? alturaCm, int? pesoKg, string? posicao, bool possuiPlanoSaude, string? nomePlanoSaude)
    {
        if (alturaCm is not null)
            Validacoes.ValidarMinimoMaximo(alturaCm.Value, 100, 260, "Altura deve estar entre 100 e 260 cm");
        if (pesoKg is not null)
            Validacoes.ValidarMinimoMaximo(pesoKg.Value, 30, 250, "Peso deve estar entre 30 e 250 kg");
        if (possuiPlanoSaude)
            Validacoes.ValidarSeVazio(nomePlanoSaude ?? string.Empty, "Informe o nome do plano de saúde");

        AlturaCm = alturaCm;
        PesoKg = pesoKg;
        Posicao = string.IsNullOrWhiteSpace(posicao) ? null : posicao.Trim();
        PossuiPlanoSaude = possuiPlanoSaude;
        NomePlanoSaude = possuiPlanoSaude ? nomePlanoSaude!.Trim() : null;
    }

    /// <summary>
    /// Estorna um pagamento (fica no histórico, com motivo). Se era a taxa, os pedidos efetivados voltam a aguardar pagamento.
    /// Quem chama confere antes que nenhum desses pedidos tenha atleta em equipe.
    /// </summary>
    public PagamentoInscricao ResolverExcedente(Guid pagamentoId, string nota)
    {
        var pagamento = _pagamentos.FirstOrDefault(p => p.Id == pagamentoId)
            ?? throw new DomainException("Pagamento não encontrado nesta ficha");
        pagamento.ResolverExcedente(nota);
        return pagamento;
    }

    public PagamentoInscricao EstornarPagamento(Guid pagamentoId, string motivo, string? usuario)
    {
        var pagamento = _pagamentos.FirstOrDefault(p => p.Id == pagamentoId)
            ?? throw new DomainException("Pagamento não encontrado nesta ficha");
        pagamento.Estornar(motivo, usuario);
        LancarEstorno(pagamento);

        if (pagamento.Tipo == TipoPagamento.Taxa && !TaxaPaga)
        {
            foreach (var ic in _categorias) ic.VoltarParaAguardandoPagamento();
            Adesao?.VoltarParaAguardandoPagamento();
        }
        return pagamento;
    }

    private InscricaoCategoria ObterCategoria(Guid id) =>
        _categorias.FirstOrDefault(c => c.Id == id)
        ?? throw new DomainException("Inscrição não encontrada nesta ficha");

    // ---- Pagamentos

    /// <summary>Taxa sem anuidade (torneio, ou período sem anuidade).</summary>
    public PagamentoInscricao RegistrarPagamentoTaxa(decimal? taxaDoTorneio, DateOnly data) => RegistrarPagamentoTaxa(taxaDoTorneio, 0m, data);

    /// <summary>
    /// Registra o primeiro pagamento da ficha e efetiva as categorias já aprovadas. O valor é a taxa do torneio mais a anuidade do período
    /// (quando a pessoa ainda não é associada nele); <paramref name="anuidadeNoValor"/> diz quanto desse valor é anuidade.
    /// </summary>
    public PagamentoInscricao RegistrarPagamentoTaxa(decimal? valorDevido, decimal anuidadeNoValor, DateOnly data)
    {
        if (valorDevido is null || valorDevido <= 0)
            throw new DomainException("Não há taxa a cobrar nesta inscrição");
        if (TaxaPaga)
            throw new DomainException("A taxa desta inscrição já foi paga");

        var aguardando = _categorias.Where(c => c.Status == StatusInscricaoCategoria.AguardandoPagamento).ToList();
        if (SoAssociacao)
        {
            if (StatusAssociacao != StatusInscricaoCategoria.AguardandoPagamento)
                throw new DomainException("A associação ainda não foi aprovada");
        }
        else if (aguardando.Count == 0)
            throw new DomainException("Nenhuma categoria aprovada aguardando pagamento nesta inscrição");

        var pagamento = new PagamentoInscricao(Id, TipoPagamento.Taxa, valorDevido.Value, data, anuidadeNoValor);
        _pagamentos.Add(pagamento);
        LancarPagamento(pagamento);
        foreach (var ic in aguardando) ic.Efetivar();
        if (SoAssociacao) Adesao!.Efetivar();
        return pagamento;
    }

    /// <summary>
    /// Efetiva o que está aguardando pagamento quando já não há nada a pagar (a pessoa se associou no período por outra ficha e o torneio não tem taxa).
    /// Devolve se algo mudou.
    /// </summary>
    public bool EfetivarPorNadaADever()
    {
        var mudou = false;
        foreach (var ic in _categorias.Where(c => c.Status == StatusInscricaoCategoria.AguardandoPagamento)) { ic.Efetivar(); mudou = true; }
        if (SoAssociacao && StatusAssociacao == StatusInscricaoCategoria.AguardandoPagamento) { Adesao!.Efetivar(); mudou = true; }
        return mudou;
    }

    /// <summary>A anuidade que sustentava a associação foi estornada: o que estava efetivado por ela volta a aguardar pagamento.</summary>
    public void VoltarParaAguardandoPorFaltaDeAnuidade()
    {
        foreach (var ic in _categorias) ic.VoltarParaAguardandoPagamento();
        Adesao?.VoltarParaAguardandoPagamento();
    }

    /// <summary>Registra pagamento (parcial ou total) do valor final cobrado.</summary>
    public PagamentoInscricao RegistrarPagamentoSaldo(decimal valor, DateOnly data)
    {
        if (!CobrancaGerada)
            throw new DomainException("A cobrança final ainda não foi gerada");
        if (valor > Saldo)
            throw new DomainException($"Valor maior que o saldo em aberto ({Saldo:N2})");

        var pagamento = new PagamentoInscricao(Id, TipoPagamento.Saldo, valor, data);
        _pagamentos.Add(pagamento);
        LancarPagamento(pagamento);
        return pagamento;
    }

    /// <summary>Grava no razão o que o pagamento trouxe: crédito da taxa (ou do saldo) e, se houver, da anuidade.</summary>
    private void LancarPagamento(PagamentoInscricao p)
    {
        var agora = Relogio.UtcAgora;
        var natureza = p.Tipo == TipoPagamento.Taxa ? NaturezaDoLancamento.PagamentoDaTaxa : NaturezaDoLancamento.PagamentoDoSaldo;
        var daInscricao = p.Valor - p.ValorAnuidade;
        if (daInscricao > 0m) _lancamentos.Add(LancamentoDaFicha.DoPagamento(Id, p.Id, LadoDoLancamento.Credito, natureza, daInscricao, agora));
        if (p.ValorAnuidade > 0m) _lancamentos.Add(LancamentoDaFicha.DoPagamento(Id, p.Id, LadoDoLancamento.Credito, NaturezaDoLancamento.PagamentoDaAnuidade, p.ValorAnuidade, agora));
    }

    /// <summary>O estorno é um débito que desfaz o crédito de cada linha do pagamento; as linhas originais continuam no histórico.</summary>
    private void LancarEstorno(PagamentoInscricao p)
    {
        var agora = Relogio.UtcAgora;
        var natureza = p.Tipo == TipoPagamento.Taxa ? NaturezaDoLancamento.EstornoDaTaxa : NaturezaDoLancamento.EstornoDoSaldo;
        var daInscricao = p.Valor - p.ValorAnuidade;
        if (daInscricao > 0m) _lancamentos.Add(LancamentoDaFicha.DoPagamento(Id, p.Id, LadoDoLancamento.Debito, natureza, daInscricao, agora));
        if (p.ValorAnuidade > 0m) _lancamentos.Add(LancamentoDaFicha.DoPagamento(Id, p.Id, LadoDoLancamento.Debito, NaturezaDoLancamento.EstornoDaAnuidade, p.ValorAnuidade, agora));
    }

    // ---- Cobrança final

    /// <summary>Categorias que entram na cobrança: todas as que não foram recusadas.</summary>
    public IReadOnlyList<InscricaoCategoria> CategoriasCobradas => _categorias.Where(c => c.Ativa).ToList();

    /// <param name="desconto">Desconto por combinação de categorias.</param>
    /// <param name="descontoPorIndicacao">Desconto por indicações; soma-se ao anterior, sem passar do total.</param>
    /// <param name="descontoIndividual">Descontos individuais dados à ficha; soma-se aos anteriores, sem passar do total.</param>
    /// <returns>As linhas novas do razão (quem chama as adiciona ao contexto: são filhos novos de uma ficha já carregada).</returns>
    public IReadOnlyList<LancamentoDaFicha> GerarCobranca(decimal total, decimal desconto, decimal descontoPorIndicacao = 0m, decimal descontoIndividual = 0m)
    {
        Validacoes.ValidarSeMenorQue(total, 0m, "Total inválido");
        Validacoes.ValidarSeMenorQue(desconto, 0m, "Desconto inválido");
        Validacoes.ValidarSeMenorQue(descontoPorIndicacao, 0m, "Desconto por indicação inválido");
        Validacoes.ValidarSeMenorQue(descontoIndividual, 0m, "Desconto individual inválido");

        var geracao = GeracaoAtual + 1;
        var agora = Relogio.UtcAgora;
        var novas = new List<LancamentoDaFicha> { new(Id, geracao, LadoDoLancamento.Debito, NaturezaDoLancamento.Categorias, total, agora) };
        void Credito(NaturezaDoLancamento natureza, decimal valor)
        {
            if (valor > 0m) novas.Add(new LancamentoDaFicha(Id, geracao, LadoDoLancamento.Credito, natureza, valor, agora));
        }
        Credito(NaturezaDoLancamento.DescontoPorCombinacao, desconto);
        Credito(NaturezaDoLancamento.DescontoPorIndicacao, descontoPorIndicacao);
        Credito(NaturezaDoLancamento.DescontoIndividual, descontoIndividual);
        _lancamentos.AddRange(novas);
        return novas;
    }

    // ---- Indicação

    /// <summary>Esta ficha conta como indicação válida: taxa paga e ao menos um pedido efetivado.</summary>
    public bool ContaComoIndicacao => TaxaPaga && _categorias.Any(c => c.Status == StatusInscricaoCategoria.Efetivada);

    /// <summary>Guarda o nome que a pessoa digitou como "quem indicou". Vazio apaga.</summary>
    public void InformarIndicacaoPorTexto(string? texto)
    {
        var limpo = string.IsNullOrWhiteSpace(texto) ? null : texto.Trim();
        if (limpo is not null && limpo.Length > TamanhoMaximoDoTextoDeIndicacao)
            throw new DomainException($"O nome de quem indicou deve ter no máximo {TamanhoMaximoDoTextoDeIndicacao} caracteres");
        IndicadoPorTexto = limpo;
    }

    /// <summary>Liga esta ficha à de quem indicou (a mesma temporada é conferida por quem chama). Ninguém indica a si mesmo.</summary>
    public void VincularIndicador(Guid indicadorInscricaoId)
    {
        if (indicadorInscricaoId == Guid.Empty)
            throw new DomainException("Indicador inválido");
        if (indicadorInscricaoId == Id)
            throw new DomainException("Ninguém pode indicar a si mesmo");
        IndicadoPorInscricaoId = indicadorInscricaoId;
    }

    /// <summary>Tira o vínculo; o texto digitado no site continua guardado.</summary>
    public void RemoverIndicador() => IndicadoPorInscricaoId = null;
}
