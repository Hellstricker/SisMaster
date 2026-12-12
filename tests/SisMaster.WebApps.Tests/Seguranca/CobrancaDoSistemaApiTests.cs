using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using FluentAssertions;
using Xunit;

namespace SisMaster.WebApps.Tests.Seguranca;

/// <summary>Cobrança do uso do sistema por associado e período: custos -> valor base (com margem) -> cobrança com valor ajustável -> pagamentos. Só o Administrador.</summary>
[Collection(ColecaoApi.Nome)]
public class CobrancaDoSistemaApiTests
{
    private static readonly bool SemBanco = Environment.GetEnvironmentVariable("SISMASTER_TESTE_SEM_BANCO") == "1";
    private readonly ApiFactory _fabrica;

    public CobrancaDoSistemaApiTests(ApiFactory fabrica) => _fabrica = fabrica;

    private static JsonElement Dados(JsonElement r) => r.ValueKind == JsonValueKind.Object && r.TryGetProperty("data", out var d) ? d : r;

    private static string CpfValido(int n)
    {
        var b = (100000000 + n * 7919 % 800000000).ToString()[..9].Select(c => c - '0').ToArray();
        int Dv(int[] a) { var s = a.Select((x, i) => x * (a.Length + 1 - i)).Sum(); var r = s * 10 % 11; return r == 10 ? 0 : r; }
        var d1 = Dv(b);
        var d2 = Dv([.. b, d1]);
        return string.Concat(b) + d1 + d2;
    }

    /// <summary>Associação com um período, um campeonato de associados e <paramref name="associados"/> pessoas associadas (inscritas, aprovadas e com a taxa paga).</summary>
    private async Task<(HttpClient Admin, Guid AssociacaoId, Guid PeriodoId, int Ano, Guid TemporadaId, Guid Tc)> CenarioAsync(string nome, int associados, int semente)
    {
        var admin = _fabrica.ClienteCom(ApiFactory.Token("Administrador"));
        var send = (HttpMethod m, string u, object? b) => DadosDeTeste.Enviar(admin, m, u, b);
        await send(HttpMethod.Post, "/api/associacoes", new { nome = $"Associação {nome}", sigla = nome.Length > 8 ? nome[..8] : nome, uf = "BA" });
        var assoc = (await send(HttpMethod.Get, "/api/associacoes", null)).EnumerateArray().First(a => a.GetProperty("nome").GetString() == $"Associação {nome}").GetProperty("id").GetGuid();
        await send(HttpMethod.Post, $"/api/associacoes/{assoc}/categorias", new { nome = "Master 40+", idadeMinima = 40, sexo = "Masculino", aceitaAbaixoIdadeMinima = false, minimoPeriodosEmQuadra = 1, minimoPeriodosForaQuadra = 1 });
        var categoria = (await send(HttpMethod.Get, $"/api/associacoes/{assoc}/categorias", null)).EnumerateArray().First().GetProperty("id").GetGuid();
        var ano = DateTime.UtcNow.Year;
        var periodo = Dados(await send(HttpMethod.Post, $"/api/associacoes/{assoc}/periodos", new { nome = ano.ToString(), inicio = $"{ano}-01-01", fim = $"{ano}-12-31", anuidade = 10m })).GetProperty("id").GetGuid();
        await send(HttpMethod.Post, $"/api/associacoes/{assoc}/campeonatos", new { nome = "Campeonato Cobr" });
        var campeonato = (await send(HttpMethod.Get, $"/api/associacoes/{assoc}", null)).GetProperty("campeonatos").EnumerateArray().First().GetProperty("id").GetGuid();
        var hoje = DateTime.UtcNow;
        await send(HttpMethod.Post, $"/api/campeonatos/{campeonato}/temporadas", new { ano, periodoId = periodo, dataInicioInscricoes = hoje.AddDays(-1), dataFimInscricoes = hoje.AddDays(30) });
        var temporada = (await send(HttpMethod.Get, $"/api/campeonatos/{campeonato}", null)).GetProperty("temporadas").EnumerateArray().First().GetProperty("id").GetGuid();
        await send(HttpMethod.Post, $"/api/temporadas/{temporada}/categorias", new { categoriaId = categoria });
        var tc = (await send(HttpMethod.Get, $"/api/temporadas/{temporada}", null)).GetProperty("categorias").EnumerateArray().First().GetProperty("id").GetGuid();
        await send(HttpMethod.Patch, $"/api/campeonatos/{campeonato}/temporadas/{temporada}/encerrar-inscricoes", new { });
        for (var i = 0; i < associados; i++) await AssociarAsync(admin, temporada, tc, semente + i, $"Associado Cobranca {nome} {i}");
        return (admin, assoc, periodo, ano, temporada, tc);
    }

