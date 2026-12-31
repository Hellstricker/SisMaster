using SisMaster.Core.DomainObjects;
using SisMaster.WebApps.WebApi.Domain.Participantes;

namespace SisMaster.WebApps.WebApi.Domain.Pagamentos;

/// <summary>Situação da cobrança, igual para qualquer provedor (cada adaptador traduz o status do seu provedor para estes).</summary>
public enum StatusDaCobranca
{
    /// <summary>Link criado, aguardando o pagamento.</summary>
    Criada,
    Paga,
    Cancelada,
    /// <summary>O provedor recusou o pagamento (antifraude, cartão negado).</summary>
    Rejeitada,
    /// <summary>O provedor estornou um pagamento já confirmado.</summary>
    Estornada,
    /// <summary>A validade do link passou sem pagamento.</summary>
    Expirada
}

[Flags]
public enum FormasDePagamento
{
    Nenhuma = 0,
    Cartao = 1,
    Pix = 2
}

/// <summary>O que a cobrança quita: uma taxa ou um valor do saldo de uma ficha. Uma cobrança pode ter vários itens (taxas de uma equipe).</summary>
public class ItemDaCobranca : Entity
{
    public Guid CobrancaOnlineId { get; private set; }
    public Guid InscricaoId { get; private set; }
    public TipoPagamento Tipo { get; private set; }
    public decimal Valor { get; private set; }

    protected ItemDaCobranca() { }

    internal ItemDaCobranca(Guid cobrancaId, Guid inscricaoId, TipoPagamento tipo, decimal valor)
    {
        Validacoes.ValidarSeMenorQue(valor, 0.01m, "Valor do item deve ser maior que zero");
        CobrancaOnlineId = cobrancaId;
        InscricaoId = inscricaoId;
        Tipo = tipo;
        Valor = valor;
    }
}

/// <summary>
/// Cobrança por link de pagamento de um provedor (Rede, por exemplo). O link tem valor fixo: não existe pagamento parcial. Quando o provedor
/// confirma o pagamento, o sistema lança a taxa ou o saldo de cada item (a baixa é idempotente: cada lançamento guarda o item que o originou).
/// </summary>
public class CobrancaOnline : Entity
{
    private readonly List<ItemDaCobranca> _itens = [];

    /// <summary>A associação dona do link: é com a conta dela, no provedor abaixo, que o link é consultado e cancelado.</summary>
    public Guid AssociacaoId { get; private set; }
    public string Provedor { get; private set; } = string.Empty;
    /// <summary>O ambiente em que o link nasceu (falso: simulador). É nele, e com as chaves dele, que o link é consultado e cancelado, mesmo que a associação mude de ambiente depois.</summary>
    public bool Producao { get; private set; }
    /// <summary>Identificador do link no provedor. Texto, porque cada provedor usa um formato (e a Rede já trocou o dela).</summary>
    public string? IdExterno { get; private set; }
    public string? Url { get; private set; }
    public decimal Valor { get; private set; }
    public int Parcelas { get; private set; }
    public FormasDePagamento Formas { get; private set; }
    public string Descricao { get; private set; } = string.Empty;
    public DateOnly ExpiraEm { get; private set; }
    public StatusDaCobranca Status { get; private set; }
    public DateTime CriadaEm { get; private set; }
    public string? CriadaPor { get; private set; }
    /// <summary>Avisar a pessoa por e-mail quando a taxa for confirmada (fichas feitas pela diretoria só avisam se a diretoria pedir).</summary>
    public bool AvisarPorEmail { get; private set; }
    public DateTime? PagaEm { get; private set; }
    public DateTime? ProximaConsultaEm { get; private set; }
    public DateTime? UltimaConsultaEm { get; private set; }
    /// <summary>A baixa já foi feita nas fichas (evita lançar de novo se o provedor repetir "pago").</summary>
    public bool BaixaFeita { get; private set; }
    /// <summary>Algo que a diretoria precisa olhar (por exemplo, a taxa já estava paga quando o link foi pago).</summary>
    public string? Atencao { get; private set; }
    public string? DetalheDoProvedor { get; private set; }
    /// <summary>De onde veio a baixa: aviso do provedor (com o nome do evento), consulta automática ou consulta manual. Serve para saber se os avisos estão chegando.</summary>
    public string? OrigemDaBaixa { get; private set; }
    /// <summary>De onde veio a notícia do estorno (mesmas origens da baixa).</summary>
    public string? OrigemDoEstorno { get; private set; }

    /// <summary>Quando preenchido, é a anuidade de uma associação sem campeonato (pedido direto): a cobrança não tem itens de ficha e a baixa vai para o pagamento da associação.</summary>
    public Guid? AssociacaoDoPeriodoId { get; private set; }

    public IReadOnlyCollection<ItemDaCobranca> Itens => _itens.AsReadOnly();

    protected CobrancaOnline() { }

    /// <summary>Cobrança da anuidade de um pedido direto de associação (sem ficha).</summary>
    public static CobrancaOnline DaAnuidade(Guid associacaoId, Guid associacaoDoPeriodoId, string provedor, bool producao, decimal valor, int parcelas,
        FormasDePagamento formas, string descricao, DateOnly expiraEm, string? criadaPor, DateTime agoraUtc)
    {
        Validacoes.ValidarSeMenorQue(valor, 0.01m, "O valor da anuidade deve ser maior que zero");
        var c = new CobrancaOnline(associacaoId, provedor, producao, [], parcelas, formas, descricao, expiraEm, criadaPor, true, agoraUtc, valor);
        c.AssociacaoDoPeriodoId = associacaoDoPeriodoId;
        return c;
    }

