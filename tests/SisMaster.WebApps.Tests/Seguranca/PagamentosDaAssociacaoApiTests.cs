using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using FluentAssertions;
using Xunit;

namespace SisMaster.WebApps.Tests.Seguranca;

/// <summary>Provedor de pagamento por associação: credenciais criptografadas que nunca voltam, validações da Stone e escolha do provedor em uso.</summary>
[Collection(ColecaoApi.Nome)]
public class PagamentosDaAssociacaoApiTests
{
    private static readonly bool SemBanco = Environment.GetEnvironmentVariable("SISMASTER_TESTE_SEM_BANCO") == "1";
    private const string SegredoDeProducao = "segredo-de-" + "producao-4321";
    private const string SegredoDaRede = "segredo-da-rede-NAO-PODE-VOLTAR-9876";
    private const string ChaveDaStone = "sk_test_" + "chaveDeTesteDaStoneNaoPodeVoltar1234";
    private readonly ApiFactory _fabrica;

    public PagamentosDaAssociacaoApiTests(ApiFactory fabrica) => _fabrica = fabrica;

    private static async Task<(HttpStatusCode Status, string Corpo)> Chamar(HttpClient c, HttpMethod m, string url, object? corpo = null)
    {
        var req = new HttpRequestMessage(m, url);
        if (corpo is not null) req.Content = JsonContent.Create(corpo);
        var resp = await c.SendAsync(req);
        return (resp.StatusCode, await resp.Content.ReadAsStringAsync());
    }

    private static object Rede(bool producao = false) => new { producao, clientId = "cliente-da-rede-1234", clientSecret = SegredoDaRede, pv = "12345678" };
    private static object Stone(string chave = ChaveDaStone, bool producao = false, string? descritor = "ABABAS") => new { producao, chaveSecreta = chave, descritorNaFatura = descritor };

    private async Task<(HttpClient Admin, Guid Assoc)> NovaAssociacaoAsync(string nome)
    {
        var admin = _fabrica.ClienteCom(ApiFactory.Token("Administrador"));
        var e = await DadosDeTeste.CriarAsync(admin, nome);
        return (admin, e.AssociacaoId);
    }

    private static async Task<JsonElement> SituacaoAsync(HttpClient c, Guid assoc) =>
        JsonDocument.Parse((await Chamar(c, HttpMethod.Get, $"/api/associacoes/{assoc}/pagamentos")).Corpo).RootElement.Clone();

    /// <summary>O ambiente de um provedor na situação (cada provedor guarda o simulador e a produção separados).</summary>
    private static JsonElement DeAmb(JsonElement situacao, string provedor, bool producao) =>
        situacao.GetProperty("provedores").EnumerateArray().Single(p => p.GetProperty("provedor").GetString() == provedor)
            .GetProperty("ambientes").EnumerateArray().Single(a => a.GetProperty("producao").GetBoolean() == producao);

    private static JsonElement De(JsonElement situacao, string provedor) => DeAmb(situacao, provedor, false);

    [Fact]
    public async Task Sem_conta_a_associacao_so_tem_o_provedor_do_ambiente_de_teste()
    {
        if (SemBanco) return;
        var (admin, assoc) = await NovaAssociacaoAsync("PagInicial");
        var s = await SituacaoAsync(admin, assoc);

        s.GetProperty("protecaoDisponivel").GetBoolean().Should().BeTrue();
        s.GetProperty("ambienteDeTestes").GetBoolean().Should().BeTrue();
        s.GetProperty("provedorEscolhido").ValueKind.Should().Be(JsonValueKind.Null);
        s.GetProperty("provedorEmUso").GetString().Should().Be("Falso");
        De(s, "Rede").GetProperty("salvo").GetBoolean().Should().BeFalse();
        De(s, "Stone").GetProperty("salvo").GetBoolean().Should().BeFalse();
    }

