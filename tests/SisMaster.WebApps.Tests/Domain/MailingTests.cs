using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using SisMaster.Core.DomainObjects;
using SisMaster.WebApps.WebApi.Application.Mailing;
using SisMaster.WebApps.WebApi.Domain.Mailing;
using SisMaster.WebApps.WebApi.Domain.Participantes;
using Xunit;

namespace SisMaster.WebApps.Tests.Domain;

/// <summary>Mailing da associação: chave criptografada, leitura do CSV, HTML do convite, regras da campanha e o cliente do Mailchimp (resposta simulada).</summary>
public class MailingTests
{
    private const string ChaveFalsa = "0123456789abcdef" + "0123456789abcdef" + "-us14";
    private static string ChaveMestra() => Convert.ToBase64String(RandomNumberGenerator.GetBytes(32));
    private static byte[] Csv(string texto, Encoding? codificacao = null) => (codificacao ?? new UTF8Encoding(false)).GetBytes(texto);

    // ---- chave criptografada ----

    [Fact]
    public void Segredo_protegido_nao_aparece_em_texto_e_volta_igual()
    {
        var p = new ProtetorDeSegredos(ChaveMestra());
        var protegido = p.Proteger(ChaveFalsa, "mailing:a");

        protegido.Should().StartWith("v1:").And.NotContain("us14").And.NotContain("0123456789abcdef");
        p.Revelar(protegido, "mailing:a").Should().Be(ChaveFalsa);
        p.Proteger("x", "mailing:a").Should().NotBe(p.Proteger("x", "mailing:a"), "cada proteção usa um nonce novo");
    }

    [Fact]
    public void Segredo_copiado_para_outra_associacao_ou_aberto_com_outra_chave_nao_abre()
    {
        var p = new ProtetorDeSegredos(ChaveMestra());
        var protegido = p.Proteger("segredo", "mailing:a");

        var contexto = () => p.Revelar(protegido, "mailing:b");
        contexto.Should().Throw<DomainException>();
        var outra = () => new ProtetorDeSegredos(ChaveMestra()).Revelar(protegido, "mailing:a");
        outra.Should().Throw<DomainException>();
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("nao-e-base64!!")]
    [InlineData("YWJj")] // Base64 válido, mas com 3 bytes
    public void Sem_chave_mestra_valida_nao_protege_nada(string? chave)
    {
        var p = new ProtetorDeSegredos(chave);
        p.Disponivel.Should().BeFalse();
        var acao = () => p.Proteger("x", "c");
        acao.Should().Throw<DomainException>().WithMessage("*SEGREDOS_CHAVE*");
    }

    // ---- chave do Mailchimp ----

