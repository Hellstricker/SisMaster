using SisMaster.Core.DomainObjects;
using SisMaster.WebApps.WebApi.Domain.Associacao;
using SisMaster.WebApps.WebApi.Domain.Participantes;

namespace SisMaster.WebApps.WebApi.Application.Services;

/// <summary>
/// A conta da cobrança de uma ficha, num só lugar (usada ao gerar as cobranças da temporada e ao recalcular uma ficha):
/// total das categorias cobradas; desconto por combinação; sobre o que resta, desconto por indicação e descontos individuais.
/// A taxa fixa não entra. Tudo soma, sem passar do total (isso é garantido por <see cref="Inscricao.GerarCobranca"/>).
/// </summary>
public static class CalculoDaCobranca
{
    public sealed record Resultado(decimal Total, decimal PorCombinacao, decimal PorIndicacao, decimal Individual);

    /// <exception cref="DomainException">Alguma categoria cobrada ainda não tem valor.</exception>
    public static Resultado Calcular(Temporada temporada, Inscricao ficha, int indicacoesValidas, IEnumerable<DescontoIndividual> individuais)
    {
        var cobradas = ficha.CategoriasCobradas;
        decimal total = 0;
        var semValor = new SortedSet<string>();
        foreach (var ic in cobradas)
        {
            var tc = temporada.Categorias.First(c => c.Id == ic.TemporadaCategoriaId);
            if (tc.Valor is null) semValor.Add(tc.Nome);
            else total += tc.Valor.Value;
        }
        if (semValor.Count > 0)
            throw new DomainException($"Defina o valor das categorias antes de gerar as cobranças: {string.Join(", ", semValor)}");

        var porCombinacao = temporada.CalcularDesconto(cobradas.Select(c => c.TemporadaCategoriaId).ToList(), total);
        var baseDoDesconto = total - porCombinacao;
        var porIndicacao = temporada.CalcularDescontoPorIndicacao(indicacoesValidas, baseDoDesconto);
        var individual = DescontoIndividual.CalcularTotal(individuais, baseDoDesconto);
        return new Resultado(total, porCombinacao, porIndicacao, individual);
    }
}
