using System.Net;
using SisMaster.WebApps.WebApi.Application.Pagamentos;
using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using SisMaster.WebApps.WebApi.Domain.Participantes;
using Microsoft.Extensions.DependencyInjection;
using SisMaster.WebApi.Core.Autorizacao;
using SisMaster.WebApi.Core.Usuarios;
using SisMaster.WebApps.WebApi.Data;
using System.Net.Http.Json;
using System.Text.Json;
using FluentAssertions;
using Xunit;

namespace SisMaster.WebApps.Tests.Seguranca;

/// <summary>
/// A anuidade é do período: quem entra num campeonato de associados paga a anuidade uma vez e fica associado no período inteiro.
/// No segundo campeonato do mesmo período já é associado (paga só a taxa do torneio, se houver). Campeonato aberto não cobra anuidade.
/// </summary>
[Collection(ColecaoApi.Nome)]
public class AnuidadeDoPeriodoApiTests
{
    private static readonly bool SemBanco = Environment.GetEnvironmentVariable("SISMASTER_TESTE_SEM_BANCO") == "1";
    private readonly ApiFactory _fabrica;

    public AnuidadeDoPeriodoApiTests(ApiFactory fabrica) => _fabrica = fabrica;

    private static string CpfValido(int n)
    {
        var b = (100000000 + n * 7919 % 800000000).ToString()[..9].Select(c => c - '0').ToArray();
        int Dv(int[] a) { var s = a.Select((x, i) => x * (a.Length + 1 - i)).Sum(); var r = s * 10 % 11; return r == 10 ? 0 : r; }
        var d1 = Dv(b);
        var d2 = Dv([.. b, d1]);
        return string.Concat(b) + d1 + d2;
    }

    private sealed record Torneio(Guid Id, Guid Tc);

    private sealed class Cenario
    {
        public HttpClient Admin = null!;
        public Guid AssociacaoId, PeriodoId, CategoriaId;
        public int Ano;
        public async Task<Torneio> NovoAsync(string nome, decimal? taxa, bool aberto = false)
        {
            var send = (HttpMethod m, string u, object? b) => DadosDeTeste.Enviar(Admin, m, u, b);
            await send(HttpMethod.Post, $"/api/associacoes/{AssociacaoId}/campeonatos", new { nome });
            var campeonato = (await send(HttpMethod.Get, $"/api/associacoes/{AssociacaoId}", null)).GetProperty("campeonatos").EnumerateArray()
                .First(c => c.GetProperty("nome").GetString() == nome).GetProperty("id").GetGuid();
            var hoje = DateTime.UtcNow;
            await send(HttpMethod.Post, $"/api/campeonatos/{campeonato}/temporadas",
                new { ano = Ano, periodoId = PeriodoId, dataInicioInscricoes = hoje.AddDays(-1), dataFimInscricoes = hoje.AddDays(30) });
            var temporada = (await send(HttpMethod.Get, $"/api/campeonatos/{campeonato}", null)).GetProperty("temporadas").EnumerateArray().First().GetProperty("id").GetGuid();
            await send(HttpMethod.Post, $"/api/temporadas/{temporada}/categorias", new { categoriaId = CategoriaId });
            var tc = (await send(HttpMethod.Get, $"/api/temporadas/{temporada}", null)).GetProperty("categorias").EnumerateArray().First().GetProperty("id").GetGuid();
            if (aberto) await send(HttpMethod.Patch, $"/api/temporadas/{temporada}/publico", new { publico = "Aberto" });
            if (taxa is not null) await send(HttpMethod.Patch, $"/api/temporadas/{temporada}/taxa-inscricao", new { taxa });
            await send(HttpMethod.Patch, $"/api/campeonatos/{campeonato}/temporadas/{temporada}/encerrar-inscricoes", new { });
            return new Torneio(temporada, tc);
        }

        /// <summary>Inscreve a pessoa e aprova o pedido; devolve a ficha como a gestão a vê.</summary>
        public async Task<JsonElement> InscreverEAprovarAsync(Torneio t, int cpfSemente, string nome)
        {
            var send = (HttpMethod m, string u, object? b) => DadosDeTeste.Enviar(Admin, m, u, b);
            await send(HttpMethod.Post, "/api/inscricoes", new
            {
                temporadaId = t.Id, nome, cpf = CpfValido(cpfSemente), nascimento = "1970-05-10", sexo = "Masculino", email = $"p{cpfSemente}@exemplo.test",
                telefone = "71999990000", alturaCm = 180, pesoKg = 80, posicao = "Ala", consentimentoLgpd = true, temporadaCategoriaIds = new[] { t.Tc },
            });
            var ficha = await FichaAsync(t, nome);
            await send(HttpMethod.Patch, $"/api/inscricoes-categorias/{ficha.GetProperty("categorias")[0].GetProperty("id").GetGuid()}/aprovar", new { });
            return await FichaAsync(t, nome);
        }

        public async Task<JsonElement> FichaAsync(Torneio t, string nome) =>
            (await DadosDeTeste.Enviar(Admin, HttpMethod.Get, $"/api/temporadas/{t.Id}/inscricoes")).EnumerateArray()
                .DefaultIfEmpty(default).First(f => f.ValueKind == JsonValueKind.Undefined ? throw new InvalidOperationException($"nenhuma ficha na temporada {t.Id} ao buscar {nome}") : true && f.GetProperty("pessoa").GetProperty("nome").GetString() == nome);

        public async Task<HttpResponseMessage> PagarAsync(JsonElement ficha) =>
            await Admin.PostAsJsonAsync($"/api/inscricoes/{ficha.GetProperty("id").GetGuid()}/pagamentos/taxa", new { dataPagamento = $"{Ano}-06-15" });
    }

    private async Task<Cenario> NovoCenarioAsync(string nome, decimal anuidade)
    {
        var admin = _fabrica.ClienteCom(ApiFactory.Token("Administrador"));
        var send = (HttpMethod m, string u, object? b) => DadosDeTeste.Enviar(admin, m, u, b);
        await send(HttpMethod.Post, "/api/associacoes", new { nome = $"Associação {nome}", sigla = nome.Length > 8 ? nome[..8] : nome, uf = "BA" });
        var assoc = (await send(HttpMethod.Get, "/api/associacoes", null)).EnumerateArray()
            .First(a => a.GetProperty("nome").GetString() == $"Associação {nome}").GetProperty("id").GetGuid();
        await send(HttpMethod.Post, $"/api/associacoes/{assoc}/categorias",
            new { nome = "Master 40+", idadeMinima = 40, sexo = "Masculino", aceitaAbaixoIdadeMinima = false, minimoPeriodosEmQuadra = 1, minimoPeriodosForaQuadra = 1 });
        var categoria = (await send(HttpMethod.Get, $"/api/associacoes/{assoc}/categorias", null)).EnumerateArray().First().GetProperty("id").GetGuid();
        var ano = DateTime.UtcNow.Year;
        var criado = await send(HttpMethod.Post, $"/api/associacoes/{assoc}/periodos", new { nome = ano.ToString(), inicio = $"{ano}-01-01", fim = $"{ano}-12-31", anuidade });
        var periodo = (criado.TryGetProperty("data", out var d) ? d : criado).GetProperty("id").GetGuid();
        return new Cenario { Admin = admin, AssociacaoId = assoc, PeriodoId = periodo, CategoriaId = categoria, Ano = ano };
    }

    private static decimal Num(JsonElement f, string campo) => f.GetProperty("financeiro").GetProperty(campo).GetDecimal();

    [Fact]
    public async Task A_anuidade_e_paga_uma_vez_no_periodo_e_o_segundo_campeonato_cobra_so_a_taxa_do_torneio()
    {
        if (SemBanco) return;
        var c = await NovoCenarioAsync("AnuUma", 300m);
        var a = await c.NovoAsync("Campeonato A", taxa: null);
        var b = await c.NovoAsync("Campeonato B", taxa: 50m);

        // 1º campeonato de associados: deve a anuidade do período (o torneio não tem taxa)
        var fichaA = await c.InscreverEAprovarAsync(a, 97101, "Ozias Anuidade");
        Num(fichaA, "taxaDevida").Should().Be(300m);
        Num(fichaA, "anuidadeDevida").Should().Be(300m);
        (await c.PagarAsync(fichaA)).StatusCode.Should().Be(HttpStatusCode.NoContent);

        fichaA = await c.FichaAsync(a, "Ozias Anuidade");
        fichaA.GetProperty("categorias")[0].GetProperty("status").GetString().Should().Be("Efetivada");
        // a anuidade não abate o valor final da ficha: o que conta como pago do torneio continua zero
        Num(fichaA, "totalPago").Should().Be(0m);
        Num(fichaA, "totalAnuidadePaga").Should().Be(300m);
        fichaA.GetProperty("financeiro").GetProperty("pagamentos")[0].GetProperty("valorAnuidade").GetDecimal().Should().Be(300m);

        // 2º campeonato de associados no mesmo período: já é associado, paga só a taxa do torneio
        var fichaB = await c.InscreverEAprovarAsync(b, 97101, "Ozias Anuidade");
        Num(fichaB, "anuidadeDevida").Should().Be(0m);
        Num(fichaB, "taxaDevida").Should().Be(50m);
        fichaB.GetProperty("financeiro").GetProperty("jaAssociadoNoPeriodo").GetBoolean().Should().BeTrue();
        (await c.PagarAsync(fichaB)).StatusCode.Should().Be(HttpStatusCode.NoContent);
        fichaB = await c.FichaAsync(b, "Ozias Anuidade");
        Num(fichaB, "totalPago").Should().Be(50m);
        Num(fichaB, "totalAnuidadePaga").Should().Be(0m);

        // o quadro associativo do período tem a pessoa uma vez só, com os dois campeonatos de origem
        var quadro = JsonDocument.Parse(await c.Admin.GetStringAsync($"/api/associacoes/{c.AssociacaoId}/periodos/{c.PeriodoId}/associados")).RootElement;
        var associados = (quadro.TryGetProperty("data", out var d) ? d : quadro).GetProperty("associados");
        associados.GetArrayLength().Should().Be(1);
        associados[0].GetProperty("origem").GetString().Should().Contain("Campeonato A").And.Contain("Campeonato B");
    }

    [Fact]
    public async Task O_envio_da_ficha_registra_o_consentimento_para_o_periodo_e_ele_nao_pode_ser_revogado()
    {
        if (SemBanco) return;
        var c = await NovoCenarioAsync("Consent", 300m);
        var torneio = await c.NovoAsync("Campeonato Cs", taxa: null);
        var ficha = await c.InscreverEAprovarAsync(torneio, 98741, "Consente Da Silva");
        var id = ficha.GetProperty("id").GetGuid();
        static JsonElement Dados(string corpo) { var r = JsonDocument.Parse(corpo).RootElement; return r.ValueKind == JsonValueKind.Object && r.TryGetProperty("data", out var d) ? d : r; }

        var lista = Dados(await c.Admin.GetStringAsync($"/api/inscricoes/{id}/consentimentos"));
        var dados = lista.EnumerateArray().Single(x => x.GetProperty("finalidade").GetString() == "TratamentoDeDados");
        dados.GetProperty("inscricaoId").GetGuid().Should().Be(id);
        dados.GetProperty("periodoId").GetGuid().Should().NotBeEmpty();
        dados.GetProperty("versao").GetString().Should().NotBeNullOrWhiteSpace();
        dados.TryGetProperty("vigente", out _).Should().BeFalse("o aceite vale para o período e não tem estado de revogação");

        // não existe rota para revogar: o aceite é a prova do que foi aceito
        var consentimentoId = dados.GetProperty("id").GetGuid();
        var tentativa = await c.Admin.PostAsJsonAsync($"/api/inscricoes/{id}/consentimentos/{consentimentoId}/revogar", new { motivo = "Pedido do titular" });
        tentativa.StatusCode.Should().BeOneOf(HttpStatusCode.NotFound, HttpStatusCode.MethodNotAllowed);
        Dados(await c.Admin.GetStringAsync($"/api/inscricoes/{id}/consentimentos")).EnumerateArray().Should().Contain(x => x.GetProperty("id").GetGuid() == consentimentoId);
    }

