using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using FluentAssertions;
using Xunit;

namespace SisMaster.WebApps.Tests.Seguranca;

/// <summary>
/// Desconto por indicação pela API de verdade: liga na temporada, vincula quem indicou, conta só indicado com taxa paga e
/// entra no valor final ao gerar as cobranças. Exigem SQL Server (SISMASTER_TESTE_SEM_BANCO=1 os dispensa).
/// </summary>
[Collection(ColecaoApi.Nome)]
public class IndicacaoDeInscritoApiTests
{
    private static readonly bool SemBanco = Environment.GetEnvironmentVariable("SISMASTER_TESTE_SEM_BANCO") == "1";
    private readonly ApiFactory _fabrica;

    public IndicacaoDeInscritoApiTests(ApiFactory fabrica) => _fabrica = fabrica;

    private HttpClient Admin() => _fabrica.ClienteCom(ApiFactory.Token("Administrador"));

    private static async Task<(HttpStatusCode Status, string Corpo)> Chamar(HttpClient c, HttpMethod m, string url, object? corpo = null)
    {
        var req = new HttpRequestMessage(m, url);
        if (corpo is not null) req.Content = JsonContent.Create(corpo);
        var resp = await c.SendAsync(req);
        return (resp.StatusCode, await resp.Content.ReadAsStringAsync());
    }

    private static object Ficha(Guid temporada, Guid tc, string cpf, string nome, string? indicadoPor = null) => new
    {
        temporadaId = temporada, nome, cpf, nascimento = "1980-05-10", sexo = "Masculino", email = $"{cpf}@exemplo.test",
        telefone = "71999990000", consentimentoLgpd = true, temporadaCategoriaIds = new[] { tc }, indicadoPorTexto = indicadoPor,
    };

    private static async Task<JsonElement> Fichas(HttpClient admin, Guid temporada) =>
        JsonDocument.Parse((await Chamar(admin, HttpMethod.Get, $"/api/temporadas/{temporada}/inscricoes")).Corpo).RootElement.Clone();

    private static JsonElement Da(JsonElement fichas, string nome) =>
        fichas.EnumerateArray().Single(f => f.GetProperty("pessoa").GetProperty("nome").GetString() == nome);

    [Fact]
    public async Task Indicacao_desligada_nao_guarda_texto_nem_aceita_vinculo()
    {
        if (SemBanco) return;
        var admin = Admin();
        var e = await DadosDeTeste.CriarAsync(admin, "IndicacaoDesligada");
        var (_, corpoT) = await Chamar(admin, HttpMethod.Get, $"/api/temporadas/{e.TemporadaId}");
        var tc = JsonDocument.Parse(corpoT).RootElement.GetProperty("categorias").EnumerateArray().First().GetProperty("id").GetGuid();

        await Chamar(admin, HttpMethod.Post, "/api/inscricoes", Ficha(e.TemporadaId, tc, "39053344705", "Carlos Souza Lima"));
        await Chamar(admin, HttpMethod.Post, "/api/inscricoes", Ficha(e.TemporadaId, tc, "11144477735", "Ana Paula Reis", "Carlos Souza Lima"));
        var fichas = await Fichas(admin, e.TemporadaId);

        Da(fichas, "Ana Paula Reis").GetProperty("indicacao").ValueKind.Should().Be(JsonValueKind.Null);
        var vincular = await Chamar(admin, HttpMethod.Put, $"/api/inscricoes/{Da(fichas, "Ana Paula Reis").GetProperty("id").GetGuid()}/indicador",
            new { indicadorInscricaoId = Da(fichas, "Carlos Souza Lima").GetProperty("id").GetGuid() });
        vincular.Status.Should().Be(HttpStatusCode.BadRequest);
        vincular.Corpo.Should().Contain("não tem desconto por indicação");
    }

