using SisMaster.Core.DomainObjects;
using SisMaster.WebApps.WebApi.Domain.Participantes;

namespace SisMaster.WebApps.WebApi.Domain.Associacao;

/// <summary>
/// Tipo de desconto que a diretoria pode dar a uma ficha da temporada (ex.: ABABAS CAMP, 25% com teto de R$ 200,00).
/// O tipo é só o modelo: ao aplicar, a ficha guarda uma cópia da regra (<c>DescontoIndividual</c>), então editar ou apagar o tipo
/// não muda descontos já dados.
/// </summary>
public class TipoDeDescontoIndividual : Entity, IAggregateRoot
{
    public const int TamanhoMaximoDoNome = 100;

    public Guid TemporadaId { get; private set; }
    public string Nome { get; private set; } = string.Empty;
    public TipoDesconto Tipo { get; private set; }

    /// <summary>Percentual (0 a 100) ou valor em reais, conforme <see cref="Tipo"/>.</summary>
    public decimal Valor { get; private set; }

    /// <summary>Teto em reais do desconto calculado (só faz sentido no percentual). Nulo = sem teto.</summary>
    public decimal? Teto { get; private set; }

    protected TipoDeDescontoIndividual() { }

    public TipoDeDescontoIndividual(Guid temporadaId, string nome, TipoDesconto tipo, decimal valor, decimal? teto)
    {
        TemporadaId = temporadaId;
        Atualizar(nome, tipo, valor, teto);
    }

    public void Atualizar(string nome, TipoDesconto tipo, decimal valor, decimal? teto)
    {
        Validacoes.ValidarSeVazio(nome, "Informe o nome do tipo de desconto");
        Validacoes.ValidarSeVerdadeiro(nome.Trim().Length > TamanhoMaximoDoNome, $"O nome deve ter até {TamanhoMaximoDoNome} caracteres");
        DescontoIndividual.ValidarRegra(tipo, valor, teto);
        Nome = nome.Trim();
        Tipo = tipo;
        Valor = valor;
        Teto = tipo == TipoDesconto.Percentual ? teto : null;
    }
}
