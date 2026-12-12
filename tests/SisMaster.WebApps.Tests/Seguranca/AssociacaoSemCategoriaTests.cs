using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using FluentAssertions;
using SisMaster.Core.DomainObjects;
using SisMaster.WebApps.WebApi.Domain.Participantes;
using Xunit;

namespace SisMaster.WebApps.Tests.Seguranca;

/// <summary>Ficha só de associação (sem categoria): regras do domínio, sem banco.</summary>
public class AssociacaoSemCategoriaDominioTests
{
    private static Inscricao Nova()
    {
        var i = new Inscricao(Guid.NewGuid(), Guid.NewGuid(), null, null, null, false, null, true);
        i.MarcarSoAssociacao(Guid.NewGuid());
        return i;
    }

    [Fact]
    public void Aprovada_paga_a_taxa_e_efetiva_a_associacao()
    {
        var i = Nova();
        i.StatusAssociacao.Should().Be(StatusInscricaoCategoria.Pendente);

        i.AprovarAssociacao();
        i.StatusAssociacao.Should().Be(StatusInscricaoCategoria.AguardandoPagamento);

        i.RegistrarPagamentoTaxa(120m, new DateOnly(2027, 1, 5));
        i.StatusAssociacao.Should().Be(StatusInscricaoCategoria.Efetivada);
        i.AssociacaoEfetivada.Should().BeTrue();
        i.TaxaPaga.Should().BeTrue();
    }

    [Fact]
    public void Taxa_sem_aprovacao_e_recusada()
    {
        var i = Nova();
        var pagar = () => i.RegistrarPagamentoTaxa(120m, new DateOnly(2027, 1, 5));
        pagar.Should().Throw<DomainException>().WithMessage("*não foi aprovada*");
    }

    [Fact]
    public void Estornar_a_taxa_volta_para_aguardando_pagamento()
    {
        var i = Nova();
        i.AprovarAssociacao();
        var pagamento = i.RegistrarPagamentoTaxa(120m, new DateOnly(2027, 1, 5));

        i.EstornarPagamento(pagamento.Id, "Pago em duplicidade", "admin");
        i.StatusAssociacao.Should().Be(StatusInscricaoCategoria.AguardandoPagamento);
        i.AssociacaoEfetivada.Should().BeFalse();
    }

    [Fact]
    public void Recusar_exige_motivo_e_so_vale_para_pendente_e_pode_reabrir()
    {
        var i = Nova();
        var semMotivo = () => i.RecusarAssociacao(" ");
        semMotivo.Should().Throw<DomainException>();

        i.RecusarAssociacao("Cadastro incompleto");
        i.StatusAssociacao.Should().Be(StatusInscricaoCategoria.Recusada);
        i.MotivoRecusaAssociacao.Should().Be("Cadastro incompleto");

        var aprovarRecusada = () => i.AprovarAssociacao();
        aprovarRecusada.Should().Throw<DomainException>();

        i.ReabrirAssociacao();
        i.StatusAssociacao.Should().Be(StatusInscricaoCategoria.Pendente);
    }

    [Fact]
    public void Desfazer_a_aprovacao_volta_para_pendente()
    {
        var i = Nova();
        i.AprovarAssociacao();
        i.DesfazerAprovacaoAssociacao();
        i.StatusAssociacao.Should().Be(StatusInscricaoCategoria.Pendente);
    }

    [Fact]
    public void Incluir_em_categoria_aproveita_a_taxa_ja_paga()
    {
        var i = Nova();
        i.AprovarAssociacao();
        i.RegistrarPagamentoTaxa(120m, new DateOnly(2027, 1, 5));

        var pedido = i.IncluirEmCategoria(Guid.NewGuid());
        i.SoAssociacao.Should().BeFalse();
        i.AssociacaoEfetivada.Should().BeTrue("a pessoa continua associada na temporada");
        pedido.Status.Should().Be(StatusInscricaoCategoria.Pendente);

        i.AprovarCategoria(pedido.Id, null, false);
        pedido.Status.Should().Be(StatusInscricaoCategoria.Efetivada, "a taxa da ficha já estava paga");
    }

    [Fact]
    public void Associacao_recusada_nao_inclui_em_categoria_e_ficha_com_categoria_nao_e_so_associacao()
    {
        var recusada = Nova();
        recusada.RecusarAssociacao("Não é elegível");
        var incluir = () => recusada.IncluirEmCategoria(Guid.NewGuid());
        incluir.Should().Throw<DomainException>().WithMessage("*reabra*");

        var comCategoria = new Inscricao(Guid.NewGuid(), Guid.NewGuid(), null, null, null, false, null, true);
        comCategoria.AdicionarCategoria(Guid.NewGuid());
        var marcar = () => comCategoria.MarcarSoAssociacao(Guid.NewGuid());
        marcar.Should().Throw<DomainException>();
        var aprovar = () => comCategoria.AprovarAssociacao();
        aprovar.Should().Throw<DomainException>();
    }
}

