using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using FluentAssertions;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;
using SisMaster.Identidade.Api.Controllers;
using SisMaster.Identidade.Api.Services;
using Xunit;

namespace SisMaster.Identidade.Tests;

/// <summary>Contas do site para o Administrador (e-mail escondido, sem confirmar, reenviar, corrigir e-mail), último acesso gravado e sugestão de domínio.</summary>
[Collection(ColecaoIdentidade.Nome)]
public class ContasDoSiteTests
{
    private static readonly bool SemBanco = Environment.GetEnvironmentVariable("SISMASTER_TESTE_SEM_BANCO") == "1";
    private readonly IdentidadeFactory _fabrica;

    public ContasDoSiteTests(IdentidadeFactory fabrica) => _fabrica = fabrica;

    private static string NovoEmail() => $"site.{Guid.NewGuid():N}@teste.local";

    private async Task<HttpClient> ComoAsync(string email, string senha = "Senha1234")
    {
        var cliente = _fabrica.CreateClient();
        var resp = await cliente.PostAsJsonAsync("/api/identidade/autenticar", new { email, password = senha });
        resp.EnsureSuccessStatusCode();
        var corpo = JsonDocument.Parse(await resp.Content.ReadAsStringAsync()).RootElement;
        cliente.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", corpo.GetProperty("accessToken").GetString());
        return cliente;
    }

    private async Task<string> CadastrarAsync(string email)
    {
        (await _fabrica.CreateClient().PostAsJsonAsync("/api/identidade/cadastrar", new { nome = "José Santana", email, senha = "Senha1234", aceiteTermos = true, versaoTermos = "1.0" })).EnsureSuccessStatusCode();
        using var escopo = _fabrica.Services.CreateScope();
        return (await escopo.ServiceProvider.GetRequiredService<UserManager<IdentityUser>>().FindByEmailAsync(email))!.Id;
    }

    private static JsonElement Dados(JsonElement r) => r.TryGetProperty("data", out var d) ? d : r;

    [Fact]
    public async Task Sugestao_de_dominio_corrige_erro_de_digitacao_e_respeita_dominio_proprio()
    {
        DominiosDeEmail.SugerirCorrecao("jose@gmial.com").Should().Be("jose@gmail.com");
        DominiosDeEmail.SugerirCorrecao("ana@hotmal.com").Should().Be("ana@hotmail.com");
        DominiosDeEmail.SugerirCorrecao("ana@gmail.com").Should().BeNull();
        DominiosDeEmail.SugerirCorrecao("ana@minhaempresa.com.br").Should().BeNull();
        DominiosDeEmail.SugerirCorrecao("sem-arroba").Should().BeNull();
        await Task.CompletedTask;
    }

    [Fact]
    public async Task So_o_Administrador_ve_as_contas_do_site_e_o_e_mail_sai_com_o_meio_escondido()
    {
        if (SemBanco) return;
        var email = NovoEmail();
        var id = await CadastrarAsync(email);
        var admin = await ComoAsync(await _fabrica.CriarUsuarioAsync("Administrador"));

        var r = await admin.GetAsync("/api/identidade/contas-do-site?semConfirmar=true");
        r.StatusCode.Should().Be(HttpStatusCode.OK);
        var corpo = Dados(JsonDocument.Parse(await r.Content.ReadAsStringAsync()).RootElement);
        var conta = corpo.GetProperty("contas").EnumerateArray().Single(c => c.GetProperty("id").GetString() == id);
        conta.GetProperty("email").GetString().Should().Be($"s***@teste.local").And.NotContain(email.Split('@')[0]);
        conta.GetProperty("confirmada").GetBoolean().Should().BeFalse();
        conta.GetProperty("apagadaEm").ValueKind.Should().Be(JsonValueKind.String);
        corpo.GetProperty("resumo").GetProperty("semConfirmar").GetInt32().Should().BeGreaterThan(0);

        // gestão de associação e participante não entram
        var assoc = await ComoAsync(await _fabrica.CriarUsuarioAsync("AdministradorDeAssociacao", associacoes: [Guid.NewGuid()]));
        (await assoc.GetAsync("/api/identidade/contas-do-site")).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await _fabrica.CreateClient().GetAsync("/api/identidade/contas-do-site")).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Corrigir_o_e_mail_de_conta_nao_confirmada_envia_o_link_so_ao_endereco_novo()
    {
        if (SemBanco) return;
        var errado = NovoEmail();
        var id = await CadastrarAsync(errado);
        var admin = await ComoAsync(await _fabrica.CriarUsuarioAsync("Administrador"));
        var certo = NovoEmail();

        (await admin.PostAsJsonAsync($"/api/identidade/contas-do-site/{id}/corrigir-email", new { email = "invalido" })).StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await admin.PostAsJsonAsync($"/api/identidade/contas-do-site/{id}/corrigir-email", new { email = certo })).StatusCode.Should().Be(HttpStatusCode.OK);