    [Fact]
    public async Task Credenciais_ficam_guardadas_mas_nunca_voltam_na_resposta()
    {
        if (SemBanco) return;
        var (admin, assoc) = await NovaAssociacaoAsync("PagSegredo");
        (await Chamar(admin, HttpMethod.Put, $"/api/associacoes/{assoc}/pagamentos/provedores/Rede", Rede())).Status.Should().Be(HttpStatusCode.NoContent);
        (await Chamar(admin, HttpMethod.Put, $"/api/associacoes/{assoc}/pagamentos/provedores/Stone", Stone())).Status.Should().Be(HttpStatusCode.NoContent);

        var bruto = (await Chamar(admin, HttpMethod.Get, $"/api/associacoes/{assoc}/pagamentos")).Corpo;
        bruto.Should().NotContain(SegredoDaRede).And.NotContain(ChaveDaStone).And.NotContain("chaveDeTesteDaStone");
        var s = JsonDocument.Parse(bruto).RootElement;
        var rede = De(s, "Rede");
        rede.GetProperty("salvo").GetBoolean().Should().BeTrue();
        rede.GetProperty("pv").GetString().Should().Be("12345678");
        rede.GetProperty("clientSecret").GetString().Should().StartWith("••••");
        rede.GetProperty("testeOk").ValueKind.Should().Be(JsonValueKind.Null, "credenciais novas ainda não foram testadas");
        De(s, "Stone").GetProperty("descritorNaFatura").GetString().Should().Be("ABABAS");
    }

    [Fact]
    public async Task Salvar_sem_repetir_o_segredo_mantem_o_que_ja_estava_guardado()
    {
        if (SemBanco) return;
        var (admin, assoc) = await NovaAssociacaoAsync("PagMantem");
        (await Chamar(admin, HttpMethod.Put, $"/api/associacoes/{assoc}/pagamentos/provedores/Rede", Rede())).Status.Should().Be(HttpStatusCode.NoContent);
        // só o PV muda: client id e secret em branco = manter
        (await Chamar(admin, HttpMethod.Put, $"/api/associacoes/{assoc}/pagamentos/provedores/Rede", new { producao = false, pv = "87654321" })).Status.Should().Be(HttpStatusCode.NoContent);
        var rede = De(await SituacaoAsync(admin, assoc), "Rede");
        rede.GetProperty("pv").GetString().Should().Be("87654321");
        rede.GetProperty("clientSecret").GetString().Should().EndWith("9876");

        // primeira vez sem os segredos: erro claro
        var (outra, a2) = await NovaAssociacaoAsync("PagVazia");
        var r = await Chamar(outra, HttpMethod.Put, $"/api/associacoes/{a2}/pagamentos/provedores/Rede", new { producao = false, pv = "1" });
        r.Status.Should().Be(HttpStatusCode.BadRequest);
        r.Corpo.Should().Contain("Client ID");
    }

    [Fact]
    public async Task Chave_da_stone_precisa_combinar_com_o_ambiente()
    {
        if (SemBanco) return;
        var (admin, assoc) = await NovaAssociacaoAsync("PagStone");
        var url = $"/api/associacoes/{assoc}/pagamentos/provedores/Stone";

        var testeEmProducao = await Chamar(admin, HttpMethod.Put, url, Stone(producao: true));
        testeEmProducao.Status.Should().Be(HttpStatusCode.BadRequest);
        testeEmProducao.Corpo.Should().Contain("chave de teste");

        var producaoNoSimulador = await Chamar(admin, HttpMethod.Put, url, Stone("sk_chaveDeProducao1234567890", producao: false));
        producaoNoSimulador.Status.Should().Be(HttpStatusCode.BadRequest);
        producaoNoSimulador.Corpo.Should().Contain("chave de produção");

        (await Chamar(admin, HttpMethod.Put, url, Stone("pk_chavePublica1234567890"))).Status.Should().Be(HttpStatusCode.BadRequest);
        (await Chamar(admin, HttpMethod.Put, url, Stone(descritor: "TEXTO MUITO LONGO NA FATURA"))).Status.Should().Be(HttpStatusCode.BadRequest);
        (await Chamar(admin, HttpMethod.Put, url, Stone("sk_chaveDeProducao1234567890", producao: true))).Status.Should().Be(HttpStatusCode.NoContent);
    }

