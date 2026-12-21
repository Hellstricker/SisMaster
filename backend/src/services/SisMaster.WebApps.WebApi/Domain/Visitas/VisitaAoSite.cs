using SisMaster.Core.DomainObjects;

namespace SisMaster.WebApps.WebApi.Domain.Visitas;

/// <summary>
/// Uma página do site público aberta por alguém. Contagem anônima: guarda só o dia, a associação do site, a página (de uma lista fixa) e um
/// código do visitante que vale um dia só (calculado com um sal que muda a cada dia e nunca é guardado). Não há IP, cookie nem dado da pessoa.
/// </summary>
public class VisitaAoSite : Entity
{
    /// <summary>O dia (na hora local da associação).</summary>
    public DateTime Dia { get; private set; }
    public Guid AssociacaoId { get; private set; }

    /// <summary>Chave da página: "inicio", "campeonatos", "campeonato:{id}", "jogos", "noticias"...</summary>
    public string Pagina { get; private set; } = string.Empty;

    /// <summary>Código do visitante naquele dia (16 caracteres hexadecimais). Não liga um dia ao outro.</summary>
    public string Codigo { get; private set; } = string.Empty;

    protected VisitaAoSite() { }

    public VisitaAoSite(DateTime dia, Guid associacaoId, string pagina, string codigo)
    {
        Dia = dia.Date;
        AssociacaoId = associacaoId;
        Pagina = pagina;
        Codigo = codigo;
    }
}