    [Fact]
    public async Task O_filtro_global_esconde_as_fichas_de_outra_associacao_do_usuario_de_associacao()
    {
        if (SemBanco) return;
        var c1 = await NovoCenarioAsync("Esc1", 300m);
        var c2 = await NovoCenarioAsync("Esc2", 300m);
        var f1 = await c1.InscreverEAprovarAsync(await c1.NovoAsync("Campeonato E1", taxa: null), 98751, "Escopo Um");
        var f2 = await c2.InscreverEAprovarAsync(await c2.NovoAsync("Campeonato E2", taxa: null), 98752, "Escopo Dois");
        var id1 = f1.GetProperty("id").GetGuid();
        var id2 = f2.GetProperty("id").GetGuid();

        using var escopo = _fabrica.Services.CreateScope();
        var opcoes = escopo.ServiceProvider.GetRequiredService<DbContextOptions<CampeonatoDbContext>>();
        static ClaimsPrincipal Usuario(string perfil, params Guid[] associacoes) => new(new ClaimsIdentity(
            new[] { new Claim(ClaimTypes.Role, perfil) }.Concat(associacoes.Select(a => new Claim(TiposDeClaim.Associacao, a.ToString()))), "teste"));

        await using (var daAssociacao1 = new CampeonatoDbContext(opcoes, new AcessoDoUsuario(Usuario(Perfis.AdministradorDeAssociacao, c1.AssociacaoId))))
        {
            (await daAssociacao1.Inscricoes.AnyAsync(i => i.Id == id1)).Should().BeTrue();
            (await daAssociacao1.Inscricoes.AnyAsync(i => i.Id == id2)).Should().BeFalse("a ficha é de outra associação");
        }
        await using (var administrador = new CampeonatoDbContext(opcoes, new AcessoDoUsuario(Usuario(Perfis.Administrador))))
        {
            (await administrador.Inscricoes.AnyAsync(i => i.Id == id1)).Should().BeTrue();
            (await administrador.Inscricoes.AnyAsync(i => i.Id == id2)).Should().BeTrue();
        }
        await using (var semUsuario = new CampeonatoDbContext(opcoes))
            (await semUsuario.Inscricoes.AnyAsync(i => i.Id == id2)).Should().BeTrue("tarefas de fundo e rotas públicas não são limitadas por associação");
    }

    [Fact]
    public async Task O_filtro_global_cobre_campeonato_temporada_categoria_e_o_que_vem_abaixo()
    {
        if (SemBanco) return;
        var c1 = await NovoCenarioAsync("EscA1", 300m);
        var c2 = await NovoCenarioAsync("EscA2", 300m);
        var t1 = await c1.NovoAsync("Campeonato Esc A1", taxa: null);
        var t2 = await c2.NovoAsync("Campeonato Esc A2", taxa: null);
        // uma pessoa associada em cada associação (vínculo, adesão e consentimentos de cada período)
        foreach (var (cenario, torneio, cpf, nome) in new[] { (c1, t1, 98781, "Escopo Vinculo Um"), (c2, t2, 98782, "Escopo Vinculo Dois") })
        {
            var ficha = await cenario.InscreverEAprovarAsync(torneio, cpf, nome);
            (await cenario.PagarAsync(ficha)).StatusCode.Should().Be(HttpStatusCode.NoContent);
        }

        using var escopo = _fabrica.Services.CreateScope();
        var opcoes = escopo.ServiceProvider.GetRequiredService<DbContextOptions<CampeonatoDbContext>>();
        static ClaimsPrincipal Usuario(string perfil, params Guid[] associacoes) => new(new ClaimsIdentity(
            new[] { new Claim(ClaimTypes.Role, perfil) }.Concat(associacoes.Select(a => new Claim(TiposDeClaim.Associacao, a.ToString()))), "teste"));

        await using (var daAssociacao1 = new CampeonatoDbContext(opcoes, new AcessoDoUsuario(Usuario(Perfis.AdministradorDeAssociacao, c1.AssociacaoId))))
        {
            (await daAssociacao1.Temporadas.AnyAsync(t => t.Id == t1.Id)).Should().BeTrue();
            (await daAssociacao1.Temporadas.AnyAsync(t => t.Id == t2.Id)).Should().BeFalse("a temporada é de outra associação");
            (await daAssociacao1.TemporadaCategorias.AnyAsync(tc => tc.Id == t2.Tc)).Should().BeFalse();
            (await daAssociacao1.Campeonatos.AnyAsync(c => c.AssociacaoId == c2.AssociacaoId)).Should().BeFalse();
            (await daAssociacao1.Campeonatos.AnyAsync(c => c.AssociacaoId == c1.AssociacaoId)).Should().BeTrue();
            (await daAssociacao1.Categorias.AnyAsync(c => c.AssociacaoId == c2.AssociacaoId)).Should().BeFalse();
            (await daAssociacao1.Categorias.AnyAsync(c => c.AssociacaoId == c1.AssociacaoId)).Should().BeTrue();
            // o que vem abaixo (equipes, jogos, súmulas) também passa pelo filtro, e a consulta é traduzida para SQL sem erro
            (await daAssociacao1.Equipes.CountAsync(e => e.TemporadaCategoriaId == t2.Tc)).Should().Be(0);
            (await daAssociacao1.Jogos.CountAsync(j => j.TemporadaId == t2.Id)).Should().Be(0);
            (await daAssociacao1.Sumulas.CountAsync()).Should().BeGreaterThanOrEqualTo(0);

            // período e o que depende dele: só o da própria associação
            (await daAssociacao1.PeriodosDaAssociacao.AnyAsync(p => p.Id == c1.PeriodoId)).Should().BeTrue();
            (await daAssociacao1.PeriodosDaAssociacao.AnyAsync(p => p.Id == c2.PeriodoId)).Should().BeFalse();
            (await daAssociacao1.AssociadosEfetivados.AnyAsync(v => v.PeriodoId == c1.PeriodoId)).Should().BeTrue();
            (await daAssociacao1.AssociadosEfetivados.AnyAsync(v => v.PeriodoId == c2.PeriodoId)).Should().BeFalse("o vínculo é do período de outra associação");
            (await daAssociacao1.Adesoes.AnyAsync(a => a.PeriodoId == c2.PeriodoId)).Should().BeFalse();
            (await daAssociacao1.ConsentimentosRegistrados.AnyAsync(x => x.PeriodoId == c1.PeriodoId)).Should().BeTrue();
            (await daAssociacao1.ConsentimentosRegistrados.AnyAsync(x => x.PeriodoId == c2.PeriodoId)).Should().BeFalse();
            (await daAssociacao1.Mandatos.AnyAsync(m => m.AssociacaoId == c2.AssociacaoId)).Should().BeFalse();
            (await daAssociacao1.DespesasDoPeriodo.AnyAsync(d => d.PeriodoId == c2.PeriodoId)).Should().BeFalse();
            (await daAssociacao1.CobrancasDoPeriodo.AnyAsync(d => d.PeriodoId == c2.PeriodoId)).Should().BeFalse();
            (await daAssociacao1.PaginasPublicas.AnyAsync(p => p.AssociacaoId == c2.AssociacaoId)).Should().BeFalse();
            (await daAssociacao1.VersoesLegais.AnyAsync(v => v.AssociacaoId == c2.AssociacaoId)).Should().BeFalse();
            // competição, súmula e inscrição de equipe: as consultas passam pelo filtro e são traduzidas para SQL sem erro
            (await daAssociacao1.Fases.CountAsync(f => f.TemporadaCategoriaId == t2.Tc)).Should().Be(0);
            (await daAssociacao1.Grupos.CountAsync()).Should().BeGreaterThanOrEqualTo(0);
            (await daAssociacao1.Confrontos.CountAsync()).Should().BeGreaterThanOrEqualTo(0);
            (await daAssociacao1.FaseEquipes.CountAsync()).Should().BeGreaterThanOrEqualTo(0);
            (await daAssociacao1.SorteiosDeDesempate.CountAsync()).Should().BeGreaterThanOrEqualTo(0);
            (await daAssociacao1.Atletas.CountAsync()).Should().BeGreaterThanOrEqualTo(0);
            (await daAssociacao1.SumulaTimes.CountAsync()).Should().BeGreaterThanOrEqualTo(0);
            (await daAssociacao1.SumulaJogadores.CountAsync()).Should().BeGreaterThanOrEqualTo(0);
            (await daAssociacao1.EventosSumula.CountAsync()).Should().BeGreaterThanOrEqualTo(0);
            (await daAssociacao1.SubstituicoesSumula.CountAsync()).Should().BeGreaterThanOrEqualTo(0);
            (await daAssociacao1.SumulaDadosExternos.CountAsync()).Should().BeGreaterThanOrEqualTo(0);
            (await daAssociacao1.InscricoesDeEquipe.CountAsync(i => i.TemporadaId == t2.Id)).Should().Be(0);
            (await daAssociacao1.ConvitesDeAtleta.CountAsync()).Should().BeGreaterThanOrEqualTo(0);
            (await daAssociacao1.CargosDoMandato.CountAsync()).Should().BeGreaterThanOrEqualTo(0);
        }
        await using (var administrador = new CampeonatoDbContext(opcoes, new AcessoDoUsuario(Usuario(Perfis.Administrador))))
        {
            (await administrador.Temporadas.AnyAsync(t => t.Id == t1.Id)).Should().BeTrue();
            (await administrador.Temporadas.AnyAsync(t => t.Id == t2.Id)).Should().BeTrue();
            (await administrador.Categorias.AnyAsync(c => c.AssociacaoId == c2.AssociacaoId)).Should().BeTrue();
            (await administrador.AssociadosEfetivados.AnyAsync(v => v.PeriodoId == c2.PeriodoId)).Should().BeTrue();
            (await administrador.ConsentimentosRegistrados.AnyAsync(x => x.PeriodoId == c2.PeriodoId)).Should().BeTrue();
        }
        await using (var semUsuario = new CampeonatoDbContext(opcoes))
            (await semUsuario.Temporadas.AnyAsync(t => t.Id == t2.Id)).Should().BeTrue("rotas públicas e tarefas de fundo não são limitadas por associação");
    }

    /// <summary>Faz a segunda gravação de cada ciclo falhar: a primeira grava a ficha, a segunda seria a do vínculo.</summary>
    private sealed class FalhaNaSegundaGravacao : SaveChangesInterceptor
    {
        private int _chamadas;
        public override ValueTask<InterceptionResult<int>> SavingChangesAsync(DbContextEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default)
        {
            if (++_chamadas == 2) throw new InvalidOperationException("falha simulada na gravação do vínculo");
            return base.SavingChangesAsync(eventData, result, cancellationToken);
        }
    }

