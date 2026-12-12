using SisMaster.Core.DomainObjects;

namespace SisMaster.WebApps.WebApi.Domain.Faturamento;

public enum CategoriaDeCusto { Hospedagem, Dominio, Email, Desenvolvimento, Suporte, Outros }
public enum PeriodicidadeDoCusto { Mensal, Anual, Unico }
public enum FormaDePagamentoDoSistema { Pix, Transferencia, Dinheiro, Outra }

/// <summary>Um custo do sistema (hospedagem, domínio, e-mail, desenvolvimento...). Base do valor cobrado por associado: não é de uma associação, é do sistema.</summary>
public class CustoDoSistema : Entity
{
    public string Descricao { get; private set; } = string.Empty;
    public CategoriaDeCusto Categoria { get; private set; }
    public PeriodicidadeDoCusto Periodicidade { get; private set; }
    public decimal Valor { get; private set; }
    /// <summary>Quando o custo foi pago. Só registro: não define em que período ele pesa (isso é a competência).</summary>
    public DateOnly? DataDoPagamento { get; private set; }

    /// <summary>A que período o custo se refere. Único: a data a que ele se refere (o período que a contém recebe o valor inteiro). Mensal e anual: de quando vale.</summary>
    public DateOnly CompetenciaInicio { get; private set; }
    public DateOnly? CompetenciaFim { get; private set; }
    public string? Observacao { get; private set; }

    protected CustoDoSistema() { }

    public CustoDoSistema(string descricao, CategoriaDeCusto categoria, PeriodicidadeDoCusto periodicidade, decimal valor, DateOnly? dataDoPagamento, DateOnly competenciaInicio, DateOnly? competenciaFim, string? observacao) =>
        Definir(descricao, categoria, periodicidade, valor, dataDoPagamento, competenciaInicio, competenciaFim, observacao);

    public void Definir(string descricao, CategoriaDeCusto categoria, PeriodicidadeDoCusto periodicidade, decimal valor, DateOnly? dataDoPagamento, DateOnly competenciaInicio, DateOnly? competenciaFim, string? observacao)
    {
        Validacoes.ValidarSeVazio(descricao, "Informe a descrição do custo");
        Validacoes.ValidarSeVerdadeiro(descricao.Trim().Length > 150, "A descrição deve ter até 150 caracteres");
        Validacoes.ValidarSeVerdadeiro(!Enum.IsDefined(categoria), "Categoria inválida");
        Validacoes.ValidarSeVerdadeiro(!Enum.IsDefined(periodicidade), "Periodicidade inválida");
        Validacoes.ValidarSeVerdadeiro(valor < 0m || valor > 10_000_000m, "O valor do custo deve estar entre zero e 10.000.000,00");
        Validacoes.ValidarSeVerdadeiro(competenciaFim is { } f && f < competenciaInicio, "O fim da competência não pode ser antes do início");
        var o = string.IsNullOrWhiteSpace(observacao) ? null : observacao.Trim();
        if (o is not null) Validacoes.ValidarSeVerdadeiro(o.Length > 200, "A observação deve ter até 200 caracteres");
        Descricao = descricao.Trim();
        Categoria = categoria;
        Periodicidade = periodicidade;
        Valor = Math.Round(valor, 2, MidpointRounding.AwayFromZero);
        DataDoPagamento = dataDoPagamento;
        CompetenciaInicio = competenciaInicio;
        CompetenciaFim = periodicidade == PeriodicidadeDoCusto.Unico ? null : competenciaFim;
        Observacao = o;
    }

    /// <summary>Quanto este custo pesa num período, pela COMPETÊNCIA (não pela data do pagamento): mensal × meses em que vale; anual ÷ 12 × meses; único inteiro se a competência cai no período.</summary>
    public decimal ValorNoPeriodo(DateOnly inicioDoPeriodo, DateOnly fimDoPeriodo)
    {
        if (Periodicidade == PeriodicidadeDoCusto.Unico)
            return CompetenciaInicio >= inicioDoPeriodo && CompetenciaInicio <= fimDoPeriodo ? Valor : 0m;
        var de = CompetenciaInicio > inicioDoPeriodo ? CompetenciaInicio : inicioDoPeriodo;
        var ate = CompetenciaFim is { } f && f < fimDoPeriodo ? f : fimDoPeriodo;
        if (de > ate) return 0m;
        var meses = (ate.Year - de.Year) * 12 + ate.Month - de.Month + 1;
        return Periodicidade == PeriodicidadeDoCusto.Mensal
            ? Math.Round(Valor * meses, 2, MidpointRounding.AwayFromZero)
            : Math.Round(Valor / 12m * meses, 2, MidpointRounding.AwayFromZero);
    }
}

/// <summary>Margem de lucro e previsão de associados de um período, para o cálculo do valor base.</summary>
public class ParametrosDeCobranca : Entity
{
    public Guid PeriodoId { get; private set; }
    public decimal MargemPercentual { get; private set; }
    public int? AssociadosPrevistos { get; private set; }

    protected ParametrosDeCobranca() { }

