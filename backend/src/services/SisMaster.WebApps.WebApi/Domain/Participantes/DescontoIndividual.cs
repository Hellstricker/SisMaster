using SisMaster.WebApps.WebApi.Domain;
using SisMaster.Core.DomainObjects;
using SisMaster.WebApps.WebApi.Domain.Associacao;

namespace SisMaster.WebApps.WebApi.Domain.Participantes;

/// <summary>
/// Desconto dado individualmente a uma ficha (ex.: ABABAS CAMP). Guarda uma cópia da regra do tipo no momento em que foi dado e entra
/// no cálculo da cobrança: incide sobre o total das categorias já descontada a combinação, soma-se aos demais descontos e nunca
/// passa do total da ficha.
/// </summary>
public class DescontoIndividual : Entity
{
    public const int TamanhoMaximoDaObservacao = 200;

    public Guid InscricaoId { get; private set; }

    /// <summary>Tipo de origem (informativo; nulo no desconto de valor livre). Sem chave estrangeira: apagar o tipo não apaga o desconto.</summary>
    public Guid? TipoDeDescontoId { get; private set; }

    public string Nome { get; private set; } = string.Empty;
    public TipoDesconto Tipo { get; private set; }
    public decimal Valor { get; private set; }
    public decimal? Teto { get; private set; }
    public string? Observacao { get; private set; }
    public DateTime CriadoEm { get; private set; }

    protected DescontoIndividual() { }

    public DescontoIndividual(Guid inscricaoId, Guid? tipoDeDescontoId, string nome, TipoDesconto tipo, decimal valor, decimal? teto, string? observacao)
    {
        Validacoes.ValidarSeVazio(nome, "Informe o nome do desconto");
        ValidarRegra(tipo, valor, teto);
        var obs = string.IsNullOrWhiteSpace(observacao) ? null : observacao.Trim();
        Validacoes.ValidarSeVerdadeiro(obs is not null && obs.Length > TamanhoMaximoDaObservacao, $"A observação deve ter até {TamanhoMaximoDaObservacao} caracteres");

        InscricaoId = inscricaoId;
        TipoDeDescontoId = tipoDeDescontoId;
        Nome = nome.Trim();
        Tipo = tipo;
        Valor = valor;
        Teto = tipo == TipoDesconto.Percentual ? teto : null;
        Observacao = obs;
        CriadoEm = Relogio.UtcAgora;
    }

    internal static void ValidarRegra(TipoDesconto tipo, decimal valor, decimal? teto)
    {
        Validacoes.ValidarSeVerdadeiro(valor <= 0, "O valor do desconto deve ser maior que zero");
        if (tipo == TipoDesconto.Percentual)
            Validacoes.ValidarSeVerdadeiro(valor > 100, "O percentual de desconto deve estar entre 0 e 100");
        Validacoes.ValidarSeVerdadeiro(teto is <= 0, "O teto deve ser maior que zero");
    }

    /// <summary>Quanto este desconto vale sobre a base (nunca mais que a base).</summary>
    public decimal Calcular(decimal baseDoDesconto)
    {
        if (baseDoDesconto <= 0) return 0m;
        var desconto = Tipo == TipoDesconto.Percentual ? Math.Round(baseDoDesconto * Valor / 100m, 2) : Valor;
        if (Teto is { } teto) desconto = Math.Min(desconto, teto);
        return Math.Min(desconto, baseDoDesconto);
    }

    /// <summary>Soma dos descontos individuais sobre a mesma base, sem passar da base.</summary>
    public static decimal CalcularTotal(IEnumerable<DescontoIndividual> descontos, decimal baseDoDesconto) =>
        Math.Min(descontos.Sum(d => d.Calcular(baseDoDesconto)), Math.Max(baseDoDesconto, 0m));
}