    [Fact]
    public async Task Configuracao_invalida_e_recusada()
    {
        if (SemBanco) return;
        var admin = Admin();
        var e = await DadosDeTeste.CriarAsync(admin, "IndicacaoConfig");

        var invalida = await Chamar(admin, HttpMethod.Patch, $"/api/temporadas/{e.TemporadaId}/indicacao", new { percentual = 10, limite = 5 });
        invalida.Status.Should().Be(HttpStatusCode.BadRequest);

        (await Chamar(admin, HttpMethod.Patch, $"/api/temporadas/{e.TemporadaId}/indicacao", new { percentual = 10, limite = 30 })).Status.Should().Be(HttpStatusCode.NoContent);
        var t = JsonDocument.Parse((await Chamar(admin, HttpMethod.Get, $"/api/temporadas/{e.TemporadaId}")).Corpo).RootElement;
        t.GetProperty("indicacaoPercentual").GetDecimal().Should().Be(10m);
        t.GetProperty("indicacaoLimitePercentual").GetDecimal().Should().Be(30m);

        (await Chamar(admin, HttpMethod.Patch, $"/api/temporadas/{e.TemporadaId}/indicacao", new { percentual = (decimal?)null, limite = (decimal?)null })).Status.Should().Be(HttpStatusCode.NoContent);
        JsonDocument.Parse((await Chamar(admin, HttpMethod.Get, $"/api/temporadas/{e.TemporadaId}")).Corpo).RootElement
            .GetProperty("indicacaoPercentual").ValueKind.Should().Be(JsonValueKind.Null);
    }

