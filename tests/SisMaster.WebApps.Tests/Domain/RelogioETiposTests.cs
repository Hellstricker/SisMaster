using FluentAssertions;
using SisMaster.WebApps.WebApi.Domain;
using SisMaster.WebApps.WebApi.Domain.Participantes;
using Xunit;

namespace SisMaster.WebApps.Tests.Domain;

/// <summary>Etapa 7: a hora vem de um ponto só (dá para fixar nos testes) e os valores fixos viraram enums sem mudar o que o banco e a API trocam.</summary>
public class RelogioETiposTests
{
    [Fact]
    public void O_relogio_pode_ser_fixado_e_volta_ao_normal_depois()
    {
        var antes = Relogio.UtcAgora;
        using (Relogio.Fixar(new DateTime(2027, 1, 1, 1, 30, 0, DateTimeKind.Utc)))
        {
            Relogio.UtcAgora.Should().Be(new DateTime(2027, 1, 1, 1, 30, 0, DateTimeKind.Utc));
            // 01h30 UTC ainda é a noite de 31/12 na Bahia (UTC−3): o dia do lugar é o de ontem, não o do servidor
            Relogio.Hoje.Should().Be(new DateOnly(2026, 12, 31));
        }
        Relogio.UtcAgora.Should().BeOnOrAfter(antes);
        Relogio.UtcAgora.Year.Should().BeGreaterThan(2025);
    }

    [Fact]
    public void O_dominio_grava_a_hora_do_relogio_fixado()
    {
        var instante = new DateTime(2027, 3, 10, 15, 0, 0, DateTimeKind.Utc);
        using var _ = Relogio.Fixar(instante);

        var ficha = new Inscricao(Guid.NewGuid(), Guid.NewGuid(), null, null, null, false, null, true);
        ficha.DataEnvio.Should().Be(instante);
        ficha.ConsentimentoLgpdEm.Should().Be(instante);

        var consentimento = new ConsentimentoRegistrado(Guid.NewGuid(), ficha.Id, FinalidadeDoConsentimento.UsoDeImagem, "1.0", instante);
        consentimento.Revogar("pedido do titular", "gestao");
        consentimento.RevogadoEm.Should().Be(instante);
    }

    [Fact]
    public void Um_relogio_com_avanco_manual_move_o_tempo_sem_esperar()
    {
        var relogio = new RelogioFixo(new DateTime(2027, 1, 1, 12, 0, 0, DateTimeKind.Utc));
        using var _ = Relogio.Usar(relogio);

        relogio.Avancar(TimeSpan.FromMinutes(90));

        Relogio.UtcAgora.Should().Be(new DateTime(2027, 1, 1, 13, 30, 0, DateTimeKind.Utc));
    }

    [Theory]
    [InlineData("A+", TipoSanguineo.APositivo)]
    [InlineData("O-", TipoSanguineo.ONegativo)]
    [InlineData("AB+", TipoSanguineo.ABPositivo)]
    [InlineData("NaoSei", TipoSanguineo.NaoSei)]
    public void O_tipo_sanguineo_e_um_enum_que_guarda_e_devolve_o_mesmo_texto(string texto, TipoSanguineo esperado)
    {
        TiposSanguineos.DoTexto(texto).Should().Be(esperado);
        esperado.ComoTexto().Should().Be(texto);

        var ficha = new FichaDeSaude(Guid.NewGuid());
        ficha.Definir(texto, "Maria", "71999990000");
        ficha.TipoSanguineo.Should().Be(esperado);
        ficha.TipoSanguineoTexto.Should().Be(texto);
    }

    [Fact]
    public void Todos_os_tipos_tem_texto_e_o_texto_desconhecido_e_recusado()
    {
        TiposSanguineos.Textos.Should().HaveCount(Enum.GetValues<TipoSanguineo>().Length).And.OnlyHaveUniqueItems();
        TiposSanguineos.DoTexto(null).Should().BeNull();
        var errado = () => TiposSanguineos.DoTexto("Z+");
        errado.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void A_ficha_nasce_da_diretoria_e_so_vem_do_site_pelo_registro_do_envio()
    {
        var ficha = new Inscricao(Guid.NewGuid(), Guid.NewGuid(), null, null, null, false, null, true);
        ficha.Origem.Should().Be(OrigemDaInscricao.Diretoria);
        ficha.VeioDoSite.Should().BeFalse();

        ficha.RegistrarEnvioPeloSite("2027-0001", DateTime.UtcNow, "1.0", Guid.NewGuid());
        ficha.Origem.Should().Be(OrigemDaInscricao.Site);
        ficha.VeioDoSite.Should().BeTrue();

        var porEquipe = new Inscricao(Guid.NewGuid(), Guid.NewGuid(), null, null, null, false, null, true);
        porEquipe.RegistrarEnvioPeloSite("E2027-0001", DateTime.UtcNow, "1.0", Guid.NewGuid(), OrigemDaInscricao.Equipe);
        porEquipe.VeioDoSite.Should().BeTrue();
    }
}
