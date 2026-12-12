using Xunit;
using FluentAssertions;
using SisMaster.Core.DomainObjects;
using SisMaster.WebApps.WebApi.Domain.Associacao;

namespace SisMaster.WebApps.Tests.Domain;

public class ComposicaoPorIdadeTests
{
    private static TemporadaCategoria Categoria()
    {
        var t = new Temporada(Guid.NewGuid(), Guid.NewGuid(), new DateOnly(2027, 12, 31), new DateTime(2027, 1, 1), new DateTime(2027, 2, 1));
        return t.AdicionarCategoria(new Categoria(Guid.NewGuid(), "30+ Masculino", 30));
    }

    [Fact]
    public void Sem_exigencia_nada_falta()
    {
        Categoria().FaltasDeComposicao([30, 31, 32]).Should().BeEmpty();
    }

    [Fact]
    public void Dois_50_e_um_60_pedem_tres_atletas_diferentes()
    {
        var c = Categoria();
        c.DefinirComposicaoPorIdade([new ExigenciaDeIdade(50, 2), new ExigenciaDeIdade(60, 1)]);

        c.FaltasDeComposicao([61, 52, 51, 35, 33, 31, 30]).Should().BeEmpty();
        // só dois com 50+: o 61 serve ao 60+ e sobra apenas um para os 50+
        c.FaltasDeComposicao([61, 52, 45, 35, 33, 31, 30]).Should().ContainSingle().Which.Should().Contain("faltam 1").And.Contain("50+");
        // nenhum 60+
        c.FaltasDeComposicao([58, 55, 52, 35, 33, 31, 30]).Should().ContainSingle().Which.Should().Contain("60+");
    }

    [Fact]
    public void Exigencias_ficam_gravadas_da_maior_idade_para_a_menor_e_lista_vazia_remove()
    {
        var c = Categoria();
        c.DefinirComposicaoPorIdade([new ExigenciaDeIdade(50, 2), new ExigenciaDeIdade(60, 1)]);
        c.Exigencias.Select(e => e.IdadeMinima).Should().Equal(60, 50);
        c.DefinirComposicaoPorIdade([]);
        c.Exigencias.Should().BeEmpty();
        c.ComposicaoPorIdade.Should().BeNull();
    }

    [Fact]
    public void Idade_repetida_ou_invalida_e_recusada()
    {
        var c = Categoria();
        c.Invoking(x => x.DefinirComposicaoPorIdade([new ExigenciaDeIdade(50, 1), new ExigenciaDeIdade(50, 2)])).Should().Throw<DomainException>();
        c.Invoking(x => x.DefinirComposicaoPorIdade([new ExigenciaDeIdade(50, 0)])).Should().Throw<DomainException>();
    }
}
