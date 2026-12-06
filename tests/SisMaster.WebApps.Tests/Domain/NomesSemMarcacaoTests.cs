using FluentAssertions;
using SisMaster.Core.DomainObjects;
using SisMaster.WebApps.WebApi.Domain.Associacao;
using SisMaster.WebApps.WebApi.Domain.Equipes;
using SisMaster.WebApps.WebApi.Domain.Participantes;
using Xunit;

namespace SisMaster.WebApps.Tests.Domain;

/// <summary>Nomes digitados pelo público não carregam HTML (XSS nas telas da mesa) nem endereço de internet (phishing nos e-mails).</summary>
public class NomesSemMarcacaoTests
{
    [Theory]
    [InlineData("<img src=x onerror=alert(1)>")]
    [InlineData("Time <b>Forte</b>")]
    [InlineData("Visite http://golpe.exemplo")]
    [InlineData("www.golpe.exemplo")]
    public void Equipe_recusa_nome_com_marcacao_ou_endereco(string nome)
    {
        var act = () => new Equipe(Guid.NewGuid(), nome, null);
        act.Should().Throw<DomainException>();
    }

    [Theory]
    [InlineData("<script>alert(1)</script>")]
    [InlineData("Maria https://golpe.exemplo")]
    public void Pessoa_recusa_nome_com_marcacao_ou_endereco(string nome)
    {
        var act = () => new Pessoa(nome, "52998224725", new DateOnly(1990, 1, 1), Sexo.Feminino, "a@b.com");
        act.Should().Throw<DomainException>();
    }

    [Theory]
    [InlineData("Águias do Sul")]
    [InlineData("Os Bons de Bola 50+")]
    [InlineData("São João & Cia")]
    public void Nomes_comuns_continuam_valendo(string nome)
    {
        var equipe = new Equipe(Guid.NewGuid(), nome, null);
        equipe.Nome.Should().Be(nome);
    }
}
