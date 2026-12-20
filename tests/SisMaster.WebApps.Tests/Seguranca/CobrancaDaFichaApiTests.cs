using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using FluentAssertions;
using Xunit;

namespace SisMaster.WebApps.Tests.Seguranca;

/// <summary>Gerar e recalcular a cobrança de uma ficha só, pela API de verdade. Exigem SQL Server (SISMASTER_TESTE_SEM_BANCO=1 os dispensa).</summary>
[Collection(ColecaoApi.Nome)]
public class CobrancaDaFichaApiTests
{
    private static readonly bool SemBanco = Environment.GetEnvironmentVariable("SISMASTER_TESTE_SEM_BANCO") == "1";
    private readonly ApiFactory _fabrica;

    public CobrancaDaFichaApiTests(ApiFactory fabrica) => _fabrica = fabrica;

    private static async Task<(HttpStatusCode Status, string Corpo)> Chamar(HttpClient c, HttpMethod m, string url, object? corpo = null)
    {
        var req = new HttpRequestMessage(m, url);
        if (corpo is not null) req.Content = JsonContent.Create(corpo);
        var resp = await c.SendAsync(req);
        return (resp.StatusCode, await resp.Content.ReadAsStringAsync());
    }

    private static object NovaFicha(Guid temporada, Guid tc, string cpf, string nome) => new
    {
        temporadaId = temporada, nome, cpf, nascimento = "1980-05-10", sexo = "Masculino", email = $"{cpf}@exemplo.test",
        telefone = "71999990000", consentimentoLgpd = true, temporadaCategoriaIds = new[] { tc },
    };

    private static async Task<JsonElement> FichaDe(HttpClient admin, Guid temporada, string nome)
    {
        var fichas = JsonDocument.Parse((await Chamar(admin, HttpMethod.Get, $"/api/temporadas/{temporada}/inscricoes")).Corpo).RootElement;
        return fichas.EnumerateArray().Single(f => f.GetProperty("pessoa").GetProperty("nome").GetString() == nome).Clone();
    }

    private static async Task<JsonElement> Previa(HttpClient admin, Guid ficha) =>
        JsonDocument.Parse((await Chamar(admin, HttpMethod.Get, $"/api/inscricoes/{ficha}/cobranca/previa")).Corpo).RootElement.Clone();

