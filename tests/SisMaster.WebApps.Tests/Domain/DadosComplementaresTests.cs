using FluentAssertions;
using SisMaster.Core.DomainObjects;
using SisMaster.WebApps.WebApi.Domain.Associacao;
using SisMaster.WebApps.WebApi.Domain.Participantes;
using Xunit;

namespace SisMaster.WebApps.Tests.Domain;

public class DadosComplementaresTests
{
    private static Pessoa NovaPessoa() => new("Fulano de Tal", "52998224725", new DateOnly(1975, 5, 10), Sexo.Masculino, "f@exemplo.test");

    [Fact]
    public void Avaliar_normaliza_instagram_cep_telefone_uf_e_tipo_sanguineo()
    {
        var (d, erros) = new DadosComplementaresDaPessoa
        {
            Instagram = "https://www.instagram.com/fulano.tal/?hl=pt", Cep = "40.010-000", Uf = "ba", TipoSanguineo = "o −",
            ContatoEmergenciaTelefone = "+55 (71) 91111-2222", Rg = "  1234567 ", Cidade = ""
        }.Avaliar();

        erros.Should().BeEmpty();
        d.Instagram.Should().Be("fulano.tal");
        d.Cep.Should().Be("40010000");
        d.Uf.Should().Be("BA");
        d.TipoSanguineo.Should().Be("O-");
        d.ContatoEmergenciaTelefone.Should().Be("71911112222");
        d.Rg.Should().Be("1234567");
        d.Cidade.Should().BeNull("vazio vira nulo");
    }

    [Theory]
    [InlineData("Não sei")]
    [InlineData("nao sei")]
    [InlineData("NaoSei")]
    public void Tipo_sanguineo_aceita_nao_sei(string texto) =>
        new DadosComplementaresDaPessoa { TipoSanguineo = texto }.Validado().TipoSanguineo.Should().Be("NaoSei");

    [Fact]
    public void Avaliar_descarta_o_que_e_invalido_e_diz_o_que_foi()
    {
        var (d, erros) = new DadosComplementaresDaPessoa
        {
            Instagram = "nome com espaço!", Cep = "123", Uf = "BAHIA", TipoSanguineo = "Z+", ContatoEmergenciaTelefone = "123", Logradouro = "Rua <b>"
        }.Avaliar();

        erros.Should().HaveCount(6);
        d.Vazio.Should().BeTrue("nada do que veio era válido");
        var estrito = () => new DadosComplementaresDaPessoa { Cep = "123" }.Validado();
        estrito.Should().Throw<DomainException>().WithMessage("*CEP*");
    }

    [Fact]
    public void Preencher_vazios_nunca_troca_o_que_ja_esta_cadastrado()
    {
        var p = NovaPessoa();
        p.DefinirComplementares(new DadosComplementaresDaPessoa { Rg = "111", Cidade = "Salvador" }, ModoDosComplementares.Substituir);

        var mudou = p.DefinirComplementares(new DadosComplementaresDaPessoa { Rg = "999", Cidade = "Lauro", Bairro = "Centro" }, ModoDosComplementares.PreencherVazios);

        mudou.Should().BeEquivalentTo(["bairro"]);
        p.Rg.Should().Be("111");
        p.Cidade.Should().Be("Salvador");
        p.Bairro.Should().Be("Centro");
    }

    [Fact]
    public void Substituir_se_informado_troca_mas_nao_apaga_e_substituir_apaga()
    {
        var p = NovaPessoa();
        p.DefinirComplementares(new DadosComplementaresDaPessoa { Rg = "111", Cidade = "Salvador" }, ModoDosComplementares.Substituir);

        p.DefinirComplementares(new DadosComplementaresDaPessoa { Rg = "222" }, ModoDosComplementares.SubstituirSeInformado);
        p.Rg.Should().Be("222");
        p.Cidade.Should().Be("Salvador", "vazio não apaga neste modo");

        p.DefinirComplementares(new DadosComplementaresDaPessoa { Rg = "222" }, ModoDosComplementares.Substituir);
        p.Cidade.Should().BeNull("na correção da gestão, vazio apaga");
    }

    [Fact]
    public void Com_lista_de_avisos_o_campo_invalido_e_descartado_sem_recusar_o_resto()
    {
        var p = NovaPessoa();
        var avisos = new List<string>();

        p.DefinirComplementares(new DadosComplementaresDaPessoa { Rg = "111", Cep = "12" }, ModoDosComplementares.PreencherVazios, avisos);

        p.Rg.Should().Be("111");
        p.Cep.Should().BeNull();
        avisos.Should().ContainSingle().Which.Should().Contain("CEP");
    }

    [Fact]
    public void Ultimo_ano_jogando_basquete_fica_entre_1930_e_o_ano_atual()
    {
        var ficha = new Inscricao(Guid.NewGuid(), Guid.NewGuid(), null, null, null, false, null, true);
        ficha.InformarUltimoAnoBasquete(2019);
        ficha.UltimoAnoBasquete.Should().Be(2019);
        ficha.InformarUltimoAnoBasquete(null);
        ficha.UltimoAnoBasquete.Should().BeNull();
        var antigo = () => ficha.InformarUltimoAnoBasquete(1900);
        antigo.Should().Throw<DomainException>();
        var futuro = () => ficha.InformarUltimoAnoBasquete(DateTime.Today.Year + 1);
        futuro.Should().Throw<DomainException>();
    }
}
