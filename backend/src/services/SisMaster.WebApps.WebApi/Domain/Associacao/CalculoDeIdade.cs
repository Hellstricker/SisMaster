namespace SisMaster.WebApps.WebApi.Domain.Associacao;

/// <summary>Idade completa de uma pessoa em uma data. Em 31/12 é simplesmente o ano menos o ano de nascimento.</summary>
public static class CalculoDeIdade
{
    public static int Em(DateOnly nascimento, DateOnly data)
    {
        var idade = data.Year - nascimento.Year;
        if (data < nascimento.AddYears(idade)) idade--;
        return idade;
    }

    /// <summary>31/12 do ano: a data de referência padrão dos campeonatos master.</summary>
    public static DateOnly FimDoAno(int ano) => new(ano, 12, 31);
}
