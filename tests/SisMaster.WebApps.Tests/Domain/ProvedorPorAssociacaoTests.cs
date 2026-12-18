using System.Net;
using System.Security.Cryptography;
using System.Text;
using FluentAssertions;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using SisMaster.Core.DomainObjects;
using SisMaster.WebApps.WebApi.Application.Mailing;
using SisMaster.WebApps.WebApi.Application.Pagamentos;
using SisMaster.WebApps.WebApi.Domain.Participantes;
using SisMaster.WebApps.WebApi.Domain.Pagamentos;
using Xunit;

namespace SisMaster.WebApps.Tests.Domain;

/// <summary>Credenciais de pagamento por associação: o adaptador certo com o ambiente certo, o teste de conexão e o token da Rede de cada conta.</summary>
public class ProvedorPorAssociacaoTests
{
    private sealed class Dublê(Func<HttpRequestMessage, HttpResponseMessage> responder) : HttpMessageHandler, IHttpClientFactory
    {
        public List<(HttpMethod Metodo, string Url)> Pedidos { get; } = [];

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage req, CancellationToken ct)
        {
            lock (Pedidos) Pedidos.Add((req.Method, req.RequestUri!.ToString()));
            return Task.FromResult(responder(req));
        }

        public HttpClient CreateClient(string name) => new(this);
    }

    private static HttpResponseMessage Json(HttpStatusCode status, string corpo) =>
        new(status) { Content = new StringContent(corpo, Encoding.UTF8, "application/json") };

    // O banco não entra em Montar: só a configuração, o cliente HTTP e o log.
    private static ProvedoresDePagamento Provedores(Dublê d, string? provedorDoAmbiente = null) =>
        new(new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?> { ["Pagamentos:Provedor"] = provedorDoAmbiente }).Build(),
            d, NullLoggerFactory.Instance, null!, new ProtetorDeSegredos(Convert.ToBase64String(RandomNumberGenerator.GetBytes(32))));

    private static string Rede(string? clientId = null) => ProvedoresDePagamento.Serializar(new CredenciaisDaRede(clientId ?? $"cliente-{Guid.NewGuid():N}", "segredo", "123"));
    private static string Stone(string chave) => ProvedoresDePagamento.Serializar(new CredenciaisDaStone(chave, "ABABAS"));

    [Theory]
    [InlineData(false, "https://sdx-api.pagar.me/")]
    [InlineData(true, "https://api.pagar.me/")]
    public async Task Stone_usa_o_simulador_ou_a_producao_conforme_a_conta(bool producao, string inicioDaUrl)
    {
        var d = new Dublê(_ => Json(HttpStatusCode.OK, "{}"));
        var p = Provedores(d).Montar("Stone", Stone(producao ? "sk_abc123456789" : "sk_test_" + "abc123456789"), producao);

        await p.TestarConexaoAsync(CancellationToken.None);

        d.Pedidos.Should().ContainSingle(x => x.Metodo == HttpMethod.Get && x.Url.StartsWith(inicioDaUrl) && x.Url.Contains("/paymentlinks"));
    }

    [Fact]
    public async Task Stone_com_chave_recusada_diz_que_a_conta_nao_foi_aceita()
    {
        var p = Provedores(new Dublê(_ => Json(HttpStatusCode.Unauthorized, "{}"))).Montar("Stone", Stone("sk_test_" + "errada1234"), false);

        var teste = () => p.TestarConexaoAsync(CancellationToken.None);

        (await teste.Should().ThrowAsync<ProvedorDePagamentoException>()).WithMessage("*credenciais desta conta*");
    }

    [Theory]
    [InlineData(false, "rl7-sandbox-api.useredecloud.com.br")]
    [InlineData(true, "api.userede.com.br")]
    public async Task Rede_pede_o_token_no_ambiente_da_conta(bool producao, string host)
    {
        var d = new Dublê(_ => Json(HttpStatusCode.OK, """{"access_token":"t","expires_in":1440}"""));
        var p = Provedores(d).Montar("Rede", Rede(), producao);

        await p.TestarConexaoAsync(CancellationToken.None);

        d.Pedidos.Should().ContainSingle().Which.Url.Should().Contain(host);
    }

    [Fact]
    public async Task Rede_guarda_um_token_por_conta_e_nao_mistura_associacoes()
    {
        var d = new Dublê(_ => Json(HttpStatusCode.OK, """{"access_token":"t","expires_in":1440,"paymentLinkId":"x","url":"https://r/x","Order":{"status":"CREATED"}}"""));
        var provedores = Provedores(d);
        var contaA = Rede(); var contaB = Rede();
        var tokens = () => d.Pedidos.Count(x => x.Url.Contains("oauth2/token"));

        await provedores.Montar("Rede", contaA, false).ConsultarAsync("link-1", CancellationToken.None);
        await provedores.Montar("Rede", contaA, false).ConsultarAsync("link-2", CancellationToken.None);
        tokens().Should().Be(1, "a mesma conta reaproveita o token");

        await provedores.Montar("Rede", contaB, false).ConsultarAsync("link-3", CancellationToken.None);
        tokens().Should().Be(2, "outra conta pede o próprio token, em vez de usar o da primeira");
    }

    [Fact]
    public async Task Rede_com_credenciais_recusadas_falha_no_teste_de_conexao()
    {
        var p = Provedores(new Dublê(_ => Json(HttpStatusCode.Unauthorized, "{}"))).Montar("Rede", Rede(), false);

        var teste = () => p.TestarConexaoAsync(CancellationToken.None);

        (await teste.Should().ThrowAsync<ProvedorDePagamentoException>()).WithMessage("*Client ID e o Client Secret*");
    }

    [Fact]
    public async Task Rede_incompleta_nao_esta_configurada_e_nao_chega_a_chamar_o_provedor()
    {
        var d = new Dublê(_ => Json(HttpStatusCode.OK, "{}"));
        var p = Provedores(d).Montar("Rede", ProvedoresDePagamento.Serializar(new CredenciaisDaRede("id", null, "123")), false);

        p.Configurado.Should().BeFalse();
        var teste = () => p.TestarConexaoAsync(CancellationToken.None);
        await teste.Should().ThrowAsync<ProvedorDePagamentoException>();
        d.Pedidos.Should().BeEmpty();
    }

    [Fact]
    public void Provedor_desconhecido_e_recusado()
    {
        var montar = () => Provedores(new Dublê(_ => Json(HttpStatusCode.OK, "{}"))).Montar("MercadoPago", "{}", false);
        montar.Should().Throw<DomainException>();
    }

    [Theory]
    [InlineData("Falso", true)]
    [InlineData("falso", true)]
    [InlineData("Rede", false)]
    [InlineData("", false)]
    [InlineData(null, false)]
    public void Provedor_de_mentira_so_liga_quando_o_ambiente_pede(string? valor, bool ligado) =>
        Provedores(new Dublê(_ => Json(HttpStatusCode.OK, "{}")), valor).FalsoDoAmbiente.Should().Be(ligado);

    [Theory]
    [InlineData("rede", "Rede")]
    [InlineData(" STONE ", "Stone")]
    [InlineData("Falso", null)]   // o provedor de mentira não é uma escolha da associação
    [InlineData("MercadoPago", null)]
    [InlineData(null, null)]
    public void So_rede_e_stone_sao_escolhas_da_associacao(string? nome, string? esperado) =>
        ProvedoresDePagamento.NomeCanonico(nome).Should().Be(esperado);

    [Theory]
    [InlineData("sk_" + "test_abcdefgh12345678", "••••5678")]
    [InlineData("curto", "••••")]
    [InlineData("", null)]
    [InlineData(null, null)]
    public void Dica_mostra_so_os_ultimos_caracteres(string? segredo, string? esperado) => PagamentosDaAssociacaoServico.Dica(segredo).Should().Be(esperado);

    [Fact]
    public void Segredo_de_pagamento_de_uma_associacao_nao_abre_em_outra_nem_em_outro_provedor()
    {
        var protetor = new ProtetorDeSegredos(Convert.ToBase64String(RandomNumberGenerator.GetBytes(32)));
        var a = Guid.NewGuid(); var b = Guid.NewGuid();
        var guardado = protetor.Proteger(Rede(), ProvedoresDePagamento.Contexto(a, "Rede"));

        protetor.Revelar(guardado, ProvedoresDePagamento.Contexto(a, "Rede")).Should().Contain("segredo");
        var outraAssociacao = () => protetor.Revelar(guardado, ProvedoresDePagamento.Contexto(b, "Rede"));
        outraAssociacao.Should().Throw<DomainException>();
        var outroProvedor = () => protetor.Revelar(guardado, ProvedoresDePagamento.Contexto(a, "Stone"));
        outroProvedor.Should().Throw<DomainException>();
    }

    [Fact]
    public void Cobranca_sem_associacao_e_recusada()
    {
        var criar = () => new CobrancaOnline(Guid.Empty, "Rede", false, [(Guid.NewGuid(), TipoPagamento.Taxa, 10m)], 1, FormasDePagamento.Pix, "Taxa",
            new DateOnly(2027, 1, 20), null, false, new DateTime(2027, 1, 10, 12, 0, 0, DateTimeKind.Utc));
        criar.Should().Throw<DomainException>().WithMessage("*Associação*");
    }
}

