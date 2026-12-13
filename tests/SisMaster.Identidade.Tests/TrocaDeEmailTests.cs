using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using FluentAssertions;
using Xunit;

namespace SisMaster.Identidade.Tests;

/// <summary>A pessoa troca o e-mail da conta em dois passos: pede com a senha atual, o link vai ao e-mail NOVO, o antigo é avisado e só o link conclui.</summary>
[Collection(ColecaoIdentidade.Nome)]
public class TrocaDeEmailTests
{
    private static readonly bool SemBanco = Environment.GetEnvironmentVariable("SISMASTER_TESTE_SEM_BANCO") == "1";
    private readonly IdentidadeFactory _fabrica;

    public TrocaDeEmailTests(IdentidadeFactory fabrica) => _fabrica = fabrica;

    private static string NovoEmail() => $"troca.{Guid.NewGuid():N}@teste.local";

    private async Task<(string Email, HttpClient Cliente)> ContaLogadaAsync()
    {
        var email = NovoEmail();
        var anonimo = _fabrica.CreateClient();
        (await anonimo.PostAsJsonAsync("/api/identidade/cadastrar", new { nome = "José Santana", email, senha = "Senha1234", aceiteTermos = true, versaoTermos = "1.0" })).EnsureSuccessStatusCode();
        var (e, token, _) = _fabrica.Emails.ConfirmacaoEnviadaPara(email);
        (await anonimo.PostAsJsonAsync("/api/identidade/confirmar-email", new { usuario = e, token })).EnsureSuccessStatusCode();
        var r = await anonimo.PostAsJsonAsync("/api/identidade/autenticar", new { email, password = "Senha1234" });
        var corpo = JsonDocument.Parse(await r.Content.ReadAsStringAsync()).RootElement;
        corpo = corpo.TryGetProperty("data", out var d) ? d : corpo;
        var cliente = _fabrica.CreateClient();
        cliente.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", corpo.GetProperty("accessToken").GetString());
        return (email, cliente);
    }

    /// <summary>O link novo leva só a conta e o código; o e-mail novo não vai na URL.</summary>
    private static (string Id, string Token) LerLink(string corpo)
    {
        var linha = corpo.Split('\n').Single(l => l.Contains("/confirmar-troca-de-email?")).Trim();
        var q = System.Web.HttpUtility.ParseQueryString(new Uri(linha).Query);
        q["email"].Should().BeNull("o e-mail não vai na URL do link");
        return (q["u"]!, q["token"]!);
    }

    private string CorpoPara(string para, string assuntoComeca)
    {
        lock (_fabrica.Emails.Enviados) return _fabrica.Emails.Enviados.Last(e => e.Para == para && e.Assunto.StartsWith(assuntoComeca)).Corpo;
    }

    [Fact]
    public async Task A_troca_so_vale_depois_do_link_e_o_login_passa_a_ser_o_e_mail_novo()
    {
        if (SemBanco) return;
        var (atual, cliente) = await ContaLogadaAsync();
        var novo = NovoEmail();

        (await cliente.PostAsJsonAsync("/api/identidade/trocar-email/solicitar", new { novoEmail = novo, senhaAtual = "errada" })).StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await cliente.PostAsJsonAsync("/api/identidade/trocar-email/solicitar", new { novoEmail = novo, senhaAtual = "Senha1234" })).StatusCode.Should().Be(HttpStatusCode.OK);

        _fabrica.Emails.Quantos(novo, "Confirme o novo").Should().Be(1);
        _fabrica.Emails.Quantos(atual, "Pediram para trocar").Should().Be(1);

        // antes do link, o login continua sendo o e-mail antigo
        var anonimo = _fabrica.CreateClient();
        (await anonimo.PostAsJsonAsync("/api/identidade/autenticar", new { email = atual, password = "Senha1234" })).StatusCode.Should().Be(HttpStatusCode.OK);
        (await anonimo.PostAsJsonAsync("/api/identidade/autenticar", new { email = novo, password = "Senha1234" })).StatusCode.Should().NotBe(HttpStatusCode.OK);

        var (id, token) = LerLink(CorpoPara(novo, "Confirme o novo"));
        (await anonimo.PostAsJsonAsync("/api/identidade/trocar-email/confirmar", new { id, token })).StatusCode.Should().Be(HttpStatusCode.OK);
        (await cliente.PostAsync("/api/identidade/renovar", null)).StatusCode.Should().Be(HttpStatusCode.Unauthorized, "a sessão aberta antes da troca não renova mais");
        (await anonimo.PostAsJsonAsync("/api/identidade/trocar-email/confirmar", new { id, token })).StatusCode.Should().Be(HttpStatusCode.BadRequest, "o link é de uso único");

