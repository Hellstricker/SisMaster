using System.Net;
using System.Text;
using FluentAssertions;
using SisMaster.WebApps.WebApi.Application.Logs;
using Xunit;

namespace SisMaster.WebApps.Tests.Domain;

public class RegistradorDeChamadasTests
{
    private sealed class Interno(Func<HttpRequestMessage, HttpResponseMessage> responder) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage r, CancellationToken ct) => Task.FromResult(responder(r));
    }

    private sealed class Falha(Exception ex) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage r, CancellationToken ct) => throw ex;
    }

    private static (HttpClient Cliente, FilaDeChamadas Fila) Montar(HttpMessageHandler interno, string provedor = "Rede", bool habilitado = true)
    {
        var fila = new FilaDeChamadas();
        return (new HttpClient(new RegistradorDeChamadas(provedor, fila, habilitado) { InnerHandler = interno }), fila);
    }

    private static ChamadaRegistrada Unica(FilaDeChamadas fila)
    {
        fila.Leitor.TryRead(out var c).Should().BeTrue("a chamada deve ir para a fila");
        fila.Leitor.TryRead(out _).Should().BeFalse("só uma chamada foi feita");
        return c!;
    }

    private static HttpResponseMessage Json(HttpStatusCode status, string corpo) =>
        new(status) { Content = new StringContent(corpo, Encoding.UTF8, "application/json") };

    [Fact]
    public async Task Pedido_de_token_grava_o_endereco_e_esconde_o_segredo_e_o_token()
    {
        var (http, fila) = Montar(new Interno(_ => Json(HttpStatusCode.OK, "{\"access_token\":\"tokenzinho123\",\"expires_in\":1440}")));
        var dona = Guid.NewGuid();
        using var req = new HttpRequestMessage(HttpMethod.Post, "https://api.userede.com.br/redelabs/oauth2/token")
        {
            Content = new FormUrlEncodedContent([new KeyValuePair<string, string>("grant_type", "client_credentials")])
        };
        req.Headers.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Basic", Convert.ToBase64String(Encoding.UTF8.GetBytes("meu-id:segredo-do-cliente-123")));
        req.Options.Set(RegistradorDeChamadas.Associacao, dona);

        using var resposta = await http.SendAsync(req);
        (await resposta.Content.ReadAsStringAsync()).Should().Contain("tokenzinho123", "quem chamou continua recebendo a resposta inteira");

        var c = Unica(fila);
        c.Provedor.Should().Be("Rede");
        c.Operacao.Should().Be("Pedir token");
        c.Metodo.Should().Be("POST");
        c.Url.Should().Be("https://api.userede.com.br/redelabs/oauth2/token");
        c.StatusHttp.Should().Be(200);
        c.Sucesso.Should().BeTrue();
        c.AssociacaoId.Should().Be(dona);
        c.Requisicao.Should().Contain("Authorization: Basic ***").And.Contain("grant_type=client_credentials");
        c.Requisicao.Should().NotContain(Convert.ToBase64String(Encoding.UTF8.GetBytes("meu-id:segredo-do-cliente-123"))).And.NotContain("segredo-do-cliente-123");
        c.Resposta.Should().NotContain("tokenzinho123").And.Contain("expires_in");
    }

    [Fact]
    public async Task Recusa_do_provedor_grava_status_corpo_enviado_e_resposta_sem_dado_pessoal()
    {
        var (http, fila) = Montar(new Interno(_ => Json(HttpStatusCode.Unauthorized, "{\"message\":\"User is not authorized: explicit deny\"}")));
        using var req = new HttpRequestMessage(HttpMethod.Post, "https://payments-api.useredecloud.com.br/payment-link/v1/create")
        {
            Content = new StringContent("{\"amount\":80,\"description\":\"Taxa de Maria\",\"comments\":\"maria@exemplo.com.br CPF 123.456.789-09\"}", Encoding.UTF8, "application/json")
        };
        req.Headers.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", "abc.def.ghi");
        req.Headers.Add("Company-number", "1234567");

        using var resposta = await http.SendAsync(req);
        resposta.StatusCode.Should().Be(HttpStatusCode.Unauthorized);

        var c = Unica(fila);
        c.Operacao.Should().Be("Criar link");
        c.StatusHttp.Should().Be(401);
        c.Sucesso.Should().BeFalse();
        c.Requisicao.Should().Contain("Authorization: Bearer ***").And.Contain("Company-number: 1234567").And.Contain("\"amount\":80")
            .And.NotContain("abc.def.ghi").And.NotContain("maria@exemplo.com.br").And.NotContain("123.456.789-09");
        c.Resposta.Should().Contain("explicit deny");
    }

    [Fact]
    public async Task Falha_sem_resposta_e_gravada_e_o_erro_segue_para_quem_chamou()
    {
        var (http, fila) = Montar(new Falha(new HttpRequestException("Connection refused")), "Stone");
        var act = () => http.GetAsync("https://api.pagar.me/core/v5/paymentlinks/pl_123");
        await act.Should().ThrowAsync<HttpRequestException>();

        var c = Unica(fila);
        c.Provedor.Should().Be("Stone");
        c.Operacao.Should().Be("Consultar link");
        c.StatusHttp.Should().BeNull();
        c.Sucesso.Should().BeFalse();
        c.Resposta.Should().Contain("sem resposta").And.Contain("HttpRequestException");
    }

    [Fact]
    public async Task Desligado_nao_grava_nada()
    {
        var (http, fila) = Montar(new Interno(_ => Json(HttpStatusCode.OK, "{}")), habilitado: false);
        using var resposta = await http.GetAsync("https://payments-api.useredecloud.com.br/payment-link/v1/details/abc");
        fila.Leitor.TryRead(out _).Should().BeFalse();
    }

    [Theory]
    [InlineData("Rede", "POST", "https://api.userede.com.br/redelabs/oauth2/token", "Pedir token")]
    [InlineData("Rede", "POST", "https://payments-api.useredecloud.com.br/payment-link/v1/create", "Criar link")]
    [InlineData("Rede", "GET", "https://payments-api.useredecloud.com.br/payment-link/v1/details/33j36w0", "Consultar link")]
    [InlineData("Rede", "PATCH", "https://payments-api.useredecloud.com.br/payment-link/v1/cancel/33j36w0", "Cancelar link")]
    [InlineData("Stone", "POST", "https://api.pagar.me/core/v5/paymentlinks", "Criar link")]
    [InlineData("Stone", "GET", "https://api.pagar.me/core/v5/paymentlinks/pl_1", "Consultar link")]
    [InlineData("Stone", "GET", "https://api.pagar.me/core/v5/paymentlinks?page=1&size=1", "Testar conexão")]
    [InlineData("Stone", "PATCH", "https://api.pagar.me/core/v5/paymentlinks/pl_1/cancel", "Cancelar link")]
    public void Operacao_e_deduzida_do_metodo_e_do_caminho(string provedor, string metodo, string url, string esperado) =>
        RegistradorDeChamadas.Operacao(provedor, new HttpMethod(metodo), new Uri(url)).Should().Be(esperado);
}