    [Fact]
    public async Task Gera_e_recalcula_so_a_ficha_com_as_travas_da_temporada()
    {
        if (SemBanco) return;
        var admin = _fabrica.ClienteCom(ApiFactory.Token("Administrador"));
        var e = await DadosDeTeste.CriarAsync(admin, "CobrancaDaFicha");
        var cat = JsonDocument.Parse((await Chamar(admin, HttpMethod.Get, $"/api/temporadas/{e.TemporadaId}")).Corpo).RootElement
            .GetProperty("categorias").EnumerateArray().First();
        var tc = cat.GetProperty("id").GetGuid();
        var categoria = cat.GetProperty("categoriaId").GetGuid();
        var valorUrl = $"/api/temporadas/{e.TemporadaId}/categorias/{categoria}/valor";
        (await Chamar(admin, HttpMethod.Patch, valorUrl, new { valor = 1000 })).Status.Should().Be(HttpStatusCode.NoContent);
        (await Chamar(admin, HttpMethod.Patch, $"/api/temporadas/{e.TemporadaId}/taxa-inscricao", new { taxa = 100 })).Status.Should().Be(HttpStatusCode.NoContent);

        async Task<Guid> Inscrever(string cpf, string nome)
        {
            (await Chamar(admin, HttpMethod.Post, "/api/inscricoes", NovaFicha(e.TemporadaId, tc, cpf, nome))).Status.Should().Be(HttpStatusCode.NoContent);
            var f = await FichaDe(admin, e.TemporadaId, nome);
            var pedido = f.GetProperty("categorias").EnumerateArray().First().GetProperty("id").GetGuid();
            (await Chamar(admin, HttpMethod.Patch, $"/api/inscricoes-categorias/{pedido}/aprovar", new { })).Status.Should().Be(HttpStatusCode.NoContent);
            return f.GetProperty("id").GetGuid();
        }
        var ana = await Inscrever("73122456842", "Ana Paula Reis");
        var bia = await Inscrever("84619327573", "Bia Souza Lima");

        // Com as inscrições abertas não gera, nem na prévia nem no POST.
        var habilitar = $"/api/campeonatos/{e.CampeonatoId}/temporadas/{e.TemporadaId}/inscricoes-habilitadas";
        (await Chamar(admin, HttpMethod.Patch, habilitar, new { habilitadas = true })).Status.Should().Be(HttpStatusCode.NoContent);
        (await Previa(admin, ana)).GetProperty("motivo").GetString().Should().Contain("inscrições");
        var travada = await Chamar(admin, HttpMethod.Post, $"/api/inscricoes/{ana}/cobranca");
        travada.Status.Should().Be(HttpStatusCode.BadRequest);
        (await Chamar(admin, HttpMethod.Patch, habilitar, new { habilitadas = false })).Status.Should().Be(HttpStatusCode.NoContent);

        // Ficha sem cobrança: a prévia mostra a conta e o POST gera só ela.
        var previa = await Previa(admin, ana);
        previa.GetProperty("jaTemCobranca").GetBoolean().Should().BeFalse();
        previa.GetProperty("motivo").ValueKind.Should().Be(JsonValueKind.Null);
        previa.GetProperty("nova").GetProperty("final").GetDecimal().Should().Be(1000m);
        (await Chamar(admin, HttpMethod.Post, $"/api/inscricoes/{ana}/cobranca")).Status.Should().Be(HttpStatusCode.NoContent);
        (await FichaDe(admin, e.TemporadaId, "Ana Paula Reis")).GetProperty("financeiro").GetProperty("valorFinal").GetDecimal().Should().Be(1000m);
        (await FichaDe(admin, e.TemporadaId, "Bia Souza Lima")).GetProperty("financeiro").GetProperty("cobrancaGerada").GetBoolean().Should().BeFalse();

        // Recalcular sem mudança nenhuma: nada a fazer.
        var igual = await Previa(admin, ana);
        igual.GetProperty("muda").GetBoolean().Should().BeFalse();
        igual.GetProperty("motivo").GetString().Should().Contain("mesmo valor");
        (await Chamar(admin, HttpMethod.Post, $"/api/inscricoes/{ana}/cobranca")).Status.Should().Be(HttpStatusCode.BadRequest);

        // O valor da categoria mudou: a ficha continua com a cobrança velha até ser recalculada, e só ela muda.
        (await Chamar(admin, HttpMethod.Patch, valorUrl, new { valor = 800 })).Status.Should().Be(HttpStatusCode.NoContent);
        (await FichaDe(admin, e.TemporadaId, "Ana Paula Reis")).GetProperty("financeiro").GetProperty("valorFinal").GetDecimal().Should().Be(1000m);
        var muda = await Previa(admin, ana);
        muda.GetProperty("muda").GetBoolean().Should().BeTrue();
        muda.GetProperty("atual").GetProperty("final").GetDecimal().Should().Be(1000m);
        muda.GetProperty("nova").GetProperty("final").GetDecimal().Should().Be(800m);
        (await Chamar(admin, HttpMethod.Post, $"/api/inscricoes/{ana}/cobranca")).Status.Should().Be(HttpStatusCode.NoContent);
        (await FichaDe(admin, e.TemporadaId, "Ana Paula Reis")).GetProperty("financeiro").GetProperty("valorFinal").GetDecimal().Should().Be(800m);

        // Quem já pagou mais que o novo valor final não é recalculado: é preciso estornar o excesso antes.
        (await Chamar(admin, HttpMethod.Post, $"/api/inscricoes/{ana}/pagamentos/taxa", new { dataPagamento = "2027-01-06" })).Status.Should().Be(HttpStatusCode.NoContent);
        (await Chamar(admin, HttpMethod.Post, $"/api/inscricoes/{ana}/pagamentos/saldo", new { valor = 700, dataPagamento = "2027-01-07" })).Status.Should().Be(HttpStatusCode.NoContent);
        (await Chamar(admin, HttpMethod.Patch, valorUrl, new { valor = 500 })).Status.Should().Be(HttpStatusCode.NoContent);
        var excede = await Previa(admin, ana);
        excede.GetProperty("motivo").GetString().Should().Contain("já pagou");
        var recusa = await Chamar(admin, HttpMethod.Post, $"/api/inscricoes/{ana}/cobranca");
        recusa.Status.Should().Be(HttpStatusCode.BadRequest);
        recusa.Corpo.Should().Contain("já pagou");
        (await FichaDe(admin, e.TemporadaId, "Ana Paula Reis")).GetProperty("financeiro").GetProperty("valorFinal").GetDecimal().Should().Be(800m);

        // A outra ficha ainda pode ser gerada, com o valor de hoje, sem tocar na primeira.
        (await Chamar(admin, HttpMethod.Post, $"/api/inscricoes/{bia}/cobranca")).Status.Should().Be(HttpStatusCode.NoContent);
        (await FichaDe(admin, e.TemporadaId, "Bia Souza Lima")).GetProperty("financeiro").GetProperty("valorFinal").GetDecimal().Should().Be(500m);

        (await Chamar(admin, HttpMethod.Get, $"/api/inscricoes/{Guid.NewGuid()}/cobranca/previa")).Status.Should().Be(HttpStatusCode.NotFound);
    }
}
