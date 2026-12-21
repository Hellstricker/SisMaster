using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using FluentAssertions;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace SisMaster.WebApps.Tests.Seguranca;

/// <summary>Contagem anônima de acessos ao site e o painel do Administrador, pela API de verdade. Exigem SQL Server.</summary>
[Collection(ColecaoApi.Nome)]
public class AcessosAoSiteApiTests
{
    private static readonly bool SemBanco = Environment.GetEnvironmentVariable("SISMASTER_TESTE_SEM_BANCO") == "1";
    private const string Navegador = "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/124.0 Safari/537.36";
    private readonly ApiFactory _fabrica;

    public AcessosAoSiteApiTests(ApiFactory fabrica) => _fabrica = fabrica;

    private static async Task<HttpStatusCode> Visitar(HttpClient c, string sigla, string caminho, string agente = Navegador, bool naoRastrear = false)
    {
        var req = new HttpRequestMessage(HttpMethod.Post, "/api/publico/visitas") { Content = JsonContent.Create(new { sigla, caminho }) };
        req.Headers.TryAddWithoutValidation("User-Agent", agente);
        if (naoRastrear) req.Headers.TryAddWithoutValidation("DNT", "1");
        return (await c.SendAsync(req)).StatusCode;
    }

    private static async Task<JsonElement> Painel(HttpClient admin, Guid assoc, int dias = 7, Func<JsonElement, bool>? ate = null)
    {
        // o gravador junta as visitas em lotes a cada poucos segundos: espera aparecer
        JsonElement r = default;
        for (var i = 0; i < 40; i++)
        {
            var resp = await admin.GetAsync($"/api/acessos-ao-site?dias={dias}&associacaoId={assoc}");
            resp.StatusCode.Should().Be(HttpStatusCode.OK);
            r = JsonDocument.Parse(await resp.Content.ReadAsStringAsync()).RootElement.Clone();
            if (ate is null || ate(r)) break;
            await Task.Delay(500);
        }
        return r;
    }

    [Fact]
    public async Task Conta_so_pagina_publica_de_navegador_e_o_painel_mostra_por_dia_pagina_e_associacao()
    {
        if (SemBanco) return;
        var admin = _fabrica.ClienteCom(ApiFactory.Token("Administrador"));
        var e = await DadosDeTeste.CriarAsync(admin, "Visitas");
        var anonimo = _fabrica.ClienteCom(null);

        (await Visitar(anonimo, "Visitas", "/")).Should().Be(HttpStatusCode.NoContent);
        await Visitar(anonimo, "Visitas", "/");
        await Visitar(anonimo, "Visitas", "/campeonatos");
        await Visitar(anonimo, "Visitas", $"/campeonatos/{e.CampeonatoId}");
        // não contam: robô, DNT, área logada, associação que não existe
        (await Visitar(anonimo, "Visitas", "/", "Googlebot/2.1")).Should().Be(HttpStatusCode.NoContent);
        await Visitar(anonimo, "Visitas", "/", naoRastrear: true);
        await Visitar(anonimo, "Visitas", "/minha-conta");
        await Visitar(anonimo, "NaoExiste", "/");

        var r = await Painel(admin, e.AssociacaoId, ate: p => p.GetProperty("visitas").GetInt32() >= 4);
        r.GetProperty("visitas").GetInt32().Should().Be(4);
        r.GetProperty("visitantesPorDia").GetInt32().Should().BeLessThanOrEqualTo(1, "foi um navegador só");
        r.GetProperty("serie").GetArrayLength().Should().Be(7);
        r.GetProperty("serie").EnumerateArray().Last().GetProperty("visitas").GetInt32().Should().Be(4, "tudo caiu hoje");
        r.GetProperty("serie").EnumerateArray().Last().GetProperty("visitantes").GetInt32().Should().Be(1);

        var paginas = r.GetProperty("paginas").EnumerateArray().ToDictionary(p => p.GetProperty("pagina").GetString()!, p => p.GetProperty("visitas").GetInt32());
        paginas["Início"].Should().Be(2);
        paginas["Campeonatos"].Should().Be(1);
        paginas.Keys.Should().Contain(k => k.StartsWith("Campeonato: "));

        var porAssociacao = r.GetProperty("porAssociacao").EnumerateArray().Single();
        porAssociacao.GetProperty("sigla").GetString().Should().BeEquivalentTo("Visitas");
        porAssociacao.GetProperty("visitas").GetInt32().Should().Be(4);
    }

    [Fact]
    public async Task Resposta_e_sempre_204_sem_revelar_se_contou_e_dado_invalido_nao_derruba()
    {
        if (SemBanco) return;
        var anonimo = _fabrica.ClienteCom(null);
        (await Visitar(anonimo, "ZZZ", "/")).Should().Be(HttpStatusCode.NoContent);
        var sem = await anonimo.PostAsJsonAsync("/api/publico/visitas", new { });
        sem.StatusCode.Should().Be(HttpStatusCode.NoContent);
    }

    [Fact]
    public async Task Painel_e_so_do_Administrador()
    {
        if (SemBanco) return;
        var assoc = Guid.NewGuid();
        (await _fabrica.ClienteCom(null).GetAsync("/api/acessos-ao-site")).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        foreach (var perfil in new[] { "AdministradorDeAssociacao", "Arbitro", "Participante" })
            (await _fabrica.ClienteCom(ApiFactory.Token(perfil, assoc)).GetAsync("/api/acessos-ao-site")).StatusCode
                .Should().Be(HttpStatusCode.Forbidden, perfil);
        (await _fabrica.ClienteCom(ApiFactory.Token("Administrador")).GetAsync("/api/acessos-ao-site")).StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Nada_pessoal_fica_gravado()
    {
        if (SemBanco) return;
        var admin = _fabrica.ClienteCom(ApiFactory.Token("Administrador"));
        var e = await DadosDeTeste.CriarAsync(admin, "VisAnon");
        await Visitar(_fabrica.ClienteCom(null), "VisAnon", "/contato");
        await Painel(admin, e.AssociacaoId, ate: p => p.GetProperty("visitas").GetInt32() >= 1);

        using var escopo = _fabrica.Services.CreateScope();
        var db = escopo.ServiceProvider.GetRequiredService<SisMaster.WebApps.WebApi.Data.CampeonatoDbContext>();
        var v = db.VisitasAoSite.Single(x => x.AssociacaoId == e.AssociacaoId);
        v.Pagina.Should().Be("contato");
        v.Codigo.Should().MatchRegex("^[0-9a-f]{16}$");
        v.Codigo.Should().NotContain("127.0.0.1");
    }
}
