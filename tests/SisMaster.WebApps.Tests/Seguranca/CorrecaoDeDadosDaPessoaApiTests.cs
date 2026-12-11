using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using FluentAssertions;
using Xunit;

namespace SisMaster.WebApps.Tests.Seguranca;

/// <summary>A pessoa altera os próprios dados: baixo risco na hora (auditado); nome, nascimento e sexo por pedido que a diretoria aprova ou recusa.</summary>
[Collection(ColecaoApi.Nome)]
public class CorrecaoDeDadosDaPessoaApiTests
{
    private static readonly bool SemBanco = Environment.GetEnvironmentVariable("SISMASTER_TESTE_SEM_BANCO") == "1";
    private readonly ApiFactory _fabrica;

    public CorrecaoDeDadosDaPessoaApiTests(ApiFactory fabrica) => _fabrica = fabrica;

    private static JsonElement Dados(JsonElement r) => r.ValueKind == JsonValueKind.Object && r.TryGetProperty("data", out var d) ? d : r;

    private static string CpfValido(int n)
    {
        var b = (100000000 + n * 7919 % 800000000).ToString()[..9].Select(c => c - '0').ToArray();
        int Dv(int[] a) { var s = a.Select((x, i) => x * (a.Length + 1 - i)).Sum(); var r = s * 10 % 11; return r == 10 ? 0 : r; }
        var d1 = Dv(b);
        var d2 = Dv([.. b, d1]);
        return string.Concat(b) + d1 + d2;
    }

