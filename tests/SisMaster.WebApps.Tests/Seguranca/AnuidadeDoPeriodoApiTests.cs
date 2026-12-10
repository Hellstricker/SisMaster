using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using FluentAssertions;
using Xunit;

namespace SisMaster.WebApps.Tests.Seguranca;

/// <summary>
/// A anuidade é do período: quem entra num campeonato de associados paga a anuidade uma vez e fica associado no período inteiro.
/// No segundo campeonato do mesmo período já é associado (paga só a taxa do torneio, se houver). Campeonato aberto não cobra anuidade.
/// </summary>
[Collection(ColecaoApi.Nome)]
public class AnuidadeDoPeriodoApiTests
{
    private static readonly bool SemBanco = Environment.GetEnvironmentVariable("SISMASTER_TESTE_SEM_BANCO") == "1";
    private readonly ApiFactory _fabrica;

    public AnuidadeDoPeriodoApiTests(ApiFactory fabrica) => _fabrica = fabrica;

    private static string CpfValido(int n)
    {
        var b = (100000000 + n * 7919 % 800000000).ToString()[..9].Select(c => c - '0').ToArray();
        int Dv(int[] a) { var s = a.Select((x, i) => x * (a.Length + 1 - i)).Sum(); var r = s * 10 % 11; return r == 10 ? 0 : r; }
        var d1 = Dv(b);
        var d2 = Dv([.. b, d1]);
        return string.Concat(b) + d1 + d2;
    }

    private sealed record Torneio(Guid Id, Guid Tc);

    private sealed class Cenario
    {
        public HttpClient Admin = null!;
        public Guid AssociacaoId, PeriodoId, CategoriaId;
        public int Ano;
        public async Task<Torneio> NovoAsync(string nome, decimal? taxa, bool aberto = false)
        {
            var send = (HttpMethod m, string u, object? b) => DadosDeTeste.Enviar(Admin, m, u, b);
            await send(HttpMethod.Post, $"/api/associacoes/{AssociacaoId}/campeonatos", new { nome });
            var campeonato = (await send(HttpMethod.Get, $"/api/associacoes/{AssociacaoId}", null)).GetProperty("campeonatos").EnumerateArray()
                .First(c => c.GetProperty("nome").GetString() == nome).GetProperty("id").GetGuid();
            var hoje = DateTime.UtcNow;
            await send(HttpMethod.Post, $"/api/campeonatos/{campeonato}/temporadas",
                new { ano = Ano, periodoId = PeriodoId, dataInicioInscricoes = hoje.AddDays(-1), dataFimInscricoes = hoje.AddDays(30) });
            var temporada = (await send(HttpMethod.Get, $"/api/campeonatos/{campeonato}", null)).GetProperty("temporadas").EnumerateArray().First().GetProperty("id").GetGuid();
            await send(HttpMethod.Post, $"/api/temporadas/{temporada}/categorias", new { categoriaId = CategoriaId });
            var tc = (await send(HttpMethod.Get, $"/api/temporadas/{temporada}", null)).GetProperty("categorias").EnumerateArray().First().GetProperty("id").GetGuid();
            if (aberto) await send(HttpMethod.Patch, $"/api/temporadas/{temporada}/publico", new { publico = "Aberto" });
            if (taxa is not null) await send(HttpMethod.Patch, $"/api/temporadas/{temporada}/taxa-inscricao", new { taxa });
            await send(HttpMethod.Patch, $"/api/campeonatos/{campeonato}/temporadas/{temporada}/encerrar-inscricoes", new { });
            return new Torneio(temporada, tc);
        }

        /// <summary>Inscreve a pessoa e aprova o pedido; devolve a ficha como a gestão a vê.</summary>
        public async Task<JsonElement> InscreverEAprovarAsync(Torneio t, int cpfSemente, string nome)
        {
            var send = (HttpMethod m, string u, object? b) => DadosDeTeste.Enviar(Admin, m, u, b);
            await send(HttpMethod.Post, "/api/inscricoes", new
            {
                temporadaId = t.Id, nome, cpf = CpfValido(cpfSemente), nascimento = "1970-05-10", sexo = "Masculino", email = $"p{cpfSemente}@exemplo.test",
                telefone = "71999990000", alturaCm = 180, pesoKg = 80, posicao = "Ala", consentimentoLgpd = true, temporadaCategoriaIds = new[] { t.Tc },
            });
            var ficha = await FichaAsync(t, nome);
            await send(HttpMethod.Patch, $"/api/inscricoes-categorias/{ficha.GetProperty("categorias")[0].GetProperty("id").GetGuid()}/aprovar", new { });
            return await FichaAsync(t, nome);
        }