    private static async Task AssociarAsync(HttpClient admin, Guid temporada, Guid tc, int semente, string nome)
    {
        var send = (HttpMethod m, string u, object? b) => DadosDeTeste.Enviar(admin, m, u, b);
        await send(HttpMethod.Post, "/api/inscricoes", new
        {
            temporadaId = temporada, nome, cpf = CpfValido(semente), nascimento = "1970-05-10", sexo = "Masculino", email = $"c{semente}@exemplo.test",
            telefone = "71999990000", alturaCm = 180, pesoKg = 80, posicao = "Ala", consentimentoLgpd = true, temporadaCategoriaIds = new[] { tc },
        });
        var ficha = (await send(HttpMethod.Get, $"/api/temporadas/{temporada}/inscricoes", null)).EnumerateArray().First(f => f.GetProperty("pessoa").GetProperty("nome").GetString() == nome);
        await send(HttpMethod.Patch, $"/api/inscricoes-categorias/{ficha.GetProperty("categorias")[0].GetProperty("id").GetGuid()}/aprovar", new { });
        // a anuidade do período (R$ 10) fica paga: só quem tem ficha efetivada conta como associado
        (await admin.PostAsJsonAsync($"/api/inscricoes/{ficha.GetProperty("id").GetGuid()}/pagamentos/taxa", new { dataPagamento = $"{DateTime.UtcNow.Year}-06-15" })).StatusCode.Should().Be(HttpStatusCode.NoContent);
    }

