using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using FluentAssertions;
using SisMaster.Core.DomainObjects;
using SisMaster.WebApps.WebApi.Application.Services;
using SisMaster.WebApps.WebApi.Domain.Associacao;
using SisMaster.WebApps.WebApi.Domain.Participantes;
using Xunit;

namespace SisMaster.WebApps.Tests.Seguranca;

/// <summary>Aviso de pagamento: chave Pix da associação, link da ficha e telefone do WhatsApp, sem banco.</summary>
public class AvisoDePagamentoDominioTests
{
    [Theory]
    [InlineData(TipoDeChavePix.Cnpj, "12.345.678/0001-95")]
    [InlineData(TipoDeChavePix.Cpf, "123.456.789-09")]
    [InlineData(TipoDeChavePix.Email, "diretoria@ababas.org")]
    [InlineData(TipoDeChavePix.Telefone, "+55 71 99999-0000")]
    [InlineData(TipoDeChavePix.Aleatoria, "123e4567-e89b-12d3-a456-426614174000")]
    public void Chave_pix_valida_para_cada_tipo(TipoDeChavePix tipo, string chave)
    {
        var a = new Associacao("ABABAS", "ABABAS", "BA");
        a.DefinirPagamento(tipo, chave, "  ABABAS  ", "  Banco do Brasil  ");
        a.TipoChavePix.Should().Be(tipo);
        a.ChavePix.Should().Be(chave);
        a.FavorecidoPix.Should().Be("ABABAS");
        a.BancoPix.Should().Be("Banco do Brasil");
    }

    [Theory]
    [InlineData(TipoDeChavePix.Cnpj, "123")]
    [InlineData(TipoDeChavePix.Cpf, "123")]
    [InlineData(TipoDeChavePix.Email, "sem-arroba")]
    [InlineData(TipoDeChavePix.Telefone, "123")]
    [InlineData(TipoDeChavePix.Aleatoria, "curta")]
    public void Chave_pix_fora_do_formato_do_tipo_e_recusada(TipoDeChavePix tipo, string chave)
    {
        var a = new Associacao("ABABAS", "ABABAS", "BA");
        var definir = () => a.DefinirPagamento(tipo, chave, null);
        definir.Should().Throw<DomainException>();
    }

    [Fact]
    public void Chave_exige_tipo_e_chave_vazia_limpa_tudo()
    {
        var a = new Associacao("ABABAS", "ABABAS", "BA");
        var semTipo = () => a.DefinirPagamento(null, "diretoria@ababas.org", null);
        semTipo.Should().Throw<DomainException>().WithMessage("*tipo*");

        a.DefinirPagamento(TipoDeChavePix.Email, "diretoria@ababas.org", "ABABAS", "Banco do Brasil");
        a.DefinirPagamento(null, " ", "ABABAS", "Banco do Brasil");
        a.TipoChavePix.Should().BeNull();
        a.ChavePix.Should().BeNull();
        a.FavorecidoPix.Should().BeNull();
        a.BancoPix.Should().BeNull();
    }

    private static Inscricao Ficha() => new(Guid.NewGuid(), Guid.NewGuid(), null, null, null, false, null, true);

    [Fact]
    public void Link_de_pagamento_aceita_https_e_vazio_remove()
    {
        var f = Ficha();
        f.DefinirLinkDePagamento("  https://pagamento.exemplo.com/abc?x=1  ");
        f.LinkDePagamento.Should().Be("https://pagamento.exemplo.com/abc?x=1");
        f.DefinirLinkDePagamento("   ");
        f.LinkDePagamento.Should().BeNull();
    }

    [Theory]
    [InlineData("pagamento.exemplo.com/abc")]
    [InlineData("http://pagamento.exemplo.com/abc")]
    [InlineData("https://")]
    [InlineData("https://com espaco.com/abc")]
    [InlineData("javascript:alert(1)")]
    public void Link_de_pagamento_invalido_e_recusado(string link)
    {
        var definir = () => Ficha().DefinirLinkDePagamento(link);
        definir.Should().Throw<DomainException>();
    }

    [Fact]
    public void Link_de_pagamento_tem_limite_de_tamanho()
    {
        var definir = () => Ficha().DefinirLinkDePagamento("https://exemplo.com/" + new string('a', 500));
        definir.Should().Throw<DomainException>();
    }

    [Theory]
    [InlineData("(71) 99999-0000", "5571999990000")]
    [InlineData("71 3333-4444", "557133334444")]
    [InlineData("+55 71 99999-0000", "5571999990000")]
    [InlineData("5571999990000", "5571999990000")]
    [InlineData("99999-0000", null)]
    [InlineData("", null)]
    [InlineData(null, null)]
    public void Telefone_para_whatsapp(string? telefone, string? esperado) =>
        MensagensDePagamento.TelefoneParaWhatsapp(telefone).Should().Be(esperado);
}

