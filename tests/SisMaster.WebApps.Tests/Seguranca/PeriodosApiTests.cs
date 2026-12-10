using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using FluentAssertions;
using Xunit;

namespace SisMaster.WebApps.Tests.Seguranca;

/// <summary>Períodos da associação (o ano dela): a temporada nasce dentro de um período, as datas não se sobrepõem e a anuidade é do período.</summary>
[Collection(ColecaoApi.Nome)]
public class PeriodosApiTests
{
    private static readonly bool SemBanco = Environment.GetEnvironmentVariable("SISMASTER_TESTE_SEM_BANCO") == "1";
    private readonly ApiFactory _fabrica;

    public PeriodosApiTests(ApiFactory fabrica) => _fabrica = fabrica;

    private static async Task<(HttpStatusCode Status, string Corpo)> Chamar(HttpClient c, HttpMethod m, string url, object? corpo = null)
    {
        var req = new HttpRequestMessage(m, url);
        if (corpo is not null) req.Content = JsonContent.Create(corpo);
        var resp = await c.SendAsync(req);
        return (resp.StatusCode, await resp.Content.ReadAsStringAsync());
    }

    private static async Task<JsonElement> Periodos(HttpClient admin, Guid associacao)
    {
        var r = await Chamar(admin, HttpMethod.Get, $"/api/associacoes/{associacao}/periodos");
        r.Status.Should().Be(HttpStatusCode.OK, r.Corpo);
        var j = JsonDocument.Parse(r.Corpo).RootElement.Clone();
        return j.ValueKind == JsonValueKind.Object && j.TryGetProperty("data", out var d) ? d : j;
    }

    [Fact]
    public async Task A_temporada_nasce_no_periodo_do_ano_e_as_datas_dos_periodos_nao_se_sobrepoem()
    {
        if (SemBanco) return;
        var admin = _fabrica.ClienteCom(ApiFactory.Token("Administrador"));
        var e = await DadosDeTeste.CriarAsync(admin, "PeriodoA");

        // a temporada criada pelo cenário já gerou o período do ano (1º de janeiro a 31 de dezembro), sem anuidade e com uma temporada
        var ano = SisMaster.WebApps.WebApi.Application.Services.RelogioLocal.Hoje.Year;
        var lista = await Periodos(admin, e.AssociacaoId);
        lista.GetArrayLength().Should().Be(1);
        var p = lista[0];
        p.GetProperty("nome").GetString().Should().Be(ano.ToString());
        p.GetProperty("inicio").GetString().Should().Be($"{ano}-01-01");
        p.GetProperty("fim").GetString().Should().Be($"{ano}-12-31");
        p.GetProperty("anuidade").ValueKind.Should().Be(JsonValueKind.Null);
        p.GetProperty("temporadas").GetInt32().Should().Be(1);

        // outro período que se sobrepõe não é aceito; um do ano seguinte é, com anuidade
        (await Chamar(admin, HttpMethod.Post, $"/api/associacoes/{e.AssociacaoId}/periodos", new { nome = "Meio", inicio = $"{ano}-06-01", fim = $"{ano + 1}-05-31", anuidade = 300 }))
            .Status.Should().Be(HttpStatusCode.BadRequest);
        var criado = await Chamar(admin, HttpMethod.Post, $"/api/associacoes/{e.AssociacaoId}/periodos", new { nome = (ano + 1).ToString(), inicio = $"{ano + 1}-01-01", fim = $"{ano + 1}-12-31", anuidade = 300 });
        criado.Status.Should().Be(HttpStatusCode.OK, criado.Corpo);
        var seguinte = JsonDocument.Parse(criado.Corpo).RootElement;
        var idSeguinte = (seguinte.TryGetProperty("data", out var d) ? d : seguinte).GetProperty("id").GetGuid();

        // fim antes do início e anuidade negativa são recusados
        (await Chamar(admin, HttpMethod.Post, $"/api/associacoes/{e.AssociacaoId}/periodos", new { nome = "X", inicio = $"{ano + 3}-02-01", fim = $"{ano + 3}-01-01" })).Status.Should().Be(HttpStatusCode.BadRequest);
        (await Chamar(admin, HttpMethod.Post, $"/api/associacoes/{e.AssociacaoId}/periodos", new { nome = "X", inicio = $"{ano + 3}-01-01", fim = $"{ano + 3}-12-31", anuidade = -1 })).Status.Should().Be(HttpStatusCode.BadRequest);

        // editar: muda a anuidade e as datas (sem invadir o período vizinho)
        (await Chamar(admin, HttpMethod.Put, $"/api/associacoes/{e.AssociacaoId}/periodos/{idSeguinte}", new { nome = $"{ano + 1} (gestão)", inicio = $"{ano + 1}-01-01", fim = $"{ano + 1}-12-31", anuidade = 350 }))
            .Status.Should().Be(HttpStatusCode.NoContent);
        (await Chamar(admin, HttpMethod.Put, $"/api/associacoes/{e.AssociacaoId}/periodos/{idSeguinte}", new { nome = "Invade", inicio = $"{ano}-12-01", fim = $"{ano + 1}-12-31", anuidade = 350 }))
            .Status.Should().Be(HttpStatusCode.BadRequest);
        var depois = await Periodos(admin, e.AssociacaoId);
        depois.GetArrayLength().Should().Be(2);
        depois[0].GetProperty("nome").GetString().Should().Be($"{ano + 1} (gestão)");
        depois[0].GetProperty("anuidade").GetDecimal().Should().Be(350m);
    }