public class FalhaDeRedeTests
{
    [Fact]
    public void Tempo_esgotado_diz_que_o_provedor_nao_respondeu()
        => Assert.Contains("não respondeu a tempo", FalhaDeRede.Mensagem("Rede", new TaskCanceledException("x", new TimeoutException())));

    [Fact]
    public void Certificado_ou_TLS_tem_mensagem_propria()
        => Assert.Contains("certificado ou TLS", FalhaDeRede.Mensagem("Rede", new HttpRequestException("x", new System.Security.Authentication.AuthenticationException("y"))));

    [Fact]
    public void Endereco_nao_encontrado_diz_que_e_DNS()
        => Assert.Contains("DNS", FalhaDeRede.Mensagem("Stone", new HttpRequestException("x", new System.Net.Sockets.SocketException((int)System.Net.Sockets.SocketError.HostNotFound))));

    [Fact]
    public void Conexao_recusada_diz_que_foi_recusada_ou_bloqueada()
        => Assert.Contains("recusada ou bloqueada", FalhaDeRede.Mensagem("Rede", new HttpRequestException("x", new System.Net.Sockets.SocketException((int)System.Net.Sockets.SocketError.ConnectionRefused))));

    [Fact]
    public void Outro_erro_mantem_a_mensagem_generica()
        => Assert.Equal("Não foi possível falar com a Rede agora. Tente de novo em instantes.", FalhaDeRede.Mensagem("Rede", new HttpRequestException("x")));
}