    [Fact]
    public async Task Dados_de_baixo_risco_mudam_na_hora_e_nome_nascimento_e_sexo_dependem_da_diretoria()
    {
        if (SemBanco) return;
        var admin = _fabrica.ClienteCom(ApiFactory.Token("Administrador"));
        var send = (HttpClient c, HttpMethod m, string u, object? b) => DadosDeTeste.Enviar(c, m, u, b);

        // associação com a categoria Master 40+ (masculina) e uma temporada
        await send(admin, HttpMethod.Post, "/api/associacoes", new { nome = "Associação CorrPessoa", sigla = "CorrPes", uf = "BA" });
        var assoc = (await send(admin, HttpMethod.Get, "/api/associacoes", null)).EnumerateArray().First(a => a.GetProperty("nome").GetString() == "Associação CorrPessoa").GetProperty("id").GetGuid();
        await send(admin, HttpMethod.Post, $"/api/associacoes/{assoc}/categorias", new { nome = "Master 40+", idadeMinima = 40, sexo = "Masculino", aceitaAbaixoIdadeMinima = false, minimoPeriodosEmQuadra = 1, minimoPeriodosForaQuadra = 1 });
        var categoria = (await send(admin, HttpMethod.Get, $"/api/associacoes/{assoc}/categorias", null)).EnumerateArray().First().GetProperty("id").GetGuid();
        await send(admin, HttpMethod.Post, $"/api/associacoes/{assoc}/campeonatos", new { nome = "Campeonato CorrPes" });
        var campeonato = (await send(admin, HttpMethod.Get, $"/api/associacoes/{assoc}", null)).GetProperty("campeonatos").EnumerateArray().First().GetProperty("id").GetGuid();
        var ano = DateTime.UtcNow.Year;
        var hoje = DateTime.UtcNow;
        await send(admin, HttpMethod.Post, $"/api/campeonatos/{campeonato}/temporadas", new { ano, dataInicioInscricoes = hoje.AddDays(-1), dataFimInscricoes = hoje.AddDays(30) });
        var temporada = (await send(admin, HttpMethod.Get, $"/api/campeonatos/{campeonato}", null)).GetProperty("temporadas").EnumerateArray().First().GetProperty("id").GetGuid();
        await send(admin, HttpMethod.Post, $"/api/temporadas/{temporada}/categorias", new { categoriaId = categoria });
        var tc = (await send(admin, HttpMethod.Get, $"/api/temporadas/{temporada}", null)).GetProperty("categorias").EnumerateArray().First().GetProperty("id").GetGuid();

        // a ficha foi feita pela diretoria; a pessoa liga a conta pelo CPF (e-mail igual ao do cadastro)
        var cpf = CpfValido(99201);
        var email = $"pessoa.{cpf}@exemplo.test";
        await send(admin, HttpMethod.Post, "/api/inscricoes", new
        {
            temporadaId = temporada, nome = "Fulano Original Souza", cpf, nascimento = "1975-05-10", sexo = "Masculino", email, telefone = "71999990000",
            alturaCm = 180, pesoKg = 80, posicao = "Ala", consentimentoLgpd = true, temporadaCategoriaIds = new[] { tc },
        });
        var conta = Guid.NewGuid();
        var pessoa = _fabrica.ClienteCom(ApiFactory.TokenDoParticipante(conta, email));
        var vinculo = Dados(await send(pessoa, HttpMethod.Post, "/api/participante/vinculo", new { nome = "Fulano Original Souza", cpf, nascimento = "1975-05-10", sexo = "Masculino", telefone = "71999990000" }));
        vinculo.GetProperty("situacao").GetString().Should().Be("Vinculada");

        // ---- nível 1: dados de baixo risco mudam na hora
        var ruim = await pessoa.PutAsJsonAsync("/api/participante/meus-dados", new { telefone = "123" });
        ruim.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        await send(pessoa, HttpMethod.Put, "/api/participante/meus-dados", new
        {
            telefone = "71988887777", telefoneWhatsapp = true, apelido = "Zeca",
            complementares = new { rg = "1234567", cep = "40010000", logradouro = "Av. Sete", numero = "100", bairro = "Centro", cidade = "Salvador", uf = "BA", tipoSanguineo = "NaoSei", contatoEmergenciaNome = "Maria", contatoEmergenciaTelefone = "71911112222" }
        });
        var conta1 = Dados(await send(pessoa, HttpMethod.Get, "/api/participante/conta", null)).GetProperty("pessoa");
        conta1.GetProperty("telefone").GetString().Should().Be("71988887777");
        conta1.GetProperty("telefoneWhatsapp").GetBoolean().Should().BeTrue();
        conta1.GetProperty("apelido").GetString().Should().Be("Zeca");
        conta1.GetProperty("complementares").GetProperty("rg").GetString().Should().Be("1234567");
        conta1.GetProperty("complementares").GetProperty("cidade").GetString().Should().Be("Salvador");
        var ficha = (await send(admin, HttpMethod.Get, $"/api/temporadas/{temporada}/inscricoes", null)).EnumerateArray().First();
        ficha.GetProperty("pessoa").GetProperty("telefoneWhatsapp").GetBoolean().Should().BeTrue();

        // ---- nível 2: nome, nascimento e sexo por pedido
        (await pessoa.PostAsJsonAsync("/api/participante/pedidos-de-correcao", new { campo = "Nome", valorNovo = "Fulano Corrigido Souza", motivo = "" })).StatusCode.Should().Be(HttpStatusCode.BadRequest);
        await send(pessoa, HttpMethod.Post, "/api/participante/pedidos-de-correcao", new { campo = "Nome", valorNovo = "Fulano Corrigido Souza", motivo = "Assim está no documento" });
        (await pessoa.PostAsJsonAsync("/api/participante/pedidos-de-correcao", new { campo = "Nome", valorNovo = "Outro Nome Qualquer", motivo = "de novo" })).StatusCode
            .Should().Be(HttpStatusCode.BadRequest, "já há um pedido de nome em análise");
        await send(pessoa, HttpMethod.Post, "/api/participante/pedidos-de-correcao", new { campo = "Nascimento", valorNovo = "1990-01-01", motivo = "Digitei o ano errado" });
        await send(pessoa, HttpMethod.Post, "/api/participante/pedidos-de-correcao", new { campo = "Sexo", valorNovo = "Feminino", motivo = "Teste de recusa" });

        // a pessoa não decide nada; a gestão de outra associação também não vê
        (await pessoa.GetAsync($"/api/associacoes/{assoc}/pedidos-de-correcao")).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        var outra = _fabrica.ClienteCom(ApiFactory.Token("AdministradorDeAssociacao", Guid.NewGuid()));
        (await outra.GetAsync($"/api/associacoes/{assoc}/pedidos-de-correcao")).StatusCode.Should().Be(HttpStatusCode.Forbidden);

        var fila = Dados(await send(admin, HttpMethod.Get, $"/api/associacoes/{assoc}/pedidos-de-correcao?situacao=EmAnalise", null));
        fila.GetProperty("contagem").GetProperty("emAnalise").GetInt32().Should().Be(3);
        var pedidos = fila.GetProperty("pedidos").EnumerateArray().ToDictionary(p => p.GetProperty("campo").GetString()!);
        pedidos["Nome"].GetProperty("impacto")[0].GetString().Should().Contain("histórico");
        pedidos["Nascimento"].GetProperty("foraDeCategoria").GetBoolean().Should().BeTrue("com 36 anos deixaria de caber em Master 40+");

        // aprova o nome: o cadastro muda e a pessoa é avisada por e-mail
        (await admin.PostAsJsonAsync($"/api/associacoes/{assoc}/pedidos-de-correcao/{pedidos["Nome"].GetProperty("id").GetGuid()}/aprovar", new { })).StatusCode.Should().Be(HttpStatusCode.NoContent);
        Dados(await send(pessoa, HttpMethod.Get, "/api/participante/conta", null)).GetProperty("pessoa").GetProperty("nome").GetString().Should().Be("Fulano Corrigido Souza");
        _fabrica.Emails.Quantos(email, "Correção de nome aprovada").Should().Be(1);
        (await admin.PostAsJsonAsync($"/api/associacoes/{assoc}/pedidos-de-correcao/{pedidos["Nome"].GetProperty("id").GetGuid()}/aprovar", new { })).StatusCode
            .Should().Be(HttpStatusCode.BadRequest, "o pedido já foi decidido");

        // nascimento que tira a pessoa da categoria: exige confirmar o impacto
        var nasc = pedidos["Nascimento"].GetProperty("id").GetGuid();
        (await admin.PostAsJsonAsync($"/api/associacoes/{assoc}/pedidos-de-correcao/{nasc}/aprovar", new { confirmarImpacto = false })).StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await admin.PostAsJsonAsync($"/api/associacoes/{assoc}/pedidos-de-correcao/{nasc}/aprovar", new { confirmarImpacto = true })).StatusCode.Should().Be(HttpStatusCode.NoContent);
        Dados(await send(pessoa, HttpMethod.Get, "/api/participante/conta", null)).GetProperty("pessoa").GetProperty("nascimento").GetString().Should().Be("1990-01-01");