    [Fact]
    public async Task A_ficha_e_o_vinculo_sao_gravados_juntos_ou_nenhum_dos_dois()
    {
        if (SemBanco) return;
        var c = await NovoCenarioAsync("Atomo", 300m);
        var torneio = await c.NovoAsync("Campeonato At", taxa: null);
        var ficha = await c.InscreverEAprovarAsync(torneio, 98761, "Atomico Da Silva");
        var fichaId = ficha.GetProperty("id").GetGuid();

        using var escopo = _fabrica.Services.CreateScope();
        var banco = escopo.ServiceProvider.GetRequiredService<CampeonatoDbContext>().Database.GetConnectionString();
        var opcoes = new DbContextOptionsBuilder<CampeonatoDbContext>().UseSqlServer(banco).AddInterceptors(new FalhaNaSegundaGravacao()).Options;

        await using (var contexto = new CampeonatoDbContext(opcoes))
        {
            var entidade = await contexto.Inscricoes.Include(i => i.Categorias).Include(i => i.Pagamentos).SingleAsync(i => i.Id == fichaId);
            contexto.Add(entidade.RegistrarPagamentoTaxa(300m, 300m, new DateOnly(c.Ano, 6, 15)));
            var gravar = () => contexto.SaveChangesAsync();
            await gravar.Should().ThrowAsync<InvalidOperationException>().WithMessage("*vínculo*");
        }

        // nada ficou pela metade: a ficha continua aguardando pagamento, sem pagamento e sem vínculo
        await using var conferencia = new CampeonatoDbContext(escopo.ServiceProvider.GetRequiredService<DbContextOptions<CampeonatoDbContext>>());
        var depois = await conferencia.Inscricoes.AsNoTracking().Include(i => i.Categorias).Include(i => i.Pagamentos).SingleAsync(i => i.Id == fichaId);
        depois.Pagamentos.Should().BeEmpty();
        depois.Categorias.Should().OnlyContain(x => x.Status == StatusInscricaoCategoria.AguardandoPagamento);
        (await conferencia.AssociadosEfetivados.AnyAsync(v => v.PessoaId == depois.PessoaId && v.PeriodoId == c.PeriodoId)).Should().BeFalse();

        // e sem falha, as duas coisas entram juntas
        (await c.PagarAsync(ficha)).StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await conferencia.AssociadosEfetivados.AnyAsync(v => v.PessoaId == depois.PessoaId && v.PeriodoId == c.PeriodoId)).Should().BeTrue();
    }

    [Fact]
    public async Task O_balanco_do_periodo_acompanha_pagamento_estorno_despesa_e_o_fechamento_das_contas()
    {
        if (SemBanco) return;
        var c = await NovoCenarioAsync("Balan", 300m);
        var torneio = await c.NovoAsync("Campeonato Ba", taxa: 50m);
        static JsonElement Dados(string corpo) { var r = JsonDocument.Parse(corpo).RootElement; return r.ValueKind == JsonValueKind.Object && r.TryGetProperty("data", out var d) ? d : r; }
        async Task<JsonElement> BalancoAsync() => Dados(await c.Admin.GetStringAsync($"/api/associacoes/{c.AssociacaoId}/periodos/{c.PeriodoId}/balanco"));
        async Task<HttpResponseMessage> DespesaAsync(decimal valor) => await c.Admin.PostAsJsonAsync($"/api/associacoes/{c.AssociacaoId}/periodos/{c.PeriodoId}/despesas",
            new { data = $"{c.Ano}-07-01", descricao = "Quadra", categoria = "Quadra", valor });
        static decimal Receita(JsonElement b, string origem) =>
            b.GetProperty("receitas").EnumerateArray().Single(r => r.GetProperty("origem").GetString()!.StartsWith(origem)).GetProperty("valor").GetDecimal();

        // aprovada e sem pagar: nada recebido, a receber a taxa do torneio e a anuidade
        var ficha = await c.InscreverEAprovarAsync(torneio, 98791, "Balanco Da Silva");
        var antes = await BalancoAsync();
        antes.GetProperty("totalReceitas").GetDecimal().Should().Be(0m);
        antes.GetProperty("aReceber").GetDecimal().Should().Be(350m);
        antes.GetProperty("aReceberDetalhe").GetProperty("taxas").GetDecimal().Should().Be(50m);
        antes.GetProperty("aReceberDetalhe").GetProperty("anuidades").GetDecimal().Should().Be(300m);

        // pagou: anuidade e taxa viram receita, separadas, e nada mais a receber
        (await c.PagarAsync(ficha)).StatusCode.Should().Be(HttpStatusCode.NoContent);
        var pago = await BalancoAsync();
        pago.GetProperty("totalReceitas").GetDecimal().Should().Be(350m);
        Receita(pago, "Anuidades").Should().Be(300m);
        Receita(pago, "Taxas").Should().Be(50m);
        pago.GetProperty("aReceber").GetDecimal().Should().Be(0m);

        // despesa abate o resultado
        (await DespesaAsync(120m)).StatusCode.Should().Be(HttpStatusCode.OK);
        var comDespesa = await BalancoAsync();
        comDespesa.GetProperty("totalDespesas").GetDecimal().Should().Be(120m);
        comDespesa.GetProperty("resultado").GetDecimal().Should().Be(230m);

        // estornou: a receita some (o pagamento fica no histórico) e a ficha volta a dever
        ficha = await c.FichaAsync(torneio, "Balanco Da Silva");
        (await Estornar(c, ficha)).StatusCode.Should().Be(HttpStatusCode.NoContent);
        var estornado = await BalancoAsync();
        estornado.GetProperty("totalReceitas").GetDecimal().Should().Be(0m);
        estornado.GetProperty("resultado").GetDecimal().Should().Be(-120m);
        estornado.GetProperty("aReceber").GetDecimal().Should().Be(350m);

        // contas fechadas: as despesas não mudam; reabrindo (com motivo) voltam a aceitar
        (await c.Admin.PostAsync($"/api/associacoes/{c.AssociacaoId}/periodos/{c.PeriodoId}/fechar-contas", null)).StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await BalancoAsync()).GetProperty("periodo").GetProperty("contasFechadas").GetBoolean().Should().BeTrue();
        (await DespesaAsync(10m)).StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await c.Admin.PostAsync($"/api/associacoes/{c.AssociacaoId}/periodos/{c.PeriodoId}/fechar-contas", null)).StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await c.Admin.PostAsJsonAsync($"/api/associacoes/{c.AssociacaoId}/periodos/{c.PeriodoId}/reabrir-contas", new { motivo = "ajuste de despesa" })).StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await DespesaAsync(10m)).StatusCode.Should().Be(HttpStatusCode.OK);
        (await BalancoAsync()).GetProperty("totalDespesas").GetDecimal().Should().Be(130m);
    }

    [Fact]
    public async Task O_ja_e_associado_vem_do_vinculo_e_sem_vinculo_a_anuidade_volta_a_ser_cobrada()
    {
        if (SemBanco) return;
        var c = await NovoCenarioAsync("JaVinc", 300m);
        var a = await c.NovoAsync("Campeonato Ja A", taxa: null);
        var b = await c.NovoAsync("Campeonato Ja B", taxa: 50m);
        var fichaA = await c.InscreverEAprovarAsync(a, 98771, "Vinculado Da Silva");
        (await c.PagarAsync(fichaA)).StatusCode.Should().Be(HttpStatusCode.NoContent);

        var fichaB = await c.InscreverEAprovarAsync(b, 98771, "Vinculado Da Silva");
        fichaB.GetProperty("financeiro").GetProperty("jaAssociadoNoPeriodo").GetBoolean().Should().BeTrue();
        Num(fichaB, "anuidadeDevida").Should().Be(0m);

        // se a associação do período não existe, a pessoa não é associada para a cobrança, mesmo com a ficha antiga (a associação é a fonte da verdade)
        using var escopo = _fabrica.Services.CreateScope();
        var contexto = escopo.ServiceProvider.GetRequiredService<CampeonatoDbContext>();
        var pessoaId = await contexto.Inscricoes.AsNoTracking().Where(i => i.Id == fichaB.GetProperty("id").GetGuid()).Select(i => i.PessoaId).SingleAsync();
        await contexto.AssociacoesDoPeriodo.Where(v => v.PessoaId == pessoaId && v.PeriodoId == c.PeriodoId).ExecuteDeleteAsync();

        fichaB = await c.FichaAsync(b, "Vinculado Da Silva");
        fichaB.GetProperty("financeiro").GetProperty("jaAssociadoNoPeriodo").GetBoolean().Should().BeFalse();
        Num(fichaB, "anuidadeDevida").Should().Be(300m);
    }

    [Fact]
    public async Task O_vinculo_nasce_ao_efetivar_guarda_desde_e_origem_e_some_ao_estornar_a_taxa()
    {
        if (SemBanco) return;
        var c = await NovoCenarioAsync("VincVida", 300m);
        var torneio = await c.NovoAsync("Campeonato V", taxa: null);
        static JsonElement Dados(string corpo) { var r = JsonDocument.Parse(corpo).RootElement; return r.ValueKind == JsonValueKind.Object && r.TryGetProperty("data", out var d) ? d : r; }
        async Task<JsonElement> QuadroAsync() => Dados(await c.Admin.GetStringAsync($"/api/associacoes/{c.AssociacaoId}/periodos/{c.PeriodoId}/associados"));

        // aprovada mas sem pagar: ainda não é associada
        var ficha = await c.InscreverEAprovarAsync(torneio, 98721, "Vinculo Da Silva");
        (await QuadroAsync()).GetProperty("associados").GetArrayLength().Should().Be(0);

        // pagou: o vínculo nasce, desde a data do pagamento, com origem Categoria
        (await c.PagarAsync(ficha)).StatusCode.Should().Be(HttpStatusCode.NoContent);
        var associado = (await QuadroAsync()).GetProperty("associados").EnumerateArray().Single();
        associado.GetProperty("nome").GetString().Should().Be("Vinculo Da Silva");
        associado.GetProperty("desde").GetString().Should().Be($"{c.Ano}-06-15");
        var periodos = Dados(await c.Admin.GetStringAsync($"/api/associacoes/{c.AssociacaoId}/periodos"));
        periodos.EnumerateArray().Single(p => p.GetProperty("id").GetGuid() == c.PeriodoId).GetProperty("associados").GetInt32().Should().Be(1);

        // estornou a taxa: nada mais sustenta o vínculo, que some
        ficha = await c.FichaAsync(torneio, "Vinculo Da Silva");
        (await Estornar(c, ficha)).StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await QuadroAsync()).GetProperty("associados").GetArrayLength().Should().Be(0);
    }

    [Fact]
    public async Task O_quadro_mostra_a_antiguidade_a_renovacao_e_quem_ainda_falta_renovar()
    {
        if (SemBanco) return;
        var c = await NovoCenarioAsync("Renova", 300m);
        static JsonElement Dados(string corpo) { var r = JsonDocument.Parse(corpo).RootElement; return r.ValueKind == JsonValueKind.Object && r.TryGetProperty("data", out var d) ? d : r; }

        // período anterior, com dois associados
        var anterior = await c.Admin.PostAsJsonAsync($"/api/associacoes/{c.AssociacaoId}/periodos",
            new { nome = (c.Ano - 1).ToString(), inicio = $"{c.Ano - 1}-01-01", fim = $"{c.Ano - 1}-12-31", anuidade = 250m });
        var periodoAnterior = Dados(await anterior.Content.ReadAsStringAsync()).GetProperty("id").GetGuid();
        var cAnterior = new Cenario { Admin = c.Admin, AssociacaoId = c.AssociacaoId, PeriodoId = periodoAnterior, CategoriaId = c.CategoriaId, Ano = c.Ano - 1 };
        var antigo = await cAnterior.NovoAsync("Torneio Anterior", taxa: null);
        (await cAnterior.PagarAsync(await cAnterior.InscreverEAprovarAsync(antigo, 98711, "Renovou Da Silva"))).StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await cAnterior.PagarAsync(await cAnterior.InscreverEAprovarAsync(antigo, 98712, "Faltou Renovar"))).StatusCode.Should().Be(HttpStatusCode.NoContent);

        // período atual: uma pessoa renova e outra se associa pela primeira vez
        var atual = await c.NovoAsync("Torneio Atual", taxa: null);
        (await c.PagarAsync(await c.InscreverEAprovarAsync(atual, 98711, "Renovou Da Silva"))).StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await c.PagarAsync(await c.InscreverEAprovarAsync(atual, 98713, "Chegou Agora"))).StatusCode.Should().Be(HttpStatusCode.NoContent);

        var quadro = Dados(await c.Admin.GetStringAsync($"/api/associacoes/{c.AssociacaoId}/periodos/{c.PeriodoId}/associados"));
        var associados = quadro.GetProperty("associados");
        associados.GetArrayLength().Should().Be(2);
        var renovou = associados.EnumerateArray().First(a => a.GetProperty("nome").GetString() == "Renovou Da Silva");
        renovou.GetProperty("renovou").GetBoolean().Should().BeTrue();
        renovou.GetProperty("primeiroPeriodo").GetString().Should().Be((c.Ano - 1).ToString());
        var novo = associados.EnumerateArray().First(a => a.GetProperty("nome").GetString() == "Chegou Agora");
        novo.GetProperty("renovou").GetBoolean().Should().BeFalse();
        novo.GetProperty("primeiroPeriodo").GetString().Should().Be(c.Ano.ToString());

        var aRenovar = quadro.GetProperty("aRenovar");
        aRenovar.GetProperty("periodoAnterior").GetString().Should().Be((c.Ano - 1).ToString());
        aRenovar.GetProperty("pessoas").GetArrayLength().Should().Be(1);
        aRenovar.GetProperty("pessoas")[0].GetProperty("nome").GetString().Should().Be("Faltou Renovar");

        // o período anterior não tem ninguém "a renovar" (não há período antes dele)
        var quadroAnterior = Dados(await c.Admin.GetStringAsync($"/api/associacoes/{c.AssociacaoId}/periodos/{periodoAnterior}/associados"));
        quadroAnterior.GetProperty("aRenovar").ValueKind.Should().Be(JsonValueKind.Null);
        quadroAnterior.GetProperty("associados").EnumerateArray().All(a => !a.GetProperty("renovou").GetBoolean()).Should().BeTrue();

        // a lista de atletas e a das equipes dizem quem é associado no período, sem rótulo gravado na pessoa
        var fichas = Dados(await c.Admin.GetStringAsync($"/api/temporadas/{atual.Id}/inscricoes"));
        fichas.EnumerateArray().All(f => f.GetProperty("pessoa").GetProperty("associado").GetBoolean()).Should().BeTrue();
    }

    [Fact]
    public async Task O_balanco_mostra_como_a_receber_a_taxa_e_a_anuidade_de_quem_foi_aprovado_e_ainda_nao_pagou()
    {
        if (SemBanco) return;
        var c = await NovoCenarioAsync("BalReceber", 300m);
        var b = await c.NovoAsync("Campeonato B", taxa: 50m);
        await c.InscreverEAprovarAsync(b, 97311, "Ozias Pendente");
        var rota = $"/api/associacoes/{c.AssociacaoId}/periodos/{c.PeriodoId}";
        static JsonElement Dados(string corpo) { var r = JsonDocument.Parse(corpo).RootElement; return r.TryGetProperty("data", out var d) ? d : r; }

        var inteiro = Dados(await c.Admin.GetStringAsync($"{rota}/balanco"));
        inteiro.GetProperty("totalReceitas").GetDecimal().Should().Be(0m);
        inteiro.GetProperty("aReceber").GetDecimal().Should().Be(350m);                                          // anuidade 300 + taxa do torneio 50
        inteiro.GetProperty("aReceberDetalhe").GetProperty("taxas").GetDecimal().Should().Be(50m);
        inteiro.GetProperty("aReceberDetalhe").GetProperty("anuidades").GetDecimal().Should().Be(300m);
        // por campeonato, a anuidade pendente da ficha daquele campeonato entra no "a receber" (o total do período continua batendo)
        Dados(await c.Admin.GetStringAsync($"{rota}/balanco?temporadaId={b.Id}")).GetProperty("aReceber").GetDecimal().Should().Be(350m);
    }

    [Fact]
    public async Task O_balanco_soma_receitas_e_despesas_do_periodo_e_filtra_por_campeonato()
    {
        if (SemBanco) return;
        var c = await NovoCenarioAsync("BalPer", 300m);
        var a = await c.NovoAsync("Campeonato A", taxa: null);
        var b = await c.NovoAsync("Campeonato B", taxa: 50m);
        var fichaA = await c.InscreverEAprovarAsync(a, 97301, "Ozias Balanco");
        (await c.PagarAsync(fichaA)).StatusCode.Should().Be(HttpStatusCode.NoContent);                         // anuidade 300
        var fichaB = await c.InscreverEAprovarAsync(b, 97301, "Ozias Balanco");
        (await c.PagarAsync(fichaB)).StatusCode.Should().Be(HttpStatusCode.NoContent);                         // taxa do torneio 50

        var rota = $"/api/associacoes/{c.AssociacaoId}/periodos/{c.PeriodoId}";
        var despesa = await c.Admin.PostAsJsonAsync($"{rota}/despesas", new { temporadaId = b.Id, data = $"{c.Ano}-07-01", descricao = "Quadra", categoria = "Quadra", valor = 120m, referencia = "NF 10" });
        despesa.StatusCode.Should().Be(HttpStatusCode.OK, await despesa.Content.ReadAsStringAsync());
        // a data tem que cair dentro do período, e a temporada tem que ser dele
        (await c.Admin.PostAsJsonAsync($"{rota}/despesas", new { data = $"{c.Ano + 1}-01-02", descricao = "Fora", categoria = "Outros", valor = 10m })).StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await c.Admin.PostAsJsonAsync($"{rota}/despesas", new { temporadaId = Guid.NewGuid(), data = $"{c.Ano}-07-01", descricao = "Sem temporada", categoria = "Outros", valor = 10m })).StatusCode.Should().BeOneOf(HttpStatusCode.BadRequest, HttpStatusCode.Forbidden, HttpStatusCode.NotFound);

        static JsonElement Dados(string corpo) { var r = JsonDocument.Parse(corpo).RootElement; return r.TryGetProperty("data", out var d) ? d : r; }
        var inteiro = Dados(await c.Admin.GetStringAsync($"{rota}/balanco"));
        inteiro.GetProperty("totalReceitas").GetDecimal().Should().Be(350m);        // 300 de anuidade + 50 de taxa do torneio
        inteiro.GetProperty("totalDespesas").GetDecimal().Should().Be(120m);
        inteiro.GetProperty("resultado").GetDecimal().Should().Be(230m);

        // por campeonato a anuidade (do período) não entra
        var porB = Dados(await c.Admin.GetStringAsync($"{rota}/balanco?temporadaId={b.Id}"));
        porB.GetProperty("totalReceitas").GetDecimal().Should().Be(50m);
        porB.GetProperty("totalDespesas").GetDecimal().Should().Be(120m);
        Dados(await c.Admin.GetStringAsync($"{rota}/balanco?temporadaId={a.Id}")).GetProperty("totalDespesas").GetDecimal().Should().Be(0m);

        // editar e excluir a despesa
        var id = inteiro.GetProperty("despesas")[0].GetProperty("id").GetGuid();
        (await c.Admin.PutAsJsonAsync($"{rota}/despesas/{id}", new { temporadaId = b.Id, data = $"{c.Ano}-07-01", descricao = "Quadra", categoria = "Quadra", valor = 100m })).StatusCode.Should().Be(HttpStatusCode.NoContent);
        Dados(await c.Admin.GetStringAsync($"{rota}/balanco")).GetProperty("totalDespesas").GetDecimal().Should().Be(100m);
        (await c.Admin.DeleteAsync($"{rota}/despesas/{id}")).StatusCode.Should().Be(HttpStatusCode.NoContent);
        Dados(await c.Admin.GetStringAsync($"{rota}/balanco")).GetProperty("totalDespesas").GetDecimal().Should().Be(0m);
    }

    [Fact]
    public async Task A_diretoria_e_do_mandato_e_o_site_mostra_a_do_mandato_em_andamento()
    {
        if (SemBanco) return;
        var c = await NovoCenarioAsync("DirMand", 300m);
        var rotaMandatos = $"/api/associacoes/{c.AssociacaoId}/mandatos";
        static JsonElement Dados(string corpo) { var r = JsonDocument.Parse(corpo).RootElement; return r.TryGetProperty("data", out var d) ? d : r; }

        var criado = await c.Admin.PostAsJsonAsync(rotaMandatos, new { nome = "Gestão do teste", inicio = $"{c.Ano}-01-01", fim = $"{c.Ano + 1}-12-31" });
        criado.StatusCode.Should().Be(HttpStatusCode.OK);
        var mandatoId = Dados(await criado.Content.ReadAsStringAsync()).GetProperty("id").GetGuid();
        var rota = $"{rotaMandatos}/{mandatoId}";

        (await c.Admin.PutAsJsonAsync($"{rota}/diretoria", new { cargos = new object[] { new { cargo = "Presidente", nome = "Maria Silva" }, new { cargo = "Secretário" } } }))
            .StatusCode.Should().Be(HttpStatusCode.NoContent);
        var lista = Dados(await c.Admin.GetStringAsync($"{rota}/diretoria")).GetProperty("cargos");
        lista.GetArrayLength().Should().Be(2);
        lista[0].GetProperty("inicio").GetString().Should().Be($"{c.Ano}-01-01");   // cargo em branco = as datas do mandato
        lista[0].GetProperty("fim").GetString().Should().Be($"{c.Ano + 1}-12-31");
        lista[0].GetProperty("associadoNoMandato").GetBoolean().Should().BeFalse();

        // cargo sem nome não aparece no site; o do mandato em andamento aparece, com o nome do mandato como gestão
        var site = _fabrica.ClienteCom(null);
        var pagina = Dados(await site.GetStringAsync("/api/publico/associacoes/DirMand/pagina"));
        var diretoria = pagina.GetProperty("diretoria");
        diretoria.GetArrayLength().Should().Be(1);
        diretoria[0].GetProperty("nome").GetString().Should().Be("Maria Silva");
        pagina.GetProperty("gestao").GetString().Should().Be("Gestão do teste");

        // pessoa que não existe é recusada
        (await c.Admin.PutAsJsonAsync($"{rota}/diretoria", new { cargos = new object[] { new { cargo = "Tesoureiro", pessoaId = Guid.NewGuid() } } }))
            .StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task Mandatos_nao_se_sobrepoem_e_os_periodos_do_mandato_sao_seguidos_e_dentro_das_datas()
    {
        if (SemBanco) return;
        var c = await NovoCenarioAsync("MandReg", 300m);
        var rotaMandatos = $"/api/associacoes/{c.AssociacaoId}/mandatos";
        var rotaPeriodos = $"/api/associacoes/{c.AssociacaoId}/periodos";
        static JsonElement Dados(string corpo) { var r = JsonDocument.Parse(corpo).RootElement; return r.ValueKind == JsonValueKind.Object && r.TryGetProperty("data", out var d) ? d : r; }
        object Periodo(int ano, int anoFim, Guid? mandatoId) => new { nome = $"{ano}", inicio = $"{ano}-01-01", fim = $"{anoFim}-12-31", anuidade = 100m, mandatoId };

        var m = await c.Admin.PostAsJsonAsync(rotaMandatos, new { nome = "Gestão A", inicio = $"{c.Ano}-01-01", fim = $"{c.Ano + 1}-12-31" });
        var mandatoId = Dados(await m.Content.ReadAsStringAsync()).GetProperty("id").GetGuid();

        // outro mandato por cima é recusado
        (await c.Admin.PostAsJsonAsync(rotaMandatos, new { nome = "Gestão B", inicio = $"{c.Ano + 1}-06-01", fim = $"{c.Ano + 2}-12-31" }))
            .StatusCode.Should().Be(HttpStatusCode.BadRequest);

        // o período do cenário entra no mandato; o seguinte (ano + 1) também, sem lacuna
        (await c.Admin.PutAsJsonAsync($"{rotaPeriodos}/{c.PeriodoId}", Periodo(c.Ano, c.Ano, mandatoId))).StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await c.Admin.PostAsJsonAsync(rotaPeriodos, Periodo(c.Ano + 1, c.Ano + 1, mandatoId))).StatusCode.Should().Be(HttpStatusCode.OK);

        // período fora das datas do mandato é recusado; o período sem mandato (gestão não definida) é aceito
        (await c.Admin.PostAsJsonAsync(rotaPeriodos, Periodo(c.Ano + 2, c.Ano + 2, mandatoId))).StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await c.Admin.PostAsJsonAsync(rotaPeriodos, Periodo(c.Ano + 2, c.Ano + 2, null))).StatusCode.Should().Be(HttpStatusCode.OK);

        // encurtar o mandato deixando um período de fora é recusado; mandato com períodos não se exclui
        (await c.Admin.PutAsJsonAsync($"{rotaMandatos}/{mandatoId}", new { nome = "Gestão A", inicio = $"{c.Ano}-01-01", fim = $"{c.Ano}-12-31" }))
            .StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await c.Admin.DeleteAsync($"{rotaMandatos}/{mandatoId}")).StatusCode.Should().Be(HttpStatusCode.BadRequest);

        var periodos = Dados(await c.Admin.GetStringAsync(rotaPeriodos));
        periodos.EnumerateArray().Count(p => p.GetProperty("mandatoId").ValueKind == JsonValueKind.String).Should().Be(2);
        var mandatos = Dados(await c.Admin.GetStringAsync(rotaMandatos));
        mandatos[0].GetProperty("periodos").GetArrayLength().Should().Be(2);
    }

    [Fact]
    public void Periodos_do_mandato_com_lacuna_ou_fora_das_datas_sao_recusados()
    {
        var m = new SisMaster.WebApps.WebApi.Domain.Associacao.Mandato(Guid.NewGuid(), "Gestão", new DateOnly(2027, 1, 1), new DateOnly(2028, 12, 31));
        m.ValidarPeriodos([("2027", new DateOnly(2027, 1, 1), new DateOnly(2027, 12, 31)), ("2028", new DateOnly(2028, 1, 1), new DateOnly(2028, 12, 31))]);
        m.ValidarPeriodos([("2028", new DateOnly(2028, 1, 1), new DateOnly(2028, 12, 31))]);   // começar no meio do mandato é permitido (planejamento)

        var lacuna = () => m.ValidarPeriodos([("2027", new DateOnly(2027, 1, 1), new DateOnly(2027, 6, 30)), ("2028", new DateOnly(2028, 1, 1), new DateOnly(2028, 12, 31))]);
        lacuna.Should().Throw<SisMaster.Core.DomainObjects.DomainException>().WithMessage("*lacuna*");
        var fora = () => m.ValidarPeriodos([("2029", new DateOnly(2029, 1, 1), new DateOnly(2029, 12, 31))]);
        fora.Should().Throw<SisMaster.Core.DomainObjects.DomainException>().WithMessage("*fora do mandato*");
    }

    [Fact]
    public async Task Campeonato_aberto_nao_cobra_anuidade_e_sem_nada_a_pagar_a_aprovacao_ja_efetiva()
    {
        if (SemBanco) return;
        var c = await NovoCenarioAsync("AnuAberto", 300m);
        var aberto = await c.NovoAsync("Torneio Aberto", taxa: 80m, aberto: true);
        var a = await c.NovoAsync("Campeonato A", taxa: null);
        var semTaxa = await c.NovoAsync("Campeonato C", taxa: null);

        // aberto: só a taxa do torneio, sem anuidade e sem criar vínculo
        var fichaAberta = await c.InscreverEAprovarAsync(aberto, 97201, "Ozias Aberto");
        Num(fichaAberta, "anuidadeDevida").Should().Be(0m);
        Num(fichaAberta, "taxaDevida").Should().Be(80m);
        (await c.PagarAsync(fichaAberta)).StatusCode.Should().Be(HttpStatusCode.NoContent);
        var quadro = JsonDocument.Parse(await c.Admin.GetStringAsync($"/api/associacoes/{c.AssociacaoId}/periodos/{c.PeriodoId}/associados")).RootElement;
        (quadro.TryGetProperty("data", out var d0) ? d0 : quadro).GetProperty("associados").GetArrayLength().Should().Be(0);

        // dois campeonatos de associados aprovados antes de pagar: cada um deve a anuidade; pagar uma vez efetiva o outro sozinho (nada a pagar nele)
        var fichaA = await c.InscreverEAprovarAsync(a, 97202, "Ozias Dois");
        var fichaC = await c.InscreverEAprovarAsync(semTaxa, 97202, "Ozias Dois");
        Num(fichaA, "taxaDevida").Should().Be(300m);
        Num(fichaC, "taxaDevida").Should().Be(300m);
        fichaC.GetProperty("categorias")[0].GetProperty("status").GetString().Should().Be("AguardandoPagamento");

        (await c.PagarAsync(fichaA)).StatusCode.Should().Be(HttpStatusCode.NoContent);
        fichaC = await c.FichaAsync(semTaxa, "Ozias Dois");
        fichaC.GetProperty("categorias")[0].GetProperty("status").GetString().Should().Be("Efetivada");

        // quem já é associado e entra num campeonato sem taxa é efetivado na própria aprovação
        var tardio = await c.NovoAsync("Campeonato D", taxa: null);
        var fichaD = await c.InscreverEAprovarAsync(tardio, 97202, "Ozias Dois");
        fichaD.GetProperty("categorias")[0].GetProperty("status").GetString().Should().Be("Efetivada");
    }

    private static Guid PagamentoAtivo(JsonElement ficha) =>
        ficha.GetProperty("financeiro").GetProperty("pagamentos").EnumerateArray().First(p => !p.GetProperty("estornado").GetBoolean()).GetProperty("id").GetGuid();

    private static Task<HttpResponseMessage> Estornar(Cenario c, JsonElement ficha) =>
        c.Admin.PostAsJsonAsync($"/api/inscricoes/{ficha.GetProperty("id").GetGuid()}/pagamentos/{PagamentoAtivo(ficha)}/estornar", new { motivo = "lançada por engano" });

    [Fact]
    public async Task Estornar_a_anuidade_devolve_a_aguardando_as_fichas_que_dependiam_dela()
    {
        if (SemBanco) return;
        var c = await NovoCenarioAsync("EstAnu", 300m);
        var a = await c.NovoAsync("Campeonato A", taxa: null);
        var b = await c.NovoAsync("Campeonato B", taxa: null);
        var t = await c.NovoAsync("Campeonato C", taxa: 50m);

        var fichaA = await c.InscreverEAprovarAsync(a, 97401, "Ozias Estorno");
        (await c.PagarAsync(fichaA)).StatusCode.Should().Be(HttpStatusCode.NoContent);                  // anuidade
        var fichaB = await c.InscreverEAprovarAsync(b, 97401, "Ozias Estorno");                          // já associado e sem taxa: efetivada na aprovação
        fichaB.GetProperty("categorias")[0].GetProperty("status").GetString().Should().Be("Efetivada");
        var fichaC = await c.InscreverEAprovarAsync(t, 97401, "Ozias Estorno");
        (await c.PagarAsync(fichaC)).StatusCode.Should().Be(HttpStatusCode.NoContent);                  // taxa do torneio

        // com a taxa do torneio C paga, estornar a anuidade é recusado: a pessoa participa de C por ser associada
        fichaA = await c.FichaAsync(a, "Ozias Estorno");
        var recusado = await Estornar(c, fichaA);
        recusado.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await recusado.Content.ReadAsStringAsync()).Should().Contain("Campeonato C");

        // estornada a taxa de C, estornar a anuidade passa e B volta a aguardar pagamento
        (await Estornar(c, await c.FichaAsync(t, "Ozias Estorno"))).StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await Estornar(c, fichaA)).StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await c.FichaAsync(a, "Ozias Estorno")).GetProperty("categorias")[0].GetProperty("status").GetString().Should().Be("AguardandoPagamento");
        (await c.FichaAsync(b, "Ozias Estorno")).GetProperty("categorias")[0].GetProperty("status").GetString().Should().Be("AguardandoPagamento");
    }

    private static readonly object ConfigOnline = new { habilitado = true, parcelasAssociacao = 6, parcelasTorneio = 6, parcelasCustosFinais = 6, validadePadraoEmDias = 7, pessoaPodeGerar = true, baixaAutomatica = true, aceitaCartao = true, aceitaPix = true };

    private static JsonElement Lido(string corpo) { var r = JsonDocument.Parse(corpo).RootElement.Clone(); return r.TryGetProperty("data", out var d) ? d : r; }

    [Fact]
    public async Task O_link_ativo_da_anuidade_serve_a_outra_ficha_da_pessoa_no_mesmo_periodo()
    {
        if (SemBanco) return;
        var c = await NovoCenarioAsync("LinkAnu", 300m);
        (await c.Admin.PutAsJsonAsync($"/api/associacoes/{c.AssociacaoId}/pagamento-online", ConfigOnline)).StatusCode.Should().Be(HttpStatusCode.NoContent);
        var a = await c.NovoAsync("Campeonato A", taxa: null);
        var b = await c.NovoAsync("Campeonato B", taxa: null);
        var t = await c.NovoAsync("Campeonato C", taxa: 50m);
        var fichaA = await c.InscreverEAprovarAsync(a, 97501, "Ozias Link");
        var fichaB = await c.InscreverEAprovarAsync(b, 97501, "Ozias Link");
        var fichaC = await c.InscreverEAprovarAsync(t, 97501, "Ozias Link");
        Guid Id(JsonElement f) => f.GetProperty("id").GetGuid();

        var primeiro = await c.Admin.PostAsJsonAsync($"/api/inscricoes/{Id(fichaA)}/links-de-pagamento", new { tipo = "Taxa" });
        primeiro.StatusCode.Should().Be(HttpStatusCode.OK, await primeiro.Content.ReadAsStringAsync());
        var linkA = Lido(await primeiro.Content.ReadAsStringAsync());
        linkA.GetProperty("valor").GetDecimal().Should().Be(300m);

        // B só deve a anuidade (o torneio não tem taxa): o link que já está ativo para ela é o mesmo
        var segundo = await c.Admin.PostAsJsonAsync($"/api/inscricoes/{Id(fichaB)}/links-de-pagamento", new { tipo = "Taxa" });
        segundo.StatusCode.Should().Be(HttpStatusCode.OK, await segundo.Content.ReadAsStringAsync());
        Lido(await segundo.Content.ReadAsStringAsync()).GetProperty("id").GetGuid().Should().Be(linkA.GetProperty("id").GetGuid());

        // C deve a anuidade e a taxa do torneio: um link novo, cobrando a anuidade duas vezes, não é gerado
        var terceiro = await c.Admin.PostAsJsonAsync($"/api/inscricoes/{Id(fichaC)}/links-de-pagamento", new { tipo = "Taxa" });
        terceiro.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await terceiro.Content.ReadAsStringAsync()).Should().Contain("anuidade");
    }

    [Fact]
    public async Task Link_pago_depois_de_a_anuidade_ser_paga_por_outra_ficha_registra_o_excedente_a_devolver()
    {
        if (SemBanco) return;
        var c = await NovoCenarioAsync("Excede", 300m);
        (await c.Admin.PutAsJsonAsync($"/api/associacoes/{c.AssociacaoId}/pagamento-online", ConfigOnline)).StatusCode.Should().Be(HttpStatusCode.NoContent);
        var a = await c.NovoAsync("Campeonato A", taxa: null);
        var t = await c.NovoAsync("Campeonato C", taxa: 50m);
        // C é aprovada primeiro e ganha o link com anuidade + taxa do torneio (350)
        var fichaC = await c.InscreverEAprovarAsync(t, 97801, "Ozias Excedente");
        var fichaA = await c.InscreverEAprovarAsync(a, 97801, "Ozias Excedente");
        Guid Id(JsonElement f) => f.GetProperty("id").GetGuid();
        var existentes = Lido(await c.Admin.GetStringAsync($"/api/inscricoes/{Id(fichaC)}/links-de-pagamento")).GetProperty("links");
        JsonElement link;
        if (existentes.GetArrayLength() > 0) link = existentes[0].Clone();
        else
        {
            var gerado = await c.Admin.PostAsJsonAsync($"/api/inscricoes/{Id(fichaC)}/links-de-pagamento", new { tipo = "Taxa" });
            gerado.StatusCode.Should().Be(HttpStatusCode.OK, await gerado.Content.ReadAsStringAsync());
            link = Lido(await gerado.Content.ReadAsStringAsync());
        }
        link.GetProperty("valor").GetDecimal().Should().Be(350m);

        // antes de o link ser pago, a anuidade é paga na ficha A (à mão): a de C passa a dever só os 50 do torneio
        (await c.PagarAsync(fichaA)).StatusCode.Should().Be(HttpStatusCode.NoContent);
        var url = link.GetProperty("url").GetString()!;
        SisMaster.WebApps.WebApi.Application.Pagamentos.ProvedorFalso.Pagar(url.Split('/').Last());
        (await c.Admin.PostAsync($"/api/inscricoes/{Id(fichaC)}/links-de-pagamento/{link.GetProperty("id").GetGuid()}/atualizar", null)).StatusCode.Should().Be(HttpStatusCode.OK);

        // a ficha registra o devido (50) e o provedor recebeu 350: os 300 a mais ficam a devolver, sem virar receita
        fichaC = await c.FichaAsync(t, "Ozias Excedente");
        var pagamento = fichaC.GetProperty("financeiro").GetProperty("pagamentos").EnumerateArray().Single(p => !p.GetProperty("estornado").GetBoolean());
        pagamento.GetProperty("valor").GetDecimal().Should().Be(50m);
        pagamento.GetProperty("excedenteRecebido").GetDecimal().Should().Be(300m);
        pagamento.GetProperty("excedenteEmAberto").GetBoolean().Should().BeTrue();
        var links = Lido(await c.Admin.GetStringAsync($"/api/inscricoes/{Id(fichaC)}/links-de-pagamento")).GetProperty("links");
        links[0].GetProperty("atencao").GetString().Should().Contain("Pago a mais");

        var rota = $"/api/associacoes/{c.AssociacaoId}/periodos/{c.PeriodoId}";
        var balanco = Lido(await c.Admin.GetStringAsync($"{rota}/balanco"));
        balanco.GetProperty("totalReceitas").GetDecimal().Should().Be(350m);     // 300 de anuidade + 50 de taxa: o excedente não é receita
        balanco.GetProperty("aDevolver").GetDecimal().Should().Be(300m);

        // marcar como resolvido exige observação e tira o valor do "a devolver"
        var resolver = $"/api/inscricoes/{Id(fichaC)}/pagamentos/{pagamento.GetProperty("id").GetGuid()}/excedente-resolvido";
        (await c.Admin.PostAsJsonAsync(resolver, new { nota = "" })).StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await c.Admin.PostAsJsonAsync(resolver, new { nota = "devolvido por Pix em 10/12" })).StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await c.Admin.PostAsJsonAsync(resolver, new { nota = "de novo" })).StatusCode.Should().Be(HttpStatusCode.BadRequest);
        Lido(await c.Admin.GetStringAsync($"{rota}/balanco")).GetProperty("aDevolver").GetDecimal().Should().Be(0m);
    }

    [Fact]
    public async Task Quem_so_se_associa_deve_apenas_a_anuidade_mesmo_quando_o_torneio_tem_taxa()
    {
        if (SemBanco) return;
        var c = await NovoCenarioAsync("SoAnuid", 300m);
        var t = await c.NovoAsync("Campeonato A", taxa: 50m);

        // quem joga o torneio deve a anuidade do período mais a taxa do torneio
        var jogador = await c.InscreverEAprovarAsync(t, 98901, "Ozias Jogador");
        Num(jogador, "anuidadeDevida").Should().Be(300m);
        Num(jogador, "taxaDevida").Should().Be(350m);

        // quem só se associa não participa do campeonato: deve só a anuidade
        (await c.Admin.PostAsJsonAsync("/api/inscricoes", new
        {
            temporadaId = t.Id, nome = "Ozias Socio Unico", cpf = CpfValido(98902), nascimento = "1970-05-10", sexo = "Masculino", email = "p98902@exemplo.test",
            telefone = "71999990000", consentimentoLgpd = true, temporadaCategoriaIds = Array.Empty<Guid>(), soAssociacao = true,
        })).StatusCode.Should().Be(HttpStatusCode.NoContent);
        var socio = await c.FichaAsync(t, "Ozias Socio Unico");
        (await c.Admin.PostAsJsonAsync($"/api/inscricoes/{socio.GetProperty("id").GetGuid()}/associacao/aprovar", new { })).StatusCode.Should().Be(HttpStatusCode.NoContent);
        socio = await c.FichaAsync(t, "Ozias Socio Unico");
        Num(socio, "anuidadeDevida").Should().Be(300m);
        Num(socio, "taxaDevida").Should().Be(300m);

        (await c.PagarAsync(socio)).StatusCode.Should().Be(HttpStatusCode.NoContent);
        socio = await c.FichaAsync(t, "Ozias Socio Unico");
        socio.GetProperty("associacao").GetProperty("status").GetString().Should().Be("Efetivada");
        Num(socio, "totalAnuidadePaga").Should().Be(300m);
        socio.GetProperty("financeiro").GetProperty("pagamentos")[0].GetProperty("valor").GetDecimal().Should().Be(300m);
    }

    [Fact]
    public async Task A_diretoria_nao_cria_pedido_so_de_associacao_para_quem_ja_e_associado_no_periodo()
    {
        if (SemBanco) return;
        var c = await NovoCenarioAsync("DirJaAssoc", 300m);
        var a = await c.NovoAsync("Campeonato A", taxa: null);
        var b = await c.NovoAsync("Campeonato B", taxa: 50m);
        var ficha = await c.InscreverEAprovarAsync(a, 98911, "Ozias Ja Associado");
        (await c.PagarAsync(ficha)).StatusCode.Should().Be(HttpStatusCode.NoContent);

        // mesma regra do site: quem já é associado no período não pede só a associação de novo (mesmo em outra temporada)
        var resposta = await c.Admin.PostAsJsonAsync("/api/inscricoes", new
        {
            temporadaId = b.Id, nome = "Ozias Ja Associado", cpf = CpfValido(98911), nascimento = "1970-05-10", sexo = "Masculino", email = "p98911@exemplo.test",
            telefone = "71999990000", consentimentoLgpd = true, temporadaCategoriaIds = Array.Empty<Guid>(), soAssociacao = true,
        });
        resposta.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await resposta.Content.ReadAsStringAsync()).Should().Contain("já é associado");
    }

    [Fact]
    public async Task Quem_so_se_associa_num_periodo_sem_anuidade_nao_tem_nada_a_pagar_pelo_torneio()
    {
        if (SemBanco) return;
        var c = await NovoCenarioAsync("SoSemAnu", 0m);
        var t = await c.NovoAsync("Campeonato A", taxa: 50m);
        (await c.Admin.PostAsJsonAsync("/api/inscricoes", new
        {
            temporadaId = t.Id, nome = "Ozias Socio Sem", cpf = CpfValido(98903), nascimento = "1970-05-10", sexo = "Masculino", email = "p98903@exemplo.test",
            telefone = "71999990000", consentimentoLgpd = true, temporadaCategoriaIds = Array.Empty<Guid>(), soAssociacao = true,
        })).StatusCode.Should().Be(HttpStatusCode.NoContent);
        var socio = await c.FichaAsync(t, "Ozias Socio Sem");
        (await c.Admin.PostAsJsonAsync($"/api/inscricoes/{socio.GetProperty("id").GetGuid()}/associacao/aprovar", new { })).StatusCode.Should().Be(HttpStatusCode.NoContent);
        socio = await c.FichaAsync(t, "Ozias Socio Sem");
        Num(socio, "taxaDevida").Should().Be(0m, "a taxa do torneio é de quem participa do campeonato, não de quem só se associa");
    }

    [Fact]
    public async Task A_associacao_do_periodo_acompanha_pedido_aprovacao_pagamento_e_recusa_e_e_refeita_na_conferencia()
    {
        if (SemBanco) return;
        var c = await NovoCenarioAsync("AssocPer", 300m);
        var t = await c.NovoAsync("Campeonato A", taxa: null);
        object Pedido(int semente, string nome) => new
        {
            temporadaId = t.Id, nome, cpf = CpfValido(semente), nascimento = "1970-05-10", sexo = "Masculino", email = $"p{semente}@exemplo.test",
            telefone = "71999990000", consentimentoLgpd = true, temporadaCategoriaIds = Array.Empty<Guid>(), soAssociacao = true,
        };
        using var escopo = _fabrica.Services.CreateScope();
        var opcoes = escopo.ServiceProvider.GetRequiredService<DbContextOptions<CampeonatoDbContext>>();
        async Task<AssociacaoDoPeriodo> Associacao(JsonElement ficha)
        {
            await using var db = new CampeonatoDbContext(opcoes);
            var pessoaId = await db.Inscricoes.AsNoTracking().Where(i => i.Id == ficha.GetProperty("id").GetGuid()).Select(i => i.PessoaId).SingleAsync();
            return await db.AssociacoesDoPeriodo.AsNoTracking().SingleAsync(a => a.PessoaId == pessoaId && a.PeriodoId == c.PeriodoId);
        }

        // pedido direto: pendente -> aprovado aguarda o pagamento -> pago, associado
        (await c.Admin.PostAsJsonAsync("/api/inscricoes", Pedido(98921, "Ozias Direto"))).StatusCode.Should().Be(HttpStatusCode.NoContent);
        var direto = await c.FichaAsync(t, "Ozias Direto");
        var a1 = await Associacao(direto);
        (a1.Status, a1.Origem, a1.Desde).Should().Be((StatusDaAssociacao.Pendente, OrigemDaAssociacao.PedidoDireto, (DateOnly?)null));
        (await c.Admin.PostAsJsonAsync($"/api/inscricoes/{direto.GetProperty("id").GetGuid()}/associacao/aprovar", new { })).StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await Associacao(direto)).Status.Should().Be(StatusDaAssociacao.AguardandoPagamento);
        (await c.PagarAsync(await c.FichaAsync(t, "Ozias Direto"))).StatusCode.Should().Be(HttpStatusCode.NoContent);
        var pago = await Associacao(direto);
        pago.Status.Should().Be(StatusDaAssociacao.Efetivada);
        pago.Desde.Should().Be(new DateOnly(c.Ano, 6, 15));

        // inscrição em campeonato de associados: a associação nasce junto, com origem na inscrição
        var jogador = await c.InscreverEAprovarAsync(t, 98922, "Ozias Jogador Assoc");
        var a2 = await Associacao(jogador);
        (a2.Status, a2.Origem).Should().Be((StatusDaAssociacao.AguardandoPagamento, OrigemDaAssociacao.Inscricao));
        (await c.PagarAsync(jogador)).StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await Associacao(jogador)).Status.Should().Be(StatusDaAssociacao.Efetivada);

        // recusa com motivo
        (await c.Admin.PostAsJsonAsync("/api/inscricoes", Pedido(98923, "Ozias Recusado"))).StatusCode.Should().Be(HttpStatusCode.NoContent);
        var recusado = await c.FichaAsync(t, "Ozias Recusado");
        (await c.Admin.PostAsJsonAsync($"/api/inscricoes/{recusado.GetProperty("id").GetGuid()}/associacao/recusar", new { motivo = "Cadastro duplicado" })).StatusCode.Should().Be(HttpStatusCode.NoContent);
        var a3 = await Associacao(recusado);
        (a3.Status, a3.MotivoRecusa).Should().Be((StatusDaAssociacao.Recusada, "Cadastro duplicado"));

        // a conferência da subida da API recria o que faltar e corrige o que divergir
        await using (var db = new CampeonatoDbContext(opcoes))
        {
            db.AssociacoesDoPeriodo.RemoveRange(await db.AssociacoesDoPeriodo.Where(a => a.PeriodoId == c.PeriodoId).ToListAsync());
            await db.SaveChangesAsync();
            (await SincronizacaoDeAssociacoes.ReconciliarTudoAsync(db, default)).Should().BeGreaterThanOrEqualTo(3);
        }
        (await Associacao(direto)).Status.Should().Be(StatusDaAssociacao.Efetivada);
        (await Associacao(jogador)).Status.Should().Be(StatusDaAssociacao.Efetivada);
        (await Associacao(recusado)).Status.Should().Be(StatusDaAssociacao.Recusada);
    }

    [Fact]
    public async Task Pedido_direto_de_associacao_sem_campeonato_e_aprovado_pago_estornado_e_conta_no_quadro_e_no_balanco()
    {
        if (SemBanco) return;
        var c = await NovoCenarioAsync("DiretoAssoc", 300m);
        var t = await c.NovoAsync("Campeonato A", taxa: 50m);
        var rota = $"/api/associacoes/{c.AssociacaoId}/periodos/{c.PeriodoId}";
        static JsonElement Dados(string corpo) { var r = JsonDocument.Parse(corpo).RootElement; return r.TryGetProperty("data", out var d) ? d : r; }
        object Pedido(string nome, int semente) => new
        {
            nome, cpf = CpfValido(semente), nascimento = "1970-05-10", sexo = "Masculino", email = $"p{semente}@exemplo.test",
            telefone = "71999990000", telefoneWhatsapp = false, consentimentoLgpd = true,
        };
        async Task<JsonElement> Linha(string nome) =>
            Dados(await c.Admin.GetStringAsync($"{rota}/associacoes")).GetProperty("associacoes").EnumerateArray().Single(a => a.GetProperty("nome").GetString() == nome);
        async Task<JsonElement> Balanco() => Dados(await c.Admin.GetStringAsync($"{rota}/balanco"));

        // sem o consentimento não cadastra; com ele, nasce pendente e sem ficha
        (await c.Admin.PostAsJsonAsync($"{rota}/associacoes", new { nome = "Ozias Direto Dois", cpf = CpfValido(98932), nascimento = "1970-05-10", sexo = "Masculino", email = "p98932@exemplo.test", consentimentoLgpd = false }))
            .StatusCode.Should().Be(HttpStatusCode.BadRequest);
        var criada = await c.Admin.PostAsJsonAsync($"{rota}/associacoes", Pedido("Ozias Direto Pago", 98931));
        criada.StatusCode.Should().Be(HttpStatusCode.OK);
        var id = Dados(await criada.Content.ReadAsStringAsync()).GetProperty("id").GetGuid();
        var linha = await Linha("Ozias Direto Pago");
        (linha.GetProperty("status").GetString(), linha.GetProperty("origem").GetString(), linha.GetProperty("direta").GetBoolean()).Should().Be(("Pendente", "PedidoDireto", true));
        (await c.Admin.PostAsJsonAsync($"{rota}/associacoes", Pedido("Ozias Direto Pago", 98931))).StatusCode.Should().Be(HttpStatusCode.BadRequest, "já tem pedido neste período");
        // o card do período mostra quantos pedidos esperam análise
        JsonDocument.Parse(await c.Admin.GetStringAsync($"/api/associacoes/{c.AssociacaoId}/periodos")).RootElement.EnumerateArray().Single(x => x.GetProperty("id").GetGuid() == c.PeriodoId)
            .GetProperty("pedidosDeAssociacaoPendentes").GetInt32().Should().Be(1);

        // o pagamento só vem depois da aprovação
        (await c.Admin.PostAsJsonAsync($"{rota}/associacoes/{id}/pagamentos", new { data = $"{c.Ano}-06-15" })).StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await c.Admin.PostAsJsonAsync($"{rota}/associacoes/{id}/aprovar", new { })).StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await Linha("Ozias Direto Pago")).GetProperty("status").GetString().Should().Be("AguardandoPagamento");
        (await Balanco()).GetProperty("aReceberDetalhe").GetProperty("anuidades").GetDecimal().Should().Be(300m);

        // pagou: associado, no quadro (como "Somente associação") e na receita do período
        (await c.Admin.PostAsJsonAsync($"{rota}/associacoes/{id}/pagamentos", new { data = $"{c.Ano}-06-15" })).StatusCode.Should().Be(HttpStatusCode.NoContent);
        linha = await Linha("Ozias Direto Pago");
        (linha.GetProperty("status").GetString(), linha.GetProperty("pago").GetDecimal(), linha.GetProperty("desde").GetString()).Should().Be(("Efetivada", 300m, $"{c.Ano}-06-15"));
        var quadro = Dados(await c.Admin.GetStringAsync($"{rota}/associados")).GetProperty("associados").EnumerateArray().Single(a => a.GetProperty("nome").GetString() == "Ozias Direto Pago");
        quadro.GetProperty("origem").GetString().Should().Be("Somente associação");
        (await Balanco()).GetProperty("totalReceitas").GetDecimal().Should().Be(300m);

        // já é associado: ao se inscrever no campeonato não paga a anuidade de novo, só a taxa do torneio
        var ficha = await c.InscreverEAprovarAsync(t, 98931, "Ozias Direto Pago");
        Num(ficha, "anuidadeDevida").Should().Be(0m);
        Num(ficha, "taxaDevida").Should().Be(50m);
        ficha.GetProperty("financeiro").GetProperty("jaAssociadoNoPeriodo").GetBoolean().Should().BeTrue();

        // estorno: volta a aguardar o pagamento e a receita some
        var pagamentoId = (await Linha("Ozias Direto Pago")).GetProperty("pagamentos")[0].GetProperty("id").GetGuid();
        (await c.Admin.PostAsJsonAsync($"{rota}/associacoes/{id}/pagamentos/{pagamentoId}/estornar", new { motivo = "" })).StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await c.Admin.PostAsJsonAsync($"{rota}/associacoes/{id}/pagamentos/{pagamentoId}/estornar", new { motivo = "Pagamento em duplicidade" })).StatusCode.Should().Be(HttpStatusCode.NoContent);
        linha = await Linha("Ozias Direto Pago");
        (linha.GetProperty("status").GetString(), linha.GetProperty("pago").GetDecimal()).Should().Be(("AguardandoPagamento", 0m));
        (await Balanco()).GetProperty("totalReceitas").GetDecimal().Should().Be(0m);

        // recusa exige motivo e pode ser reaberta
        var outra = Dados(await (await c.Admin.PostAsJsonAsync($"{rota}/associacoes", Pedido("Ozias Direto Recusado", 98933))).Content.ReadAsStringAsync()).GetProperty("id").GetGuid();
        (await c.Admin.PostAsJsonAsync($"{rota}/associacoes/{outra}/recusar", new { motivo = "" })).StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await c.Admin.PostAsJsonAsync($"{rota}/associacoes/{outra}/recusar", new { motivo = "Cadastro duplicado" })).StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await Linha("Ozias Direto Recusado")).GetProperty("motivoRecusa").GetString().Should().Be("Cadastro duplicado");
        (await c.Admin.PostAsJsonAsync($"{rota}/associacoes/{outra}/reabrir", new { })).StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await Linha("Ozias Direto Recusado")).GetProperty("status").GetString().Should().Be("Pendente");

        // a associação que veio de inscrição em campeonato aparece na lista, mas segue na ficha (não é "direta")
        var daFicha = await Linha("Ozias Direto Pago");
        daFicha.GetProperty("direta").GetBoolean().Should().BeTrue("o pedido direto continua mandando enquanto não é efetivado por ficha");
    }

    [Fact]
    public async Task Pelo_site_a_pessoa_pede_a_associacao_sem_campeonato_e_acompanha_a_situacao()
    {
        if (SemBanco) return;
        var c = await NovoCenarioAsync("SiteAssoc", 250m);
        var rota = $"/api/associacoes/{c.AssociacaoId}/periodos/{c.PeriodoId}";
        static JsonElement Dados(string corpo) { var r = JsonDocument.Parse(corpo).RootElement; return r.TryGetProperty("data", out var d) ? d : r; }
        var contaId = Guid.NewGuid();
        var email = $"conta.{contaId:N}@exemplo.com";
        var conta = _fabrica.ClienteCom(ApiFactory.TokenDoParticipante(contaId, email));
        async Task<JsonElement> MeuPeriodo() =>
            Dados(await conta.GetStringAsync("/api/participante/associacao/periodos")).GetProperty("periodos").EnumerateArray().Single(p => p.GetProperty("periodoId").GetGuid() == c.PeriodoId);

        // sem cadastro ligado, não dá para pedir
        Dados(await conta.GetStringAsync("/api/participante/associacao/periodos")).GetProperty("vinculada").GetBoolean().Should().BeFalse();
        (await conta.PostAsJsonAsync($"/api/participante/associacao/periodos/{c.PeriodoId}/pedido", new { aceiteDados = true })).StatusCode.Should().Be(HttpStatusCode.BadRequest);

        // liga a conta ao cadastro pelo CPF e pede
        (await conta.PostAsJsonAsync("/api/participante/vinculo", new { nome = "Ozias Pelo Site", cpf = CpfValido(98941), nascimento = "1970-05-10", sexo = "Masculino", telefone = "71999990000" }))
            .StatusCode.Should().Be(HttpStatusCode.OK);
        var antes = await MeuPeriodo();
        (antes.GetProperty("anuidade").GetDecimal(), antes.GetProperty("podePedir").GetBoolean()).Should().Be((250m, true));
        (await conta.PostAsJsonAsync($"/api/participante/associacao/periodos/{c.PeriodoId}/pedido", new { aceiteDados = false })).StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await conta.PostAsJsonAsync($"/api/participante/associacao/periodos/{c.PeriodoId}/pedido", new { aceiteDados = true })).StatusCode.Should().Be(HttpStatusCode.OK);
        (await conta.PostAsJsonAsync($"/api/participante/associacao/periodos/{c.PeriodoId}/pedido", new { aceiteDados = true })).StatusCode.Should().Be(HttpStatusCode.BadRequest, "já pediu");

        var depois = await MeuPeriodo();
        (depois.GetProperty("podePedir").GetBoolean(), depois.GetProperty("minha").GetProperty("status").GetString()).Should().Be((false, "Pendente"));

        // a diretoria vê o pedido, aprova e registra o pagamento; a pessoa vê a mudança
        var linha = Dados(await c.Admin.GetStringAsync($"{rota}/associacoes")).GetProperty("associacoes").EnumerateArray().Single(a => a.GetProperty("nome").GetString() == "Ozias Pelo Site");
        var id = linha.GetProperty("id").GetGuid();
        (await c.Admin.PostAsJsonAsync($"{rota}/associacoes/{id}/aprovar", new { })).StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await MeuPeriodo()).GetProperty("minha").GetProperty("status").GetString().Should().Be("AguardandoPagamento");
        (await c.Admin.PostAsJsonAsync($"{rota}/associacoes/{id}/pagamentos", new { data = $"{c.Ano}-06-15" })).StatusCode.Should().Be(HttpStatusCode.NoContent);
        var final = (await MeuPeriodo()).GetProperty("minha");
        (final.GetProperty("status").GetString(), final.GetProperty("pago").GetDecimal()).Should().Be(("Efetivada", 250m));
    }

    [Fact]
    public async Task A_anuidade_do_pedido_direto_e_paga_por_link_online_com_baixa_automatica_e_avisos_por_email()
    {
        if (SemBanco) return;
        var c = await NovoCenarioAsync("LinkAssoc", 300m);
        var rota = $"/api/associacoes/{c.AssociacaoId}/periodos/{c.PeriodoId}";
        static JsonElement Dados(string corpo) { var r = JsonDocument.Parse(corpo).RootElement; return r.TryGetProperty("data", out var d) ? d : r; }
        (await c.Admin.PutAsJsonAsync($"/api/associacoes/{c.AssociacaoId}/pagamento-online",
            new { habilitado = true, parcelasAssociacao = 6, parcelasTorneio = 6, parcelasCustosFinais = 6, validadePadraoEmDias = 7, pessoaPodeGerar = true, baixaAutomatica = true, aceitaCartao = true, aceitaPix = true }))
            .StatusCode.Should().Be(HttpStatusCode.NoContent);
        async Task<JsonElement> Linha(string nome) =>
            Dados(await c.Admin.GetStringAsync($"{rota}/associacoes")).GetProperty("associacoes").EnumerateArray().Single(a => a.GetProperty("nome").GetString() == nome).Clone();
        bool Enviou(string para, string assunto) { lock (_fabrica.Emails.Enviados) return _fabrica.Emails.Enviados.Any(m => m.Para == para && m.Assunto.StartsWith(assunto)); }
        async Task<Guid> Pedido(string nome, int semente)
        {
            var r = await c.Admin.PostAsJsonAsync($"{rota}/associacoes", new { nome, cpf = CpfValido(semente), nascimento = "1970-05-10", sexo = "Masculino", email = $"p{semente}@exemplo.test", telefone = "71999990000", telefoneWhatsapp = false, consentimentoLgpd = true });
            r.StatusCode.Should().Be(HttpStatusCode.OK);
            return Dados(await r.Content.ReadAsStringAsync()).GetProperty("id").GetGuid();
        }

        // aprovado: já sai com o link e o e-mail de aprovação o leva
        var id = await Pedido("Ozias Link Online", 98951);
        (await c.Admin.PostAsJsonAsync($"{rota}/associacoes/{id}/aprovar", new { })).StatusCode.Should().Be(HttpStatusCode.NoContent);
        var linha = await Linha("Ozias Link Online");
        var link = linha.GetProperty("link");
        var url = link.GetProperty("url").GetString()!;
        var cobranca = link.GetProperty("id").GetGuid();
        link.GetProperty("valor").GetDecimal().Should().Be(300m);
        Enviou("p98951@exemplo.test", "Associação aprovada").Should().BeTrue();
        lock (_fabrica.Emails.Enviados) _fabrica.Emails.Enviados.Last(m => m.Para == "p98951@exemplo.test" && m.Assunto.StartsWith("Associação aprovada")).Corpo.Should().Contain(url);

        // gerar de novo reaproveita o mesmo link
        (await c.Admin.PostAsJsonAsync($"{rota}/associacoes/{id}/link", new { })).StatusCode.Should().Be(HttpStatusCode.OK);
        (await Linha("Ozias Link Online")).GetProperty("link").GetProperty("id").GetGuid().Should().Be(cobranca);

        // pagou no provedor: a consulta dá a baixa, uma vez só, e avisa a pessoa
        ProvedorFalso.Pagar(url.Split('/').Last());
        (await c.Admin.PostAsJsonAsync($"{rota}/associacoes/{id}/link/{cobranca}/atualizar", new { })).StatusCode.Should().Be(HttpStatusCode.OK);
        (await c.Admin.PostAsJsonAsync($"{rota}/associacoes/{id}/link/{cobranca}/atualizar", new { })).StatusCode.Should().Be(HttpStatusCode.OK);
        linha = await Linha("Ozias Link Online");
        (linha.GetProperty("status").GetString(), linha.GetProperty("pago").GetDecimal(), linha.GetProperty("pagamentos").GetArrayLength()).Should().Be(("Efetivada", 300m, 1));
        Enviou("p98951@exemplo.test", "Associação confirmada").Should().BeTrue();
        Dados(await c.Admin.GetStringAsync($"{rota}/balanco")).GetProperty("totalReceitas").GetDecimal().Should().Be(300m);

        // a pessoa gera o próprio link pelo site; pagar à mão cancela o link que estava aberto
        var contaId = Guid.NewGuid();
        var conta = _fabrica.ClienteCom(ApiFactory.TokenDoParticipante(contaId, $"conta.{contaId:N}@exemplo.com"));
        (await conta.PostAsJsonAsync("/api/participante/vinculo", new { nome = "Ozias Link Pelo Site", cpf = CpfValido(98952), nascimento = "1970-05-10", sexo = "Masculino", telefone = "71999990000" })).StatusCode.Should().Be(HttpStatusCode.OK);
        (await conta.PostAsJsonAsync($"/api/participante/associacao/periodos/{c.PeriodoId}/link", new { })).StatusCode.Should().Be(HttpStatusCode.BadRequest, "ainda não pediu");
        (await conta.PostAsJsonAsync($"/api/participante/associacao/periodos/{c.PeriodoId}/pedido", new { aceiteDados = true })).StatusCode.Should().Be(HttpStatusCode.OK);
        (await conta.PostAsJsonAsync($"/api/participante/associacao/periodos/{c.PeriodoId}/link", new { })).StatusCode.Should().Be(HttpStatusCode.BadRequest, "ainda não foi aprovado");
        var id2 = (await Linha("Ozias Link Pelo Site")).GetProperty("id").GetGuid();
        (await c.Admin.PostAsJsonAsync($"{rota}/associacoes/{id2}/aprovar", new { })).StatusCode.Should().Be(HttpStatusCode.NoContent);
        var doSite = await conta.PostAsJsonAsync($"/api/participante/associacao/periodos/{c.PeriodoId}/link", new { });
        doSite.StatusCode.Should().Be(HttpStatusCode.OK);
        Dados(await doSite.Content.ReadAsStringAsync()).GetProperty("url").GetString().Should().NotBeNullOrEmpty();
        (await c.Admin.PostAsJsonAsync($"{rota}/associacoes/{id2}/pagamentos", new { data = $"{c.Ano}-06-20" })).StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await Linha("Ozias Link Pelo Site")).GetProperty("link").ValueKind.Should().Be(JsonValueKind.Null, "o pagamento à mão cancela o link aberto");
    }

    [Fact]
    public async Task Fichas_so_associacao_antigas_viram_pedidos_diretos_sem_perder_situacao_nem_pagamento_e_sem_contar_a_anuidade_duas_vezes()
    {
        if (SemBanco) return;
        var c = await NovoCenarioAsync("ConvAntigas", 300m);
        var t = await c.NovoAsync("Campeonato Conv", taxa: null);
        var rota = $"/api/associacoes/{c.AssociacaoId}/periodos/{c.PeriodoId}";
        static JsonElement Dados(string corpo) { var r = JsonDocument.Parse(corpo).RootElement; return r.TryGetProperty("data", out var d) ? d : r; }
        async Task<JsonElement> Antiga(string nome, int semente)
        {
            (await c.Admin.PostAsJsonAsync("/api/inscricoes", new
            {
                temporadaId = t.Id, nome, cpf = CpfValido(semente), nascimento = "1970-05-10", sexo = "Masculino", email = $"p{semente}@exemplo.test",
                telefone = "71999990000", consentimentoLgpd = true, temporadaCategoriaIds = Array.Empty<Guid>(), soAssociacao = true,
            })).StatusCode.Should().Be(HttpStatusCode.NoContent);
            return await c.FichaAsync(t, nome);
        }

        // uma ficha antiga já paga (efetivada) e outra ainda pendente
        var paga = await Antiga("Ozias Antiga Paga", 98961);
        (await c.Admin.PostAsJsonAsync($"/api/inscricoes/{paga.GetProperty("id").GetGuid()}/associacao/aprovar", new { })).StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await c.PagarAsync(await c.FichaAsync(t, "Ozias Antiga Paga"))).StatusCode.Should().Be(HttpStatusCode.NoContent);
        await Antiga("Ozias Antiga Pendente", 98962);
        var receitaAntes = Dados(await c.Admin.GetStringAsync($"{rota}/balanco")).GetProperty("totalReceitas").GetDecimal();
        receitaAntes.Should().Be(300m);

        // a previsão não altera nada
        var previsao = Dados(await c.Admin.GetStringAsync($"{rota}/conversao-so-associacao")).GetProperty("fichas").EnumerateArray().ToList();
        previsao.Should().HaveCount(2);
        previsao.Single(f => f.GetProperty("nome").GetString() == "Ozias Antiga Paga").GetProperty("pagoDeAnuidade").GetDecimal().Should().Be(300m);
        previsao.Should().OnlyContain(f => f.GetProperty("impedimento").ValueKind == JsonValueKind.Null);

        var resposta = await c.Admin.PostAsJsonAsync($"{rota}/conversao-so-associacao", new { });
        resposta.StatusCode.Should().Be(HttpStatusCode.OK);
        Dados(await resposta.Content.ReadAsStringAsync()).GetProperty("convertidas").GetInt32().Should().Be(2);

        // viraram pedidos diretos, com a situação e o pagamento; a ficha antiga saiu
        var linhas = Dados(await c.Admin.GetStringAsync($"{rota}/associacoes")).GetProperty("associacoes").EnumerateArray().ToList();
        var a = linhas.Single(x => x.GetProperty("nome").GetString() == "Ozias Antiga Paga");
        (a.GetProperty("direta").GetBoolean(), a.GetProperty("status").GetString(), a.GetProperty("pago").GetDecimal(), a.GetProperty("pagamentos").GetArrayLength()).Should().Be((true, "Efetivada", 300m, 1));
        var b = linhas.Single(x => x.GetProperty("nome").GetString() == "Ozias Antiga Pendente");
        (b.GetProperty("direta").GetBoolean(), b.GetProperty("status").GetString()).Should().Be((true, "Pendente"));
        Dados(await c.Admin.GetStringAsync($"{rota}/conversao-so-associacao")).GetProperty("fichas").GetArrayLength().Should().Be(0);

        // a anuidade não é contada duas vezes e a pessoa continua associada no quadro
        Dados(await c.Admin.GetStringAsync($"{rota}/balanco")).GetProperty("totalReceitas").GetDecimal().Should().Be(300m);
        Dados(await c.Admin.GetStringAsync($"{rota}/associados")).GetProperty("associados").EnumerateArray()
            .Single(x => x.GetProperty("nome").GetString() == "Ozias Antiga Paga").GetProperty("origem").GetString().Should().Be("Somente associação");

        // e o pedido que era pendente segue o fluxo novo
        (await c.Admin.PostAsJsonAsync($"{rota}/associacoes/{b.GetProperty("id").GetGuid()}/aprovar", new { })).StatusCode.Should().Be(HttpStatusCode.NoContent);
    }

    [Fact]
    public async Task A_data_limite_da_taxa_nao_vale_para_quem_so_quer_se_associar()
    {
        if (SemBanco) return;
        var c = await NovoCenarioAsync("LimiteAnu", 300m);
        (await c.Admin.PutAsJsonAsync($"/api/associacoes/{c.AssociacaoId}/pagamento-online", ConfigOnline)).StatusCode.Should().Be(HttpStatusCode.NoContent);
        var a = await c.NovoAsync("Campeonato A", taxa: null);
        var limite = DateTime.UtcNow.AddDays(5).ToString("yyyy-MM-dd");
        (await c.Admin.PatchAsJsonAsync($"/api/temporadas/{a.Id}/data-limite-da-taxa", new { data = limite })).StatusCode.Should().Be(HttpStatusCode.NoContent);

        var jogador = await c.InscreverEAprovarAsync(a, 97601, "Ozias Jogador");
        (await c.Admin.PostAsJsonAsync("/api/inscricoes", new
        {
            temporadaId = a.Id, nome = "Ozias Socio", cpf = CpfValido(97602), nascimento = "1970-05-10", sexo = "Masculino", email = "p97602@exemplo.test",
            telefone = "71999990000", consentimentoLgpd = true, temporadaCategoriaIds = Array.Empty<Guid>(), soAssociacao = true,
        })).StatusCode.Should().Be(HttpStatusCode.NoContent);
        var socio = await c.FichaAsync(a, "Ozias Socio");
        (await c.Admin.PostAsJsonAsync($"/api/inscricoes/{socio.GetProperty("id").GetGuid()}/associacao/aprovar", new { })).StatusCode.Should().Be(HttpStatusCode.NoContent);

        async Task<JsonElement> Config(JsonElement ficha) =>
            Lido(await c.Admin.GetStringAsync($"/api/inscricoes/{ficha.GetProperty("id").GetGuid()}/links-de-pagamento")).GetProperty("config");
        (await Config(jogador)).GetProperty("dataLimiteDaTaxa").GetString().Should().Be(limite);          // quem joga o torneio tem prazo
        (await Config(socio)).GetProperty("dataLimiteDaTaxa").ValueKind.Should().Be(JsonValueKind.Null);   // quem só se associa, não
    }

    [Fact]
    public async Task Fechar_as_contas_trava_despesas_comprovantes_e_o_periodo_e_reabrir_exige_motivo()
    {
        if (SemBanco) return;
        var c = await NovoCenarioAsync("FechaCt", 300m);
        await c.NovoAsync("Campeonato A", taxa: null);
        var rota = $"/api/associacoes/{c.AssociacaoId}/periodos/{c.PeriodoId}";
        static JsonElement Dados(string corpo) { var r = JsonDocument.Parse(corpo).RootElement; return r.TryGetProperty("data", out var d) ? d : r; }
        var criada = await c.Admin.PostAsJsonAsync($"{rota}/despesas", new { data = $"{c.Ano}-07-01", descricao = "Material", categoria = "Material", valor = 60m });
        var despesaId = Dados(await criada.Content.ReadAsStringAsync()).GetProperty("id").GetGuid();

        (await c.Admin.PostAsync($"{rota}/reabrir-contas", JsonContent.Create(new { motivo = "conferência final" }))).StatusCode.Should().Be(HttpStatusCode.BadRequest, "não há o que reabrir");
        (await c.Admin.PostAsync($"{rota}/fechar-contas", null)).StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await c.Admin.PostAsync($"{rota}/fechar-contas", null)).StatusCode.Should().Be(HttpStatusCode.BadRequest, "já fechadas");

        var balanco = Dados(await c.Admin.GetStringAsync($"{rota}/balanco")).GetProperty("periodo");
        balanco.GetProperty("contasFechadas").GetBoolean().Should().BeTrue();
        balanco.GetProperty("contasFechadasEm").ValueKind.Should().NotBe(JsonValueKind.Null);

        // fechado: lançar, editar, excluir despesa e anexar comprovante são recusados; o período não é editado
        (await c.Admin.PostAsJsonAsync($"{rota}/despesas", new { data = $"{c.Ano}-07-02", descricao = "Nova", categoria = "Outros", valor = 10m })).StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await c.Admin.PutAsJsonAsync($"{rota}/despesas/{despesaId}", new { data = $"{c.Ano}-07-01", descricao = "Material", categoria = "Material", valor = 70m })).StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await c.Admin.DeleteAsync($"{rota}/despesas/{despesaId}")).StatusCode.Should().Be(HttpStatusCode.BadRequest);
        var form = new MultipartFormDataContent { { new ByteArrayContent(new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 1 }), "arquivo", "n.png" } };
        (await c.Admin.PostAsync($"{rota}/despesas/{despesaId}/comprovantes", form)).StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await c.Admin.PutAsJsonAsync($"/api/associacoes/{c.AssociacaoId}/periodos/{c.PeriodoId}", new { nome = "X", inicio = $"{c.Ano}-01-01", fim = $"{c.Ano}-12-31", anuidade = 100m })).StatusCode.Should().Be(HttpStatusCode.BadRequest);
        Dados(await c.Admin.GetStringAsync($"{rota}/balanco")).GetProperty("totalDespesas").GetDecimal().Should().Be(60m);

        // as receitas não travam: o pagamento de inscrição continua entrando
        var t = await c.NovoAsync("Campeonato B", taxa: 50m);
        var ficha = await c.InscreverEAprovarAsync(t, 97701, "Ozias Fechado");
        (await c.PagarAsync(ficha)).StatusCode.Should().Be(HttpStatusCode.NoContent);

        // reabrir exige motivo
        (await c.Admin.PostAsJsonAsync($"{rota}/reabrir-contas", new { motivo = "" })).StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await c.Admin.PostAsJsonAsync($"{rota}/reabrir-contas", new { motivo = "nota fiscal esquecida" })).StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await c.Admin.PutAsJsonAsync($"{rota}/despesas/{despesaId}", new { data = $"{c.Ano}-07-01", descricao = "Material", categoria = "Material", valor = 70m })).StatusCode.Should().Be(HttpStatusCode.NoContent);
        Dados(await c.Admin.GetStringAsync($"{rota}/balanco")).GetProperty("periodo").GetProperty("contasFechadas").GetBoolean().Should().BeFalse();
    }

    [Fact]
    public async Task A_despesa_aceita_comprovantes_em_arquivo_e_recusa_o_que_nao_e_imagem_ou_pdf()
    {
        if (SemBanco) return;
        var c = await NovoCenarioAsync("DespComp", 300m);
        await c.NovoAsync("Campeonato A", taxa: null);
        var rota = $"/api/associacoes/{c.AssociacaoId}/periodos/{c.PeriodoId}";
        static JsonElement Dados(string corpo) { var r = JsonDocument.Parse(corpo).RootElement; return r.TryGetProperty("data", out var d) ? d : r; }

        var criada = await c.Admin.PostAsJsonAsync($"{rota}/despesas", new { data = $"{c.Ano}-07-01", descricao = "Arbitragem", categoria = "Arbitragem", valor = 80m });
        var despesaId = Dados(await criada.Content.ReadAsStringAsync()).GetProperty("id").GetGuid();

        static MultipartFormDataContent Arquivo(byte[] bytes, string nome)
        {
            var form = new MultipartFormDataContent();
            var parte = new ByteArrayContent(bytes);
            parte.Headers.ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue("application/octet-stream");
            form.Add(parte, "arquivo", nome);
            return form;
        }
        var png = new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 1, 2, 3, 4 };

        (await c.Admin.PostAsync($"{rota}/despesas/{despesaId}/comprovantes", Arquivo("texto qualquer"u8.ToArray(), "nota.txt"))).StatusCode.Should().Be(HttpStatusCode.BadRequest);
        var enviado = await c.Admin.PostAsync($"{rota}/despesas/{despesaId}/comprovantes", Arquivo(png, "../nota fiscal.png"));
        enviado.StatusCode.Should().Be(HttpStatusCode.OK, await enviado.Content.ReadAsStringAsync());
        var comprovanteId = Dados(await enviado.Content.ReadAsStringAsync()).GetProperty("id").GetGuid();

        // o balanço lista o comprovante (sem o arquivo) e o arquivo abre com o tipo certo
        var balanco = Dados(await c.Admin.GetStringAsync($"{rota}/balanco"));
        var lista = balanco.GetProperty("despesas")[0].GetProperty("comprovantes");
        lista.GetArrayLength().Should().Be(1);
        lista[0].GetProperty("nome").GetString().Should().Be("nota fiscal.png");
        var arquivo = await c.Admin.GetAsync($"{rota}/despesas/{despesaId}/comprovantes/{comprovanteId}");
        arquivo.StatusCode.Should().Be(HttpStatusCode.OK);
        arquivo.Content.Headers.ContentType!.MediaType.Should().Be("image/png");
        (await arquivo.Content.ReadAsByteArrayAsync()).Should().Equal(png);

        // limite de 5 por despesa
        for (var i = 0; i < 4; i++) (await c.Admin.PostAsync($"{rota}/despesas/{despesaId}/comprovantes", Arquivo(png, $"n{i}.png"))).StatusCode.Should().Be(HttpStatusCode.OK);
        (await c.Admin.PostAsync($"{rota}/despesas/{despesaId}/comprovantes", Arquivo(png, "sexto.png"))).StatusCode.Should().Be(HttpStatusCode.BadRequest);

        (await c.Admin.DeleteAsync($"{rota}/despesas/{despesaId}/comprovantes/{comprovanteId}")).StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await c.Admin.GetAsync($"{rota}/despesas/{despesaId}/comprovantes/{comprovanteId}")).StatusCode.Should().Be(HttpStatusCode.NotFound);

        // quem não é da gestão não vê o comprovante
        var anonimo = _fabrica.ClienteCom(null);
        (await anonimo.GetAsync($"{rota}/despesas/{despesaId}/comprovantes/{comprovanteId}")).StatusCode.Should().BeOneOf(HttpStatusCode.Unauthorized, HttpStatusCode.Forbidden);
    }
}
