using SisMaster.Core.DomainObjects;

namespace SisMaster.WebApps.WebApi.Domain.Participantes;

/// <summary>
/// A pessoa é associada em um período (um registro por pessoa e período). Nasce quando uma ficha dela se efetiva em campeonato de associados
/// (por categoria ou pela adesão) e some quando nada mais a sustenta (ex.: a taxa foi estornada). A antiguidade é o primeiro vínculo, em qualquer período.
/// </summary>
public enum OrigemDoVinculo
{
    /// <summary>A pessoa participa de um campeonato de associados (pedido de categoria efetivado).</summary>
    Categoria,

    /// <summary>A pessoa só se associou (adesão efetivada), sem categoria.</summary>
    Adesao,

    /// <summary>Veio do modelo anterior à 2.0, a partir das fichas efetivadas.</summary>
    Migracao
}

public class Vinculo : Entity
{
    public Guid PessoaId { get; private set; }
    public Guid PeriodoId { get; private set; }

    /// <summary>Desde quando: o primeiro pagamento de taxa, ou o dia em que o vínculo nasceu quando não houve pagamento.</summary>
    public DateOnly Desde { get; private set; }

    public OrigemDoVinculo Origem { get; private set; }

    protected Vinculo() { }

    public Vinculo(Guid pessoaId, Guid periodoId, DateOnly desde, OrigemDoVinculo origem)
    {
        PessoaId = pessoaId;
        PeriodoId = periodoId;
        Desde = desde;
        Origem = origem;
    }

    public void AtualizarOrigem(OrigemDoVinculo origem) => Origem = origem;
}
