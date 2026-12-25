using System.Net;
using System.Text;
using System.Text.Json;
using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using SisMaster.WebApps.WebApi.Application.Pagamentos;
using SisMaster.WebApps.WebApi.Domain.Pagamentos;
using Xunit;

namespace SisMaster.WebApps.Tests.Domain;

/// <summary>Adaptador da Asaas por link de pagamento (só cartão): corpo enviado, autenticação, soma das parcelas, estorno por parcela e erros, com resposta simulada.</summary>
public class ProvedorAsaasTests
{
    private sealed class Dublê(Func<HttpRequestMessage, HttpResponseMessage> responder) : HttpMessageHandler, IHttpClientFactory
    {
        public List<(HttpMethod Metodo, string Url, string? Chave, string? UserAgent, string? Corpo)> Pedidos { get; } = [];

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage req, CancellationToken ct)
        {
            req.Headers.TryGetValues("access_token", out var chave);
            Pedidos.Add((req.Method, req.RequestUri!.ToString(), chave?.SingleOrDefault(), req.Headers.UserAgent.ToString(), req.Content is null ? null : await req.Content.ReadAsStringAsync(ct)));
            return responder(req);
        }

        public HttpClient CreateClient(string name) => new(this);
    }

    private static HttpResponseMessage Json(HttpStatusCode status, string corpo) =>
        new(status) { Content = new StringContent(corpo, Encoding.UTF8, "application/json") };

    private static ProvedorAsaas Criar(Dublê d, string? chave = "$aact_hmlg_abc", string baseUrl = OpcoesDaAsaas.BaseUrlDoSandbox) =>
        new(d, Options.Create(new OpcoesDaAsaas { ChaveDeApi = chave, BaseUrl = baseUrl }), NullLogger<ProvedorAsaas>.Instance);

    private static PedidoDeLink Pedido(FormasDePagamento formas = FormasDePagamento.Cartao | FormasDePagamento.Pix, int parcelas = 1) =>
        new(150.55m, new DateOnly(2027, 1, 20), parcelas, formas, "Taxa de inscrição — Torneio de Verão 2027", null, "u", "11111111-2222-3333-4444-555555555555");

    private static readonly ReferenciaDaCobranca Ref = new("11111111-2222-3333-4444-555555555555", 120m);

    /// <summary>Lista de pagamentos no formato da Asaas.</summary>
    private static string Lista(bool temMais, params (string Id, string Status, decimal Valor, string? Dia)[] pagamentos) =>
        JsonSerializer.Serialize(new
        {
            data = pagamentos.Select(p => new { id = p.Id, status = p.Status, value = p.Valor, paymentDate = p.Dia, deleted = false }),
            hasMore = temMais
        });

    private static (string, string, decimal, string?)[] Parcelas(int n, string status, decimal valor, string? dia = "2026-12-23") =>
        Enumerable.Range(1, n).Select(i => ($"pay_{i}", status, valor, dia)).ToArray();

    [Fact]
    public void Estorno_de_cartao_parcelado_usa_o_parcelamento_inteiro_uma_so_vez_e_o_a_vista_usa_o_pagamento()
    {
        var parcelado = new[] { new ProvedorAsaas.PagamentoDoLink("pay_1", "CONFIRMED", 60m, null, "ins_9"), new ProvedorAsaas.PagamentoDoLink("pay_2", "CONFIRMED", 60m, null, "ins_9") };
        ProvedorAsaas.RotasDeEstorno(parcelado).Should().Equal("/installments/ins_9/refund");

        var avista = new[] { new ProvedorAsaas.PagamentoDoLink("pay_7", "CONFIRMED", 120m, null) };
        ProvedorAsaas.RotasDeEstorno(avista).Should().Equal("/payments/pay_7/refund");
    }

    [Fact]
    public void Sem_chave_nao_esta_configurado() => Criar(new Dublê(_ => Json(HttpStatusCode.OK, "{}")), chave: null).Configurado.Should().BeFalse();

    [Fact]
    public void Sandbox_e_producao_pela_url_ate_12_parcelas_com_estorno_e_sem_pagador()
    {
        var sandbox = Criar(new Dublê(_ => Json(HttpStatusCode.OK, "{}")));
        sandbox.Producao.Should().BeFalse();
        Criar(new Dublê(_ => Json(HttpStatusCode.OK, "{}")), baseUrl: OpcoesDaAsaas.BaseUrlDeProducao).Producao.Should().BeTrue();
        sandbox.ParcelasMaximas.Should().Be(12);
        sandbox.PermiteEstorno.Should().BeTrue();
        sandbox.FormasAceitas.Should().Be(FormasDePagamento.Cartao, "o Pix é pago direto à associação, fora da Asaas");
        sandbox.IntervaloDeConsulta.Should().BeGreaterThan(TimeSpan.FromMinutes(1), "o webhook é o caminho principal");
    }

    [Fact]
    public async Task Cria_o_link_com_um_unico_pedido_e_devolve_id_e_url()
    {
        var d = new Dublê(_ => Json(HttpStatusCode.OK, """{"id":"lnk_123","url":"https://sandbox.asaas.com/000/c/lnk_123","active":true}"""));
        var link = await Criar(d).CriarLinkAsync(Pedido(parcelas: 3), default);

        link.IdExterno.Should().Be("lnk_123");
        link.Url.Should().Be("https://sandbox.asaas.com/000/c/lnk_123");
        var p = d.Pedidos.Single();
        p.Metodo.Should().Be(HttpMethod.Post);
        new Uri(p.Url).AbsolutePath.Should().Be("/v3/paymentLinks");
        p.Chave.Should().Be("$aact_hmlg_abc");
        p.UserAgent.Should().Be("SisMaster");
    }

    [Fact]
    public void Corpo_parcelado_e_so_cartao_uma_venda_sem_endereco_aviso_nem_redirecionamento()
    {
        using var doc = JsonDocument.Parse(ProvedorAsaas.MontarCorpo(Pedido(parcelas: 7)));
        var r = doc.RootElement;
        r.GetProperty("billingType").GetString().Should().Be("CREDIT_CARD");
        r.GetProperty("chargeType").GetString().Should().Be("INSTALLMENT");
        r.GetProperty("maxInstallmentCount").GetInt32().Should().Be(7);
        r.GetProperty("value").GetDecimal().Should().Be(150.55m);
        r.GetProperty("endDate").GetString().Should().Be("2027-01-20");
        r.GetProperty("externalReference").GetString().Should().Be("11111111-2222-3333-4444-555555555555");
        r.GetProperty("limit").GetInt32().Should().Be(1);
        r.GetProperty("notificationEnabled").GetBoolean().Should().BeFalse();
        r.GetProperty("isAddressRequired").GetBoolean().Should().BeFalse();
        r.TryGetProperty("callback", out _).Should().BeFalse("o site não está cadastrado na conta da associação");
        r.TryGetProperty("dueDateLimitDays", out _).Should().BeFalse("sem boleto");
    }

    [Fact]
    public void Corpo_a_vista_e_avulso_sem_parcelas()
    {
        using var doc = JsonDocument.Parse(ProvedorAsaas.MontarCorpo(Pedido(FormasDePagamento.Cartao, parcelas: 1)));
        doc.RootElement.GetProperty("chargeType").GetString().Should().Be("DETACHED");
        doc.RootElement.TryGetProperty("maxInstallmentCount", out _).Should().BeFalse();
    }

    [Fact]
    public async Task So_pix_ou_parcelas_fora_de_1_a_12_sao_recusados_sem_chamar_a_asaas()
    {
        var d = new Dublê(_ => Json(HttpStatusCode.OK, "{}"));
        await FluentActions.Invoking(() => Criar(d).CriarLinkAsync(Pedido(FormasDePagamento.Pix), default)).Should().ThrowAsync<ProvedorDePagamentoException>().WithMessage("*só cobra por cartão*");
        await FluentActions.Invoking(() => Criar(d).CriarLinkAsync(Pedido(parcelas: 13), default)).Should().ThrowAsync<ProvedorDePagamentoException>();
        await FluentActions.Invoking(() => Criar(d).CriarLinkAsync(Pedido(parcelas: 0), default)).Should().ThrowAsync<ProvedorDePagamentoException>();
        d.Pedidos.Should().BeEmpty();
    }

    [Theory]
    [InlineData(StatusDaCobranca.Paga, 12, "CONFIRMED", 10.0)]            // as 12 parcelas de 10 somam os 120
    [InlineData(StatusDaCobranca.Paga, 12, "RECEIVED", 10.0)]
    [InlineData(StatusDaCobranca.Criada, 11, "CONFIRMED", 10.0)]          // falta uma parcela: ainda não é pago
    [InlineData(StatusDaCobranca.Criada, 12, "PENDING", 10.0)]
    [InlineData(StatusDaCobranca.Criada, 12, "CAPTURE_REFUSED", 10.0)]
    [InlineData(StatusDaCobranca.Criada, 12, "AWAITING_RISK_ANALYSIS", 10.0)]
    [InlineData(StatusDaCobranca.Estornada, 12, "REFUNDED", 10.0)]
    [InlineData(StatusDaCobranca.Paga, 12, "CHARGEBACK_REQUESTED", 10.0)]
    public void Resume_os_pagamentos_do_link_pela_soma_das_parcelas(StatusDaCobranca esperado, int quantas, string status, double valor)
    {
        var lista = Enumerable.Range(1, quantas).Select(i => new ProvedorAsaas.PagamentoDoLink($"pay_{i}", status, (decimal)valor, null)).ToList();
        ProvedorAsaas.Resumir(lista, 120m).Status.Should().Be(esperado);
    }

    [Fact]
    public void Parcela_estornada_com_o_resto_pago_deixa_o_link_como_estornado_e_sem_pagamentos_segue_criado()
    {
        var misto = new[]
        {
            new ProvedorAsaas.PagamentoDoLink("a", "CONFIRMED", 60m, null), new ProvedorAsaas.PagamentoDoLink("b", "REFUNDED", 60m, null)
        };
        ProvedorAsaas.Resumir(misto, 120m).Status.Should().Be(StatusDaCobranca.Estornada);
        ProvedorAsaas.Resumir([], 120m).Status.Should().Be(StatusDaCobranca.Criada);
    }

    [Fact]
    public async Task Consulta_busca_pela_referencia_e_da_o_dia_do_ultimo_pagamento()
    {
        var d = new Dublê(_ => Json(HttpStatusCode.OK, Lista(false, Parcelas(12, "CONFIRMED", 10m, "2026-12-23"))));
        var s = await Criar(d).ConsultarAsync("lnk_1", Ref, default);

        s.Status.Should().Be(StatusDaCobranca.Paga);
        // meio-dia de 23/12 na Bahia (UTC−3) = 15:00 UTC: a data local não muda
        s.PagaEmUtc.Should().Be(new DateTime(2026, 12, 23, 15, 0, 0, DateTimeKind.Unspecified));
        var url = d.Pedidos.Single().Url;
        url.Should().Contain("/v3/payments?externalReference=11111111-2222-3333-4444-555555555555").And.Contain("limit=100", "o padrão da Asaas é 10 por página");
    }

    [Fact]
    public async Task Consulta_percorre_todas_as_paginas()
    {
        var chamada = 0;
        var d = new Dublê(_ => ++chamada == 1
            ? Json(HttpStatusCode.OK, Lista(true, Parcelas(6, "CONFIRMED", 10m)))
            : Json(HttpStatusCode.OK, Lista(false, Enumerable.Range(7, 6).Select(i => ($"pay_{i}", "CONFIRMED", 10m, (string?)"2026-12-23")).ToArray())));
        (await Criar(d).ConsultarAsync("lnk_1", Ref, default)).Status.Should().Be(StatusDaCobranca.Paga);
        d.Pedidos.Should().HaveCount(2);
        d.Pedidos[1].Url.Should().Contain("offset=100");
    }

    [Theory]
    [InlineData(true, StatusDaCobranca.Cancelada)]
    [InlineData(false, StatusDaCobranca.Criada)]
    public async Task Sem_pagamento_nenhum_olha_se_o_link_foi_excluido(bool excluido, StatusDaCobranca esperado)
    {
        var d = new Dublê(r => r.RequestUri!.AbsolutePath.EndsWith("/payments")
            ? Json(HttpStatusCode.OK, Lista(false))
            : Json(HttpStatusCode.OK, $$"""{"id":"lnk_1","active":{{(!excluido).ToString().ToLowerInvariant()}},"deleted":{{excluido.ToString().ToLowerInvariant()}}}"""));
        (await Criar(d).ConsultarAsync("lnk_1", Ref, default)).Status.Should().Be(esperado);
        d.Pedidos.Last().Url.Should().EndWith("/v3/paymentLinks/lnk_1");
    }

    [Fact]
    public async Task Cancela_com_delete_no_link()
    {
        var d = new Dublê(_ => Json(HttpStatusCode.OK, """{"deleted":true,"id":"lnk_9"}"""));
        await Criar(d).CancelarAsync("lnk_9", default);
        var p = d.Pedidos.Single();
        p.Metodo.Should().Be(HttpMethod.Delete);
        p.Url.Should().EndWith("/v3/paymentLinks/lnk_9");
    }

    [Fact]
    public async Task Estorna_cada_parcela_confirmada_com_o_motivo()
    {
        var d = new Dublê(r => r.Method == HttpMethod.Get
            ? Json(HttpStatusCode.OK, Lista(false, ("pay_1", "CONFIRMED", 40m, "2026-12-23"), ("pay_2", "CONFIRMED", 40m, "2026-12-23"), ("pay_3", "PENDING", 40m, null)))
            : Json(HttpStatusCode.OK, """{"status":"REFUND_IN_PROGRESS"}"""));
        await Criar(d).EstornarAsync("lnk_1", Ref, "Cobrança em duplicidade", default);

        var posts = d.Pedidos.Where(p => p.Metodo == HttpMethod.Post).ToList();
        posts.Select(p => new Uri(p.Url).AbsolutePath).Should().Equal("/v3/payments/pay_1/refund", "/v3/payments/pay_2/refund");
        using var doc = JsonDocument.Parse(posts[0].Corpo!);
        doc.RootElement.GetProperty("description").GetString().Should().Be("Cobrança em duplicidade");
    }

    [Fact]
    public async Task Estorno_sem_pagamento_confirmado_e_recusado_e_falha_no_meio_diz_quantas_foram()
    {
        var vazio = new Dublê(_ => Json(HttpStatusCode.OK, Lista(false, ("pay_1", "PENDING", 40m, null))));
        await FluentActions.Invoking(() => Criar(vazio).EstornarAsync("lnk_1", Ref, null, default)).Should().ThrowAsync<ProvedorDePagamentoException>().WithMessage("*não tem pagamento confirmado*");

        var falha = new Dublê(r => r.Method == HttpMethod.Get
            ? Json(HttpStatusCode.OK, Lista(false, ("pay_1", "CONFIRMED", 60m, "2026-12-23"), ("pay_2", "CONFIRMED", 60m, "2026-12-23")))
            : r.RequestUri!.AbsolutePath.Contains("pay_2") ? Json(HttpStatusCode.BadRequest, "{}") : Json(HttpStatusCode.OK, "{}"));
        await FluentActions.Invoking(() => Criar(falha).EstornarAsync("lnk_1", Ref, null, default)).Should().ThrowAsync<ProvedorDePagamentoException>().WithMessage("*fez 1 de 2 estornos*");
    }

    [Fact]
    public async Task Teste_de_conexao_lista_no_maximo_um_link()
    {
        var d = new Dublê(_ => Json(HttpStatusCode.OK, """{"data":[],"hasMore":false}"""));
        await Criar(d).TestarConexaoAsync(default);
        d.Pedidos.Single().Url.Should().EndWith("/v3/paymentLinks?limit=1");
    }

    [Theory]
    [InlineData(HttpStatusCode.BadRequest, """{"errors":[{"code":"invalid_action","description":"O valor mínimo é R$ 5,00."}]}""", "A Asaas recusou o pedido: O valor mínimo é R$ 5,00.")]
    [InlineData(HttpStatusCode.BadRequest, "{}", "A Asaas recusou o pedido: confira o valor, a validade e as parcelas")]
    [InlineData(HttpStatusCode.Unauthorized, """{"errors":[{"code":"invalid_access_token","description":"x"}]}""", "A Asaas recusou a chave desta conta (confira se é a do ambiente certo e se não expirou)")]
    [InlineData(HttpStatusCode.Forbidden, "{}", "A Asaas bloqueou o acesso (confira a lista de IPs permitidos da chave)")]
    [InlineData(HttpStatusCode.TooManyRequests, "{}", "A Asaas pediu para esperar um pouco (limite de requisições). Tente de novo em instantes.")]
    [InlineData(HttpStatusCode.InternalServerError, "", "A Asaas não conseguiu atender agora. Tente de novo em instantes.")]
    public async Task Erros_viram_mensagem_segura_para_a_diretoria(HttpStatusCode status, string corpo, string mensagem)
    {
        var d = new Dublê(_ => Json(status, corpo));
        var ex = await FluentActions.Invoking(() => Criar(d).TestarConexaoAsync(default)).Should().ThrowAsync<ProvedorDePagamentoException>();
        ex.Which.Message.Should().Be(mensagem);
        ex.Which.Status.Should().Be((int)status);
    }

    [Fact]
    public async Task Link_inexistente_e_404_com_status_para_o_sistema_tratar()
    {
        var d = new Dublê(_ => Json(HttpStatusCode.NotFound, "{}"));
        var ex = await FluentActions.Invoking(() => Criar(d).CancelarAsync("lnk_x", default)).Should().ThrowAsync<ProvedorDePagamentoException>();
        ex.Which.Status.Should().Be(404);
        ex.Which.Message.Should().Be("Link ou pagamento não encontrado na Asaas");
    }

    [Fact]
    public async Task Sem_chave_nao_chama_a_asaas()
    {
        var d = new Dublê(_ => Json(HttpStatusCode.OK, "{}"));
        await FluentActions.Invoking(() => Criar(d, chave: null).TestarConexaoAsync(default)).Should().ThrowAsync<ProvedorDePagamentoException>();
        d.Pedidos.Should().BeEmpty();
    }
}