/// <summary>Aviso de pagamento pela API de verdade. Exigem SQL Server (SISMASTER_TESTE_SEM_BANCO=1 os dispensa).</summary>
[Collection(ColecaoApi.Nome)]
public class AvisoDePagamentoApiTests
{
    private static readonly bool SemBanco = Environment.GetEnvironmentVariable("SISMASTER_TESTE_SEM_BANCO") == "1";
    private readonly ApiFactory _fabrica;

    public AvisoDePagamentoApiTests(ApiFactory fabrica) => _fabrica = fabrica;

    private static async Task<(HttpStatusCode Status, string Corpo)> Chamar(HttpClient c, HttpMethod m, string url, object? corpo = null)
    {
        var req = new HttpRequestMessage(m, url);
        if (corpo is not null) req.Content = JsonContent.Create(corpo);
        var resp = await c.SendAsync(req);
        return (resp.StatusCode, await resp.Content.ReadAsStringAsync());
    }

    private static int _semente = 9_000_000;
    private static string CpfUnico()
    {
        var n = Interlocked.Add(ref _semente, 1013);
        var b = (100000000 + n * 7919 % 800000000).ToString()[..9].Select(c => c - '0').ToArray();
        int Dv(int[] a) { var s = a.Select((x, i) => x * (a.Length + 1 - i)).Sum(); var r = s * 10 % 11; return r == 10 ? 0 : r; }
        var d1 = Dv(b);
        var d2 = Dv([.. b, d1]);
        return string.Concat(b) + d1 + d2;
    }