    private CobrancaOnline(Guid associacaoId, string provedor, bool producao, IEnumerable<(Guid InscricaoId, TipoPagamento Tipo, decimal Valor)> itens, int parcelas,
        FormasDePagamento formas, string descricao, DateOnly expiraEm, string? criadaPor, bool avisarPorEmail, DateTime agoraUtc, decimal valor)
        : this(associacaoId, provedor, producao, itens, parcelas, formas, descricao, expiraEm, criadaPor, avisarPorEmail, agoraUtc, exigirItens: false)
    {
        Valor = valor;
    }

    public CobrancaOnline(Guid associacaoId, string provedor, bool producao, IEnumerable<(Guid InscricaoId, TipoPagamento Tipo, decimal Valor)> itens, int parcelas,
        FormasDePagamento formas, string descricao, DateOnly expiraEm, string? criadaPor, bool avisarPorEmail, DateTime agoraUtc, bool exigirItens = true)
    {
        Validacoes.ValidarSeVerdadeiro(associacaoId == Guid.Empty, "Associação da cobrança não informada");
        Validacoes.ValidarSeVazio(provedor, "Provedor de pagamento não informado");
        Validacoes.ValidarSeVazio(descricao, "Informe a descrição do link");
        Validacoes.ValidarSeVerdadeiro(formas == FormasDePagamento.Nenhuma, "Escolha ao menos uma forma de pagamento");
        Validacoes.ValidarSeVerdadeiro(parcelas is < 1 or > 12, "As parcelas do cartão devem ficar entre 1 e 12");
        Validacoes.ValidarSeVerdadeiro(!formas.HasFlag(FormasDePagamento.Cartao) && parcelas != 1, "Sem cartão, o pagamento é à vista");

        AssociacaoId = associacaoId;
        Provedor = provedor;
        Producao = producao;
        Descricao = descricao.Trim();
        Parcelas = parcelas;
        Formas = formas;
        ExpiraEm = expiraEm;
        CriadaPor = criadaPor;
        AvisarPorEmail = avisarPorEmail;
        CriadaEm = agoraUtc;
        Status = StatusDaCobranca.Criada;
        ProximaConsultaEm = agoraUtc.AddMinutes(5);   // a Rede pede para começar a consultar 5 minutos depois

        foreach (var (inscricaoId, tipo, valor) in itens)
            _itens.Add(new ItemDaCobranca(Id, inscricaoId, tipo, valor));
        Validacoes.ValidarSeVerdadeiro(exigirItens && _itens.Count == 0, "A cobrança precisa de ao menos um item");
        Valor = _itens.Sum(i => i.Valor);
        Validacoes.ValidarSeVerdadeiro(_itens.GroupBy(i => (i.InscricaoId, i.Tipo)).Any(g => g.Count() > 1 && g.Key.Tipo == TipoPagamento.Taxa),
            "A taxa de uma ficha só pode aparecer uma vez na cobrança");
    }

    /// <summary>A cobrança está ativa: aguardando pagamento e ainda dentro da validade.</summary>
    public bool Ativa(DateOnly hoje) => Status == StatusDaCobranca.Criada && ExpiraEm >= hoje;

    public void DefinirLink(string idExterno, string url)
    {
        Validacoes.ValidarSeVazio(idExterno, "O provedor não devolveu o identificador do link");
        Validacoes.ValidarSeVazio(url, "O provedor não devolveu o endereço do link");
        IdExterno = idExterno;
        Url = url;
    }

    public void RegistrarConsulta(DateTime agoraUtc, string? detalhe)
    {
        UltimaConsultaEm = agoraUtc;
        DetalheDoProvedor = detalhe is { Length: > 4000 } ? detalhe[..4000] : detalhe;
    }

    public void AgendarProximaConsulta(DateTime? quando) => ProximaConsultaEm = quando;

    public void MarcarPaga(DateTime pagaEmUtc)
    {
        if (Status is StatusDaCobranca.Cancelada)
            throw new DomainException("Cobrança cancelada não pode ser marcada como paga");
        Status = StatusDaCobranca.Paga;
        PagaEm ??= pagaEmUtc;
    }

    public void MarcarBaixaFeita(string? origem = null)
    {
        BaixaFeita = true;
        if (origem is not null) OrigemDaBaixa = origem.Length > 100 ? origem[..100] : origem;
    }

    public void RegistrarOrigemDoEstorno(string origem) => OrigemDoEstorno = origem.Length > 100 ? origem[..100] : origem;

    public void MarcarCancelada()
    {
        if (Status == StatusDaCobranca.Paga) throw new DomainException("Este link já foi pago e não pode ser cancelado");
        Status = StatusDaCobranca.Cancelada;
        ProximaConsultaEm = null;
    }

    public void MarcarRejeitada()
    {
        if (Status == StatusDaCobranca.Paga) return;
        Status = StatusDaCobranca.Rejeitada;
        ProximaConsultaEm = null;
    }

    public void MarcarEstornada()
    {
        Status = StatusDaCobranca.Estornada;
        ProximaConsultaEm = null;
    }

    public void MarcarExpirada()
    {
        if (Status != StatusDaCobranca.Criada) return;
        Status = StatusDaCobranca.Expirada;
        ProximaConsultaEm = null;
    }

    public void RegistrarAtencao(string texto) => Atencao = texto.Length > 300 ? texto[..300] : texto;
}