        // recusa o sexo: exige motivo e a pessoa vê a resposta
        var sexo = pedidos["Sexo"].GetProperty("id").GetGuid();
        (await admin.PostAsJsonAsync($"/api/associacoes/{assoc}/pedidos-de-correcao/{sexo}/recusar", new { motivo = "" })).StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await admin.PostAsJsonAsync($"/api/associacoes/{assoc}/pedidos-de-correcao/{sexo}/recusar", new { motivo = "Falta documento" })).StatusCode.Should().Be(HttpStatusCode.NoContent);
        var meus = Dados(await send(pessoa, HttpMethod.Get, "/api/participante/pedidos-de-correcao", null)).EnumerateArray().ToDictionary(p => p.GetProperty("campo").GetString()!);
        meus["Sexo"].GetProperty("situacao").GetString().Should().Be("Recusado");
        meus["Sexo"].GetProperty("motivoDaDecisao").GetString().Should().Be("Falta documento");
        meus["Nome"].GetProperty("situacao").GetString().Should().Be("Aprovado");
        _fabrica.Emails.Quantos(email, "Correção de sexo recusada").Should().Be(1);
        Dados(await send(pessoa, HttpMethod.Get, "/api/participante/conta", null)).GetProperty("pessoa").GetProperty("sexo").GetString().Should().Be("Masculino");

        // a troca de e-mail confirmada na conta chega ao cadastro no próximo acesso (o token traz o e-mail novo)
        var novoEmail = $"novo.{cpf}@exemplo.test";
        var comEmailNovo = _fabrica.ClienteCom(ApiFactory.TokenDoParticipante(conta, novoEmail));
        Dados(await send(comEmailNovo, HttpMethod.Get, "/api/participante/conta", null)).GetProperty("pessoa").GetProperty("email").GetString().Should().Be(novoEmail);
    }

    [Fact]
    public async Task Lista_de_contas_com_ficha_e_so_do_Administrador()
    {
        if (SemBanco) return;
        var admin = _fabrica.ClienteCom(ApiFactory.Token("Administrador"));
        var r = await admin.PostAsJsonAsync("/api/contas-do-site/com-ficha", new { ids = new[] { Guid.NewGuid().ToString() } });
        r.StatusCode.Should().Be(HttpStatusCode.OK);
        Dados(JsonDocument.Parse(await r.Content.ReadAsStringAsync()).RootElement).GetArrayLength().Should().Be(0);

        var assoc = _fabrica.ClienteCom(ApiFactory.Token("AdministradorDeAssociacao", Guid.NewGuid()));
        (await assoc.PostAsJsonAsync("/api/contas-do-site/com-ficha", new { ids = new[] { "x" } })).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        var pessoa = _fabrica.ClienteCom(ApiFactory.TokenDoParticipante(Guid.NewGuid(), "a@exemplo.test"));
        (await pessoa.PostAsJsonAsync("/api/contas-do-site/com-ficha", new { ids = new[] { "x" } })).StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }
}
