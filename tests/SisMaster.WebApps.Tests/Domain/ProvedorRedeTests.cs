using System.Net;
using System.Text;
using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using SisMaster.WebApps.WebApi.Application.Pagamentos;
using SisMaster.WebApps.WebApi.Domain.Pagamentos;
using Xunit;

namespace SisMaster.WebApps.Tests.Domain;

/// <summary>Mensagens de falha do adaptador da Rede: cada motivo diz à diretoria o que aconteceu e quem resolve (resposta simulada, sem falar com a Rede).</summary>
public class ProvedorRedeTests
{
    private sealed class Dublê(Func<HttpRequestMessage, HttpResponseMessage> responder) : HttpMessageHandler, IHttpClientFactory
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage req, CancellationToken ct) => Task.FromResult(responder(req));
        public HttpClient CreateClient(string name) => new(this);
    }

    private static HttpResponseMessage Json(HttpStatusCode status, string corpo) =>
        new(status) { Content = new StringContent(corpo, Encoding.UTF8, "application/json") };

    // O token fica em cache estático por (url, id, secret): cada teste usa um Client ID só seu.
    private static ProvedorRede Criar(Dublê d, string clientId) =>
        new(d, Options.Create(new OpcoesDaRede { ClientId = clientId, ClientSecret = "segredo-de-teste", CompanyNumber = "123", BaseUrl = OpcoesDaRede.BaseUrlDeProducao, TokenUrl = OpcoesDaRede.TokenUrlDeProducao }),
            NullLogger<ProvedorRede>.Instance);

    private static PedidoDeLink Pedido() =>
        new(150m, new DateOnly(2027, 1, 20), 1, FormasDePagamento.Cartao | FormasDePagamento.Pix, "Taxa de inscrição — Torneio", null, "u");

    private static bool EhToken(HttpRequestMessage r) => r.RequestUri!.AbsoluteUri.Contains("oauth2/token");

    [Fact]
    public async Task Token_recusado_diz_que_a_Rede_nao_aceitou_o_client_id_e_o_secret()
    {
        var p = Criar(new Dublê(_ => Json(HttpStatusCode.Unauthorized, "{}")), "rede-token-recusado");

        var erro = await Assert.ThrowsAsync<ProvedorDePagamentoException>(() => p.TestarConexaoAsync(default));

        erro.Message.Should().Contain("Client ID e o Client Secret").And.Contain("401").And.Contain("ambiente");
    }

    [Fact]
    public async Task Criar_link_com_explicit_deny_diz_que_o_produto_Link_de_pagamento_nao_esta_liberado()
    {
        var d = new Dublê(r => EhToken(r)
            ? Json(HttpStatusCode.OK, "{\"access_token\":\"tk\",\"expires_in\":1440}")
            : Json(HttpStatusCode.Unauthorized, "{\"message\":\"User is not authorized to access this resource with an explicit deny in an identity-based policy\"}"));
        var p = Criar(d, "rede-explicit-deny");

        var erro = await Assert.ThrowsAsync<ProvedorDePagamentoException>(() => p.CriarLinkAsync(Pedido(), default));

        erro.Message.Should().Contain("negou a permissão para criar links").And.Contain("Link de pagamento").And.Contain("liberação");
        erro.Message.Should().NotContain("credenciais desta conta", "a conta entrou; o que falta é permissão");
    }

    [Fact]
    public async Task Criar_link_com_403_sem_explicit_deny_pede_para_conferir_as_credenciais_de_producao()
    {
        var d = new Dublê(r => EhToken(r)
            ? Json(HttpStatusCode.OK, "{\"access_token\":\"tk\",\"expires_in\":1440}")
            : Json(HttpStatusCode.Forbidden, "{\"message\":\"Forbidden\"}"));
        var p = Criar(d, "rede-403");

        var erro = await Assert.ThrowsAsync<ProvedorDePagamentoException>(() => p.CriarLinkAsync(Pedido(), default));

        erro.Message.Should().Contain("403").And.Contain("produção");
    }

    [Fact]
    public async Task Erro_do_servidor_da_Rede_mostra_o_codigo()
    {
        var d = new Dublê(r => EhToken(r)
            ? Json(HttpStatusCode.OK, "{\"access_token\":\"tk\",\"expires_in\":1440}")
            : Json(HttpStatusCode.BadGateway, "{}"));
        var p = Criar(d, "rede-502");

        var erro = await Assert.ThrowsAsync<ProvedorDePagamentoException>(() => p.CriarLinkAsync(Pedido(), default));

        erro.Message.Should().Contain("502").And.Contain("Tente de novo");
    }

    [Theory]
    [InlineData("o provedor está fora do ar", "Não foi possível gerar o link de pagamento online. O provedor está fora do ar.")]
    [InlineData("A Rede negou a permissão.", "Não foi possível gerar o link de pagamento online. A Rede negou a permissão.")]
    public void Mensagem_da_falha_do_link_comeca_igual_e_termina_com_ponto(string motivo, string esperado) =>
        new SisMaster.WebApps.WebApi.Application.Services.LinkDePagamentoNaoGeradoException(motivo).Message.Should().Be(esperado);
}
