using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SisMaster.WebApps.WebApi.Data;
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
        // long: com int, n * 7919 estoura e o número pode sair com menos de 9 dígitos (dependia da ordem e da quantidade de testes)
        var b = (100_000_000L + (long)n * 7919 % 800_000_000L).ToString()[..9].Select(c => c - '0').ToArray();
        int Dv(int[] a) { var s = a.Select((x, i) => x * (a.Length + 1 - i)).Sum(); var r = s * 10 % 11; return r == 10 ? 0 : r; }
        var d1 = Dv(b);
        var d2 = Dv([.. b, d1]);
        return string.Concat(b) + d1 + d2;
    }

    private static readonly object Config = new { habilitado = true, parcelasAssociacao = 6, parcelasTorneio = 6, parcelasCustosFinais = 6, validadePadraoEmDias = 7, pessoaPodeGerar = true, baixaAutomatica = true, aceitaCartao = true, aceitaPix = true };

    private async Task<(HttpClient Admin, Estrutura E, Guid Ficha, string Cpf)> FichaAprovadaAsync(string nome, bool ligar = true)
    {
        var admin = _fabrica.ClienteCom(ApiFactory.Token("Administrador"));
        var e = await DadosDeTeste.CriarAsync(admin, nome);
        await DadosDeTeste.DefinirAnuidadeAsync(admin, e.AssociacaoId, 120m);   // quem só se associa deve a anuidade do período, não a taxa do torneio
        if (ligar) (await Chamar(admin, HttpMethod.Put, $"/api/associacoes/{e.AssociacaoId}/pagamento-online", Config)).Status.Should().Be(HttpStatusCode.NoContent);

        var cpf = CpfUnico();
        (await Chamar(admin, HttpMethod.Post, "/api/inscricoes", new
        {
            temporadaId = e.TemporadaId, nome = "Marta Souza Rocha", cpf, nascimento = "1975-03-20", sexo = "Feminino", email = $"{cpf}@exemplo.test",
            telefone = "71999990000", consentimentoLgpd = true, temporadaCategoriaIds = new[] { await PrimeiraCategoriaAsync(admin, e.TemporadaId) },
        })).Status.Should().Be(HttpStatusCode.NoContent);
        var fichas = JsonDocument.Parse((await Chamar(admin, HttpMethod.Get, $"/api/temporadas/{e.TemporadaId}/inscricoes")).Corpo).RootElement;
        var id = fichas.EnumerateArray().Single().GetProperty("id").GetGuid();
        (await AprovarAsync(admin, e, id, true)).Status.Should().Be(HttpStatusCode.NoContent);
        return (admin, e, id, cpf);
    }

    private static async Task<Guid> PrimeiraCategoriaAsync(HttpClient admin, Guid temporada) =>
        JsonDocument.Parse((await Chamar(admin, HttpMethod.Get, $"/api/temporadas/{temporada}")).Corpo).RootElement.GetProperty("categorias").EnumerateArray().First().GetProperty("id").GetGuid();

    /// <summary>Aprova o pedido de categoria da ficha (a diretoria aprova o pedido; a ficha só de associação deixou de existir).</summary>
    private static async Task<(HttpStatusCode Status, string Corpo)> AprovarAsync(HttpClient admin, Estrutura e, Guid ficha, bool avisarPorEmail)
    {
        var fichas = JsonDocument.Parse((await Chamar(admin, HttpMethod.Get, $"/api/temporadas/{e.TemporadaId}/inscricoes")).Corpo).RootElement;
        var pedido = fichas.EnumerateArray().Single(f => f.GetProperty("id").GetGuid() == ficha).GetProperty("categorias").EnumerateArray().Single().GetProperty("id").GetGuid();
        return await Chamar(admin, HttpMethod.Patch, $"/api/inscricoes-categorias/{pedido}/aprovar", new { justificativaExcecao = "Teste", avisarPorEmail });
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

        // O link automático sai com o teto de parcelas do tipo (6 na configuração do teste), e não à vista; o e-mail diz isso.
        link.GetProperty("parcelas").GetInt32().Should().Be(6);
        _fabrica.Emails.Enviados.Should().Contain(m => m.Para == $"{cpf}@exemplo.test" && m.Corpo.Contains("cartão em até 6x"));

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
    public async Task Baixa_e_estorno_guardam_a_origem_e_a_taxa_estornada_no_cartao_fica_sinalizada_ate_a_diretoria_acertar_a_ficha()
    {
        if (SemBanco) return;
        var (admin, e, ficha, _) = await FichaAprovadaAsync("LinkOrigem");
        var link = (await Links(admin, ficha))[0];
        var cobranca = link.GetProperty("id").GetGuid();
        var idExterno = link.GetProperty("url").GetString()!.Split('/').Last();

        async Task<JsonElement> FichaDaLista() =>
            JsonDocument.Parse((await Chamar(admin, HttpMethod.Get, $"/api/temporadas/{e.TemporadaId}/inscricoes")).Corpo).RootElement.EnumerateArray().Single().Clone();
        async Task<JsonElement> Atualizar() =>
            JsonDocument.Parse((await Chamar(admin, HttpMethod.Post, $"/api/inscricoes/{ficha}/links-de-pagamento/{cobranca}/atualizar")).Corpo).RootElement.Clone();

        ProvedorFalso.Pagar(idExterno);
        var paga = await Atualizar();
        paga.GetProperty("origemDaBaixa").GetString().Should().Be("consulta manual");
        paga.GetProperty("origemDoEstorno").ValueKind.Should().Be(JsonValueKind.Null);
        (await FichaDaLista()).GetProperty("estornoNoCartaoAAcertar").GetBoolean().Should().BeFalse();

        // O provedor devolve a taxa no cartão: a ficha continua com o lançamento (de propósito) e fica sinalizada.
        ProvedorFalso.Estornar(idExterno);
        var estornada = await Atualizar();
        estornada.GetProperty("status").GetString().Should().Be("Estornada");
        estornada.GetProperty("origemDoEstorno").GetString().Should().Be("consulta manual");
        estornada.GetProperty("origemDaBaixa").GetString().Should().Be("consulta manual");
        var comEtiqueta = await FichaDaLista();
        comEtiqueta.GetProperty("estornoNoCartaoAAcertar").GetBoolean().Should().BeTrue();

        // A diretoria estorna o lançamento na ficha: a etiqueta some.
        var pagamento = comEtiqueta.GetProperty("financeiro").GetProperty("pagamentos").EnumerateArray().Single(p => !p.GetProperty("estornado").GetBoolean()).GetProperty("id").GetGuid();
        (await Chamar(admin, HttpMethod.Post, $"/api/inscricoes/{ficha}/pagamentos/{pagamento}/estornar", new { motivo = "devolvida no cartão" })).Status.Should().Be(HttpStatusCode.NoContent);
        (await FichaDaLista()).GetProperty("estornoNoCartaoAAcertar").GetBoolean().Should().BeFalse();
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

    // ---- falha do provedor: com o pagamento online ligado, nada que dependa do link segue sem ele ----

    private const string Marcador = ProvedorFalso.MarcadorDeFalha;

    /// <summary>Associação com o pagamento online ligado e uma ficha de associação pendente. O provedor de teste recusa a criação do link enquanto o campeonato tiver o marcador no nome.</summary>
    private async Task<(HttpClient Admin, Estrutura E, Guid Ficha, string Email)> FichaPendenteComProvedorFalhandoAsync(string nome)
    {
        var admin = _fabrica.ClienteCom(ApiFactory.Token("Administrador"));
        var e = await DadosDeTeste.CriarAsync(admin, nome);
        await DadosDeTeste.DefinirAnuidadeAsync(admin, e.AssociacaoId, 120m);
        (await Chamar(admin, HttpMethod.Put, $"/api/associacoes/{e.AssociacaoId}/pagamento-online", Config)).Status.Should().Be(HttpStatusCode.NoContent);
        (await Chamar(admin, HttpMethod.Patch, $"/api/campeonatos/{e.CampeonatoId}", new { nome = $"Campeonato {Marcador}" })).Status.Should().Be(HttpStatusCode.NoContent);

        var cpf = CpfUnico();
        (await Chamar(admin, HttpMethod.Post, "/api/inscricoes", new
        {
            temporadaId = e.TemporadaId, nome = "Marta Souza Rocha", cpf, nascimento = "1975-03-20", sexo = "Feminino", email = $"{cpf}@exemplo.test",
            telefone = "71999990000", consentimentoLgpd = true, temporadaCategoriaIds = new[] { await PrimeiraCategoriaAsync(admin, e.TemporadaId) },
        })).Status.Should().Be(HttpStatusCode.NoContent);
        var fichas = JsonDocument.Parse((await Chamar(admin, HttpMethod.Get, $"/api/temporadas/{e.TemporadaId}/inscricoes")).Corpo).RootElement;
        return (admin, e, fichas.EnumerateArray().Single().GetProperty("id").GetGuid(), $"{cpf}@exemplo.test");
    }

    private static Task<(HttpStatusCode Status, string Corpo)> CorrigirProvedor(HttpClient admin, Estrutura e) =>
        Chamar(admin, HttpMethod.Patch, $"/api/campeonatos/{e.CampeonatoId}", new { nome = "Campeonato" });

    [Fact]
    public async Task Provedor_falhando_aborta_a_aprovacao_com_o_motivo_sem_gravar_e_sem_enviar_email()
    {
        if (SemBanco) return;
        var (admin, e, ficha, email) = await FichaPendenteComProvedorFalhandoAsync("LinkAborta");

        // Vai sair e-mail com o link e o link não sai: a aprovação não acontece.
        var recusada = await AprovarAsync(admin, e, ficha, true);
        recusada.Status.Should().Be(HttpStatusCode.BadRequest);
        recusada.Corpo.Should().Contain("Não foi possível gerar o link de pagamento online").And.Contain("Falha simulada pelo provedor de teste")
            .And.Contain("A aprovação não foi feita e nenhum e-mail foi enviado");
        _fabrica.Emails.Enviados.Should().NotContain(m => m.Para == email, "o e-mail não pode sair sem o link");
        (await Links(admin, ficha)).GetArrayLength().Should().Be(0);

        // Corrigido o problema, a mesma aprovação passa: prova que a tentativa anterior não gravou nada (a ficha continuava pendente).
        (await CorrigirProvedor(admin, e)).Status.Should().Be(HttpStatusCode.NoContent);
        (await AprovarAsync(admin, e, ficha, true)).Status.Should().Be(HttpStatusCode.NoContent);
        var link = (await Links(admin, ficha)).EnumerateArray().Single();
        _fabrica.Emails.Enviados.Should().Contain(m => m.Para == email && m.Corpo.Contains(link.GetProperty("url").GetString()!));
    }

    [Fact]
    public async Task Sem_email_a_aprovar_nao_depende_do_link_mas_o_aviso_e_a_previa_recusam_enquanto_o_provedor_falha()
    {
        if (SemBanco) return;
        var (admin, e, ficha, email) = await FichaPendenteComProvedorFalhandoAsync("LinkAviso");

        // Aprovar sem avisar a pessoa: nenhuma mensagem depende do link, a aprovação segue.
        (await AprovarAsync(admin, e, ficha, false)).Status.Should().Be(HttpStatusCode.NoContent);

        // Lembrete por e-mail e prévia do WhatsApp (tipo 1 = lembrete da taxa): recusados, com o motivo, e nada enviado.
        var envio = await Chamar(admin, HttpMethod.Post, $"/api/inscricoes/{ficha}/aviso/email", new { tipo = 1 });
        envio.Status.Should().Be(HttpStatusCode.BadRequest);
        envio.Corpo.Should().Contain("Não foi possível gerar o link de pagamento online").And.Contain("O e-mail não foi enviado");
        var previa = await Chamar(admin, HttpMethod.Get, $"/api/inscricoes/{ficha}/aviso?tipo=1");
        previa.Status.Should().Be(HttpStatusCode.BadRequest);
        previa.Corpo.Should().Contain("Não foi possível gerar o link de pagamento online");
        _fabrica.Emails.Enviados.Should().NotContain(m => m.Para == email);

        // Provedor de volta: o mesmo lembrete sai, e com o link.
        (await CorrigirProvedor(admin, e)).Status.Should().Be(HttpStatusCode.NoContent);
        (await Chamar(admin, HttpMethod.Post, $"/api/inscricoes/{ficha}/aviso/email", new { tipo = 1 })).Status.Should().Be(HttpStatusCode.NoContent);
        var url = (await Links(admin, ficha)).EnumerateArray().Single().GetProperty("url").GetString()!;
        _fabrica.Emails.Enviados.Should().Contain(m => m.Para == email && m.Corpo.Contains(url));
    }

    /// <summary>Muda direto no banco o provedor, o ambiente e o id externo do link: simula um link criado por outro provedor ou ambiente (por exemplo, o simulador de antes da troca).</summary>
    private async Task SimularLinkDeOutroAmbienteAsync(Guid cobranca, string provedor, bool producao, string idExterno)
    {
        using var escopo = _fabrica.Services.CreateScope();
        var opcoes = escopo.ServiceProvider.GetRequiredService<DbContextOptions<CampeonatoDbContext>>();
        await using var db = new CampeonatoDbContext(opcoes);
        var n = await db.Database.ExecuteSqlInterpolatedAsync($"UPDATE CobrancasOnline SET Provedor = {provedor}, Producao = {producao}, IdExterno = {idExterno} WHERE Id = {cobranca}");
        n.Should().Be(1);
    }

    [Fact]
    public async Task Link_de_outro_ambiente_nao_e_reaproveitado_e_o_email_leva_o_link_do_ambiente_em_uso()
    {
        if (SemBanco) return;
        var (admin, _, ficha, cpf) = await FichaAprovadaAsync("LinkOutroAmbiente");
        var antigo = (await Links(admin, ficha)).EnumerateArray().Single();
        var urlAntiga = antigo.GetProperty("url").GetString()!;
        await SimularLinkDeOutroAmbienteAsync(antigo.GetProperty("id").GetGuid(), "Rede", false, "sandbox-123");

        // O lembrete não pode reaproveitar o link do simulador: gera um novo, no provedor em uso, e é esse que vai no e-mail.
        (await Chamar(admin, HttpMethod.Post, $"/api/inscricoes/{ficha}/aviso/email", new { tipo = 1 })).Status.Should().Be(HttpStatusCode.NoContent);
        var links = (await Links(admin, ficha)).EnumerateArray().ToList();
        links.Should().HaveCount(2);
        var novo = links.Single(l => l.GetProperty("provedor").GetString() == "Falso");
        var urlNova = novo.GetProperty("url").GetString()!;
        urlNova.Should().NotBe(urlAntiga);
        _fabrica.Emails.Enviados.Should().Contain(m => m.Para == $"{cpf}@exemplo.test" && m.Corpo.Contains(urlNova) && !m.Corpo.Contains(urlAntiga) && m.Corpo.Contains("Como pagar:"));
        // O comprovante vai sempre para a diretoria, mesmo quando o link online confirma sozinho: o e-mail não diz que o pagamento online dispensa o comprovante.
        _fabrica.Emails.Enviados.Should().Contain(m => m.Para == $"{cpf}@exemplo.test" && m.Corpo.Contains(urlNova) && m.Corpo.Contains("envie o comprovante para a diretoria")
            && !m.Corpo.Contains("não precisa de comprovante") && !m.Corpo.Contains("confirmação é automática"));

        // Um segundo lembrete reaproveita o link novo (continua um só link do ambiente em uso).
        (await Chamar(admin, HttpMethod.Post, $"/api/inscricoes/{ficha}/aviso/email", new { tipo = 1 })).Status.Should().Be(HttpStatusCode.NoContent);
        (await Links(admin, ficha)).GetArrayLength().Should().Be(2);
    }

    [Fact]
    public async Task Parcelas_no_cartao_respeitam_o_maximo_de_cada_tipo_e_o_ajuste_da_temporada()
    {
        if (SemBanco) return;
        var (admin, e, ficha, _) = await FichaAprovadaAsync("LinkParcelasPorTipo", ligar: false);
        object Cfg(int assoc, int torneio, int custos) => new { habilitado = true, parcelasAssociacao = assoc, parcelasTorneio = torneio, parcelasCustosFinais = custos, validadePadraoEmDias = 7, pessoaPodeGerar = true, baixaAutomatica = true, aceitaCartao = true, aceitaPix = true };
        async Task<int> MaximoDaTaxa() => JsonDocument.Parse((await Chamar(admin, HttpMethod.Get, $"/api/inscricoes/{ficha}/links-de-pagamento")).Corpo).RootElement
            .GetProperty("config").GetProperty("maximoDeParcelasDaTaxa").GetInt32();

        // Valores fora de 1..12 são recusados em qualquer um dos três tipos.
        (await Chamar(admin, HttpMethod.Put, $"/api/associacoes/{e.AssociacaoId}/pagamento-online", Cfg(13, 3, 7))).Status.Should().Be(HttpStatusCode.BadRequest);
        (await Chamar(admin, HttpMethod.Put, $"/api/associacoes/{e.AssociacaoId}/pagamento-online", Cfg(2, 0, 7))).Status.Should().Be(HttpStatusCode.BadRequest);
        (await Chamar(admin, HttpMethod.Put, $"/api/associacoes/{e.AssociacaoId}/pagamento-online", Cfg(2, 3, 13))).Status.Should().Be(HttpStatusCode.BadRequest);

        // A ficha de teste é só de associação: deve apenas a anuidade do período, então vale o máximo da associação.
        (await Chamar(admin, HttpMethod.Put, $"/api/associacoes/{e.AssociacaoId}/pagamento-online", Cfg(2, 3, 7))).Status.Should().Be(HttpStatusCode.NoContent);
        (await MaximoDaTaxa()).Should().Be(2);
        (await Chamar(admin, HttpMethod.Post, $"/api/inscricoes/{ficha}/links-de-pagamento", new { tipo = "Taxa", parcelas = 3 })).Status.Should().Be(HttpStatusCode.BadRequest);

        // O ajuste de parcelas do torneio na temporada não vale para quem só se associa (o máximo continua o da associação).
        (await Chamar(admin, HttpMethod.Patch, $"/api/temporadas/{e.TemporadaId}/parcelas-no-cartao", new { torneio = 13, custosFinais = (int?)null })).Status.Should().Be(HttpStatusCode.BadRequest);
        (await Chamar(admin, HttpMethod.Patch, $"/api/temporadas/{e.TemporadaId}/parcelas-no-cartao", new { torneio = 1, custosFinais = (int?)null })).Status.Should().Be(HttpStatusCode.NoContent);
        (await MaximoDaTaxa()).Should().Be(2);
        var temporada = JsonDocument.Parse((await Chamar(admin, HttpMethod.Get, $"/api/temporadas/{e.TemporadaId}")).Corpo).RootElement;
        temporada.GetProperty("parcelasNoCartaoTorneio").GetInt32().Should().Be(1);
        temporada.GetProperty("padraoParcelasNoCartaoTorneio").GetInt32().Should().Be(3);
        (await Chamar(admin, HttpMethod.Post, $"/api/inscricoes/{ficha}/links-de-pagamento", new { tipo = "Taxa", parcelas = 2 })).Status.Should().Be(HttpStatusCode.OK);

        (await Chamar(admin, HttpMethod.Patch, $"/api/temporadas/{e.TemporadaId}/parcelas-no-cartao", new { torneio = (int?)null, custosFinais = (int?)null })).Status.Should().Be(HttpStatusCode.NoContent);
        (await MaximoDaTaxa()).Should().Be(2);
    }

    [Fact]
    public async Task Link_que_o_provedor_nao_conhece_mais_e_cancelado_so_no_sistema()
    {
        if (SemBanco) return;
        var (admin, _, ficha, _) = await FichaAprovadaAsync("LinkSemProvedor");
        var link = (await Links(admin, ficha)).EnumerateArray().Single().GetProperty("id").GetGuid();
        await SimularLinkDeOutroAmbienteAsync(link, "Falso", false, "nao-existe-no-provedor");   // o provedor responde 404 ao cancelar

        (await Chamar(admin, HttpMethod.Post, $"/api/inscricoes/{ficha}/links-de-pagamento/{link}/cancelar")).Status.Should().Be(HttpStatusCode.NoContent);
        (await Links(admin, ficha)).EnumerateArray().Single().GetProperty("status").GetString().Should().Be("Cancelada");
    }

    [Fact]
    public async Task Falha_do_link_vai_para_a_tela_de_logs_so_da_associacao_dona_e_a_auditoria_e_so_do_administrador()
    {
        if (SemBanco) return;
        var (admin, e, ficha, _) = await FichaPendenteComProvedorFalhandoAsync("LogsDeErro");
        (await AprovarAsync(admin, e, ficha, true)).Status.Should().Be(HttpStatusCode.BadRequest);

        // A gravação é em segundo plano: espera o registro aparecer.
        JsonElement? grupo = null;
        for (var i = 0; i < 50 && grupo is null; i++)
        {
            var lista = JsonDocument.Parse((await Chamar(admin, HttpMethod.Get, $"/api/logs/erros?busca={Uri.EscapeDataString("Falha simulada")}&associacaoId={e.AssociacaoId}")).Corpo).RootElement;
            grupo = lista.GetProperty("grupos").EnumerateArray().Select(g => (JsonElement?)g).FirstOrDefault();
            if (grupo is null) await Task.Delay(200);
        }
        grupo.Should().NotBeNull("o aviso do link não gerado deve ser gravado com a associação da ficha");
        grupo!.Value.GetProperty("origem").GetString().Should().Be("Link da taxa");
        grupo.Value.GetProperty("gravidade").GetString().Should().Be("Aviso");
        grupo.Value.GetProperty("associacaoId").GetGuid().Should().Be(e.AssociacaoId);
        grupo.Value.GetProperty("mensagem").GetString().Should().Contain("Falha simulada pelo provedor de teste");

        // O Administrador da própria associação vê; o de outra associação não vê nada disso nem pode pedir o filtro dela.
        var dono = _fabrica.ClienteCom(ApiFactory.Token("AdministradorDeAssociacao", e.AssociacaoId));
        var doDono = JsonDocument.Parse((await Chamar(dono, HttpMethod.Get, $"/api/logs/erros?busca={Uri.EscapeDataString("Falha simulada")}")).Corpo).RootElement;
        doDono.GetProperty("grupos").GetArrayLength().Should().BeGreaterThan(0);

        var outro = _fabrica.ClienteCom(ApiFactory.Token("AdministradorDeAssociacao", Guid.NewGuid()));
        var doOutro = JsonDocument.Parse((await Chamar(outro, HttpMethod.Get, $"/api/logs/erros?busca={Uri.EscapeDataString("Falha simulada")}")).Corpo).RootElement;
        doOutro.GetProperty("grupos").GetArrayLength().Should().Be(0);
        (await Chamar(outro, HttpMethod.Get, $"/api/logs/erros?associacaoId={e.AssociacaoId}")).Status.Should().Be(HttpStatusCode.Forbidden);

        // Auditoria: só o Administrador; árbitro e participante nem entram.
        (await Chamar(admin, HttpMethod.Get, "/api/logs/auditoria")).Status.Should().Be(HttpStatusCode.OK);
        (await Chamar(dono, HttpMethod.Get, "/api/logs/auditoria")).Status.Should().Be(HttpStatusCode.Forbidden);
        (await Chamar(_fabrica.ClienteCom(ApiFactory.Token("Arbitro")), HttpMethod.Get, "/api/logs/erros")).Status.Should().Be(HttpStatusCode.Forbidden);
        (await Chamar(_fabrica.ClienteCom(null), HttpMethod.Get, "/api/logs/erros")).Status.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Chamadas_de_pagamento_aparecem_nos_logs_so_para_a_associacao_dona_e_o_administrador()
    {
        if (SemBanco) return;
        var admin = _fabrica.ClienteCom(ApiFactory.Token("Administrador"));
        var e = await DadosDeTeste.CriarAsync(admin, "LogsChamadas");
        var marca = "/v1/create-" + Guid.NewGuid().ToString("N")[..8];
        var outraAssociacao = Guid.NewGuid();
        Guid minha, deOutra, semDona;
        using (var escopo = _fabrica.Services.CreateScope())
        {
            var opcoes = escopo.ServiceProvider.GetRequiredService<DbContextOptions<CampeonatoDbContext>>();
            await using var db = new CampeonatoDbContext(opcoes);
            var agora = DateTime.UtcNow;
            var a = new SisMaster.WebApps.WebApi.Domain.Logs.RegistroDeChamada(agora, "Rede", "Criar link", "POST", "https://x.test" + marca, 401, 412, false, "Authorization: Bearer ***\n\n{\"amount\":80}", "{\"message\":\"explicit deny\"}", e.AssociacaoId);
            var b = new SisMaster.WebApps.WebApi.Domain.Logs.RegistroDeChamada(agora, "Stone", "Consultar link", "GET", "https://y.test" + marca, 200, 90, true, "(sem corpo)", "{\"status\":\"active\"}", outraAssociacao);
            var c = new SisMaster.WebApps.WebApi.Domain.Logs.RegistroDeChamada(agora, "Rede", "Pedir token", "POST", "https://z.test" + marca, 200, 50, true, "x", "y", null);
            db.RegistrosDeChamada.AddRange(a, b, c);
            await db.SaveChangesAsync();
            (minha, deOutra, semDona) = (a.Id, b.Id, c.Id);
        }

        // O Administrador vê as três e filtra por provedor, resultado e texto.
        var todas = JsonDocument.Parse((await Chamar(admin, HttpMethod.Get, $"/api/logs/chamadas?busca={Uri.EscapeDataString(marca)}")).Corpo).RootElement;
        todas.GetProperty("itens").GetArrayLength().Should().Be(3);
        var soFalhas = JsonDocument.Parse((await Chamar(admin, HttpMethod.Get, $"/api/logs/chamadas?busca={Uri.EscapeDataString(marca)}&resultado=falha")).Corpo).RootElement;
        soFalhas.GetProperty("itens").EnumerateArray().Single().GetProperty("statusHttp").GetInt32().Should().Be(401);
        var soStone = JsonDocument.Parse((await Chamar(admin, HttpMethod.Get, $"/api/logs/chamadas?busca={Uri.EscapeDataString(marca)}&provedor=Stone")).Corpo).RootElement;
        soStone.GetProperty("itens").EnumerateArray().Single().GetProperty("operacao").GetString().Should().Be("Consultar link");

        // A lista não traz os textos; o detalhe traz a requisição e a resposta.
        var detalhe = JsonDocument.Parse((await Chamar(admin, HttpMethod.Get, $"/api/logs/chamadas/{minha}")).Corpo).RootElement;
        detalhe.GetProperty("requisicao").GetString().Should().Contain("Authorization: Bearer ***");
        detalhe.GetProperty("resposta").GetString().Should().Contain("explicit deny");

        // O Administrador da associação dona só vê as dela; a de outra e a sem dona ficam de fora (e o detalhe delas dá 404).
        var dono = _fabrica.ClienteCom(ApiFactory.Token("AdministradorDeAssociacao", e.AssociacaoId));
        var doDono = JsonDocument.Parse((await Chamar(dono, HttpMethod.Get, $"/api/logs/chamadas?busca={Uri.EscapeDataString(marca)}")).Corpo).RootElement;
        doDono.GetProperty("itens").EnumerateArray().Single().GetProperty("id").GetGuid().Should().Be(minha);
        (await Chamar(dono, HttpMethod.Get, $"/api/logs/chamadas/{minha}")).Status.Should().Be(HttpStatusCode.OK);
        (await Chamar(dono, HttpMethod.Get, $"/api/logs/chamadas/{deOutra}")).Status.Should().Be(HttpStatusCode.NotFound);
        (await Chamar(dono, HttpMethod.Get, $"/api/logs/chamadas/{semDona}")).Status.Should().Be(HttpStatusCode.NotFound);
        (await Chamar(dono, HttpMethod.Get, $"/api/logs/chamadas?associacaoId={outraAssociacao}")).Status.Should().Be(HttpStatusCode.Forbidden);

        // Árbitro e quem não entrou não acessam.
        (await Chamar(_fabrica.ClienteCom(ApiFactory.Token("Arbitro")), HttpMethod.Get, "/api/logs/chamadas")).Status.Should().Be(HttpStatusCode.Forbidden);
        (await Chamar(_fabrica.ClienteCom(null), HttpMethod.Get, "/api/logs/chamadas")).Status.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Cliente_http_da_rede_registrado_no_sistema_grava_a_chamada_na_tela_de_logs()
    {
        if (SemBanco) return;
        var admin = _fabrica.ClienteCom(ApiFactory.Token("Administrador"));
        var e = await DadosDeTeste.CriarAsync(admin, "LogsChamadaReal");
        var marca = "/v1/details/" + Guid.NewGuid().ToString("N")[..8];

        // Endereço que recusa a conexão na hora: não depende da internet e cai no caminho "sem resposta".
        var cliente = _fabrica.Services.GetRequiredService<IHttpClientFactory>().CreateClient(ProvedorRede.ClienteHttp);
        using var req = new HttpRequestMessage(HttpMethod.Get, "http://127.0.0.1:1/payment-link" + marca);
        req.Options.Set(SisMaster.WebApps.WebApi.Application.Logs.RegistradorDeChamadas.Associacao, e.AssociacaoId);
        req.Headers.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", "token-que-nao-pode-aparecer");
        var act = () => cliente.SendAsync(req);
        await act.Should().ThrowAsync<HttpRequestException>();

        // A gravação é em segundo plano: espera o registro aparecer, já com a associação e sem o token.
        JsonElement? linha = null;
        for (var i = 0; i < 50 && linha is null; i++)
        {
            var lista = JsonDocument.Parse((await Chamar(admin, HttpMethod.Get, $"/api/logs/chamadas?busca={Uri.EscapeDataString(marca)}&associacaoId={e.AssociacaoId}")).Corpo).RootElement;
            linha = lista.GetProperty("itens").EnumerateArray().Select(x => (JsonElement?)x).FirstOrDefault();
            if (linha is null) await Task.Delay(200);
        }
        linha.Should().NotBeNull("a chamada feita pelo cliente HTTP da Rede deve ser gravada");
        linha!.Value.GetProperty("provedor").GetString().Should().Be("Rede");
        linha.Value.GetProperty("operacao").GetString().Should().Be("Consultar link");
        linha.Value.GetProperty("sucesso").GetBoolean().Should().BeFalse();
        var detalhe = JsonDocument.Parse((await Chamar(admin, HttpMethod.Get, $"/api/logs/chamadas/{linha.Value.GetProperty("id").GetGuid()}")).Corpo).RootElement;
        detalhe.GetProperty("requisicao").GetString().Should().Contain("Authorization: Bearer ***").And.NotContain("token-que-nao-pode-aparecer");
        detalhe.GetProperty("resposta").GetString().Should().Contain("sem resposta");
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