/// <summary>Ficha só de associação pela API de verdade. Exigem SQL Server (SISMASTER_TESTE_SEM_BANCO=1 os dispensa).</summary>
[Collection(ColecaoApi.Nome)]
public class AssociacaoSemCategoriaApiTests
{
    private static readonly bool SemBanco = Environment.GetEnvironmentVariable("SISMASTER_TESTE_SEM_BANCO") == "1";
    private readonly ApiFactory _fabrica;

    public AssociacaoSemCategoriaApiTests(ApiFactory fabrica) => _fabrica = fabrica;

    private static async Task<(HttpStatusCode Status, string Corpo)> Chamar(HttpClient c, HttpMethod m, string url, object? corpo = null)
    {
        var req = new HttpRequestMessage(m, url);
        if (corpo is not null) req.Content = JsonContent.Create(corpo);
        var resp = await c.SendAsync(req);
        return (resp.StatusCode, await resp.Content.ReadAsStringAsync());
    }

    // CPF válido e único por chamada: a pessoa é reconhecida pelo CPF, então reaproveitar o de outro teste misturaria os cadastros.
    private static int _semente = 7_000_000;
    private static string CpfUnico()
    {
        var n = Interlocked.Add(ref _semente, 1013);
        var b = (100000000 + n * 7919 % 800000000).ToString()[..9].Select(c => c - '0').ToArray();
        int Dv(int[] a) { var s = a.Select((x, i) => x * (a.Length + 1 - i)).Sum(); var r = s * 10 % 11; return r == 10 ? 0 : r; }
        var d1 = Dv(b);
        var d2 = Dv([.. b, d1]);
        return string.Concat(b) + d1 + d2;
    }

    private static object Envio(Guid temporada, string cpf, string nome, Guid[] categorias, bool soAssociacao) => new
    {
        temporadaId = temporada, nome, cpf, nascimento = "1975-03-20", sexo = "Feminino", email = $"{cpf}@exemplo.test",
        telefone = "71999990000", consentimentoLgpd = true, temporadaCategoriaIds = categorias, soAssociacao,
    };

    private static async Task<JsonElement> Ficha(HttpClient admin, Guid temporada, string nome)
    {
        var fichas = JsonDocument.Parse((await Chamar(admin, HttpMethod.Get, $"/api/temporadas/{temporada}/inscricoes")).Corpo).RootElement;
        return fichas.EnumerateArray().Single(f => f.GetProperty("pessoa").GetProperty("nome").GetString() == nome).Clone();
    }