    [Fact]
    public async Task Temporada_nova_vai_para_o_periodo_escolhido_ou_para_o_que_contem_o_ano()
    {
        if (SemBanco) return;
        var admin = _fabrica.ClienteCom(ApiFactory.Token("Administrador"));
        var e = await DadosDeTeste.CriarAsync(admin, "PeriodoB");
        var ano = SisMaster.WebApps.WebApi.Application.Services.RelogioLocal.Hoje.Year;
        var hoje = SisMaster.WebApps.WebApi.Application.Services.RelogioLocal.Agora;

        // período do ano seguinte criado à mão; a temporada daquele ano cai nele, sem criar outro
        var criado = JsonDocument.Parse((await Chamar(admin, HttpMethod.Post, $"/api/associacoes/{e.AssociacaoId}/periodos",
            new { nome = "Gestão seguinte", inicio = $"{ano + 1}-01-01", fim = $"{ano + 1}-12-31", anuidade = 300 })).Corpo).RootElement;
        var idSeguinte = (criado.TryGetProperty("data", out var d) ? d : criado).GetProperty("id").GetGuid();
        (await Chamar(admin, HttpMethod.Post, $"/api/campeonatos/{e.CampeonatoId}/temporadas",
            new { ano = ano + 1, dataInicioInscricoes = hoje.AddDays(1), dataFimInscricoes = hoje.AddDays(30) })).Status.Should().Be(HttpStatusCode.NoContent);
        var lista = await Periodos(admin, e.AssociacaoId);
        lista.GetArrayLength().Should().Be(2);
        lista.EnumerateArray().Single(p => p.GetProperty("id").GetGuid() == idSeguinte).GetProperty("temporadas").GetInt32().Should().Be(1);

        // duas edições do mesmo campeonato no mesmo período são permitidas
        (await Chamar(admin, HttpMethod.Post, $"/api/campeonatos/{e.CampeonatoId}/temporadas",
            new { ano = ano + 1, periodoId = idSeguinte, dataInicioInscricoes = hoje.AddDays(1), dataFimInscricoes = hoje.AddDays(30) })).Status.Should().Be(HttpStatusCode.NoContent);
        (await Periodos(admin, e.AssociacaoId)).EnumerateArray().Single(p => p.GetProperty("id").GetGuid() == idSeguinte).GetProperty("temporadas").GetInt32().Should().Be(2);

        // período de outra associação não serve
        var outra = await DadosDeTeste.CriarAsync(admin, "PeriodoC");
        var alheio = (await Periodos(admin, outra.AssociacaoId))[0].GetProperty("id").GetGuid();
        (await Chamar(admin, HttpMethod.Post, $"/api/campeonatos/{e.CampeonatoId}/temporadas",
            new { ano = ano + 5, periodoId = alheio, dataInicioInscricoes = hoje.AddDays(1), dataFimInscricoes = hoje.AddDays(30) })).Status.Should().Be(HttpStatusCode.BadRequest);
    }
}