    [Fact]
    public async Task Provedor_em_uso_exige_conta_salva_e_pode_ser_trocado_ou_desligado()
    {
        if (SemBanco) return;
        var (admin, assoc) = await NovaAssociacaoAsync("PagEmUso");
        var emUso = $"/api/associacoes/{assoc}/pagamentos/provedor-em-uso";

        (await Chamar(admin, HttpMethod.Put, emUso, new { provedor = "Rede" })).Status.Should().Be(HttpStatusCode.BadRequest);   // sem conta
        (await Chamar(admin, HttpMethod.Put, emUso, new { provedor = "MercadoPago" })).Status.Should().Be(HttpStatusCode.BadRequest);

        await Chamar(admin, HttpMethod.Put, $"/api/associacoes/{assoc}/pagamentos/provedores/Rede", Rede());
        await Chamar(admin, HttpMethod.Put, $"/api/associacoes/{assoc}/pagamentos/provedores/Stone", Stone());

        (await Chamar(admin, HttpMethod.Put, emUso, new { provedor = "Rede" })).Status.Should().Be(HttpStatusCode.OK);
        (await SituacaoAsync(admin, assoc)).GetProperty("provedorEmUso").GetString().Should().Be("Rede");
        (await Chamar(admin, HttpMethod.Put, emUso, new { provedor = "Stone" })).Status.Should().Be(HttpStatusCode.OK);
        var s = await SituacaoAsync(admin, assoc);
        s.GetProperty("provedorEmUso").GetString().Should().Be("Stone");
        De(s, "Rede").GetProperty("salvo").GetBoolean().Should().BeTrue("trocar o provedor em uso não apaga a conta do anterior");

        // pagamento online desta associação passa a mostrar o provedor dela
        var cfg = JsonDocument.Parse((await Chamar(admin, HttpMethod.Get, $"/api/associacoes/{assoc}/pagamento-online")).Corpo).RootElement;
        cfg.GetProperty("provedor").GetString().Should().Be("Stone");
    }

[Fact]
    public async Task Simulador_e_producao_ficam_guardados_juntos_e_o_ambiente_em_uso_alterna()
    {
        if (SemBanco) return;
        var (admin, assoc) = await NovaAssociacaoAsync("PagAmbientes");
        var baseUrl = $"/api/associacoes/{assoc}/pagamentos";

        // Sem conta de produção, não dá para usar a produção.
        await Chamar(admin, HttpMethod.Put, $"{baseUrl}/provedores/Rede", Rede(producao: false));
        (await Chamar(admin, HttpMethod.Put, $"{baseUrl}/provedor-em-uso", new { provedor = "Rede", producao = true })).Status.Should().Be(HttpStatusCode.BadRequest);
        (await Chamar(admin, HttpMethod.Post, $"{baseUrl}/provedores/Rede/testar?producao=true")).Status.Should().Be(HttpStatusCode.BadRequest);

        // Com as duas guardadas, cada ambiente tem as próprias chaves e a troca não apaga nenhuma.
        await Chamar(admin, HttpMethod.Put, $"{baseUrl}/provedores/Rede", new { producao = true, clientId = "cliente-de-producao-5678", clientSecret = SegredoDeProducao, pv = "99999999" });
        var s = await SituacaoAsync(admin, assoc);
        DeAmb(s, "Rede", false).GetProperty("pv").GetString().Should().Be("12345678");
        DeAmb(s, "Rede", true).GetProperty("pv").GetString().Should().Be("99999999");
        DeAmb(s, "Rede", true).GetProperty("clientSecret").GetString().Should().EndWith("4321");

        (await Chamar(admin, HttpMethod.Put, $"{baseUrl}/provedor-em-uso", new { provedor = "Rede", producao = false })).Status.Should().Be(HttpStatusCode.OK);
        s = await SituacaoAsync(admin, assoc);
        s.GetProperty("provedorEmUso").GetString().Should().Be("Rede");
        s.GetProperty("producaoEmUso").GetBoolean().Should().BeFalse();

        (await Chamar(admin, HttpMethod.Put, $"{baseUrl}/provedor-em-uso", new { provedor = "Rede", producao = true })).Status.Should().Be(HttpStatusCode.OK);
        s = await SituacaoAsync(admin, assoc);
        s.GetProperty("producaoEmUso").GetBoolean().Should().BeTrue();
        s.GetProperty("producaoEscolhida").GetBoolean().Should().BeTrue();
        DeAmb(s, "Rede", false).GetProperty("salvo").GetBoolean().Should().BeTrue("o simulador continua guardado depois de ligar a produção");

        // Desligar tudo volta o ambiente para o simulador e não apaga nada.
        (await Chamar(admin, HttpMethod.Put, $"{baseUrl}/provedor-em-uso", new { provedor = (string?)null })).Status.Should().Be(HttpStatusCode.OK);
        s = await SituacaoAsync(admin, assoc);
        s.GetProperty("producaoEscolhida").GetBoolean().Should().BeFalse();
        DeAmb(s, "Rede", true).GetProperty("salvo").GetBoolean().Should().BeTrue();

        // Cancelar os links abertos de um ambiente sem links não falha.
        var cancelar = JsonDocument.Parse((await Chamar(admin, HttpMethod.Post, $"{baseUrl}/provedores/Rede/cancelar-links?producao=true")).Corpo).RootElement;
        cancelar.GetProperty("linksCancelados").GetInt32().Should().Be(0);
    }