    [Fact]
    public async Task Associacao_sem_categoria_segue_ate_a_taxa_e_depois_vira_participacao_pela_diretoria()
    {
        if (SemBanco) return;
        var admin = _fabrica.ClienteCom(ApiFactory.Token("Administrador"));
        var e = await DadosDeTeste.CriarAsync(admin, "SoAssociacao");
        var tc = JsonDocument.Parse((await Chamar(admin, HttpMethod.Get, $"/api/temporadas/{e.TemporadaId}")).Corpo).RootElement
            .GetProperty("categorias").EnumerateArray().First().GetProperty("id").GetGuid();
        (await Chamar(admin, HttpMethod.Patch, $"/api/temporadas/{e.TemporadaId}/taxa-inscricao", new { taxa = 120 })).Status.Should().Be(HttpStatusCode.NoContent);

        var cpf = CpfUnico();
        // Pedido sem categoria
        (await Chamar(admin, HttpMethod.Post, "/api/inscricoes", Envio(e.TemporadaId, cpf, "Marta Souza Rocha", [], true))).Status.Should().Be(HttpStatusCode.NoContent);
        var ficha = await Ficha(admin, e.TemporadaId, "Marta Souza Rocha");
        var id = ficha.GetProperty("id").GetGuid();
        ficha.GetProperty("soAssociacao").GetBoolean().Should().BeTrue();
        ficha.GetProperty("categorias").GetArrayLength().Should().Be(0);
        ficha.GetProperty("associacao").GetProperty("status").GetString().Should().Be("Pendente");

        // Uma só inscrição ativa por pessoa e temporada
        (await Chamar(admin, HttpMethod.Post, "/api/inscricoes", Envio(e.TemporadaId, cpf, "Marta Souza Rocha", [], true))).Status.Should().Be(HttpStatusCode.BadRequest);
        (await Chamar(admin, HttpMethod.Post, "/api/inscricoes", Envio(e.TemporadaId, cpf, "Marta Souza Rocha", [tc], false))).Status.Should().Be(HttpStatusCode.BadRequest);
        // Sem categoria e sem ser só associação: pedido inválido
        (await Chamar(admin, HttpMethod.Post, "/api/inscricoes", Envio(e.TemporadaId, CpfUnico(), "Outra Pessoa", [], false))).Status.Should().Be(HttpStatusCode.BadRequest);

        // Taxa antes da aprovação é recusada; depois da aprovação, efetiva
        (await Chamar(admin, HttpMethod.Post, $"/api/inscricoes/{id}/pagamentos/taxa", new { dataPagamento = "2027-01-06" })).Status.Should().Be(HttpStatusCode.BadRequest);
        (await Chamar(admin, HttpMethod.Post, $"/api/inscricoes/{id}/associacao/aprovar", new { })).Status.Should().BeOneOf(HttpStatusCode.OK, HttpStatusCode.NoContent);
        (await Ficha(admin, e.TemporadaId, "Marta Souza Rocha")).GetProperty("associacao").GetProperty("status").GetString().Should().Be("AguardandoPagamento");
        (await Chamar(admin, HttpMethod.Post, $"/api/inscricoes/{id}/pagamentos/taxa", new { dataPagamento = "2027-01-06" })).Status.Should().Be(HttpStatusCode.NoContent);
        ficha = await Ficha(admin, e.TemporadaId, "Marta Souza Rocha");
        ficha.GetProperty("associacao").GetProperty("status").GetString().Should().Be("Efetivada");
        ficha.GetProperty("financeiro").GetProperty("taxaPaga").GetBoolean().Should().BeTrue();

        // Gerar cobranças ignora a ficha sem categoria
        (await Chamar(admin, HttpMethod.Post, $"/api/temporadas/{e.TemporadaId}/gerar-cobrancas")).Status.Should().NotBe(HttpStatusCode.InternalServerError);
        (await Ficha(admin, e.TemporadaId, "Marta Souza Rocha")).GetProperty("financeiro").GetProperty("cobrancaGerada").GetBoolean().Should().BeFalse();

        // A diretoria inclui em categoria: a taxa já paga é aproveitada
        var incluir = await Chamar(admin, HttpMethod.Post, $"/api/inscricoes/{id}/incluir-em-categoria",
            new { temporadaCategoriaId = tc, alturaCm = 170, pesoKg = 65, posicao = "Armadora", possuiPlanoSaude = false });
        incluir.Status.Should().BeOneOf(HttpStatusCode.OK, HttpStatusCode.NoContent);
        ficha = await Ficha(admin, e.TemporadaId, "Marta Souza Rocha");
        ficha.GetProperty("soAssociacao").GetBoolean().Should().BeFalse();
        ficha.GetProperty("dados").GetProperty("alturaCm").GetInt32().Should().Be(170);
        var pedido = ficha.GetProperty("categorias").EnumerateArray().Single();
        pedido.GetProperty("status").GetString().Should().Be("Pendente");
        (await Chamar(admin, HttpMethod.Patch, $"/api/inscricoes-categorias/{pedido.GetProperty("id").GetGuid()}/aprovar", new { justificativaExcecao = "Teste" })).Status.Should().Be(HttpStatusCode.NoContent);
        (await Ficha(admin, e.TemporadaId, "Marta Souza Rocha")).GetProperty("categorias").EnumerateArray().Single()
            .GetProperty("status").GetString().Should().Be("Efetivada");

        // Só vale para ficha de associação
        (await Chamar(admin, HttpMethod.Post, $"/api/inscricoes/{id}/associacao/aprovar", new { })).Status.Should().Be(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task Associacao_recusada_pede_motivo_e_pode_ser_reaberta()
    {
        if (SemBanco) return;
        var admin = _fabrica.ClienteCom(ApiFactory.Token("Administrador"));
        var e = await DadosDeTeste.CriarAsync(admin, "SoAssociacaoRecusa");

        (await Chamar(admin, HttpMethod.Post, "/api/inscricoes", Envio(e.TemporadaId, CpfUnico(), "Lúcia Campos", [], true))).Status.Should().Be(HttpStatusCode.NoContent);
        var id = (await Ficha(admin, e.TemporadaId, "Lúcia Campos")).GetProperty("id").GetGuid();

        (await Chamar(admin, HttpMethod.Post, $"/api/inscricoes/{id}/associacao/recusar", new { motivo = "" })).Status.Should().Be(HttpStatusCode.BadRequest);
        (await Chamar(admin, HttpMethod.Post, $"/api/inscricoes/{id}/associacao/recusar", new { motivo = "Cadastro duplicado" })).Status.Should().BeOneOf(HttpStatusCode.OK, HttpStatusCode.NoContent);
        var ficha = await Ficha(admin, e.TemporadaId, "Lúcia Campos");
        ficha.GetProperty("associacao").GetProperty("status").GetString().Should().Be("Recusada");
        ficha.GetProperty("associacao").GetProperty("motivo").GetString().Should().Be("Cadastro duplicado");

        (await Chamar(admin, HttpMethod.Post, $"/api/inscricoes/{id}/associacao/reabrir")).Status.Should().BeOneOf(HttpStatusCode.OK, HttpStatusCode.NoContent);
        (await Ficha(admin, e.TemporadaId, "Lúcia Campos")).GetProperty("associacao").GetProperty("status").GetString().Should().Be("Pendente");
    }
}