public class DiagnosticoDeConexaoTests
{
    private sealed class Capta : Microsoft.Extensions.Logging.ILogger
    {
        public readonly List<string> Linhas = [];
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
        public bool IsEnabled(Microsoft.Extensions.Logging.LogLevel nivel) => true;
        public void Log<TState>(Microsoft.Extensions.Logging.LogLevel nivel, Microsoft.Extensions.Logging.EventId id, TState estado, Exception? ex, Func<TState, Exception?, string> formatador) => Linhas.Add(formatador(estado, ex));
    }

    [Fact]
    public async Task Porta_fechada_grava_as_etapas_e_nao_lanca()
    {
        var log = new Capta();
        await DiagnosticoDeConexao.ExecutarAsync(new Uri("https://localhost:1/x"), log);
        var linha = Assert.Single(log.Linhas);
        Assert.Contains("DNS:", linha);
        Assert.Contains("TCP ", linha);
        Assert.DoesNotContain("TLS ", linha);   // sem TCP conectado, não chega ao TLS
    }

    [Fact]
    public async Task Host_que_nao_existe_para_no_DNS()
    {
        var log = new Capta();
        await DiagnosticoDeConexao.ExecutarAsync(new Uri("https://host-que-nao-existe.invalid/"), log);
        Assert.Contains("DNS: falhou", Assert.Single(log.Linhas));
    }
}

public class AmbienteDoPagamentoTests
{
    [Fact]
    public void A_associacao_guarda_o_ambiente_junto_do_provedor_e_sem_provedor_volta_para_o_simulador()
    {
        var a = new SisMaster.WebApps.WebApi.Domain.Associacao.Associacao("ABABAS", "ABABAS", "BA");
        a.DefinirProvedorDePagamento("Rede", true);
        a.PagamentoOnlineProvedor.Should().Be("Rede");
        a.PagamentoOnlineProducao.Should().BeTrue();
        a.DefinirProvedorDePagamento(null, true);
        a.PagamentoOnlineProvedor.Should().BeNull();
        a.PagamentoOnlineProducao.Should().BeFalse("sem provedor não há ambiente em uso");
    }

    [Fact]
    public void A_cobranca_guarda_o_ambiente_em_que_nasceu()
    {
        var item = new[] { (Guid.NewGuid(), TipoPagamento.Taxa, 50m) };
        new CobrancaOnline(Guid.NewGuid(), "Rede", true, item, 1, FormasDePagamento.Pix, "Taxa", new DateOnly(2027, 1, 20), null, false, DateTime.UtcNow).Producao.Should().BeTrue();
        new CobrancaOnline(Guid.NewGuid(), "Rede", false, item, 1, FormasDePagamento.Pix, "Taxa", new DateOnly(2027, 1, 20), null, false, DateTime.UtcNow).Producao.Should().BeFalse();
    }
}
