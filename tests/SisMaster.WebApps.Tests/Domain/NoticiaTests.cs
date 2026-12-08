using FluentAssertions;
using SisMaster.Core.DomainObjects;
using SisMaster.WebApps.WebApi.Domain.Noticias;
using Xunit;

namespace SisMaster.WebApps.Tests.Domain;

public class NoticiaTests
{
    private static readonly DateTime Agora = new(2026, 12, 8, 10, 0, 0);

    [Fact]
    public void Mantem_formatacao_permitida()
    {
        const string html = "<p>Olá <b>mundo</b> e <em>você</em></p><h3>Seção</h3><ul><li>um</li></ul>";
        TextoDeNoticia.Sanear(html).Should().Be(html);
    }

    [Theory]
    [InlineData("<script>alert(1)</script>texto", "texto")]
    [InlineData("<img src=x onerror=alert(1)>texto", "texto")]
    [InlineData("<p onclick=\"x()\">texto</p>", "<p>texto</p>")]
    [InlineData("<iframe src=\"http://x\"></iframe>texto", "texto")]
    [InlineData("<style>p{display:none}</style>texto", "texto")]
    [InlineData("<b style=\"color:red\">texto</b>", "<b>texto</b>")]
    public void Remove_o_que_nao_e_permitido(string entrada, string esperado) =>
        TextoDeNoticia.Sanear(entrada).Should().Be(esperado);

    [Theory]
    [InlineData("<a href=\"javascript:alert(1)\">x</a>")]
    [InlineData("<a href=\"JaVaScRiPt:alert(1)\">x</a>")]
    [InlineData("<a href=\"data:text/html;base64,AAAA\">x</a>")]
    [InlineData("<a href=\"/relativo\">x</a>")]
    [InlineData("<a>x</a>")]
    public void Link_perigoso_ou_invalido_vira_texto(string entrada) =>
        TextoDeNoticia.Sanear(entrada).Should().Be("x");

    [Fact]
    public void Link_valido_ganha_rel_e_alvo()
    {
        var r = TextoDeNoticia.Sanear("<a href=\"https://exemplo.com/a?b=1&c=2\" onclick=\"x()\">site</a>");
        r.Should().Be("<a href=\"https://exemplo.com/a?b=1&amp;c=2\" rel=\"noopener noreferrer nofollow\" target=\"_blank\">site</a>");
    }

    [Fact]
    public void Texto_solto_com_sinal_de_menor_e_escapado() =>
        TextoDeNoticia.Sanear("1 < 2 e 3 > 2").Should().Be("1 &lt; 2 e 3 &gt; 2");

    [Fact]
    public void Fecha_as_tags_abertas()
    {
        TextoDeNoticia.Sanear("<p><b>aberto").Should().Be("<p><b>aberto</b></p>");
    }

    [Fact]
    public void Titulo_e_texto_sao_obrigatorios()
    {
        var a = Guid.NewGuid();
        FluentActions.Invoking(() => new Noticia(a, " ", null, "<p>x</p>", Agora)).Should().Throw<DomainException>().WithMessage("*título*");
        FluentActions.Invoking(() => new Noticia(a, "T", null, "<p> </p><script>x</script>", Agora)).Should().Throw<DomainException>().WithMessage("*texto*");
    }

    [Fact]
    public void Publicar_guarda_a_primeira_data_e_despublicar_volta_a_rascunho()
    {
        var n = new Noticia(Guid.NewGuid(), "T", "R", "<p>x</p>", Agora);
        n.Publicada.Should().BeFalse();
        n.Publicar(Agora);
        n.Publicar(Agora.AddDays(1));
        n.PublicadaEm.Should().Be(Agora);
        n.Despublicar(Agora.AddDays(2));
        n.Publicada.Should().BeFalse();
    }

    [Fact]
    public void Capa_e_conferida_pelo_conteudo_do_arquivo()
    {
        var n = new Noticia(Guid.NewGuid(), "T", null, "<p>x</p>", Agora);
        var png = new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0, 0 };
        n.DefinirCapa(png, Agora);
        n.CapaTipo.Should().Be("image/png");
        n.TemCapa.Should().BeTrue();

        FluentActions.Invoking(() => n.DefinirCapa("<svg onload=alert(1)>"u8.ToArray(), Agora)).Should().Throw<DomainException>().WithMessage("*JPG, PNG ou WebP*");
        FluentActions.Invoking(() => n.DefinirCapa(new byte[Noticia.TamanhoMaximoDaCapa + 1], Agora)).Should().Throw<DomainException>().WithMessage("*2 MB*");

        n.RemoverCapa(Agora);
        n.TemCapa.Should().BeFalse();
    }
}
