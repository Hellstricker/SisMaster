using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using FluentAssertions;
using SisMaster.WebApps.WebApi.Domain.Associacao;
using SisMaster.WebApps.WebApi.Domain.Participantes;
using Xunit;

namespace SisMaster.WebApps.Tests.Seguranca;

/// <summary>Regra do cálculo do desconto individual (domínio, sem banco).</summary>
public class DescontoIndividualTests
{
    private static DescontoIndividual Camp() => new(Guid.NewGuid(), null, "ABABAS CAMP", TipoDesconto.Percentual, 25m, 200m, null);

    [Fact]
    public void Percentual_incide_sobre_a_base_e_respeita_o_teto()
    {
        Camp().Calcular(480m).Should().Be(120m);
        Camp().Calcular(1000m).Should().Be(200m, "25% seriam R$ 250,00, mas o teto é R$ 200,00");
    }

    [Fact]
    public void Valor_fixo_nunca_passa_da_base()
    {
        new DescontoIndividual(Guid.NewGuid(), null, "Cortesia", TipoDesconto.Valor, 100m, null, null).Calcular(60m).Should().Be(60m);
    }

    [Fact]
    public void Descontos_somam_sem_passar_da_base()
    {
        var lista = new[] { Camp(), new DescontoIndividual(Guid.NewGuid(), null, "Cortesia", TipoDesconto.Valor, 500m, null, null) };
        DescontoIndividual.CalcularTotal(lista, 400m).Should().Be(400m);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-5)]
    public void Valor_precisa_ser_maior_que_zero(decimal valor)
    {
        var criar = () => new DescontoIndividual(Guid.NewGuid(), null, "X", TipoDesconto.Valor, valor, null, null);
        criar.Should().Throw<SisMaster.Core.DomainObjects.DomainException>();
    }

    [Fact]
    public void Percentual_acima_de_100_e_recusado()
    {
        var criar = () => new DescontoIndividual(Guid.NewGuid(), null, "X", TipoDesconto.Percentual, 101m, null, null);
        criar.Should().Throw<SisMaster.Core.DomainObjects.DomainException>();
    }

    [Fact]
    public void Apelido_tem_limite_e_vazio_apaga()
    {
        var p = new Pessoa("Carlos Eduardo Lima", "39053344705", new DateOnly(1975, 5, 10), Sexo.Masculino, "c@x.com");
        p.DefinirApelido("  Dudu ");
        p.Apelido.Should().Be("Dudu");
        p.DefinirApelido("  ");
        p.Apelido.Should().BeNull();
        var longo = () => p.DefinirApelido(new string('a', Pessoa.TamanhoMaximoDoApelido + 1));
        longo.Should().Throw<SisMaster.Core.DomainObjects.DomainException>();
    }
}

/// <summary>Apelido e descontos individuais pela API de verdade. Exigem SQL Server (SISMASTER_TESTE_SEM_BANCO=1 os dispensa).</summary>
[Collection(ColecaoApi.Nome)]
public class DescontosIndividuaisApiTests
{
    private static readonly bool SemBanco = Environment.GetEnvironmentVariable("SISMASTER_TESTE_SEM_BANCO") == "1";
    private readonly ApiFactory _fabrica;

    public DescontosIndividuaisApiTests(ApiFactory fabrica) => _fabrica = fabrica;

    private HttpClient Admin() => _fabrica.ClienteCom(ApiFactory.Token("Administrador"));

    private static async Task<(HttpStatusCode Status, string Corpo)> Chamar(HttpClient c, HttpMethod m, string url, object? corpo = null)
    {
        var req = new HttpRequestMessage(m, url);
        if (corpo is not null) req.Content = JsonContent.Create(corpo);
        var resp = await c.SendAsync(req);
        return (resp.StatusCode, await resp.Content.ReadAsStringAsync());
    }

    private static object Ficha(Guid temporada, Guid tc, string cpf, string nome, string? apelido = null) => new
    {
        temporadaId = temporada, nome, cpf, nascimento = "1980-05-10", sexo = "Masculino", email = $"{cpf}@exemplo.test",
        telefone = "71999990000", consentimentoLgpd = true, temporadaCategoriaIds = new[] { tc }, apelido,
    };

    private static async Task<JsonElement> Ficha(HttpClient admin, Guid temporada, string nome)
    {
        var fichas = JsonDocument.Parse((await Chamar(admin, HttpMethod.Get, $"/api/temporadas/{temporada}/inscricoes")).Corpo).RootElement;
        return fichas.EnumerateArray().Single(f => f.GetProperty("pessoa").GetProperty("nome").GetString() == nome).Clone();
    }

