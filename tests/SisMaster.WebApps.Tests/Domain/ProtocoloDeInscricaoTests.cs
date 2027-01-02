using FluentAssertions;
using SisMaster.WebApps.WebApi.Application.Services;
using Xunit;

namespace SisMaster.WebApps.Tests.Domain;

/// <summary>O protocolo novo leva a sigla do campeonato e o ano; os protocolos antigos (2027-0001) continuam como texto guardado.</summary>
public class ProtocoloDeInscricaoTests
{
    [Theory]
    [InlineData("Campeonato Baiano Master", "CBM")]
    [InlineData("Torneio de Verão", "TV")]
    [InlineData("Torneio de Teste", "TT")]
    [InlineData("Torneio Teste Pagamento", "TTP")]
    [InlineData("Campeonato do Site", "CS")]
    [InlineData("Liga Master de Basquete Veterano da Bahia", "LMBV")]
    [InlineData("Copa", "COP")]
    [InlineData("ABABAS", "ABA")]
    [InlineData("Ágora São José", "ASJ")]
    [InlineData("  de  da  ", "INS")]
    [InlineData("", "INS")]
    public void A_sigla_vem_das_iniciais_das_palavras_que_importam(string nome, string esperada) =>
        ProtocoloDeInscricao.Sigla(nome).Should().Be(esperada);

    [Fact]
    public void Inscricao_individual_leva_sigla_ano_de_dois_digitos_e_numero_com_quatro_casas() =>
        ProtocoloDeInscricao.Gerar("Campeonato Baiano Master", 2027, 1).Should().Be("CBM27-0001");

    [Fact]
    public void Inscricao_de_equipe_tem_o_marcador_E_antes_do_numero() =>
        ProtocoloDeInscricao.GerarDeEquipe("Campeonato Baiano Master", 2027, 142).Should().Be("CBM27-E0142");

    [Fact]
    public void O_protocolo_cabe_na_coluna_de_20_caracteres_mesmo_com_numeros_grandes() =>
        ProtocoloDeInscricao.GerarDeEquipe("Liga Master de Basquete Veterano da Bahia", 2099, 99999).Length.Should().BeLessThanOrEqualTo(20);

    [Fact]
    public void Proximo_numero_parte_do_maior_ja_usado_e_nao_da_contagem() =>
        ProtocoloDeInscricao.ProximoNumero(["CBM27-0001", "CBM27-0090", "CBM27-0002"]).Should().Be(91);

    [Fact]
    public void Proximo_numero_comeca_em_1_e_entende_o_E_da_equipe()
    {
        ProtocoloDeInscricao.ProximoNumero([]).Should().Be(1);
        ProtocoloDeInscricao.ProximoNumero(["CBM27-E0007"]).Should().Be(8);
    }
}