        public async Task<JsonElement> FichaAsync(Torneio t, string nome) =>
            (await DadosDeTeste.Enviar(Admin, HttpMethod.Get, $"/api/temporadas/{t.Id}/inscricoes")).EnumerateArray()
                .First(f => f.GetProperty("pessoa").GetProperty("nome").GetString() == nome);

        public async Task<HttpResponseMessage> PagarAsync(JsonElement ficha) =>
            await Admin.PostAsJsonAsync($"/api/inscricoes/{ficha.GetProperty("id").GetGuid()}/pagamentos/taxa", new { dataPagamento = "2026-10-09" });
    }

    private async Task<Cenario> NovoCenarioAsync(string nome, decimal anuidade)
    {
        var admin = _fabrica.ClienteCom(ApiFactory.Token("Administrador"));
        var send = (HttpMethod m, string u, object? b) => DadosDeTeste.Enviar(admin, m, u, b);
        await send(HttpMethod.Post, "/api/associacoes", new { nome = $"Associação {nome}", sigla = nome.Length > 8 ? nome[..8] : nome, uf = "BA" });
        var assoc = (await send(HttpMethod.Get, "/api/associacoes", null)).EnumerateArray()
            .First(a => a.GetProperty("nome").GetString() == $"Associação {nome}").GetProperty("id").GetGuid();
        await send(HttpMethod.Post, $"/api/associacoes/{assoc}/categorias",
            new { nome = "Master 40+", idadeMinima = 40, sexo = "Masculino", aceitaAbaixoIdadeMinima = false, minimoPeriodosEmQuadra = 1, minimoPeriodosForaQuadra = 1 });
        var categoria = (await send(HttpMethod.Get, $"/api/associacoes/{assoc}/categorias", null)).EnumerateArray().First().GetProperty("id").GetGuid();
        var ano = DateTime.UtcNow.Year;
        var criado = await send(HttpMethod.Post, $"/api/associacoes/{assoc}/periodos", new { nome = ano.ToString(), inicio = $"{ano}-01-01", fim = $"{ano}-12-31", anuidade });
        var periodo = (criado.TryGetProperty("data", out var d) ? d : criado).GetProperty("id").GetGuid();
        return new Cenario { Admin = admin, AssociacaoId = assoc, PeriodoId = periodo, CategoriaId = categoria, Ano = ano };
    }

    private static decimal Num(JsonElement f, string campo) => f.GetProperty("financeiro").GetProperty(campo).GetDecimal();