    [Theory]
    [InlineData(ChaveFalsa, "us14")]
    [InlineData("  0123456789ABCDEF0123456789abcdef-US3 ", "us3")]
    public void Chave_do_mailchimp_traz_o_servidor(string chave, string servidor) =>
        ContaMailchimp.DaChave(chave)!.Servidor.Should().Be(servidor);

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("0123456789abcdef-us14")]
    [InlineData("0123456789abcdef0123456789abcdef")]
    [InlineData(ChaveFalsa + "; DROP")]
    public void Chave_fora_do_formato_e_recusada(string? chave) => ContaMailchimp.DaChave(chave).Should().BeNull();

    // ---- CSV ----

    [Fact]
    public void Csv_do_excel_com_ponto_e_virgula_e_acentos_em_windows_1252()
    {
        var bytes = Csv("Nome;E-mail\nJosé da Silva;JOSE@EXEMPLO.com.br\nMaria;maria@exemplo.com\n", Encoding.Latin1);
        var a = LeitorDeContatos.Ler(bytes);

        a.Validos.Select(v => v.Email).Should().Equal("jose@exemplo.com.br", "maria@exemplo.com");
        a.Validos[0].Nome.Should().Be("José da Silva");
        a.TotalDeLinhas.Should().Be(2);
    }

    [Fact]
    public void Csv_utf8_com_bom_virgula_e_campos_entre_aspas()
    {
        var bytes = Csv("﻿email,nome\n\"ana@x.com\",\"Silva, Ana\"\n");
        var a = LeitorDeContatos.Ler(bytes);

        a.Validos.Should().ContainSingle().Which.Should().Be(new ContatoDeMailing("ana@x.com", "Silva, Ana"));
    }

    [Fact]
    public void Duplicados_e_invalidos_sao_contados_a_parte_com_o_numero_da_linha()
    {
        var a = LeitorDeContatos.Ler(Csv("email,nome\na@x.com,A\nA@X.COM,A de novo\njoao@gmail,J\nmaria.silva.com,M\n,Vazio\npedro@@y.com,P\nok@x.com,\n"));

        a.Validos.Select(v => v.Email).Should().Equal("a@x.com", "ok@x.com");
        a.Duplicados.Should().Be(1);
        a.Invalidos.Select(i => (i.Linha, i.Motivo)).Should().Equal((4, "endereço incompleto"), (5, "sem @"), (6, "sem e-mail"), (7, "@ repetido"));
        a.Validos[1].Nome.Should().BeNull();
    }

    [Fact]
    public void Sem_cabecalho_a_primeira_coluna_e_o_email()
    {
        var a = LeitorDeContatos.Ler(Csv("a@x.com;Ana\nb@x.com;Bia\n"));
        a.Validos.Should().HaveCount(2);
        a.Validos[1].Nome.Should().Be("Bia");
    }

    [Theory]
    [InlineData("")]
    [InlineData("nome,telefone\nAna,9999\n")]
    public void Arquivo_vazio_ou_sem_coluna_de_email_e_recusado(string texto)
    {
        var acao = () => LeitorDeContatos.Ler(Csv(texto));
        acao.Should().Throw<DomainException>();
    }

    [Fact]
    public void Lista_maior_que_o_limite_e_recusada()
    {
        var sb = new StringBuilder("email\n");
        for (var i = 0; i <= LeitorDeContatos.MaximoDeLinhas; i++) sb.Append($"p{i}@x.com\n");
        var acao = () => LeitorDeContatos.Ler(Csv(sb.ToString()));
        acao.Should().Throw<DomainException>().WithMessage("*máximo*");
    }

    // ---- HTML do convite ----

    [Fact]
    public void Previa_e_o_mesmo_html_do_envio_so_sem_as_marcas_do_mailchimp()
    {
        var html = EmailDeConvite.Montar("Convite", "Texto", "Participar", "https://site.com.br/campeonatos", "ABABAS");
        var previa = EmailDeConvite.ParaPrevia(html);

        previa.Should().NotContain("*|").And.Contain("preenchido pelo Mailchimp").And.Contain("href=\"#\"");
        previa.Replace("<em>[endereço da associação, preenchido pelo Mailchimp]</em>", "*|HTML:LIST_ADDRESS_HTML|*")
              .Replace("href=\"#\"", "href=\"*|UNSUB|*\"").Should().Be(html);
    }

    [Fact]
    public void Convite_escapa_o_texto_tem_o_botao_e_o_rodape_do_mailchimp()
    {
        var url = EmailDeConvite.EnderecoDoBotao(DestinoDoConvite.Campeonatos, null, "https://site.com.br/", Guid.Parse("11111111-2222-3333-4444-555555555555"));
        var html = EmailDeConvite.Montar("Inscrições <abertas>", "Olá!\nLinha 2\n\nSegundo <b>parágrafo</b>", "Quero & participar", url, "ABABAS");

        url.Should().Be("https://site.com.br/campeonatos?utm_source=mailchimp&utm_medium=email&utm_campaign=11111111");
        html.Should().Contain("Olá!<br>Linha 2").And.Contain("&lt;b&gt;parágrafo&lt;/b&gt;").And.NotContain("<b>parágrafo</b>");
        html.Should().Contain("Quero &amp; participar").And.Contain("*|UNSUB|*").And.Contain("*|HTML:LIST_ADDRESS_HTML|*");
        html.Should().Contain("utm_campaign=11111111");
    }

    [Fact]
    public void Destino_outro_preserva_a_query_existente()
    {
        EmailDeConvite.EnderecoDoBotao(DestinoDoConvite.Outro, "https://x.com/p?a=1", "https://site", Guid.Empty)
            .Should().StartWith("https://x.com/p?a=1&utm_source=mailchimp");
        EmailDeConvite.EnderecoDoBotao(DestinoDoConvite.Entrar, null, "https://site", Guid.Empty).Should().StartWith("https://site/entrar?utm_source");
    }

    // ---- campanha ----

    private static CampanhaDeMailing Campanha(DestinoDoConvite d = DestinoDoConvite.Campeonatos, string? url = null) =>
        new(Guid.NewGuid(), "Assunto", "Mensagem", "Quero me inscrever", d, url, new DateTime(2026, 12, 15, 10, 0, 0));

    [Fact]
    public void Disparo_exige_teste_e_so_acontece_uma_vez()
    {
        var c = Campanha();
        var antes = () => c.MarcarDisparada(DateTime.UtcNow, "Ozias", 100);
        antes.Should().Throw<DomainException>().WithMessage("*teste*");

        c.MarcarTesteEnviado(DateTime.UtcNow);
        c.MarcarDisparada(DateTime.UtcNow, "Ozias", 100);
        c.Situacao.Should().Be(SituacaoDaCampanha.Enviando);
        c.DestinatariosNoDisparo.Should().Be(100);

        var duas = () => c.MarcarDisparada(DateTime.UtcNow, "Ozias", 100);
        duas.Should().Throw<DomainException>();
        var editar = () => c.DefinirConteudo("Novo", "x", "y", DestinoDoConvite.Entrar, null, DateTime.UtcNow);
        editar.Should().Throw<DomainException>().WithMessage("*já disparada*");
    }

    [Fact]
    public void Mudar_o_texto_exige_novo_teste()
    {
        var c = Campanha();
        c.MarcarTesteEnviado(DateTime.UtcNow);
        c.DefinirConteudo("Outro assunto", "Mensagem", "Botão", DestinoDoConvite.Campeonatos, null, DateTime.UtcNow);
        c.TesteEnviadoEm.Should().BeNull();
    }

    [Theory]
    [InlineData("", "m", "b", DestinoDoConvite.Campeonatos, null)]
    [InlineData("a", "", "b", DestinoDoConvite.Campeonatos, null)]
    [InlineData("a", "m", "", DestinoDoConvite.Campeonatos, null)]
    [InlineData("a", "m", "b", DestinoDoConvite.Outro, null)]
    [InlineData("a", "m", "b", DestinoDoConvite.Outro, "javascript:alert(1)")]
    [InlineData("a", "m", "b", DestinoDoConvite.Outro, "ftp://x.com")]
    [InlineData("a", "m", "b", (DestinoDoConvite)0, null)]
    public void Campanha_invalida_e_recusada(string assunto, string msg, string botao, DestinoDoConvite destino, string? url)
    {
        var acao = () => new CampanhaDeMailing(Guid.NewGuid(), assunto, msg, botao, destino, url, DateTime.UtcNow);
        acao.Should().Throw<DomainException>();
    }

    [Fact]
    public void Remetente_exige_nome_e_email_valido()
    {
        var ok = new ConfiguracaoDeMailing(Guid.NewGuid(), "v1:x", "us14", "pub", "ABABAS", " Contato@Exemplo.com.br ", DateTime.UtcNow);
        ok.EmailDoRemetente.Should().Be("contato@exemplo.com.br");
        var sem = () => new ConfiguracaoDeMailing(Guid.NewGuid(), "v1:x", "us14", null, "", "a@b.com", DateTime.UtcNow);
        sem.Should().Throw<DomainException>();
        var ruim = () => new ConfiguracaoDeMailing(Guid.NewGuid(), "v1:x", "us14", null, "A", "sem-arroba", DateTime.UtcNow);
        ruim.Should().Throw<DomainException>();
    }

    // ---- cliente do Mailchimp ----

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

    private static HttpResponseMessage Json(HttpStatusCode s, string corpo) => new(s) { Content = new StringContent(corpo, Encoding.UTF8, "application/json") };
    private static ClienteMailchimp Cliente(Dublê d) => new(d, NullLogger<ClienteMailchimp>.Instance);
    private static readonly ContaMailchimp Conta = new(ChaveFalsa, "us14");

    [Fact]
    public async Task Chamada_vai_ao_servidor_da_conta_com_autenticacao_basic()
    {
        var d = new Dublê(_ => Json(HttpStatusCode.OK, """{"account_name":"Ababas"}"""));
        (await Cliente(d).NomeDaContaAsync(Conta, default)).Should().Be("Ababas");

        d.Pedidos[0].Url.Should().StartWith("https://us14.api.mailchimp.com/3.0/");
        Encoding.UTF8.GetString(Convert.FromBase64String(d.Pedidos[0].Autorizacao!["Basic ".Length..])).Should().EndWith(":" + Conta.Chave);
    }

    [Fact]
    public async Task Contatos_vao_em_lotes_de_500_sem_atualizar_quem_ja_existe()
    {
        var d = new Dublê(_ => Json(HttpStatusCode.OK, """{"total_created":500,"errors":[]}"""));
        var contatos = Enumerable.Range(0, 1200).Select(i => new ContatoDeMailing($"p{i}@x.com", i == 0 ? "Ana" : null)).ToList();

        var r = await Cliente(d).InscreverAsync(Conta, "pub1", contatos, default);

        d.Pedidos.Should().HaveCount(3);
        r.Novos.Should().Be(1500, "o dublê responde 500 criados em cada lote");
        using var primeiro = JsonDocument.Parse(d.Pedidos[0].Corpo!);
        primeiro.RootElement.GetProperty("update_existing").GetBoolean().Should().BeFalse();
        var membros = primeiro.RootElement.GetProperty("members");
        membros.GetArrayLength().Should().Be(500);
        membros[0].GetProperty("status").GetString().Should().Be("subscribed");
        membros[0].GetProperty("merge_fields").GetProperty("FNAME").GetString().Should().Be("Ana");
        d.Pedidos[0].Url.Should().EndWith("/lists/pub1");
    }

    [Fact]
    public async Task Descadastrado_nunca_e_reinscrito_e_a_recusa_e_contada_a_parte()
    {
        var d = new Dublê(_ => Json(HttpStatusCode.OK, """
            {"total_created":1,"errors":[
              {"email_address":"a@x.com","error_code":"ERROR_CONTACT_EXISTS","error":"a@x.com is already a list member. Use PUT to insert or update list members."},
              {"email_address":"b@x.com","error_code":"ERROR_CONTACT_EXISTS","error":"b@x.com is in a compliance state due to unsubscribe, bounce, or compliance review and cannot be subscribed."},
              {"email_address":"c@x.com","error_code":"ERROR_GENERIC","error":"Invalid Resource"}]}
            """));

        var r = await Cliente(d).InscreverAsync(Conta, "pub", [new("a@x.com", null), new("b@x.com", null), new("c@x.com", null), new("d@x.com", null)], default);

        (r.Novos, r.JaExistiam, r.Descadastrados, r.Recusados).Should().Be((1, 1, 1, 1));
        r.ExemplosDeRecusa.Should().Equal("Invalid Resource");
    }

    [Fact]
    public async Task Campanha_e_criada_para_o_publico_com_assunto_e_remetente()
    {
        var d = new Dublê(_ => Json(HttpStatusCode.OK, """{"id":"cmp123"}"""));
        var id = await Cliente(d).CriarCampanhaAsync(Conta, "pub1", "Assunto", "Título", "ABABAS", "contato@x.com", default);

        id.Should().Be("cmp123");
        using var corpo = JsonDocument.Parse(d.Pedidos[0].Corpo!);
        corpo.RootElement.GetProperty("type").GetString().Should().Be("regular");
        corpo.RootElement.GetProperty("recipients").GetProperty("list_id").GetString().Should().Be("pub1");
        var s = corpo.RootElement.GetProperty("settings");
        (s.GetProperty("subject_line").GetString(), s.GetProperty("from_name").GetString(), s.GetProperty("reply_to").GetString()).Should().Be(("Assunto", "ABABAS", "contato@x.com"));
    }

    [Fact]
    public async Task Teste_e_disparo_usam_as_acoes_da_campanha()
    {
        var d = new Dublê(_ => new HttpResponseMessage(HttpStatusCode.NoContent));
        var c = Cliente(d);
        await c.EnviarTesteAsync(Conta, "cmp1", "eu@x.com", default);
        await c.DispararAsync(Conta, "cmp1", default);

        d.Pedidos[0].Url.Should().EndWith("/campaigns/cmp1/actions/test");
        d.Pedidos[0].Corpo.Should().Contain("eu@x.com");
        d.Pedidos[1].Url.Should().EndWith("/campaigns/cmp1/actions/send");
    }

    [Fact]
    public async Task Totais_da_campanha_vem_do_mailchimp_e_falha_vira_nulo()
    {
        var d = new Dublê(req => req.RequestUri!.AbsolutePath.Contains("/reports/")
            ? Json(HttpStatusCode.OK, """{"unsubscribed":3,"opens":{"unique_opens":117},"clicks":{"unique_subscriber_clicks":34}}""")
            : Json(HttpStatusCode.OK, """{"status":"sent","emails_sent":286,"report_summary":{"open_rate":0.41,"click_rate":0.12}}"""));
        var t = await Cliente(d).ObterTotaisAsync(Conta, "cmp1", default);
        t.Should().Be(new TotaisDaCampanha("sent", 286, 0.41, 0.12, 3, 117, 34));

        var falha = new Dublê(_ => Json(HttpStatusCode.InternalServerError, "{}"));
        (await Cliente(falha).ObterTotaisAsync(Conta, "cmp1", default)).Should().BeNull();
    }

    [Fact]
    public async Task Sem_o_relatorio_as_quantidades_de_aberturas_e_cliques_ficam_nulas()
    {
        var d = new Dublê(req => req.RequestUri!.AbsolutePath.Contains("/reports/")
            ? Json(HttpStatusCode.NotFound, "{}")
            : Json(HttpStatusCode.OK, """{"status":"sent","emails_sent":100,"report_summary":{"open_rate":0.5,"click_rate":0.1}}"""));
        var t = await Cliente(d).ObterTotaisAsync(Conta, "cmp1", default);
        t.Should().Be(new TotaisDaCampanha("sent", 100, 0.5, 0.1, 0, null, null));
    }

    [Theory]
    [InlineData(HttpStatusCode.Unauthorized, "{}", "recusou a chave")]
    [InlineData(HttpStatusCode.TooManyRequests, "{}", "esperar")]
    [InlineData(HttpStatusCode.BadRequest, """{"title":"Invalid Resource","detail":"The resource submitted could not be validated."}""", "could not be validated")]
    [InlineData(HttpStatusCode.BadRequest, """{"detail":"x","errors":[{"field":"settings.reply_to","message":"Domain not verified"}]}""", "settings.reply_to: Domain not verified")]
    [InlineData(HttpStatusCode.BadRequest, """{"title":"Forbidden","detail":"You have reached your monthly sending limit."}""", "limite do plano do Mailchimp foi atingido")]
    [InlineData(HttpStatusCode.BadRequest, """{"detail":"This account exceeded its contact limit. Upgrade to add more contacts."}""", "250 contatos, 500 e-mails por mês")]
    [InlineData(HttpStatusCode.BadGateway, "<html>erro</html>", "502")]
    public async Task Erros_do_mailchimp_viram_mensagem_para_a_pessoa(HttpStatusCode status, string corpo, string trecho)
    {
        var d = new Dublê(_ => Json(status, corpo));
        var acao = async () => await Cliente(d).NomeDaContaAsync(Conta, default);
        (await acao.Should().ThrowAsync<ErroDoMailchimp>()).Which.Message.Should().Contain(trecho);
    }

    // ---- situação dos e-mails (botão "Atualizar") ----

    [Fact]
    public void Reconciliacao_acrescenta_so_as_saidas_novas_e_separa_quem_precisa_ser_conferido()
    {
        var plano = ReconciliacaoDeSaidas.Calcular(
            registrados: ["velho@x.com", "voltou@x.com", "SAIU@x.com"],
            descadastrados: ["Velho@X.com", "novo@x.com", "saiu@x.com"],
            barrados: ["invalido@x.com", "novo@x.com"]);

        plano.Novas.Should().Equal(("novo@x.com", MotivoDaSaida.Descadastrou), ("invalido@x.com", MotivoDaSaida.EmailBarrado));
        plano.Conferir.Should().Equal("voltou@x.com");
    }

    [Fact]
    public void Reconciliacao_sem_nada_novo_nao_muda_nada()
    {
        var plano = ReconciliacaoDeSaidas.Calcular(["a@x.com"], ["a@x.com"], []);
        plano.Novas.Should().BeEmpty();
        plano.Conferir.Should().BeEmpty();
    }

    [Fact]
    public async Task Lista_de_descadastrados_le_todas_as_paginas_do_mailchimp()
    {
        var chamadas = 0;
        var d = new Dublê(req =>
        {
            chamadas++;
            var offset = int.Parse(System.Web.HttpUtility.ParseQueryString(req.RequestUri!.Query)["offset"]!);
            var membros = Enumerable.Range(offset, offset == 0 ? 1000 : 5).Select(i => $$"""{"email_address":"P{{i}}@X.com"}""");
            return Json(HttpStatusCode.OK, $$"""{"members":[{{string.Join(",", membros)}}],"total_items":1005}""");
        });

        var emails = await Cliente(d).ListarEmailsPorSituacaoAsync(Conta, "pub1", "unsubscribed", default);

        chamadas.Should().Be(2);
        emails.Should().HaveCount(1005).And.Contain("p1004@x.com", "o e-mail volta em minúsculas");
        d.Pedidos[0].Url.Should().Contain("/lists/pub1/members?status=unsubscribed&count=1000&offset=0");
    }

    [Theory]
    [InlineData("sent", 3, false, "AbriuOEmail")]
    [InlineData("sent", 0, false, "NaoAbriu")]
    [InlineData("hard", 0, false, "EnderecoInexistente")]
    [InlineData("soft", 0, false, "NaoEntregue")]
    [InlineData("hardbounce", 0, false, "EnderecoInexistente")]
    [InlineData("softbounce", 0, false, "NaoEntregue")]
    [InlineData("rejected", 0, false, "Recusado")]
    [InlineData("algo-novo", 0, false, "Recusado")]
    [InlineData("sent", 2, true, "Cancelou")]
    public void Situacao_do_destinatario_vem_do_status_do_relatorio(string status, int aberturas, bool cancelou, string esperado) =>
        ClienteMailchimp.ClassificarDestinatario(status, aberturas, cancelou).Should().Be(esperado);

    [Fact]
    public async Task Destinatarios_juntam_o_relatorio_de_envio_com_os_cancelamentos_da_campanha()
    {
        var d = new Dublê(req => req.RequestUri!.AbsolutePath.EndsWith("/unsubscribed")
            ? Json(HttpStatusCode.OK, """{"unsubscribes":[{"email_address":"Saiu@x.com"}],"total_items":1}""")
            : Json(HttpStatusCode.OK, """
                {"sent_to":[
                  {"email_address":"Abriu@x.com","status":"sent","open_count":2,"merge_fields":{"FNAME":"Ana"}},
                  {"email_address":"quieto@x.com","status":"sent","open_count":0,"merge_fields":{"FNAME":""}},
                  {"email_address":"erro@x.com","status":"hardbounce","open_count":0},
                  {"email_address":"saiu@x.com","status":"sent","open_count":1}],"total_items":4}
                """));

        var r = await Cliente(d).ListarDestinatariosAsync(Conta, "camp1", default);

        r.Should().HaveCount(4);
        r.Single(x => x.Email == "abriu@x.com").Should().BeEquivalentTo(new { Email = "abriu@x.com", Nome = "Ana", Situacao = "AbriuOEmail", Aberturas = 2, Cliques = 0 });
        r.Single(x => x.Email == "quieto@x.com").Situacao.Should().Be("NaoAbriu");
        r.Single(x => x.Email == "erro@x.com").Situacao.Should().Be("EnderecoInexistente");
        r.Single(x => x.Email == "saiu@x.com").Situacao.Should().Be("Cancelou", "quem cancelou aparece assim mesmo tendo recebido");
        d.Pedidos.Should().Contain(x => x.Url.Contains("/reports/camp1/sent-to?count=1000&offset=0"));
    }

    [Fact]
    public async Task Quem_voltou_traz_quando_quantas_vezes_e_se_o_mailchimp_ja_parou_de_tentar()
    {
        var d = new Dublê(req =>
        {
            var url = req.RequestUri!.ToString();
            if (url.Contains("/unsubscribed?")) return Json(HttpStatusCode.OK, """{"unsubscribes":[],"total_items":0}""");
            if (url.Contains("/email-activity")) return Json(HttpStatusCode.OK, """
                {"emails":[
                  {"email_address":"Cheia@x.com","activity":[{"action":"bounce","timestamp":"2026-12-26T14:02:00+00:00"},{"action":"bounce","timestamp":"2026-12-26T18:30:00+00:00"},{"action":"open","timestamp":"2026-12-26T19:00:00+00:00"}]},
                  {"email_address":"morta@x.com","activity":[{"action":"bounce","timestamp":"2026-12-26T14:05:00+00:00"}]}],"total_items":2}
                """);
            if (url.Contains("members?status=cleaned")) return Json(HttpStatusCode.OK, """{"members":[{"email_address":"morta@x.com"}],"total_items":1}""");
            if (url.Contains("members?status=unsubscribed")) return Json(HttpStatusCode.OK, """{"members":[],"total_items":0}""");
            return Json(HttpStatusCode.OK, """
                {"sent_to":[
                  {"email_address":"cheia@x.com","status":"soft","open_count":0},
                  {"email_address":"morta@x.com","status":"hard","open_count":0},
                  {"email_address":"ok@x.com","status":"sent","open_count":1}],"total_items":3}
                """);
        });

        var r = await Cliente(d).ListarDestinatariosAsync(Conta, "camp1", default, "pub1");

        var cheia = r.Single(x => x.Email == "cheia@x.com");
        cheia.Situacao.Should().Be("NaoEntregue");
        cheia.Tentativas.Should().Be(2, "só as devoluções contam, não a abertura");
        cheia.DevolvidoEm.Should().Be(new DateTime(2026, 12, 26, 18, 30, 0, DateTimeKind.Utc));
        cheia.NoPublico.Should().Be("subscribed");
        var morta = r.Single(x => x.Email == "morta@x.com");
        morta.Situacao.Should().Be("EnderecoInexistente");
        morta.NoPublico.Should().Be("cleaned");
        r.Single(x => x.Email == "ok@x.com").Tentativas.Should().Be(0);
    }

    [Fact]
    public async Task Cliques_vem_do_relatorio_de_atividade_com_links_e_filtro_de_robos()
    {
        var d = new Dublê(req =>
        {
            var url = req.RequestUri!.ToString();
            if (url.Contains("/unsubscribed?")) return Json(HttpStatusCode.OK, """{"unsubscribes":[],"total_items":0}""");
            if (url.Contains("/email-activity")) return Json(HttpStatusCode.OK, """
                {"emails":[
                  {"email_address":"Clicou@x.com","activity":[
                    {"action":"open","timestamp":"2026-12-20T10:00:00+00:00"},
                    {"action":"click","timestamp":"2026-12-20T10:05:00+00:00","url":"https://site/inscrever"},
                    {"action":"click","timestamp":"2026-12-21T09:00:00+00:00","url":"https://site/regulamento"},
                    {"action":"click","timestamp":"2026-12-21T09:10:00+00:00","url":"https://site/inscrever"}]}],"total_items":1}
                """);
            return Json(HttpStatusCode.OK, """{"sent_to":[{"email_address":"clicou@x.com","status":"sent","open_count":1},{"email_address":"quieto@x.com","status":"sent","open_count":0}],"total_items":2}""");
        });

        var r = await Cliente(d).ListarDestinatariosAsync(Conta, "camp1", default);

        var c = r.Single(x => x.Email == "clicou@x.com");
        c.Cliques.Should().Be(3);
        c.PrimeiroClique.Should().Be(new DateTime(2026, 12, 20, 10, 5, 0, DateTimeKind.Utc));
        c.UltimoClique.Should().Be(new DateTime(2026, 12, 21, 9, 10, 0, DateTimeKind.Utc));
        c.Links.Should().Equal("https://site/inscrever", "https://site/regulamento");
        c.CliqueSuspeito.Should().BeFalse();
        r.Single(x => x.Email == "quieto@x.com").Cliques.Should().Be(0);
        d.Pedidos.Should().Contain(x => x.Url.Contains("/email-activity") && x.Url.Contains("filter_bots=true"));
    }

    [Fact]
    public void Clique_suspeito_quando_vem_junto_da_abertura_ou_varre_varios_links_de_uma_vez()
    {
        var t = new DateTime(2026, 12, 20, 10, 0, 0, DateTimeKind.Utc);
        ClienteMailchimp.ResumirAtividade(0, null, t, [(t.AddSeconds(2), "a")]).CliqueSuspeito.Should().BeTrue("clique 2 s depois de abrir");
        ClienteMailchimp.ResumirAtividade(0, null, t, [(t.AddSeconds(1), "a"), (t.AddSeconds(2), "b")]).CliqueSuspeito.Should().BeTrue();
        ClienteMailchimp.ResumirAtividade(0, null, t, [(t.AddMinutes(3), "a"), (t.AddMinutes(4), "b")]).CliqueSuspeito.Should().BeFalse("pessoa de verdade");
        ClienteMailchimp.ResumirAtividade(0, null, null, [(t, "a"), (t.AddSeconds(1), "a")]).CliqueSuspeito.Should().BeFalse("o mesmo link duas vezes não é varredura");
    }

    [Fact]
    public async Task Falha_nos_detalhes_de_devolucao_nao_derruba_a_lista()
    {
        var d = new Dublê(req => req.RequestUri!.ToString() switch
        {
            var u when u.Contains("/unsubscribed?") => Json(HttpStatusCode.OK, """{"unsubscribes":[],"total_items":0}"""),
            var u when u.Contains("/sent-to") => Json(HttpStatusCode.OK, """{"sent_to":[{"email_address":"a@x.com","status":"soft"}],"total_items":1}"""),
            _ => Json(HttpStatusCode.TooManyRequests, """{"status":429}"""),
        });

        var r = await Cliente(d).ListarDestinatariosAsync(Conta, "camp1", default, "pub1");

        r.Should().ContainSingle().Which.Should().BeEquivalentTo(new { Situacao = "NaoEntregue", Tentativas = 0, NoPublico = (string?)null });
    }

    [Fact]
    public async Task Situacao_do_contato_usa_o_md5_do_email_em_minusculas_e_contato_desconhecido_vira_nulo()
    {
        // MD5 de "test@example.com" (o exemplo da documentação do Mailchimp)
        var d = new Dublê(req => req.RequestUri!.AbsolutePath.EndsWith("/members/55502f40dc8b7c769880b10874abc9d0")
            ? Json(HttpStatusCode.OK, """{"status":"subscribed"}""")
            : Json(HttpStatusCode.NotFound, """{"title":"Resource Not Found","status":404}"""));
        var c = Cliente(d);

        (await c.SituacaoDoContatoAsync(Conta, "pub1", " Test@Example.com ", default)).Should().Be("subscribed");
        (await c.SituacaoDoContatoAsync(Conta, "pub1", "outro@example.com", default)).Should().BeNull();
    }

    [Fact]
    public async Task Erro_de_outro_tipo_na_consulta_do_contato_continua_sendo_erro()
    {
        var d = new Dublê(_ => Json(HttpStatusCode.Unauthorized, "{}"));
        var acao = async () => await Cliente(d).SituacaoDoContatoAsync(Conta, "pub1", "a@x.com", default);
        await acao.Should().ThrowAsync<ErroDoMailchimp>();
    }
}