    [Fact]
    public async Task Do_custo_ao_pagamento_o_valor_base_fica_registrado_e_o_cobrado_pode_mudar()
    {
        if (SemBanco) return;
        var (admin, _, periodo, ano, temporada, tc) = await CenarioAsync("CobrSis", 2, 98001);
        var send = (HttpMethod m, string u, object? b) => DadosDeTeste.Enviar(admin, m, u, b);

        var custoId = Dados(await send(HttpMethod.Post, "/api/cobranca-sistema/custos",
            new { descricao = "VPS de teste", categoria = "Hospedagem", periodicidade = "Mensal", valor = 100m, dataDoPagamento = $"{ano - 1}-12-20", competenciaInicio = $"{ano}-01-01", competenciaFim = (string?)null, observacao = (string?)null })).GetProperty("id").GetGuid();
        try
        {
            var custos = Dados(await send(HttpMethod.Get, $"/api/cobranca-sistema/custos?periodoId={periodo}", null));
            var totalDosCustos = custos.GetProperty("totalNoPeriodo").GetDecimal();
            totalDosCustos.Should().BeGreaterThanOrEqualTo(1200m);
            custos.GetProperty("custos").EnumerateArray().First(c => c.GetProperty("id").GetGuid() == custoId).GetProperty("noPeriodo").GetDecimal().Should().Be(1200m);

            // sem parâmetros: margem 0, base = custo por associado
            var p0 = Dados(await send(HttpMethod.Get, $"/api/cobranca-sistema/periodos/{periodo}", null));
            p0.GetProperty("apuracao").GetProperty("associadosApurados").GetInt32().Should().Be(2);
            p0.GetProperty("apuracao").GetProperty("custoDoPeriodo").GetDecimal().Should().Be(totalDosCustos);
            p0.GetProperty("resumo").GetProperty("situacao").GetString().Should().Be("SemCobranca");

            // com margem de 25%: base = custo / 2 * 1,25
            await send(HttpMethod.Put, $"/api/cobranca-sistema/periodos/{periodo}/parametros", new { margemPercentual = 25m, associadosPrevistos = (int?)null });
            var esperado = Math.Round(totalDosCustos / 2m * 1.25m, 2, MidpointRounding.AwayFromZero);
            var p1 = Dados(await send(HttpMethod.Get, $"/api/cobranca-sistema/periodos/{periodo}", null));
            p1.GetProperty("apuracao").GetProperty("valorBase").GetDecimal().Should().Be(esperado);

            // com previsão de 10 associados, a base usa a previsão
            await send(HttpMethod.Put, $"/api/cobranca-sistema/periodos/{periodo}/parametros", new { margemPercentual = 25m, associadosPrevistos = 10 });
            var prev = Dados(await send(HttpMethod.Get, $"/api/cobranca-sistema/periodos/{periodo}", null));
            prev.GetProperty("apuracao").GetProperty("associadosUsados").GetInt32().Should().Be(10);
            prev.GetProperty("apuracao").GetProperty("valorBase").GetDecimal().Should().Be(Math.Round(totalDosCustos / 10m * 1.25m, 2, MidpointRounding.AwayFromZero));
            await send(HttpMethod.Put, $"/api/cobranca-sistema/periodos/{periodo}/parametros", new { margemPercentual = 25m, associadosPrevistos = (int?)null });

            // gera a cobrança com valor diferente do base
            var gerada = Dados(await send(HttpMethod.Post, $"/api/cobranca-sistema/periodos/{periodo}/cobrancas", new { valorCobrado = 40m, observacao = "desconto combinado" }));
            gerada.GetProperty("numero").GetInt32().Should().Be(1);
            var p2 = Dados(await send(HttpMethod.Get, $"/api/cobranca-sistema/periodos/{periodo}", null));
            var cobranca = p2.GetProperty("cobrancas")[0];
            cobranca.GetProperty("valorBase").GetDecimal().Should().Be(esperado);
            cobranca.GetProperty("valorCobrado").GetDecimal().Should().Be(40m);
            cobranca.GetProperty("quantidade").GetInt32().Should().Be(2);
            cobranca.GetProperty("total").GetDecimal().Should().Be(80m);
            p2.GetProperty("associadosACobrar").GetInt32().Should().Be(0);
            p2.GetProperty("resumo").GetProperty("situacao").GetString().Should().Be("Cobrada");

            // todos já cobrados: não gera de novo
            (await admin.PostAsJsonAsync($"/api/cobranca-sistema/periodos/{periodo}/cobrancas", new { valorCobrado = 40m })).StatusCode.Should().Be(HttpStatusCode.BadRequest);

            // mudar custo e margem depois não altera o que já foi cobrado
            await send(HttpMethod.Put, $"/api/cobranca-sistema/periodos/{periodo}/parametros", new { margemPercentual = 100m, associadosPrevistos = (int?)null });
            var depois = Dados(await send(HttpMethod.Get, $"/api/cobranca-sistema/periodos/{periodo}", null));
            depois.GetProperty("cobrancas")[0].GetProperty("margemPercentual").GetDecimal().Should().Be(25m);
            depois.GetProperty("cobrancas")[0].GetProperty("valorBase").GetDecimal().Should().Be(esperado);

            // um associado novo gera cobrança complementar só dele
            await AssociarAsync(admin, temporada, tc, 98050, "Associado Cobranca CobrSis novo");
            var comNovo = Dados(await send(HttpMethod.Get, $"/api/cobranca-sistema/periodos/{periodo}", null));
            comNovo.GetProperty("associadosACobrar").GetInt32().Should().Be(1);
            Dados(await send(HttpMethod.Post, $"/api/cobranca-sistema/periodos/{periodo}/cobrancas", new { })).GetProperty("numero").GetInt32().Should().Be(2);
            var p3 = Dados(await send(HttpMethod.Get, $"/api/cobranca-sistema/periodos/{periodo}", null));
            p3.GetProperty("cobrancas")[1].GetProperty("quantidade").GetInt32().Should().Be(1);
            p3.GetProperty("cobrancas")[1].GetProperty("complementar").GetBoolean().Should().BeTrue();
            var cobrado = p3.GetProperty("resumo").GetProperty("cobrado").GetDecimal();
            cobrado.Should().Be(80m + p3.GetProperty("cobrancas")[1].GetProperty("total").GetDecimal());

            // pagamento parcial, estorno e quitação
            var pagamento = Dados(await send(HttpMethod.Post, $"/api/cobranca-sistema/periodos/{periodo}/pagamentos", new { data = $"{ano}-06-20", forma = "Pix", valor = 50m, observacao = "1ª parte" })).GetProperty("id").GetGuid();
            Dados(await send(HttpMethod.Get, $"/api/cobranca-sistema/periodos/{periodo}", null)).GetProperty("resumo").GetProperty("situacao").GetString().Should().Be("PagaParcialmente");
            (await admin.PostAsJsonAsync($"/api/cobranca-sistema/pagamentos/{pagamento}/estornar", new { motivo = "" })).StatusCode.Should().Be(HttpStatusCode.BadRequest);
            await send(HttpMethod.Post, $"/api/cobranca-sistema/pagamentos/{pagamento}/estornar", new { motivo = "lançado em duplicidade" });
            Dados(await send(HttpMethod.Get, $"/api/cobranca-sistema/periodos/{periodo}", null)).GetProperty("resumo").GetProperty("pago").GetDecimal().Should().Be(0m);
            await send(HttpMethod.Post, $"/api/cobranca-sistema/periodos/{periodo}/pagamentos", new { data = $"{ano}-06-21", forma = "Transferencia", valor = cobrado });
            var quitado = Dados(await send(HttpMethod.Get, $"/api/cobranca-sistema/periodos/{periodo}", null));
            quitado.GetProperty("resumo").GetProperty("situacao").GetString().Should().Be("Paga");
            quitado.GetProperty("resumo").GetProperty("saldo").GetDecimal().Should().Be(0m);

            // a visão geral lista o período
            var geral = Dados(await send(HttpMethod.Get, "/api/cobranca-sistema/visao-geral", null));
            geral.GetProperty("periodos").EnumerateArray().Any(l => l.GetProperty("periodoId").GetGuid() == periodo).Should().BeTrue();
        }
        finally
        {
            await admin.DeleteAsync($"/api/cobranca-sistema/custos/{custoId}");
        }
    }

