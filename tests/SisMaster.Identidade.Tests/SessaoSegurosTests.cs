using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text;
using System.Text.Json;
using FluentAssertions;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.Tokens;
using SisMaster.WebApi.Core.Email;
using Xunit;

namespace SisMaster.Identidade.Tests;

/// <summary>Proteções da sessão e do login: conta desativada não vaza, senha temporária só serve para trocar a senha e o teto da sessão.</summary>
[Collection(ColecaoIdentidade.Nome)]
public class SessaoSegurosTests
{
    private static readonly bool SemBanco = Environment.GetEnvironmentVariable("SISMASTER_TESTE_SEM_BANCO") == "1";
    private readonly IdentidadeFactory _fabrica;

    public SessaoSegurosTests(IdentidadeFactory fabrica) => _fabrica = fabrica;

    private async Task<(HttpStatusCode Status, JsonElement Corpo)> Entrar(string email, string senha)
    {
        var resp = await _fabrica.CreateClient().PostAsJsonAsync("/api/identidade/autenticar", new { email, password = senha });
        var texto = await resp.Content.ReadAsStringAsync();
        return (resp.StatusCode, string.IsNullOrWhiteSpace(texto) ? default : JsonDocument.Parse(texto).RootElement.Clone());
    }

    private static string Mensagem(JsonElement corpo) => corpo.GetProperty("errors").GetProperty("messages")[0].GetString()!;

    [Fact]
    public async Task Conta_desativada_com_senha_errada_nao_revela_que_esta_desativada()
    {
        if (SemBanco) return;
        var email = await _fabrica.CriarUsuarioAsync("Arbitro", senha: "Certa1234", desativado: true);

        var (status, corpo) = await Entrar(email, "Errada1234");

        status.Should().Be(HttpStatusCode.BadRequest);
        Mensagem(corpo).Should().Be("E-mail ou senha incorretos.", "quem não sabe a senha não pode descobrir que o e-mail é de uma conta desativada");
    }

    [Fact]
    public async Task Senha_temporaria_so_serve_para_trocar_a_senha_e_renovar()
    {
        if (SemBanco) return;
        var email = await _fabrica.CriarUsuarioAsync("Administrador", senha: "Temporaria1");
        using (var escopo = _fabrica.Services.CreateScope())
        {
            var usuarios = escopo.ServiceProvider.GetRequiredService<UserManager<IdentityUser>>();
            await usuarios.AddClaimAsync((await usuarios.FindByEmailAsync(email))!, new("trocar-senha", "1"));
        }
        var (_, corpo) = await Entrar(email, "Temporaria1");
        var cliente = _fabrica.CreateClient();
        cliente.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", corpo.GetProperty("accessToken").GetString());

        // Outras rotas da Identidade (aqui, a lista de usuários) ficam bloqueadas, mesmo para o Administrador.
        var lista = await cliente.GetAsync("/api/identidade/usuarios");
        lista.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await lista.Content.ReadAsStringAsync()).Should().Contain("Troque a senha temporária");

        (await cliente.PostAsync("/api/identidade/renovar", null)).StatusCode.Should().Be(HttpStatusCode.OK);
        (await cliente.PostAsJsonAsync("/api/identidade/trocar-senha", new { senhaAtual = "Temporaria1", novaSenha = "NovaSenha2" }))
            .StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Renovar_mantem_o_inicio_da_sessao_e_para_no_teto()
    {
        if (SemBanco) return;
        var email = await _fabrica.CriarUsuarioAsync("Arbitro");
        var (_, corpo) = await Entrar(email, "Senha1234");
        var token = IdentidadeFactory.Ler(corpo.GetProperty("accessToken").GetString()!);
        var inicioDoLogin = token.Claims.Single(c => c.Type == "sessao-ini").Value;

        // Renovar repassa o mesmo início de sessão.
        var cliente = _fabrica.CreateClient();
        cliente.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", corpo.GetProperty("accessToken").GetString());
        var renovado = JsonDocument.Parse(await (await cliente.PostAsync("/api/identidade/renovar", null)).Content.ReadAsStringAsync()).RootElement;
        IdentidadeFactory.Ler(renovado.GetProperty("accessToken").GetString()!).Claims.Single(c => c.Type == "sessao-ini").Value.Should().Be(inicioDoLogin);

        // Token de uma sessão que já passou do teto (12 h): não renova mais, é preciso entrar de novo.
        var antigo = DateTimeOffset.UtcNow.AddHours(-13).ToUnixTimeSeconds().ToString();
        var claims = token.Claims.Where(c => c.Type != "sessao-ini" && c.Type != JwtRegisteredClaimNames.Jti).Append(new Claim("sessao-ini", antigo)).ToList();
        var velho = new JwtSecurityTokenHandler().WriteToken(new JwtSecurityToken("SisMaster", "sismaster", claims,
            DateTime.UtcNow.AddMinutes(-1), DateTime.UtcNow.AddMinutes(20),
            new SigningCredentials(new SymmetricSecurityKey(Encoding.UTF8.GetBytes(IdentidadeFactory.Segredo)), SecurityAlgorithms.HmacSha256)));
        var cliente2 = _fabrica.CreateClient();
        cliente2.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", velho);
        (await cliente2.PostAsync("/api/identidade/renovar", null)).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Theory]
    [InlineData("maria.silva@exemplo.com", "m***@exemplo.com")]
    [InlineData("a@b.com", "a***@b.com")]
    [InlineData("semarroba", "***")]
    [InlineData("", "(sem e-mail)")]
    [InlineData(null, "(sem e-mail)")]
    public void O_e_mail_vai_mascarado_para_o_log(string? entrada, string esperado) =>
        Mascarar.Email(entrada).Should().Be(esperado);
}
