using SisMaster.Core.DomainObjects;

namespace SisMaster.WebApps.WebApi.Domain.Participantes;

/// <summary>
/// A pessoa é associada em um período (um registro por pessoa e período). Nasce quando uma ficha dela se efetiva em campeonato de associados
/// (por categoria ou pela adesão) e some quando nada mais a sustenta (ex.: a taxa foi estornada). A antiguidade é o primeiro vínculo, em qualquer período.
/// </summary>
public static class OrigemDoVinculo
{
    public const string Categoria = "Categoria";
    public const string Adesao = "Adesao";
    public const string Migracao = "Migracao";
}

public class Vinculo : Entity
{
    public Guid PessoaId { get; private set; }
    public Guid PeriodoId { get; private set; }

    /// <summary>Desde quando: o primeiro pagamento de taxa, ou o dia em que o vínculo nasceu quando não houve pagamento.</summary>
    public DateOnly Desde { get; private set; }

    /// <summary>"Categoria" (participa de um campeonato), "Adesao" (só se associou) ou "Migracao" (veio do modelo anterior).</summary>
    public string Origem { get; private set; }

    protected Vinculo() { Origem = string.Empty; }

    public Vinculo(Guid pessoaId, Guid periodoId, DateOnly desde, string origem)
    {
        PessoaId = pessoaId;
        PeriodoId = periodoId;
        Desde = desde;
        Origem = origem;
    }

    public void AtualizarOrigem(string origem) => Origem = origem;
}