    [Fact]
    public async Task So_o_administrador_global_acessa_a_cobranca_do_sistema()
    {
        if (SemBanco) return;
        var (admin, associacao, periodo, _, _, _) = await CenarioAsync("CobrAcl", 0, 98100);
        var diretoria = _fabrica.ClienteCom(ApiFactory.Token("AdministradorDeAssociacao", associacao));
        foreach (var url in new[] { "/api/cobranca-sistema/visao-geral", "/api/cobranca-sistema/custos", $"/api/cobranca-sistema/periodos/{periodo}" })
            (await diretoria.GetAsync(url)).StatusCode.Should().Be(HttpStatusCode.Forbidden, url);
        (await diretoria.PostAsJsonAsync($"/api/cobranca-sistema/periodos/{periodo}/pagamentos", new { data = "2026-01-01", forma = "Pix", valor = 1m })).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await _fabrica.ClienteCom(null).GetAsync("/api/cobranca-sistema/visao-geral")).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        (await admin.GetAsync("/api/cobranca-sistema/visao-geral")).StatusCode.Should().Be(HttpStatusCode.OK);
        // período sem associados: nada a cobrar
        (await admin.PostAsJsonAsync($"/api/cobranca-sistema/periodos/{periodo}/cobrancas", new { })).StatusCode.Should().Be(HttpStatusCode.BadRequest);
        // margem inválida
        (await admin.PutAsJsonAsync($"/api/cobranca-sistema/periodos/{periodo}/parametros", new { margemPercentual = 5000m })).StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }
}