    [Fact]
    public async Task A_anuidade_e_paga_uma_vez_no_periodo_e_o_segundo_campeonato_cobra_so_a_taxa_do_torneio()
    {
        if (SemBanco) return;
        var c = await NovoCenarioAsync("AnuUma", 300m);
        var a = await c.NovoAsync("Campeonato A", taxa: null);
        var b = await c.NovoAsync("Campeonato B", taxa: 50m);

        // 1º campeonato de associados: deve a anuidade do período (o torneio não tem taxa)
        var fichaA = await c.InscreverEAprovarAsync(a, 97101, "Ozias Anuidade");
        Num(fichaA, "taxaDevida").Should().Be(300m);
        Num(fichaA, "anuidadeDevida").Should().Be(300m);
        (await c.PagarAsync(fichaA)).StatusCode.Should().Be(HttpStatusCode.NoContent);

        fichaA = await c.FichaAsync(a, "Ozias Anuidade");
        fichaA.GetProperty("categorias")[0].GetProperty("status").GetString().Should().Be("Efetivada");
        // a anuidade não abate o valor final da ficha: o que conta como pago do torneio continua zero
        Num(fichaA, "totalPago").Should().Be(0m);
        Num(fichaA, "totalAnuidadePaga").Should().Be(300m);
        fichaA.GetProperty("financeiro").GetProperty("pagamentos")[0].GetProperty("valorAnuidade").GetDecimal().Should().Be(300m);

        // 2º campeonato de associados no mesmo período: já é associado, paga só a taxa do torneio
        var fichaB = await c.InscreverEAprovarAsync(b, 97101, "Ozias Anuidade");
        Num(fichaB, "anuidadeDevida").Should().Be(0m);
        Num(fichaB, "taxaDevida").Should().Be(50m);
        fichaB.GetProperty("financeiro").GetProperty("jaAssociadoNoPeriodo").GetBoolean().Should().BeTrue();
        (await c.PagarAsync(fichaB)).StatusCode.Should().Be(HttpStatusCode.NoContent);
        fichaB = await c.FichaAsync(b, "Ozias Anuidade");
        Num(fichaB, "totalPago").Should().Be(50m);
        Num(fichaB, "totalAnuidadePaga").Should().Be(0m);

        // o quadro associativo do período tem a pessoa uma vez só, com os dois campeonatos de origem
        var quadro = JsonDocument.Parse(await c.Admin.GetStringAsync($"/api/associacoes/{c.AssociacaoId}/periodos/{c.PeriodoId}/associados")).RootElement;
        var associados = (quadro.TryGetProperty("data", out var d) ? d : quadro).GetProperty("associados");
        associados.GetArrayLength().Should().Be(1);
        associados[0].GetProperty("origem").GetString().Should().Contain("Campeonato A").And.Contain("Campeonato B");
    }

    [Fact]
    public async Task Campeonato_aberto_nao_cobra_anuidade_e_sem_nada_a_pagar_a_aprovacao_ja_efetiva()
    {
        if (SemBanco) return;
        var c = await NovoCenarioAsync("AnuAberto", 300m);
        var aberto = await c.NovoAsync("Torneio Aberto", taxa: 80m, aberto: true);
        var a = await c.NovoAsync("Campeonato A", taxa: null);
        var semTaxa = await c.NovoAsync("Campeonato C", taxa: null);

        // aberto: só a taxa do torneio, sem anuidade e sem criar vínculo
        var fichaAberta = await c.InscreverEAprovarAsync(aberto, 97201, "Ozias Aberto");
        Num(fichaAberta, "anuidadeDevida").Should().Be(0m);
        Num(fichaAberta, "taxaDevida").Should().Be(80m);
        (await c.PagarAsync(fichaAberta)).StatusCode.Should().Be(HttpStatusCode.NoContent);
        var quadro = JsonDocument.Parse(await c.Admin.GetStringAsync($"/api/associacoes/{c.AssociacaoId}/periodos/{c.PeriodoId}/associados")).RootElement;
        (quadro.TryGetProperty("data", out var d0) ? d0 : quadro).GetProperty("associados").GetArrayLength().Should().Be(0);

        // dois campeonatos de associados aprovados antes de pagar: cada um deve a anuidade; pagar uma vez efetiva o outro sozinho (nada a pagar nele)
        var fichaA = await c.InscreverEAprovarAsync(a, 97202, "Ozias Dois");
        var fichaC = await c.InscreverEAprovarAsync(semTaxa, 97202, "Ozias Dois");
        Num(fichaA, "taxaDevida").Should().Be(300m);
        Num(fichaC, "taxaDevida").Should().Be(300m);
        fichaC.GetProperty("categorias")[0].GetProperty("status").GetString().Should().Be("AguardandoPagamento");

        (await c.PagarAsync(fichaA)).StatusCode.Should().Be(HttpStatusCode.NoContent);
        fichaC = await c.FichaAsync(semTaxa, "Ozias Dois");
        fichaC.GetProperty("categorias")[0].GetProperty("status").GetString().Should().Be("Efetivada");

        // quem já é associado e entra num campeonato sem taxa é efetivado na própria aprovação
        var tardio = await c.NovoAsync("Campeonato D", taxa: null);
        var fichaD = await c.InscreverEAprovarAsync(tardio, 97202, "Ozias Dois");
        fichaD.GetProperty("categorias")[0].GetProperty("status").GetString().Should().Be("Efetivada");
    }
}
