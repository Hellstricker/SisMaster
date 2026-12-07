using FluentAssertions;
using SisMaster.Core.DomainObjects;
using SisMaster.WebApps.WebApi.Domain.Equipes;
using Xunit;

namespace SisMaster.WebApps.Tests.Domain;

/// <summary>Atleta que saiu do campeonato: deixa de contar no elenco, mas não é apagado (as súmulas guardam o histórico).</summary>
public class DesligarAtletaTests
{
    private static Equipe ComDoisAtletas(out Atleta a, out Atleta b)
    {
        var e = new Equipe(Guid.NewGuid(), "Duke", null);
        a = e.AdicionarAtleta(Guid.NewGuid());
        b = e.AdicionarAtleta(Guid.NewGuid());
        return e;
    }

    [Fact]
    public void Desligar_tira_do_elenco_ativo_e_guarda_o_motivo()
    {
        var e = ComDoisAtletas(out var a, out _);

        e.DesligarAtleta(a.Id, "  Saiu do campeonato ", " avisou o capitão ", new DateTime(2026, 12, 7));

        a.Ativo.Should().BeFalse();
        a.MotivoDoDesligamento.Should().Be("Saiu do campeonato");
        a.ObservacaoDoDesligamento.Should().Be("avisou o capitão");
        e.Atletas.Should().HaveCount(2);   // continua no histórico
        e.AtletasAtivos.Should().Be(1);    // mas não conta no elenco
    }

    [Fact]
    public void Desligar_exige_motivo()
    {
        var e = ComDoisAtletas(out var a, out _);

        var desligar = () => e.DesligarAtleta(a.Id, "  ", null, DateTime.UtcNow);

        desligar.Should().Throw<DomainException>().WithMessage("*motivo*");
        a.Ativo.Should().BeTrue();
    }

    [Fact]
    public void Desligar_duas_vezes_e_recusado()
    {
        var e = ComDoisAtletas(out var a, out _);
        e.DesligarAtleta(a.Id, "Lesão", null, DateTime.UtcNow);

        var denovo = () => e.DesligarAtleta(a.Id, "Lesão", null, DateTime.UtcNow);

        denovo.Should().Throw<DomainException>().WithMessage("*já está desligado*");
    }

    [Fact]
    public void Religar_volta_a_contar_e_limpa_o_motivo()
    {
        var e = ComDoisAtletas(out var a, out _);
        e.DesligarAtleta(a.Id, "Lesão", "joelho", DateTime.UtcNow);

        e.ReligarAtleta(a.Id);

        a.Ativo.Should().BeTrue();
        a.MotivoDoDesligamento.Should().BeNull();
        a.ObservacaoDoDesligamento.Should().BeNull();
        e.AtletasAtivos.Should().Be(2);
    }

    [Fact]
    public void Religar_quem_nao_esta_desligado_e_recusado()
    {
        var e = ComDoisAtletas(out var a, out _);

        var religar = () => e.ReligarAtleta(a.Id);

        religar.Should().Throw<DomainException>().WithMessage("*não está desligado*");
    }

    [Fact]
    public void Atleta_desligado_nao_pode_ser_transferido()
    {
        var origem = ComDoisAtletas(out var a, out _);
        var destino = new Equipe(origem.TemporadaCategoriaId, "Outra", null);
        origem.DesligarAtleta(a.Id, "Lesão", null, DateTime.UtcNow);

        var transferir = () => origem.TransferirAtletaPara(destino, a.Id);

        transferir.Should().Throw<DomainException>().WithMessage("*desligado*");
    }

    [Fact]
    public void Observacao_longa_demais_e_recusada()
    {
        var e = ComDoisAtletas(out var a, out _);

        var desligar = () => e.DesligarAtleta(a.Id, "Outro", new string('x', 301), DateTime.UtcNow);

        desligar.Should().Throw<DomainException>().WithMessage("*300*");
    }
}
