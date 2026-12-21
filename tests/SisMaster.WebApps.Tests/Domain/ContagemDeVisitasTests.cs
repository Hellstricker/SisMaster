using FluentAssertions;
using Microsoft.Extensions.Configuration;
using SisMaster.WebApps.WebApi.Application.Visitas;
using Xunit;

namespace SisMaster.WebApps.Tests.Domain;

/// <summary>Contagem anônima de acessos: só páginas públicas da lista fixa, sem robôs, com código de visitante que não liga um dia ao outro.</summary>
public class ContagemDeVisitasTests
{
    [Theory]
    [InlineData("/", "inicio")]
    [InlineData("/campeonatos", "campeonatos")]
    [InlineData("/campeonatos/", "campeonatos")]
    [InlineData("/noticias", "noticias")]
    [InlineData("/noticias/3f2504e0-4f89-11d3-9a0c-0305e82c3301", "noticias")]
    [InlineData("/jogos/3f2504e0-4f89-11d3-9a0c-0305e82c3301", "jogos")]
    [InlineData("/campeonatos/3F2504E0-4F89-11D3-9A0C-0305E82C3301", "campeonato:3f2504e0-4f89-11d3-9a0c-0305e82c3301")]
    [InlineData("/contato?x=1#topo", "contato")]
    [InlineData("/esqueci-senha", "entrar")]
    public void Pagina_publica_vira_chave_fixa(string caminho, string esperada) => ClassificadorDePaginas.Chave(caminho).Should().Be(esperada);

    [Theory]
    [InlineData("/minha-conta")]
    [InlineData("/minhas-inscricoes/3f2504e0-4f89-11d3-9a0c-0305e82c3301")]
    [InlineData("/inscricao/3f2504e0-4f89-11d3-9a0c-0305e82c3301")]
    [InlineData("/convites/abc")]
    [InlineData("/campeonatos/nao-e-guid")]
    [InlineData("/admin/")]
    [InlineData("")]
    [InlineData(null)]
    public void Area_logada_e_lixo_nao_contam(string? caminho) => ClassificadorDePaginas.Chave(caminho).Should().BeNull();

    [Fact]
    public void Caminho_enorme_nao_conta() => ClassificadorDePaginas.Chave("/" + new string('a', 300)).Should().BeNull();

    [Theory]
    [InlineData("Googlebot/2.1 (+http://www.google.com/bot.html)", true)]
    [InlineData("curl/8.4.0", true)]
    [InlineData("Mozilla/5.0 (compatible; bingbot/2.0)", true)]
    [InlineData("WhatsApp/2.23.20", true)]
    [InlineData("", true)]
    [InlineData(null, true)]
    [InlineData("Mozilla/5.0 (Linux; Android 14; Pixel 8) AppleWebKit/537.36 Chrome/124.0 Mobile Safari/537.36", false)]
    [InlineData("Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/124.0 Safari/537.36", false)]
    public void Robo_conhecido_fica_de_fora(string? agente, bool robo) => FiltroDeRobos.Robo(agente).Should().Be(robo);

    [Fact]
    public void Codigo_do_visitante_so_vale_no_dia_e_nao_mostra_o_endereco()
    {
        var config = new ConfigurationBuilder().AddInMemoryCollection(
            new Dictionary<string, string?> { ["Seguranca:ChaveDeSegredos"] = Convert.ToBase64String(new byte[32].Select((_, i) => (byte)i).ToArray()) }).Build();
        var codigos = new CodigoDeVisitante(config);
        var dia = new DateTime(2027, 1, 10);

        var hoje = codigos.Calcular(dia, "200.100.50.25", "Chrome");
        hoje.Should().HaveLength(16).And.MatchRegex("^[0-9a-f]{16}$").And.NotContain("200");
        codigos.Calcular(dia, "200.100.50.25", "Chrome").Should().Be(hoje, "o mesmo visitante no mesmo dia");
        codigos.Calcular(dia.AddDays(1), "200.100.50.25", "Chrome").Should().NotBe(hoje, "no dia seguinte o código muda: ninguém é seguido");
        codigos.Calcular(dia, "200.100.50.26", "Chrome").Should().NotBe(hoje);
        codigos.Calcular(dia, "200.100.50.25", "Firefox").Should().NotBe(hoje);
    }
}
