using FluentAssertions;
using SisMaster.WebApps.WebApi.Application.Pagamentos;
using Xunit;

namespace SisMaster.WebApps.Tests.Domain;

/// <summary>Webhook da Asaas: token em tempo constante e leitura do aviso (o aviso só dispara a consulta, então só o evento e a referência da cobrança importam).</summary>
public class WebhookDaAsaasServicoTests
{
    [Fact]
    public void Token_gerado_tem_48_caracteres_e_nao_se_repete()
    {
        var a = WebhookDaAsaasServico.GerarToken();
        a.Should().HaveLength(48).And.MatchRegex("^[0-9a-f]{48}$");
        WebhookDaAsaasServico.GerarToken().Should().NotBe(a);
    }

    [Theory]
    [InlineData("abc", "abc", true)]
    [InlineData("abc", "abd", false)]
    [InlineData("abc", "abcd", false)]
    [InlineData("", "abc", false)]
    [InlineData(null, "abc", false)]
    [InlineData("abc", null, false)]
    [InlineData(null, null, false)]
    public void Token_so_confere_quando_igual_e_nao_vazio(string? recebido, string? esperado, bool confere) =>
        WebhookDaAsaasServico.TokenConfere(recebido, esperado).Should().Be(confere);

    [Fact]
    public void Le_o_evento_a_referencia_e_o_link_do_pagamento()
    {
        WebhookDaAsaasServico.TentarLerAviso("""{"id":"evt_1","event":"PAYMENT_CONFIRMED","novoCampo":{"x":1},"payment":{"id":"pay_42","status":"CONFIRMED","value":10.5,"externalReference":"abc-123","paymentLink":"lnk_9","installment":"ins_1","installmentNumber":2}}""",
            out var evento, out var referencia, out var link).Should().BeTrue();
        evento.Should().Be("PAYMENT_CONFIRMED");
        referencia.Should().Be("abc-123");
        link.Should().Be("lnk_9");
    }

    [Fact]
    public void Basta_a_referencia_ou_o_link()
    {
        WebhookDaAsaasServico.TentarLerAviso("""{"event":"PAYMENT_REFUNDED","payment":{"externalReference":"abc"}}""", out _, out var r1, out var l1).Should().BeTrue();
        (r1, l1).Should().Be(("abc", ""));
        WebhookDaAsaasServico.TentarLerAviso("""{"event":"PAYMENT_REFUNDED","payment":{"paymentLink":"lnk_1"}}""", out _, out var r2, out var l2).Should().BeTrue();
        (r2, l2).Should().Be(("", "lnk_1"));
    }

    [Theory]
    [InlineData("")]
    [InlineData("não é json")]
    [InlineData("[]")]
    [InlineData("""{"event":"PAYMENT_RECEIVED"}""")]
    [InlineData("""{"payment":{"externalReference":"abc"}}""")]
    [InlineData("""{"event":"PAYMENT_RECEIVED","payment":{"id":"pay_1"}}""")]
    [InlineData("""{"event":"PAYMENT_RECEIVED","payment":{"externalReference":42}}""")]
    public void Aviso_malformado_ou_sem_referencia_nem_link_e_ignorado(string corpo) =>
        WebhookDaAsaasServico.TentarLerAviso(corpo, out _, out _, out _).Should().BeFalse();
}
