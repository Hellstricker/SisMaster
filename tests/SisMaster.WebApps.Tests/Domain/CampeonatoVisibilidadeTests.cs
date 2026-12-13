using FluentAssertions;
using SisMaster.WebApps.WebApi.Domain.Associacao;
using Xunit;

namespace SisMaster.WebApps.Tests.Domain;

/// <summary>"Ocultar do site": o campeonato sai das páginas públicas sem ser apagado, e pode voltar.</summary>
public class CampeonatoVisibilidadeTests
{
    [Fact]
    public void Campeonato_novo_aparece_no_site()
        => new Campeonato(Guid.NewGuid(), "Torneio de Verão").Ativo.Should().BeTrue();

    [Fact]
    public void Desativar_oculta_e_Reativar_volta_a_mostrar()
    {
        var c = new Campeonato(Guid.NewGuid(), "Torneio de Teste");
        c.Desativar();
        c.Ativo.Should().BeFalse();
        c.Desativar();   // repetir não muda nada
        c.Ativo.Should().BeFalse();
        c.Reativar();
        c.Ativo.Should().BeTrue();
    }
}