public class CruzamentoDeCliquesTests
{
    private static readonly DateTime Clique = new(2026, 12, 20, 15, 0, 0, DateTimeKind.Utc);
    private static FichaParaCruzar Ficha(TimeSpan depois, StatusInscricaoCategoria? adesao = null, params StatusInscricaoCategoria[] categorias) => new(Clique + depois, adesao, categorias);

    [Fact]
    public void Sem_cadastro_nem_ficha_nao_solicitou() =>
        CruzamentoDeCliques.Classificar(Clique, null, []).Codigo.Should().Be("NaoSolicitou");

    [Fact]
    public void Ficha_enviada_antes_do_clique_nao_conta_como_pedido_depois() =>
        CruzamentoDeCliques.Classificar(Clique, null, [Ficha(TimeSpan.FromDays(-2), StatusInscricaoCategoria.Pendente)]).Codigo.Should().Be("NaoSolicitou");

    [Fact]
    public void Pedido_depois_do_clique_segue_o_andamento_da_ficha()
    {
        CruzamentoDeCliques.Classificar(Clique, null, [Ficha(TimeSpan.FromMinutes(11), StatusInscricaoCategoria.Pendente)]).Codigo.Should().Be("EmAnalise");
        CruzamentoDeCliques.Classificar(Clique, null, [Ficha(TimeSpan.FromHours(1), null, StatusInscricaoCategoria.AguardandoPagamento)]).Codigo.Should().Be("AguardandoPagamento");
        CruzamentoDeCliques.Classificar(Clique, null, [Ficha(TimeSpan.FromHours(1), StatusInscricaoCategoria.Recusada)]).Codigo.Should().Be("Recusada");
        CruzamentoDeCliques.Classificar(Clique, null, [Ficha(TimeSpan.FromHours(1), null, StatusInscricaoCategoria.Recusada, StatusInscricaoCategoria.Pendente)]).Codigo
            .Should().Be("EmAnalise", "basta um pedido vivo");
    }