    public ParametrosDeCobranca(Guid periodoId, decimal margem, int? previstos)
    {
        PeriodoId = periodoId;
        Definir(margem, previstos);
    }

    public void Definir(decimal margem, int? previstos)
    {
        Validacoes.ValidarSeVerdadeiro(margem < 0m || margem > 1000m, "A margem deve estar entre 0% e 1000%");
        Validacoes.ValidarSeVerdadeiro(previstos is { } p && (p < 1 || p > 100000), "Os associados previstos devem estar entre 1 e 100.000 (ou vazio)");
        MargemPercentual = Math.Round(margem, 2, MidpointRounding.AwayFromZero);
        AssociadosPrevistos = previstos;
    }
}

/// <summary>
/// Uma cobrança gerada do período: guarda uma CÓPIA do cálculo (custos, associados usados, margem, valor base) e o que foi cobrado por associado.
/// Depois de gerada não muda (custos e margem podem mudar sem afetar o que já foi cobrado). Entrada de associados depois gera uma cobrança complementar.
/// </summary>
public class CobrancaDoPeriodo : Entity
{
    public Guid PeriodoId { get; private set; }
    public int Numero { get; private set; }
    public DateTime GeradaEm { get; private set; }
    public string? GeradaPor { get; private set; }
    public decimal CustoDoPeriodo { get; private set; }
    public int AssociadosUsados { get; private set; }
    public decimal MargemPercentual { get; private set; }
    public decimal ValorBase { get; private set; }
    public decimal ValorCobrado { get; private set; }
    public int Quantidade { get; private set; }
    public string? Observacao { get; private set; }

    public decimal Total => Math.Round(ValorCobrado * Quantidade, 2, MidpointRounding.AwayFromZero);

    protected CobrancaDoPeriodo() { }

    public CobrancaDoPeriodo(Guid periodoId, int numero, DateTime geradaEmUtc, string? geradaPor, decimal custo, int associadosUsados, decimal margem,
        decimal valorBase, decimal valorCobrado, int quantidade, string? observacao)
    {
        Validacoes.ValidarSeVerdadeiro(quantidade < 1, "Não há associados a cobrar");
        Validacoes.ValidarSeVerdadeiro(valorCobrado < 0m || valorCobrado > 1_000_000m, "O valor cobrado por associado deve estar entre zero e 1.000.000,00");
        var o = string.IsNullOrWhiteSpace(observacao) ? null : observacao.Trim();
        if (o is not null) Validacoes.ValidarSeVerdadeiro(o.Length > 200, "A observação deve ter até 200 caracteres");
        PeriodoId = periodoId;
        Numero = numero;
        GeradaEm = geradaEmUtc;
        GeradaPor = geradaPor;
        CustoDoPeriodo = custo;
        AssociadosUsados = associadosUsados;
        MargemPercentual = margem;
        ValorBase = valorBase;
        ValorCobrado = Math.Round(valorCobrado, 2, MidpointRounding.AwayFromZero);
        Quantidade = quantidade;
        Observacao = o;
    }
}

/// <summary>Um pagamento recebido pela cobrança do período (parcial é aceito). Estornado, deixa de contar, mas o registro fica.</summary>
public class PagamentoDaCobranca : Entity
{
    public Guid PeriodoId { get; private set; }
    public DateOnly Data { get; private set; }
    public FormaDePagamentoDoSistema Forma { get; private set; }
    public decimal Valor { get; private set; }
    public string? Observacao { get; private set; }
    public string? RegistradoPor { get; private set; }
    public DateTime? EstornadoEm { get; private set; }
    public string? MotivoEstorno { get; private set; }
    public bool Ativo => EstornadoEm is null;

    protected PagamentoDaCobranca() { }

    public PagamentoDaCobranca(Guid periodoId, DateOnly data, FormaDePagamentoDoSistema forma, decimal valor, string? observacao, string? por)
    {
        Validacoes.ValidarSeVerdadeiro(!Enum.IsDefined(forma), "Forma de pagamento inválida");
        Validacoes.ValidarSeVerdadeiro(valor <= 0m || valor > 10_000_000m, "O valor do pagamento deve ser maior que zero");
        var o = string.IsNullOrWhiteSpace(observacao) ? null : observacao.Trim();
        if (o is not null) Validacoes.ValidarSeVerdadeiro(o.Length > 200, "A observação deve ter até 200 caracteres");
        PeriodoId = periodoId;
        Data = data;
        Forma = forma;
        Valor = Math.Round(valor, 2, MidpointRounding.AwayFromZero);
        Observacao = o;
        RegistradoPor = por;
    }

    public void Estornar(DateTime agoraUtc, string? motivo)
    {
        Validacoes.ValidarSeVerdadeiro(!Ativo, "Este pagamento já foi estornado");
        Validacoes.ValidarSeVazio(motivo, "Informe o motivo do estorno");
        Validacoes.ValidarSeVerdadeiro(motivo!.Trim().Length > 200, "O motivo deve ter até 200 caracteres");
        EstornadoEm = agoraUtc;
        MotivoEstorno = motivo.Trim();
    }
}
