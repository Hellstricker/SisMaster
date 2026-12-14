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

/// <summary>Adaptador da Stone (link de pagamento Pagar.me v5): corpo enviado, autenticação, tradução de status e erros, com resposta simulada.</summary>
public class ProvedorStoneTests
{
    private sealed class Dublê(Func<HttpRequestMessage, HttpResponseMessage> responder) : HttpMessageHandler, IHttpClientFactory
    {
        public List<(HttpMethod Metodo, string Url, string? Autorizacao, string? Corpo)> Pedidos { get; } = [];

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage req, CancellationToken ct)
        {
            Pedidos.Add((req.Method, req.RequestUri!.ToString(), req.Headers.Authorization?.ToString(), req.Content is null ? null : await req.Content.ReadAsStringAsync(ct)));
            return responder(req);
        }

        public HttpClient CreateClient(string name) => new(this);
    }

    private static HttpResponseMessage Json(HttpStatusCode status, string corpo) =>
        new(status) { Content = new StringContent(corpo, Encoding.UTF8, "application/json") };

    private static ProvedorStone Criar(Dublê d, string? chave = "sk_test_abc") =>
        new(d, Options.Create(new OpcoesDaStone { ChaveSecreta = chave, BaseUrl = "https://sdx-api.pagar.me/core/v5" }), NullLogger<ProvedorStone>.Instance);

    private static PedidoDeLink Pedido(FormasDePagamento formas = FormasDePagamento.Cartao | FormasDePagamento.Pix, int parcelas = 3) =>
        new(150.55m, new DateOnly(2027, 1, 20), parcelas, formas, "Taxa de inscrição — Torneio de Verão 2027", "Observação", "u");

    [Fact]
    public void Sem_chave_nao_esta_configurado() => Criar(new Dublê(_ => Json(HttpStatusCode.OK, "{}")), chave: null).Configurado.Should().BeFalse();

    [Fact]
    public void Corpo_do_link_vai_em_centavos_com_parcelas_sem_juros_e_validade_ate_o_fim_do_dia()
    {
        var json = ProvedorStone.MontarCorpo(Pedido(), new OpcoesDaStone());
        using var doc = JsonDocument.Parse(json);
        var raiz = doc.RootElement;

        raiz.GetProperty("type").GetString().Should().Be("order");
        raiz.GetProperty("max_paid_sessions").GetInt32().Should().Be(1, "link de uso único");
        raiz.GetProperty("name").GetString()!.Length.Should().BeLessThanOrEqualTo(64);
        // 23:59:59 de 20/01/2027 na Bahia (UTC−3) = 02:59:59 de 21/01 em UTC
        raiz.GetProperty("expires_at").GetString().Should().Be("2027-01-21T02:59:59Z");

        var pagamento = raiz.GetProperty("payment_settings");
        pagamento.GetProperty("accepted_payment_methods").EnumerateArray().Select(x => x.GetString()).Should().Equal("credit_card", "pix");
        var parcelas = pagamento.GetProperty("credit_card_settings").GetProperty("installments").EnumerateArray().ToList();
        parcelas.Should().HaveCount(3);
        parcelas.Select(p => p.GetProperty("total").GetInt64()).Should().OnlyContain(t => t == 15055, "o total é o mesmo em todas as parcelas");
        pagamento.GetProperty("credit_card_settings").GetProperty("operation_type").GetString().Should().Be("auth_and_capture");
        pagamento.GetProperty("pix_settings").GetProperty("expires_in").GetInt32().Should().Be(86_400);

        var item = raiz.GetProperty("cart_settings").GetProperty("items")[0];
        item.GetProperty("amount").GetInt64().Should().Be(15055);
        item.GetProperty("default_quantity").GetInt32().Should().Be(1);
    }

    [Fact]
    public void So_pix_nao_leva_configuracao_de_cartao_e_so_cartao_nao_leva_pix()
    {
        using var soPix = JsonDocument.Parse(ProvedorStone.MontarCorpo(Pedido(FormasDePagamento.Pix, 1), new OpcoesDaStone()));
        soPix.RootElement.GetProperty("payment_settings").TryGetProperty("credit_card_settings", out _).Should().BeFalse();
        using var soCartao = JsonDocument.Parse(ProvedorStone.MontarCorpo(Pedido(FormasDePagamento.Cartao), new OpcoesDaStone { DescritorNaFatura = "ABABAS BASQUETE LONGO" }));
        var pagamento = soCartao.RootElement.GetProperty("payment_settings");
        pagamento.TryGetProperty("pix_settings", out _).Should().BeFalse();
        pagamento.GetProperty("statement_descriptor").GetString().Should().Be("ABABAS BASQUE", "o descritor tem no máximo 13 caracteres");
    }

    [Theory]
    [InlineData("active", 0, StatusDaCobranca.Criada)]
    [InlineData("building", 0, StatusDaCobranca.Criada)]
    [InlineData("cancelled", 0, StatusDaCobranca.Cancelada)]
    [InlineData("expired", 0, StatusDaCobranca.Expirada)]
    [InlineData("expired", 1, StatusDaCobranca.Paga)]      // o link de uso único fecha depois de pago
    [InlineData("active", 1, StatusDaCobranca.Paga)]
    [InlineData("algo-novo", 0, StatusDaCobranca.Criada)]
    [InlineData(null, 0, StatusDaCobranca.Criada)]
    public void Traduz_o_status_do_link(string? status, int pagos, StatusDaCobranca esperado) =>
        ProvedorStone.Traduzir(status, pagos).Should().Be(esperado);

    [Fact]
    public async Task Cria_o_link_com_autenticacao_basic_e_devolve_id_e_url()
    {
        var d = new Dublê(_ => Json(HttpStatusCode.OK, """{"id":"pl_123","url":"https://payment-link.pagar.me/pl_123","status":"active"}"""));
        var link = await Criar(d).CriarLinkAsync(Pedido(), default);

        link.IdExterno.Should().Be("pl_123");
        link.Url.Should().Be("https://payment-link.pagar.me/pl_123");
        var pedido = d.Pedidos.Single();
        pedido.Metodo.Should().Be(HttpMethod.Post);
        pedido.Url.Should().Be("https://sdx-api.pagar.me/core/v5/paymentlinks");
        pedido.Autorizacao.Should().Be("Basic " + Convert.ToBase64String(Encoding.UTF8.GetBytes("sk_test_abc:")));
    }

    [Fact]
    public async Task Resposta_sem_link_e_erro_claro()
    {
        var d = new Dublê(_ => Json(HttpStatusCode.OK, """{"status":"active"}"""));
        await FluentActions.Invoking(() => Criar(d).CriarLinkAsync(Pedido(), default)).Should().ThrowAsync<ProvedorDePagamentoException>();
    }

    [Fact]
    public async Task Consulta_marca_paga_quando_ha_pagamento_concluido()
    {
        var d = new Dublê(_ => Json(HttpStatusCode.OK, """{"id":"pl_1","status":"expired","total_paid_sessions":1,"max_paid_sessions":1}"""));
        var s = await Criar(d).ConsultarAsync("pl_1", default);
        s.Status.Should().Be(StatusDaCobranca.Paga);
        d.Pedidos.Single().Url.Should().EndWith("/paymentlinks/pl_1");
    }

    [Fact]
    public async Task Cancela_com_patch_no_caminho_cancel()
    {
        var d = new Dublê(_ => new HttpResponseMessage(HttpStatusCode.NoContent));
        await Criar(d).CancelarAsync("pl_9", default);
        var p = d.Pedidos.Single();
        p.Metodo.Method.Should().Be("PATCH");
        p.Url.Should().EndWith("/paymentlinks/pl_9/cancel");
    }

    [Theory]
    [InlineData(HttpStatusCode.BadRequest, """{"message":"The request is invalid.","errors":{"payment_settings":["invalido"]}}""", "A Stone recusou os dados do link: The request is invalid.")]
    [InlineData(HttpStatusCode.UnprocessableEntity, """{"errors":{"cart_settings.items[0].amount":["deve ser maior que zero"]}}""", "A Stone recusou os dados do link: cart_settings.items[0].amount: deve ser maior que zero")]
    [InlineData(HttpStatusCode.Unauthorized, "{}", "A Stone recusou as credenciais deste ambiente")]
    [InlineData(HttpStatusCode.NotFound, "{}", "Link não encontrado na Stone")]
    [InlineData(HttpStatusCode.InternalServerError, "", "A Stone não conseguiu atender agora. Tente de novo em instantes.")]
    public async Task Erros_viram_mensagem_segura_para_a_diretoria(HttpStatusCode status, string corpo, string mensagem)
    {
        var d = new Dublê(_ => Json(status, corpo));
        var ex = await FluentActions.Invoking(() => Criar(d).CriarLinkAsync(Pedido(), default)).Should().ThrowAsync<ProvedorDePagamentoException>();
        ex.Which.Message.Should().Be(mensagem);
    }

    [Fact]
    public async Task Sem_chave_nao_chama_a_stone()
    {
        var d = new Dublê(_ => Json(HttpStatusCode.OK, "{}"));
        await FluentActions.Invoking(() => Criar(d, chave: null).CriarLinkAsync(Pedido(), default)).Should().ThrowAsync<ProvedorDePagamentoException>();
        d.Pedidos.Should().BeEmpty();
    }
}