    private const string ChaveDaAsaas = "$aact_hmlg_" + "chaveDoSandboxDaAsaasNaoPodeVoltar12345";

    [Fact]
    public async Task Asaas_valida_a_chave_por_ambiente_guarda_sem_devolver_e_o_token_do_webhook_nao_muda_com_a_chave()
    {
        if (SemBanco) return;
        var (admin, assoc) = await NovaAssociacaoAsync("PagAsaas");
        var url = $"/api/associacoes/{assoc}/pagamentos/provedores/Asaas";

        (await Chamar(admin, HttpMethod.Put, url, new { producao = false })).Status.Should().Be(HttpStatusCode.BadRequest);
        (await Chamar(admin, HttpMethod.Put, url, new { producao = false, chaveDeApi = "abc" })).Corpo.Should().Contain("$aact_");
        (await Chamar(admin, HttpMethod.Put, url, new { producao = true, chaveDeApi = ChaveDaAsaas })).Corpo.Should().Contain("sandbox");
        (await Chamar(admin, HttpMethod.Put, url, new { producao = false, chaveDeApi = "$aact_prod_" + "abcdefghijklmnop" })).Corpo.Should().Contain("produção");

        // Sem chave salva não há token para entregar.
        (await Chamar(admin, HttpMethod.Get, $"{url}/webhook?producao=false")).Status.Should().Be(HttpStatusCode.BadRequest);

        (await Chamar(admin, HttpMethod.Put, url, new { producao = false, chaveDeApi = ChaveDaAsaas })).Status.Should().Be(HttpStatusCode.NoContent);
        var situacao = await Chamar(admin, HttpMethod.Get, $"/api/associacoes/{assoc}/pagamentos");
        situacao.Corpo.Should().NotContain("chaveDoSandboxDaAsaasNaoPodeVoltar12345", "a chave nunca volta, só a dica");
        DeAmb(JsonDocument.Parse(situacao.Corpo).RootElement, "Asaas", false).GetProperty("chaveDeApi").GetString().Should().EndWith("2345").And.StartWith("••••");

        var dados = JsonDocument.Parse((await Chamar(admin, HttpMethod.Get, $"{url}/webhook?producao=false")).Corpo).RootElement;
        var token = dados.GetProperty("token").GetString()!;
        dados.GetProperty("url").GetString().Should().EndWith($"/api/webhooks/asaas/{assoc}");
        token.Should().HaveLength(48);

        // Trocar a chave de API não troca o token: os avisos já configurados no painel da Asaas continuam valendo.
        (await Chamar(admin, HttpMethod.Put, url, new { producao = false, chaveDeApi = "$aact_hmlg_" + "outraChaveDoSandboxDaAsaas987654321" })).Status.Should().Be(HttpStatusCode.NoContent);
        JsonDocument.Parse((await Chamar(admin, HttpMethod.Get, $"{url}/webhook?producao=false")).Corpo).RootElement.GetProperty("token").GetString().Should().Be(token);
    }

