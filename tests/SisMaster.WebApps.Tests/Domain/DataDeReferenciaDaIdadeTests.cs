using Xunit;
using FluentAssertions;
using SisMaster.Core.DomainObjects;
using SisMaster.WebApps.WebApi.Domain.Associacao;

namespace SisMaster.WebApps.Tests.Domain;

/// <summary>Domínio 2.0, etapa 1: a idade é medida na data de referência da temporada, não pelo ano.</summary>
public class DataDeReferenciaDaIdadeTests
{
    [Fact]
    public void Em_31_de_dezembro_equivale_a_diferenca_de_anos()
    {
        CalculoDeIdade.Em(new DateOnly(1987, 6, 15), new DateOnly(2027, 12, 31)).Should().Be(2027 - 1987);
        CalculoDeIdade.Em(new DateOnly(1987, 12, 31), new DateOnly(2027, 12, 31)).Should().Be(40);
    }

    [Fact]
    public void Em_outra_data_so_conta_o_aniversario_ja_ocorrido()
    {
        var referencia = new DateOnly(2027, 3, 1);
        CalculoDeIdade.Em(new DateOnly(1987, 3, 1), referencia).Should().Be(40);
        CalculoDeIdade.Em(new DateOnly(1987, 3, 2), referencia).Should().Be(39);
    }

    [Fact]
    public void Nascido_em_29_de_fevereiro_faz_aniversario_em_28_de_fevereiro_nos_anos_comuns()
    {
        CalculoDeIdade.Em(new DateOnly(1988, 2, 29), new DateOnly(2027, 2, 27)).Should().Be(38);
        CalculoDeIdade.Em(new DateOnly(1988, 2, 29), new DateOnly(2027, 2, 28)).Should().Be(39);
    }

    [Fact]
    public void Temporada_mede_a_idade_na_propria_data_de_referencia()
    {
        var t = new Temporada(Guid.NewGuid(), Guid.NewGuid(), new DateOnly(2027, 3, 1), new DateTime(2027, 1, 1), new DateTime(2027, 2, 1));
        t.IdadeNaReferencia(new DateOnly(1987, 3, 2)).Should().Be(39);
        t.DefinirDataDeReferenciaDaIdade(new DateOnly(2027, 12, 31));
        t.IdadeNaReferencia(new DateOnly(1987, 3, 2)).Should().Be(40);
    }

    [Fact]
    public void Data_de_referencia_fora_de_2000_a_2100_e_recusada()
    {
        var t = new Temporada(Guid.NewGuid(), Guid.NewGuid(), new DateOnly(2027, 12, 31), new DateTime(2027, 1, 1), new DateTime(2027, 2, 1));
        var agir = () => t.DefinirDataDeReferenciaDaIdade(new DateOnly(1999, 12, 31));
        agir.Should().Throw<DomainException>();
    }
}