        _fabrica.Emails.Quantos(certo, "Confirme").Should().Be(1);
        _fabrica.Emails.Quantos(errado, "Confirme").Should().Be(1, "o endereço antigo só recebeu o link do cadastro");
        var (e, token, _) = _fabrica.Emails.ConfirmacaoEnviadaPara(certo);
        (await _fabrica.CreateClient().PostAsJsonAsync("/api/identidade/confirmar-email", new { usuario = e, token })).StatusCode.Should().Be(HttpStatusCode.OK);
        (await _fabrica.CreateClient().PostAsJsonAsync("/api/identidade/autenticar", new { email = certo, password = "Senha1234" })).StatusCode.Should().Be(HttpStatusCode.OK);

        // conta confirmada não pode mais ser corrigida por aqui; e-mail de outra conta é recusado
        (await admin.PostAsJsonAsync($"/api/identidade/contas-do-site/{id}/corrigir-email", new { email = NovoEmail() })).StatusCode.Should().Be(HttpStatusCode.NotFound);
        var outra = await CadastrarAsync(NovoEmail());
        (await admin.PostAsJsonAsync($"/api/identidade/contas-do-site/{outra}/corrigir-email", new { email = certo })).StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task Reenviar_respeita_o_intervalo_e_avisa_quando_o_envio_falha()
    {
        if (SemBanco) return;
        var email = NovoEmail();
        var id = await CadastrarAsync(email);
        var admin = await ComoAsync(await _fabrica.CriarUsuarioAsync("Administrador"));

        // acabou de receber o link do cadastro: o reenvio imediato é recusado
        (await admin.PostAsync($"/api/identidade/contas-do-site/{id}/reenviar-confirmacao", null)).StatusCode.Should().Be(HttpStatusCode.BadRequest);

        // passado o intervalo, reenvia; com o servidor de e-mail falhando, devolve a mensagem de erro
        using (var escopo = _fabrica.Services.CreateScope())
        {
            var usuarios = escopo.ServiceProvider.GetRequiredService<UserManager<IdentityUser>>();
            var u = (await usuarios.FindByIdAsync(id))!;
            var marca = (await usuarios.GetClaimsAsync(u)).Single(c => c.Type == "confirmacao-em");
            await usuarios.ReplaceClaimAsync(u, marca, new System.Security.Claims.Claim("confirmacao-em", DateTimeOffset.UtcNow.AddHours(-1).ToUnixTimeSeconds().ToString()));
        }
        _fabrica.Emails.Falhar = true;
        try
        {
            var falha = await admin.PostAsync($"/api/identidade/contas-do-site/{id}/reenviar-confirmacao", null);
            falha.StatusCode.Should().Be(HttpStatusCode.BadRequest);
            (await falha.Content.ReadAsStringAsync()).Should().Contain(CadastroController.MensagemDeFalhaNoEnvio);
        }
        finally { _fabrica.Emails.Falhar = false; }
        (await admin.PostAsync($"/api/identidade/contas-do-site/{id}/reenviar-confirmacao", null)).StatusCode.Should().Be(HttpStatusCode.OK);
        _fabrica.Emails.Quantos(email, "Confirme").Should().Be(2);
    }

    [Fact]
    public async Task O_ultimo_acesso_e_gravado_no_login_e_aparece_para_a_equipe_e_para_o_site()
    {
        if (SemBanco) return;
        var emailEquipe = await _fabrica.CriarUsuarioAsync("Arbitro", associacoes: [Guid.NewGuid()]);
        var admin = await ComoAsync(await _fabrica.CriarUsuarioAsync("Administrador"));

        var antes = JsonDocument.Parse(await (await admin.GetAsync("/api/identidade/usuarios")).Content.ReadAsStringAsync()).RootElement.EnumerateArray()
            .Single(u => u.GetProperty("email").GetString() == emailEquipe);
        antes.GetProperty("ultimoAcesso").ValueKind.Should().Be(JsonValueKind.Null, "ainda não entrou");

        await ComoAsync(emailEquipe);   // login

        var depois = JsonDocument.Parse(await (await admin.GetAsync("/api/identidade/usuarios")).Content.ReadAsStringAsync()).RootElement.EnumerateArray()
            .Single(u => u.GetProperty("email").GetString() == emailEquipe);
        depois.GetProperty("ultimoAcesso").GetDateTimeOffset().Should().BeCloseTo(DateTimeOffset.UtcNow, TimeSpan.FromMinutes(2));

        // conta do site: o login grava e a lista mostra
        var email = NovoEmail();
        var id = await CadastrarAsync(email);
        var (e, token, _) = _fabrica.Emails.ConfirmacaoEnviadaPara(email);
        (await _fabrica.CreateClient().PostAsJsonAsync("/api/identidade/confirmar-email", new { usuario = e, token })).EnsureSuccessStatusCode();
        var lista = Dados(JsonDocument.Parse(await (await admin.GetAsync("/api/identidade/contas-do-site")).Content.ReadAsStringAsync()).RootElement);
        var conta = lista.GetProperty("contas").EnumerateArray().Single(c => c.GetProperty("id").GetString() == id);
        conta.GetProperty("confirmada").GetBoolean().Should().BeTrue();
        conta.GetProperty("ultimoAcesso").ValueKind.Should().Be(JsonValueKind.String);
    }
}