    [Fact]
    public async Task Webhook_da_asaas_so_aceita_o_token_da_propria_associacao()
    {
        if (SemBanco) return;
        var (admin, assoc) = await NovaAssociacaoAsync("PagAsaasHook");
        var (admin2, assoc2) = await NovaAssociacaoAsync("PagAsaasHook2");
        var url = $"/api/associacoes/{assoc}/pagamentos/provedores/Asaas";
        (await Chamar(admin, HttpMethod.Put, url, new { producao = false, chaveDeApi = ChaveDaAsaas })).Status.Should().Be(HttpStatusCode.NoContent);
        (await Chamar(admin2, HttpMethod.Put, $"/api/associacoes/{assoc2}/pagamentos/provedores/Asaas", new { producao = false, chaveDeApi = ChaveDaAsaas })).Status.Should().Be(HttpStatusCode.NoContent);
        var token = JsonDocument.Parse((await Chamar(admin, HttpMethod.Get, $"{url}/webhook?producao=false")).Corpo).RootElement.GetProperty("token").GetString()!;

        var aviso = """{"id":"evt_1","event":"PAYMENT_CONFIRMED","payment":{"id":"pay_1","externalReference":"00000000-0000-0000-0000-000000000001","paymentLink":"lnk_x","status":"CONFIRMED"}}""";
        async Task<HttpStatusCode> Enviar(Guid associacao, string? tokenEnviado)
        {
            var anonimo = _fabrica.ClienteCom(null);   // a Asaas não tem login
            var req = new HttpRequestMessage(HttpMethod.Post, $"/api/webhooks/asaas/{associacao}") { Content = new StringContent(aviso, System.Text.Encoding.UTF8, "application/json") };
            if (tokenEnviado is not null) req.Headers.Add("asaas-access-token", tokenEnviado);
            return (await anonimo.SendAsync(req)).StatusCode;
        }

        (await Enviar(assoc, token)).Should().Be(HttpStatusCode.OK, "o aviso de uma cobrança que o sistema não conhece é aceito e ignorado");
        (await Enviar(assoc, null)).Should().Be(HttpStatusCode.Unauthorized);
        (await Enviar(assoc, "token-errado")).Should().Be(HttpStatusCode.Unauthorized);
        (await Enviar(assoc2, token)).Should().Be(HttpStatusCode.Unauthorized, "o token de uma associação não vale em outra");
        (await Enviar(Guid.NewGuid(), token)).Should().Be(HttpStatusCode.Unauthorized, "quem erra não descobre se a associação existe");
    }

    [Fact]
    public async Task Outra_associacao_nao_ve_nem_altera_as_contas()
    {
        if (SemBanco) return;
        var (admin, assoc) = await NovaAssociacaoAsync("PagEscopo");
        await Chamar(admin, HttpMethod.Put, $"/api/associacoes/{assoc}/pagamentos/provedores/Rede", Rede());

        var alheio = _fabrica.ClienteCom(ApiFactory.Token("AdministradorDeAssociacao", Guid.NewGuid()));
        (await Chamar(alheio, HttpMethod.Get, $"/api/associacoes/{assoc}/pagamentos")).Status.Should().Be(HttpStatusCode.Forbidden);
        (await Chamar(alheio, HttpMethod.Put, $"/api/associacoes/{assoc}/pagamentos/provedores/Rede", Rede())).Status.Should().Be(HttpStatusCode.Forbidden);

        var anonimo = _fabrica.ClienteCom(null);
        (await Chamar(anonimo, HttpMethod.Get, $"/api/associacoes/{assoc}/pagamentos")).Status.Should().Be(HttpStatusCode.Unauthorized);
    }
}
