using SisMaster.Core.DomainObjects;

namespace SisMaster.WebApps.WebApi.Domain.Associacao;

/// <summary>
/// O ano da associação (padrão 1º de janeiro a 31 de dezembro, mas as datas são livres). É a ele que pertencem o quadro de associados e a anuidade;
/// as temporadas (campeonato num período) ficam dentro dele. Períodos da mesma associação não se sobrepõem, e cada um é separado dos outros.
/// </summary>
public class PeriodoDaAssociacao : Entity
{
    public Guid AssociacaoId { get; private set; }
    public string Nome { get; private set; }
    public DateOnly Inicio { get; private set; }
    public DateOnly Fim { get; private set; }

    /// <summary>Taxa de associação do período, paga uma vez por pessoa. Nulo = sem anuidade.</summary>
    public decimal? Anuidade { get; private set; }

    public Associacao Associacao { get; private set; } = null!;

    protected PeriodoDaAssociacao() { Nome = string.Empty; }

    public PeriodoDaAssociacao(Guid associacaoId, string nome, DateOnly inicio, DateOnly fim, decimal? anuidade)
    {
        AssociacaoId = associacaoId;
        Definir(nome, inicio, fim, anuidade);
    }

    /// <summary>O período-padrão de um ano: 1º de janeiro a 31 de dezembro.</summary>
    public static PeriodoDaAssociacao DoAno(Guid associacaoId, int ano, decimal? anuidade = null) =>
        new(associacaoId, ano.ToString(), new DateOnly(ano, 1, 1), new DateOnly(ano, 12, 31), anuidade);

    public void Definir(string nome, DateOnly inicio, DateOnly fim, decimal? anuidade)
    {
        Validacoes.ValidarSeVazio(nome, "O nome do período não pode ser vazio");
        Validacoes.ValidarTamanho(nome.Trim(), 1, 50, "O nome do período deve ter até 50 caracteres");
        if (fim < inicio) throw new DomainException("O fim do período não pode ser anterior ao início");
        if (anuidade is < 0m) throw new DomainException("A anuidade não pode ser negativa");
        if (anuidade is > 100000m) throw new DomainException("Anuidade acima do limite");
        Nome = nome.Trim();
        Inicio = inicio;
        Fim = fim;
        Anuidade = anuidade is null ? null : Math.Round(anuidade.Value, 2);
    }

    public bool Contem(DateOnly data) => data >= Inicio && data <= Fim;

    public bool SobrepoeCom(DateOnly inicio, DateOnly fim) => inicio <= Fim && fim >= Inicio;
}