        (await anonimo.PostAsJsonAsync("/api/identidade/autenticar", new { email = novo, password = "Senha1234" })).StatusCode.Should().Be(HttpStatusCode.OK);
        (await anonimo.PostAsJsonAsync("/api/identidade/autenticar", new { email = atual, password = "Senha1234" })).StatusCode.Should().NotBe(HttpStatusCode.OK);
        _fabrica.Emails.Quantos(atual, "O e-mail da sua conta foi alterado").Should().Be(1);
    }

    [Fact]
    public async Task Link_antigo_com_o_email_na_url_continua_valendo()
    {
        if (SemBanco) return;
        var (_, cliente) = await ContaLogadaAsync();
        var novo = NovoEmail();
        (await cliente.PostAsJsonAsync("/api/identidade/trocar-email/solicitar", new { novoEmail = novo, senhaAtual = "Senha1234" })).StatusCode.Should().Be(HttpStatusCode.OK);
        var (id, token) = LerLink(CorpoPara(novo, "Confirme o novo"));

        // os e-mails já enviados antes desta versão traziam o e-mail novo no link
        (await _fabrica.CreateClient().PostAsJsonAsync("/api/identidade/trocar-email/confirmar", new { id, novoEmail = novo, token })).StatusCode.Should().Be(HttpStatusCode.OK);
        (await _fabrica.CreateClient().PostAsJsonAsync("/api/identidade/autenticar", new { email = novo, password = "Senha1234" })).StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task E_mail_que_ja_tem_conta_recebe_a_mesma_resposta_e_nenhum_link()
    {
        if (SemBanco) return;
        var (_, cliente) = await ContaLogadaAsync();
        var (ocupado, _) = await ContaLogadaAsync();

        var r = await cliente.PostAsJsonAsync("/api/identidade/trocar-email/solicitar", new { novoEmail = ocupado, senhaAtual = "Senha1234" });

        r.StatusCode.Should().Be(HttpStatusCode.OK);
        (await r.Content.ReadAsStringAsync()).Should().Contain("Se o e-mail puder ser usado");
        _fabrica.Emails.Quantos(ocupado, "Confirme o novo").Should().Be(0);
    }

    [Fact]
    public async Task Sem_login_nao_ha_como_pedir_e_link_adulterado_e_recusado()
    {
        if (SemBanco) return;
        (await _fabrica.CreateClient().PostAsJsonAsync("/api/identidade/trocar-email/solicitar", new { novoEmail = NovoEmail(), senhaAtual = "Senha1234" })).StatusCode.Should().Be(HttpStatusCode.Unauthorized);

        var (atual, cliente) = await ContaLogadaAsync();
        var novo = NovoEmail();
        await cliente.PostAsJsonAsync("/api/identidade/trocar-email/solicitar", new { novoEmail = novo, senhaAtual = "Senha1234" });
        var (id, token) = LerLink(CorpoPara(novo, "Confirme o novo"));
        var outro = NovoEmail();   // o token vale para o e-mail pedido, não para outro
        (await _fabrica.CreateClient().PostAsJsonAsync("/api/identidade/trocar-email/confirmar", new { id, novoEmail = outro, token })).StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await _fabrica.CreateClient().PostAsJsonAsync("/api/identidade/trocar-email/confirmar", new { id, token = token + "x" })).StatusCode.Should().Be(HttpStatusCode.BadRequest, "código adulterado");
        (await _fabrica.CreateClient().PostAsJsonAsync("/api/identidade/autenticar", new { email = atual, password = "Senha1234" })).StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Trocar_o_email_ou_a_senha_derruba_a_renovacao_das_sessoes_abertas()
    {
        if (SemBanco) return;
        var (_, cliente) = await ContaLogadaAsync();
        var (_, outroAparelho) = await ContaLogadaAsync();
        (await cliente.PostAsync("/api/identidade/renovar", null)).StatusCode.Should().Be(HttpStatusCode.OK);

        // troca de senha: o aparelho que trocou recebe token novo e continua; o token antigo deixa de renovar
        var tokenAntigo = cliente.DefaultRequestHeaders.Authorization;
        var troca = await cliente.PostAsJsonAsync("/api/identidade/trocar-senha", new { senhaAtual = "Senha1234", novaSenha = "Outra5678" });
        troca.StatusCode.Should().Be(HttpStatusCode.OK);
        var corpo = JsonDocument.Parse(await troca.Content.ReadAsStringAsync()).RootElement;
        corpo = corpo.TryGetProperty("data", out var d) ? d : corpo;
        var novo = _fabrica.CreateClient();
        novo.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", corpo.GetProperty("accessToken").GetString());
        (await novo.PostAsync("/api/identidade/renovar", null)).StatusCode.Should().Be(HttpStatusCode.OK);
        var antigo = _fabrica.CreateClient();
        antigo.DefaultRequestHeaders.Authorization = tokenAntigo;
        (await antigo.PostAsync("/api/identidade/renovar", null)).StatusCode.Should().Be(HttpStatusCode.Unauthorized);

        // a conta do outro aparelho não é afetada
        (await outroAparelho.PostAsync("/api/identidade/renovar", null)).StatusCode.Should().Be(HttpStatusCode.OK);
    }
}