    [Fact]
    public async Task Aprovacao_com_pix_e_link_gera_mensagem_para_email_e_whatsapp()
    {
        if (SemBanco) return;
        var admin = _fabrica.ClienteCom(ApiFactory.Token("Administrador"));
        var e = await DadosDeTeste.CriarAsync(admin, "AvisoPagamento");
        var temporadaJson = JsonDocument.Parse((await Chamar(admin, HttpMethod.Get, $"/api/temporadas/{e.TemporadaId}")).Corpo).RootElement;
        var tc = temporadaJson.GetProperty("categorias").EnumerateArray().First().GetProperty("id").GetGuid();
        (await Chamar(admin, HttpMethod.Patch, $"/api/temporadas/{e.TemporadaId}/taxa-inscricao", new { taxa = 120 })).Status.Should().Be(HttpStatusCode.NoContent);

        // Pix da associação: tipo é obrigatório e a chave é conferida
        var pagamentoUrl = $"/api/associacoes/{e.AssociacaoId}/pagamento";
        (await Chamar(admin, HttpMethod.Put, pagamentoUrl, new { chave = "diretoria@ababas.org" })).Status.Should().Be(HttpStatusCode.BadRequest);
        (await Chamar(admin, HttpMethod.Put, pagamentoUrl, new { tipo = "Cnpj", chave = "123" })).Status.Should().Be(HttpStatusCode.BadRequest);
        (await Chamar(admin, HttpMethod.Put, pagamentoUrl, new { tipo = "Email", chave = "diretoria@ababas.org", favorecido = "ABABAS", banco = "Banco do Brasil" })).Status.Should().Be(HttpStatusCode.NoContent);
        var lido = JsonDocument.Parse((await Chamar(admin, HttpMethod.Get, pagamentoUrl)).Corpo).RootElement;
        lido.GetProperty("chave").GetString().Should().Be("diretoria@ababas.org");
        lido.GetProperty("banco").GetString().Should().Be("Banco do Brasil");

        var cpf = CpfUnico();
        (await Chamar(admin, HttpMethod.Post, "/api/inscricoes", new
        {
            temporadaId = e.TemporadaId, nome = "Paula Mendes Lima", cpf, nascimento = "1990-05-10", sexo = "Feminino", email = $"{cpf}@exemplo.test",
            telefone = "(71) 99999-0000", telefoneWhatsapp = true, consentimentoLgpd = true, temporadaCategoriaIds = new[] { tc }, soAssociacao = false,
        })).Status.Should().Be(HttpStatusCode.NoContent);
        var fichas = JsonDocument.Parse((await Chamar(admin, HttpMethod.Get, $"/api/temporadas/{e.TemporadaId}/inscricoes")).Corpo).RootElement;
        var ficha = fichas.EnumerateArray().Single(f => f.GetProperty("pessoa").GetProperty("nome").GetString() == "Paula Mendes Lima");
        var id = ficha.GetProperty("id").GetGuid();
        var pedido = ficha.GetProperty("categorias").EnumerateArray().Single().GetProperty("id").GetGuid();

        // O e-mail de inscrição recebida pode ser reenviado a qualquer momento, com o protocolo
        var recebida = JsonDocument.Parse((await Chamar(admin, HttpMethod.Get, $"/api/inscricoes/{id}/aviso?tipo=InscricaoRecebida")).Corpo).RootElement;
        recebida.GetProperty("assunto").GetString()!.Should().StartWith("Inscrição recebida — ");
        recebida.GetProperty("texto").GetString()!.Should().Contain("Recebemos o seu pedido de inscrição");

        // Antes de aprovar não há aviso de aprovação
        (await Chamar(admin, HttpMethod.Get, $"/api/inscricoes/{id}/aviso?tipo=Aprovacao")).Status.Should().Be(HttpStatusCode.BadRequest);

        // Link inválido bloqueia a aprovação; link válido fica na ficha
        (await Chamar(admin, HttpMethod.Patch, $"/api/inscricoes-categorias/{pedido}/aprovar", new { justificativaExcecao = "Teste", linkDePagamento = "http://inseguro.com" }))
            .Status.Should().Be(HttpStatusCode.BadRequest);
        (await Chamar(admin, HttpMethod.Patch, $"/api/inscricoes-categorias/{pedido}/aprovar",
            new { justificativaExcecao = "Teste", linkDePagamento = "https://pagamento.exemplo.com/paula" })).Status.Should().Be(HttpStatusCode.NoContent);

        var aviso = JsonDocument.Parse((await Chamar(admin, HttpMethod.Get, $"/api/inscricoes/{id}/aviso?tipo=Aprovacao")).Corpo).RootElement;
        var texto = aviso.GetProperty("texto").GetString()!;
        texto.Should().Contain("Pix (e-mail): diretoria@ababas.org").And.Contain("Favorecido: ABABAS").And.Contain("Banco: Banco do Brasil")
            .And.Contain("https://pagamento.exemplo.com/paula").And.Contain("comprovante para a diretoria");
        var url = aviso.GetProperty("urlWhatsapp").GetString()!;
        url.Should().StartWith("https://wa.me/5571999990000?text=");
        Uri.UnescapeDataString(url).Should().Contain("Olá, Paula!");

        // Trocar e remover o link pela ficha
        (await Chamar(admin, HttpMethod.Put, $"/api/inscricoes/{id}/link-de-pagamento", new { link = "pagamento.exemplo.com" })).Status.Should().Be(HttpStatusCode.BadRequest);
        (await Chamar(admin, HttpMethod.Put, $"/api/inscricoes/{id}/link-de-pagamento", new { link = "" })).Status.Should().Be(HttpStatusCode.OK);
        var semLink = JsonDocument.Parse((await Chamar(admin, HttpMethod.Get, $"/api/inscricoes/{id}/aviso?tipo=LembreteDeTaxa")).Corpo).RootElement;
        semLink.GetProperty("texto").GetString().Should().NotContain("pagamento.exemplo.com").And.Contain("Pix (e-mail)");

        // Registro do WhatsApp aberto
        (await Chamar(admin, HttpMethod.Post, $"/api/inscricoes/{id}/aviso/whatsapp", new { tipo = "LembreteDeTaxa" })).Status.Should().BeOneOf(HttpStatusCode.OK, HttpStatusCode.NoContent);

        // Telefone que não é WhatsApp: sem endereço do wa.me e sem registro de WhatsApp aberto; só o e-mail segue valendo
        (await Chamar(admin, HttpMethod.Patch, $"/api/inscricoes/{id}/dados", new { email = $"{cpf}@exemplo.test", telefone = "(71) 99999-0000", telefoneWhatsapp = false })).Status.Should().Be(HttpStatusCode.NoContent);
        var semWhats = JsonDocument.Parse((await Chamar(admin, HttpMethod.Get, $"/api/inscricoes/{id}/aviso?tipo=LembreteDeTaxa")).Corpo).RootElement;
        semWhats.GetProperty("telefoneWhatsapp").GetBoolean().Should().BeFalse();
        semWhats.GetProperty("urlWhatsapp").ValueKind.Should().Be(JsonValueKind.Null);
        (await Chamar(admin, HttpMethod.Post, $"/api/inscricoes/{id}/aviso/whatsapp", new { tipo = "LembreteDeTaxa" })).Status.Should().Be(HttpStatusCode.BadRequest);

        // Confirmação de taxa só depois de paga
        (await Chamar(admin, HttpMethod.Get, $"/api/inscricoes/{id}/aviso?tipo=TaxaConfirmada")).Status.Should().Be(HttpStatusCode.BadRequest);
        (await Chamar(admin, HttpMethod.Post, $"/api/inscricoes/{id}/pagamentos/taxa", new { dataPagamento = "2027-01-06" })).Status.Should().Be(HttpStatusCode.NoContent);
        (await Chamar(admin, HttpMethod.Get, $"/api/inscricoes/{id}/aviso?tipo=TaxaConfirmada")).Status.Should().Be(HttpStatusCode.OK);
        (await Chamar(admin, HttpMethod.Get, $"/api/inscricoes/{id}/aviso?tipo=LembreteDeTaxa")).Status.Should().Be(HttpStatusCode.BadRequest);
    }
}