    [Fact]
    public async Task Apelido_e_guardado_na_inscricao_corrigido_na_ficha_e_limitado()
    {
        if (SemBanco) return;
        var admin = Admin();
        var e = await DadosDeTeste.CriarAsync(admin, "Apelido");
        var tc = JsonDocument.Parse((await Chamar(admin, HttpMethod.Get, $"/api/temporadas/{e.TemporadaId}")).Corpo).RootElement
            .GetProperty("categorias").EnumerateArray().First().GetProperty("id").GetGuid();

        (await Chamar(admin, HttpMethod.Post, "/api/inscricoes", Ficha(e.TemporadaId, tc, "39053344705", "Carlos Souza Lima", "Dudu"))).Status.Should().Be(HttpStatusCode.NoContent);
        var ficha = await Ficha(admin, e.TemporadaId, "Carlos Souza Lima");
        // A pessoa pode já ter apelido de outro teste (CPF reconhecido): o que importa é a correção pela ficha.
        var id = ficha.GetProperty("id").GetGuid();

        (await Chamar(admin, HttpMethod.Patch, $"/api/inscricoes/{id}/dados", new { email = "c@exemplo.test", apelido = "Carlão" })).Status.Should().Be(HttpStatusCode.NoContent);
        (await Ficha(admin, e.TemporadaId, "Carlos Souza Lima")).GetProperty("pessoa").GetProperty("apelido").GetString().Should().Be("Carlão");

        var longo = await Chamar(admin, HttpMethod.Patch, $"/api/inscricoes/{id}/dados", new { email = "c@exemplo.test", apelido = new string('a', 31) });
        longo.Status.Should().Be(HttpStatusCode.BadRequest);

        // Sem o campo (cliente antigo), o apelido não é mexido; vazio apaga.
        (await Chamar(admin, HttpMethod.Patch, $"/api/inscricoes/{id}/dados", new { email = "c@exemplo.test" })).Status.Should().Be(HttpStatusCode.NoContent);
        (await Ficha(admin, e.TemporadaId, "Carlos Souza Lima")).GetProperty("pessoa").GetProperty("apelido").GetString().Should().Be("Carlão");
        (await Chamar(admin, HttpMethod.Patch, $"/api/inscricoes/{id}/dados", new { email = "c@exemplo.test", apelido = "" })).Status.Should().Be(HttpStatusCode.NoContent);
        (await Ficha(admin, e.TemporadaId, "Carlos Souza Lima")).GetProperty("pessoa").GetProperty("apelido").ValueKind.Should().Be(JsonValueKind.Null);
    }

    [Fact]
    public async Task Tipos_de_desconto_validam_a_regra()
    {
        if (SemBanco) return;
        var admin = Admin();
        var e = await DadosDeTeste.CriarAsync(admin, "TiposDeDesconto");
        var url = $"/api/temporadas/{e.TemporadaId}/tipos-de-desconto";

        (await Chamar(admin, HttpMethod.Post, url, new { nome = "", tipo = "Percentual", valor = 25 })).Status.Should().Be(HttpStatusCode.BadRequest);
        (await Chamar(admin, HttpMethod.Post, url, new { nome = "X", tipo = "Percentual", valor = 120 })).Status.Should().Be(HttpStatusCode.BadRequest);
        (await Chamar(admin, HttpMethod.Post, url, new { nome = "X", tipo = "Valor", valor = 0 })).Status.Should().Be(HttpStatusCode.BadRequest);

        var criado = await Chamar(admin, HttpMethod.Post, url, new { nome = "ABABAS CAMP", tipo = "Percentual", valor = 25, teto = 200 });
        criado.Status.Should().Be(HttpStatusCode.OK);
        var lista = JsonDocument.Parse((await Chamar(admin, HttpMethod.Get, url)).Corpo).RootElement;
        lista.GetArrayLength().Should().Be(1);
        lista[0].GetProperty("teto").GetDecimal().Should().Be(200m);

        var id = lista[0].GetProperty("id").GetGuid();
        (await Chamar(admin, HttpMethod.Put, $"{url}/{id}", new { nome = "ABABAS CAMP", tipo = "Percentual", valor = 20, teto = 150 })).Status.Should().Be(HttpStatusCode.NoContent);
        (await Chamar(admin, HttpMethod.Delete, $"{url}/{id}")).Status.Should().Be(HttpStatusCode.NoContent);
    }