    [Fact]
    public void Pedido_depois_do_clique_com_vinculo_no_periodo_e_associado()
    {
        var r = CruzamentoDeCliques.Classificar(Clique, new DateOnly(2026, 12, 21), [Ficha(TimeSpan.FromMinutes(11), null, StatusInscricaoCategoria.Efetivada)]);
        r.Codigo.Should().Be("Associado");
        r.PediuEm.Should().Be(Clique.AddMinutes(11));
        r.AssociadoDesde.Should().Be(new DateOnly(2026, 12, 21));
    }

    [Fact]
    public void Quem_ja_era_associado_antes_do_clique_fica_a_parte_mesmo_com_outra_ficha_depois()
    {
        CruzamentoDeCliques.Classificar(Clique, new DateOnly(2026, 12, 2), []).Codigo.Should().Be("JaEraAssociado");
        CruzamentoDeCliques.Classificar(Clique, new DateOnly(2026, 12, 2), [Ficha(TimeSpan.FromHours(2), null, StatusInscricaoCategoria.Pendente)]).Codigo.Should().Be("JaEraAssociado");
    }

    [Fact]
    public void Vinculo_novo_sem_ficha_depois_do_clique_conta_como_associado_sem_data_de_pedido()
    {
        var r = CruzamentoDeCliques.Classificar(Clique, new DateOnly(2026, 12, 20), []);
        r.Codigo.Should().Be("Associado");
        r.PediuEm.Should().BeNull();
    }
}