    [Fact]
    public async Task O_desconto_so_conta_com_a_taxa_do_indicado_paga_e_entra_no_valor_final()
    {
        if (SemBanco) return;
        var admin = Admin();
        var e = await DadosDeTeste.CriarAsync(admin, "IndicacaoCobranca");
        var (_, corpoT) = await Chamar(admin, HttpMethod.Get, $"/api/temporadas/{e.TemporadaId}");
        var cat = JsonDocument.Parse(corpoT).RootElement.GetProperty("categorias").EnumerateArray().First();
        var tc = cat.GetProperty("id").GetGuid();
        var categoria = cat.GetProperty("categoriaId").GetGuid();

        (await Chamar(admin, HttpMethod.Patch, $"/api/temporadas/{e.TemporadaId}/categorias/{categoria}/valor", new { valor = 500 })).Status.Should().Be(HttpStatusCode.NoContent);
        (await Chamar(admin, HttpMethod.Patch, $"/api/temporadas/{e.TemporadaId}/taxa-inscricao", new { taxa = 100 })).Status.Should().Be(HttpStatusCode.NoContent);
        (await Chamar(admin, HttpMethod.Patch, $"/api/temporadas/{e.TemporadaId}/indicacao", new { percentual = 10, limite = 30 })).Status.Should().Be(HttpStatusCode.NoContent);

        await Chamar(admin, HttpMethod.Post, "/api/inscricoes", Ficha(e.TemporadaId, tc, "39053344705", "Carlos Souza Lima"));
        await Chamar(admin, HttpMethod.Post, "/api/inscricoes", Ficha(e.TemporadaId, tc, "11144477735", "Ana Paula Reis", "Carlos Souza Lima"));
        await Chamar(admin, HttpMethod.Post, "/api/inscricoes", Ficha(e.TemporadaId, tc, "52998224725", "Bruno Lima Dias", "o Carlos"));
        var fichas = await Fichas(admin, e.TemporadaId);
        Guid Id(string nome) => Da(fichas, nome).GetProperty("id").GetGuid();

        // O texto digitado fica guardado, ainda sem vínculo.
        Da(fichas, "Ana Paula Reis").GetProperty("indicacao").GetProperty("indicadoPorTexto").GetString().Should().Be("Carlos Souza Lima");
        Da(fichas, "Ana Paula Reis").GetProperty("indicacao").GetProperty("indicadoPorInscricaoId").ValueKind.Should().Be(JsonValueKind.Null);

        // Regras do vínculo: ninguém indica a si mesmo e duas pessoas não se indicam.
        var proprio = await Chamar(admin, HttpMethod.Put, $"/api/inscricoes/{Id("Carlos Souza Lima")}/indicador", new { indicadorInscricaoId = Id("Carlos Souza Lima") });
        proprio.Status.Should().Be(HttpStatusCode.BadRequest);
        proprio.Corpo.Should().Contain("si mesmo");

        (await Chamar(admin, HttpMethod.Put, $"/api/inscricoes/{Id("Ana Paula Reis")}/indicador", new { indicadorInscricaoId = Id("Carlos Souza Lima") })).Status.Should().Be(HttpStatusCode.NoContent);
        (await Chamar(admin, HttpMethod.Put, $"/api/inscricoes/{Id("Bruno Lima Dias")}/indicador", new { indicadorInscricaoId = Id("Carlos Souza Lima") })).Status.Should().Be(HttpStatusCode.NoContent);
        var mutua = await Chamar(admin, HttpMethod.Put, $"/api/inscricoes/{Id("Carlos Souza Lima")}/indicador", new { indicadorInscricaoId = Id("Ana Paula Reis") });
        mutua.Status.Should().Be(HttpStatusCode.BadRequest);
        mutua.Corpo.Should().Contain("não podem se indicar");

        // Só Ana tem pedido aprovado e taxa paga: vale 1 indicação (10%).
        foreach (var nome in new[] { "Carlos Souza Lima", "Ana Paula Reis", "Bruno Lima Dias" })
        {
            var pedido = Da(fichas, nome).GetProperty("categorias").EnumerateArray().First().GetProperty("id").GetGuid();
            (await Chamar(admin, HttpMethod.Patch, $"/api/inscricoes-categorias/{pedido}/aprovar", new { })).Status.Should().Be(HttpStatusCode.NoContent);
        }
        (await Chamar(admin, HttpMethod.Post, $"/api/inscricoes/{Id("Ana Paula Reis")}/pagamentos/taxa", new { dataPagamento = "2027-01-06" })).Status.Should().Be(HttpStatusCode.NoContent);

        (await Chamar(admin, HttpMethod.Post, $"/api/temporadas/{e.TemporadaId}/gerar-cobrancas")).Status.Should().Be(HttpStatusCode.NoContent);
        var carlos = Da(await Fichas(admin, e.TemporadaId), "Carlos Souza Lima");
        carlos.GetProperty("indicacao").GetProperty("validas").GetInt32().Should().Be(1, "Bruno ainda não pagou a taxa");
        carlos.GetProperty("financeiro").GetProperty("valorDescontoIndicacao").GetDecimal().Should().Be(50m);
        carlos.GetProperty("financeiro").GetProperty("valorFinal").GetDecimal().Should().Be(450m);

        // Bruno paga a taxa; ao recalcular todas as fichas, a indicação dele passa a valer (2 × 10% de R$ 500).
        (await Chamar(admin, HttpMethod.Post, $"/api/inscricoes/{Id("Bruno Lima Dias")}/pagamentos/taxa", new { dataPagamento = "2027-01-07" })).Status.Should().Be(HttpStatusCode.NoContent);
        (await Chamar(admin, HttpMethod.Post, $"/api/temporadas/{e.TemporadaId}/gerar-cobrancas")).Status.Should().Be(HttpStatusCode.NoContent);
        var depois = await Fichas(admin, e.TemporadaId);
        var carlos2 = Da(depois, "Carlos Souza Lima");
        carlos2.GetProperty("indicacao").GetProperty("validas").GetInt32().Should().Be(2);
        carlos2.GetProperty("financeiro").GetProperty("valorDescontoIndicacao").GetDecimal().Should().Be(100m);
        carlos2.GetProperty("financeiro").GetProperty("valorFinal").GetDecimal().Should().Be(400m);

        // Quem foi indicado paga o valor cheio da própria inscrição.
        Da(depois, "Ana Paula Reis").GetProperty("financeiro").GetProperty("valorFinal").GetDecimal().Should().Be(500m);

        // Remover o vínculo e recalcular tira o desconto.
        (await Chamar(admin, HttpMethod.Put, $"/api/inscricoes/{Id("Bruno Lima Dias")}/indicador", new { indicadorInscricaoId = (Guid?)null })).Status.Should().Be(HttpStatusCode.NoContent);
        (await Chamar(admin, HttpMethod.Post, $"/api/temporadas/{e.TemporadaId}/gerar-cobrancas")).Status.Should().Be(HttpStatusCode.NoContent);
        Da(await Fichas(admin, e.TemporadaId), "Carlos Souza Lima").GetProperty("financeiro").GetProperty("valorFinal").GetDecimal().Should().Be(450m);
    }
}
