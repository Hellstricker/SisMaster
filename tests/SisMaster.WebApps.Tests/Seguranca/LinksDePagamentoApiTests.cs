using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using FluentAssertions;
using SisMaster.WebApps.WebApi.Application.Pagamentos;
using Xunit;

namespace SisMaster.WebApps.Tests.Seguranca;

/// <summary>Link de pagamento online (provedor falso): geração, e-mail de aprovação, baixa automática sem duplicar e cancelamento.</summary>
[Collection(ColecaoApi.Nome)]
public class LinksDePagamentoApiTests
{
    private static readonly bool SemBanco = Environment.GetEnvironmentVariable("SISMASTER_TESTE_SEM_BANCO") == "1";
    private readonly ApiFactory _fabrica;

    public LinksDePagamentoApiTests(ApiFactory fabrica) => _fabrica = fabrica;

    private static async Task<(HttpStatusCode Status, string Corpo)> Chamar(HttpClient c, HttpMethod m, string url, object? corpo = null)
    {
        var req = new HttpRequestMessage(m, url);
        if (corpo is not null) req.Content = JsonContent.Create(corpo);
        var resp = await c.SendAsync(req);
        return (resp.StatusCode, await resp.Content.ReadAsStringAsync());
    }

    private static int _semente = 9_100_000;
    private static string CpfUnico()
    {
        var n = Interlocked.Add(ref _semente, 1013);
        var b = (100000000 + n * 7919 % 800000000).ToString()[..9].Select(c => c - '0').ToArray();
        int Dv(int[] a) { var s = a.Select((x, i) => x * (a.Length + 1 - i)).Sum(); var r = s * 10 % 11; return r == 10 ? 0 : r; }
        var d1 = Dv(b);
        var d2 = Dv([.. b, d1]);
        return string.Concat(b) + d1 + d2;
    }

    private static readonly object Config = new { habilitado = true, maximoDeParcelas = 6, validadePadraoEmDias = 7, pessoaPodeGerar = true, baixaAutomatica = true, aceitaCartao = true, aceitaPix = true };

    private async Task<(HttpClient Admin, Estrutura E, Guid Ficha, string Cpf)> FichaAprovadaAsync(string nome, bool ligar = true)
    {
        var admin = _fabrica.ClienteCom(ApiFactory.Token("Administrador"));
        var e = await DadosDeTeste.CriarAsync(admin, nome);
        (await Chamar(admin, HttpMethod.Patch, $"/api/temporadas/{e.TemporadaId}/taxa-inscricao", new { taxa = 120 })).Status.Should().Be(HttpStatusCode.NoContent);
        if (ligar) (await Chamar(admin, HttpMethod.Put, $"/api/associacoes/{e.AssociacaoId}/pagamento-online", Config)).Status.Should().Be(HttpStatusCode.NoContent);

        var cpf = CpfUnico();
        (await Chamar(admin, HttpMethod.Post, "/api/inscricoes", new
        {
            temporadaId = e.TemporadaId, nome = "Marta Souza Rocha", cpf, nascimento = "1975-03-20", sexo = "Feminino", email = $"{cpf}@exemplo.test",
            telefone = "71999990000", consentimentoLgpd = true, temporadaCategoriaIds = Array.Empty<Guid>(), soAssociacao = true,
        })).Status.Should().Be(HttpStatusCode.NoContent);
        var fichas = JsonDocument.Parse((await Chamar(admin, HttpMethod.Get, $"/api/temporadas/{e.TemporadaId}/inscricoes")).Corpo).RootElement;
        var id = fichas.EnumerateArray().Single().GetProperty("id").GetGuid();
        (await Chamar(admin, HttpMethod.Post, $"/api/inscricoes/{id}/associacao/aprovar", new { avisarPorEmail = true })).Status.Should().Be(HttpStatusCode.NoContent);
        return (admin, e, id, cpf);
    }