    [Fact]
    public async Task Desconto_individual_entra_na_cobranca_recalcula_a_ficha_e_protege_o_que_ja_foi_pago()
    {
        if (SemBanco) return;
        var admin = Admin();
        var e = await DadosDeTeste.CriarAsync(admin, "DescontoIndividual");
        var cat = JsonDocument.Parse((await Chamar(admin, HttpMethod.Get, $"/api/temporadas/{e.TemporadaId}")).Corpo).RootElement
            .GetProperty("categorias").EnumerateArray().First();
        var tc = cat.GetProperty("id").GetGuid();
        var categoria = cat.GetProperty("categoriaId").GetGuid();

        (await Chamar(admin, HttpMethod.Patch, $"/api/temporadas/{e.TemporadaId}/categorias/{categoria}/valor", new { valor = 1000 })).Status.Should().Be(HttpStatusCode.NoContent);
        (await Chamar(admin, HttpMethod.Patch, $"/api/temporadas/{e.TemporadaId}/taxa-inscricao", new { taxa = 100 })).Status.Should().Be(HttpStatusCode.NoContent);
        var tipo = JsonDocument.Parse((await Chamar(admin, HttpMethod.Post, $"/api/temporadas/{e.TemporadaId}/tipos-de-desconto",
            new { nome = "ABABAS CAMP", tipo = "Percentual", valor = 25, teto = 200 })).Corpo).RootElement;

        (await Chamar(admin, HttpMethod.Post, "/api/inscricoes", Ficha(e.TemporadaId, tc, "11144477735", "Ana Paula Reis"))).Status.Should().Be(HttpStatusCode.NoContent);
        var ficha = await Ficha(admin, e.TemporadaId, "Ana Paula Reis");
        var id = ficha.GetProperty("id").GetGuid();
        var pedido = ficha.GetProperty("categorias").EnumerateArray().First().GetProperty("id").GetGuid();
        (await Chamar(admin, HttpMethod.Patch, $"/api/inscricoes-categorias/{pedido}/aprovar", new { })).Status.Should().Be(HttpStatusCode.NoContent);

        // Sem cobrança gerada, o desconto só fica guardado.
        var tipoId = JsonDocument.Parse((await Chamar(admin, HttpMethod.Get, $"/api/temporadas/{e.TemporadaId}/tipos-de-desconto")).Corpo).RootElement[0].GetProperty("id").GetGuid();
        (await Chamar(admin, HttpMethod.Post, $"/api/inscricoes/{id}/descontos", new { tipoDeDescontoId = tipoId, observacao = "Atleta de Santo Amaro" })).Status.Should().Be(HttpStatusCode.OK);
        (await Ficha(admin, e.TemporadaId, "Ana Paula Reis")).GetProperty("descontos").GetArrayLength().Should().Be(1);

        // Ao gerar as cobranças entra no cálculo: 25% de R$ 1.000,00 passaria do teto de R$ 200,00.
        (await Chamar(admin, HttpMethod.Post, $"/api/temporadas/{e.TemporadaId}/gerar-cobrancas")).Status.Should().Be(HttpStatusCode.NoContent);
        var fin = (await Ficha(admin, e.TemporadaId, "Ana Paula Reis")).GetProperty("financeiro");
        fin.GetProperty("valorDescontoIndividual").GetDecimal().Should().Be(200m);
        fin.GetProperty("valorFinal").GetDecimal().Should().Be(800m);

        // Mudar o desconto de uma ficha com cobrança recalcula só a ficha, na hora.
        var outro = await Chamar(admin, HttpMethod.Post, $"/api/inscricoes/{id}/descontos", new { tipo = "Valor", valor = 100 });
        outro.Status.Should().Be(HttpStatusCode.OK);
        var descontoOutro = JsonDocument.Parse(outro.Corpo).RootElement.GetProperty("id").GetGuid();
        (await Ficha(admin, e.TemporadaId, "Ana Paula Reis")).GetProperty("financeiro").GetProperty("valorFinal").GetDecimal().Should().Be(700m);

        (await Chamar(admin, HttpMethod.Delete, $"/api/inscricoes/{id}/descontos/{descontoOutro}")).Status.Should().Be(HttpStatusCode.NoContent);
        (await Ficha(admin, e.TemporadaId, "Ana Paula Reis")).GetProperty("financeiro").GetProperty("valorFinal").GetDecimal().Should().Be(800m);

        // Editar ou apagar o tipo não mexe no desconto já dado.
        (await Chamar(admin, HttpMethod.Delete, $"/api/temporadas/{e.TemporadaId}/tipos-de-desconto/{tipoId}")).Status.Should().Be(HttpStatusCode.NoContent);
        (await Ficha(admin, e.TemporadaId, "Ana Paula Reis")).GetProperty("descontos").GetArrayLength().Should().Be(1);

        // A taxa (R$ 100) já paga conta no total pago: um desconto que deixe o final abaixo do que foi pago é recusado.
        (await Chamar(admin, HttpMethod.Post, $"/api/inscricoes/{id}/pagamentos/taxa", new { dataPagamento = "2027-01-06" })).Status.Should().Be(HttpStatusCode.NoContent);
        var demais = await Chamar(admin, HttpMethod.Post, $"/api/inscricoes/{id}/descontos", new { tipo = "Valor", valor = 790 });
        demais.Status.Should().Be(HttpStatusCode.BadRequest);
        demais.Corpo.Should().Contain("já pagou");
        (await Ficha(admin, e.TemporadaId, "Ana Paula Reis")).GetProperty("financeiro").GetProperty("valorFinal").GetDecimal().Should().Be(800m);
    }
}