    private static async Task<JsonElement> Links(HttpClient admin, Guid ficha) =>
        JsonDocument.Parse((await Chamar(admin, HttpMethod.Get, $"/api/inscricoes/{ficha}/links-de-pagamento")).Corpo).RootElement.GetProperty("links").Clone();

    private static async Task<int> PagamentosDaFicha(HttpClient admin, Guid temporada) =>
        JsonDocument.Parse((await Chamar(admin, HttpMethod.Get, $"/api/temporadas/{temporada}/inscricoes")).Corpo).RootElement
            .EnumerateArray().Single().GetProperty("financeiro").GetProperty("pagamentos").EnumerateArray().Count(p => !p.GetProperty("estornado").GetBoolean());

    [Fact]
    public async Task Aprovacao_gera_o_link_da_taxa_manda_no_email_e_o_pagamento_da_baixa_uma_unica_vez()
    {
        if (SemBanco) return;
        var (admin, e, ficha, cpf) = await FichaAprovadaAsync("LinkTaxa");

        var links = await Links(admin, ficha);
        links.GetArrayLength().Should().Be(1);
        var link = links[0];
        link.GetProperty("status").GetString().Should().Be("Criada");
        link.GetProperty("valor").GetDecimal().Should().Be(120m);
        var url = link.GetProperty("url").GetString()!;
        _fabrica.Emails.Enviados.Should().Contain(m => m.Para == $"{cpf}@exemplo.test" && m.Corpo.Contains(url));

        // Gerar de novo reaproveita o link ativo da taxa
        var denovo = JsonDocument.Parse((await Chamar(admin, HttpMethod.Post, $"/api/inscricoes/{ficha}/links-de-pagamento", new { tipo = "Taxa" })).Corpo).RootElement;
        denovo.GetProperty("id").GetGuid().Should().Be(link.GetProperty("id").GetGuid());

        ProvedorFalso.Pagar(url.Split('/').Last());
        var cobranca = link.GetProperty("id").GetGuid();
        var r1 = JsonDocument.Parse((await Chamar(admin, HttpMethod.Post, $"/api/inscricoes/{ficha}/links-de-pagamento/{cobranca}/atualizar")).Corpo).RootElement;
        r1.GetProperty("status").GetString().Should().Be("Paga");
        (await PagamentosDaFicha(admin, e.TemporadaId)).Should().Be(1);

        // Consultar de novo não lança outra vez
        await Chamar(admin, HttpMethod.Post, $"/api/inscricoes/{ficha}/links-de-pagamento/{cobranca}/atualizar");
        (await PagamentosDaFicha(admin, e.TemporadaId)).Should().Be(1);

        // Link pago não pode ser cancelado; nova taxa não é gerada (já paga)
        (await Chamar(admin, HttpMethod.Post, $"/api/inscricoes/{ficha}/links-de-pagamento/{cobranca}/cancelar")).Status.Should().Be(HttpStatusCode.BadRequest);
        (await Chamar(admin, HttpMethod.Post, $"/api/inscricoes/{ficha}/links-de-pagamento", new { tipo = "Taxa" })).Status.Should().Be(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task Cancelar_o_link_libera_um_novo_e_recurso_desligado_nao_gera()
    {
        if (SemBanco) return;
        var (admin, _, ficha, _) = await FichaAprovadaAsync("LinkCancela");
        var primeiro = (await Links(admin, ficha))[0].GetProperty("id").GetGuid();
        (await Chamar(admin, HttpMethod.Post, $"/api/inscricoes/{ficha}/links-de-pagamento/{primeiro}/cancelar")).Status.Should().Be(HttpStatusCode.NoContent);
        var segundo = JsonDocument.Parse((await Chamar(admin, HttpMethod.Post, $"/api/inscricoes/{ficha}/links-de-pagamento", new { tipo = "Taxa", validadeEmDias = 3 })).Corpo).RootElement;
        segundo.GetProperty("id").GetGuid().Should().NotBe(primeiro);

        var (admin2, _, ficha2, _) = await FichaAprovadaAsync("LinkDesligado", ligar: false);
        (await Links(admin2, ficha2)).GetArrayLength().Should().Be(0);
        (await Chamar(admin2, HttpMethod.Post, $"/api/inscricoes/{ficha2}/links-de-pagamento", new { tipo = "Taxa" })).Status.Should().Be(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task Trocar_de_provedor_deixa_os_links_abertos_vencerem_sozinhos_ou_cancela_no_provedor_de_origem()
    {
        if (SemBanco) return;
        var (admin, e, ficha, _) = await FichaAprovadaAsync("LinkTroca");
        var emUso = $"/api/associacoes/{e.AssociacaoId}/pagamentos/provedor-em-uso";
        var link = (await Links(admin, ficha))[0].GetProperty("id").GetGuid();

        // O link saiu pelo provedor de mentira do ambiente. Ele guarda de qual provedor e de qual associação é.
        (await Chamar(admin, HttpMethod.Put, $"/api/associacoes/{e.AssociacaoId}/pagamentos/provedores/Rede",
            new { producao = false, clientId = "cliente", clientSecret = "segredo", pv = "1" })).Status.Should().Be(HttpStatusCode.NoContent);
        (await Chamar(admin, HttpMethod.Put, emUso, new { provedor = "Falso" })).Status.Should().Be(HttpStatusCode.OK);

        // Trocar para a Rede deixando vencer: o link segue aberto e continua sendo consultado no provedor de origem.
        var deixar = JsonDocument.Parse((await Chamar(admin, HttpMethod.Put, emUso, new { provedor = "Rede", cancelarLinksAbertos = false })).Corpo).RootElement;
        deixar.GetProperty("linksCancelados").GetInt32().Should().Be(0);
        var consultado = JsonDocument.Parse((await Chamar(admin, HttpMethod.Post, $"/api/inscricoes/{ficha}/links-de-pagamento/{link}/atualizar")).Corpo).RootElement;
        consultado.GetProperty("status").GetString().Should().Be("Criada");
        consultado.GetProperty("provedor").GetString().Should().Be("Falso");

        // A situação mostra os links abertos no provedor antigo; trocar de volta e depois cancelando na troca cancela no provedor de origem.
        (await Chamar(admin, HttpMethod.Put, emUso, new { provedor = "Falso" })).Status.Should().Be(HttpStatusCode.OK);
        var antes = JsonDocument.Parse((await Chamar(admin, HttpMethod.Get, $"/api/associacoes/{e.AssociacaoId}/pagamentos")).Corpo).RootElement;
        antes.GetProperty("provedorEmUso").GetString().Should().Be("Falso");

        var cancelar = JsonDocument.Parse((await Chamar(admin, HttpMethod.Put, emUso, new { provedor = "Rede", cancelarLinksAbertos = true })).Corpo).RootElement;
        cancelar.GetProperty("linksCancelados").GetInt32().Should().Be(1);
        (await Links(admin, ficha))[0].GetProperty("status").GetString().Should().Be("Cancelada");
    }

    [Fact]
    public async Task Data_limite_da_taxa_nao_pode_ser_no_passado()
    {
        if (SemBanco) return;
        var admin = _fabrica.ClienteCom(ApiFactory.Token("Administrador"));
        var e = await DadosDeTeste.CriarAsync(admin, "LinkLimite");
        string Dia(int d) => DateOnly.FromDateTime(DateTime.Today.AddDays(d)).ToString("yyyy-MM-dd");
        (await Chamar(admin, HttpMethod.Patch, $"/api/temporadas/{e.TemporadaId}/data-limite-da-taxa", new { data = Dia(-3) })).Status.Should().Be(HttpStatusCode.BadRequest);
        (await Chamar(admin, HttpMethod.Patch, $"/api/temporadas/{e.TemporadaId}/data-limite-da-taxa", new { data = Dia(30) })).Status.Should().Be(HttpStatusCode.NoContent);
    }
}
