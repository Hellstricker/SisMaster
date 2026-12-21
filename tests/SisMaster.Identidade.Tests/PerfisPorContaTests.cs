using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using FluentAssertions;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace SisMaster.Identidade.Tests;

/// <summary>
/// Uma conta (um e-mail) com vários perfis. A porta de entrada (área) decide com quais ela pode entrar; o token leva um perfil só,
/// então um perfil nunca amplia o poder de outro.
/// </summary>
[Collection(ColecaoIdentidade.Nome)]
public class PerfisPorContaTests
{
    private static readonly bool SemBanco = Environment.GetEnvironmentVariable("SISMASTER_TESTE_SEM_BANCO") == "1";
    private readonly IdentidadeFactory _fabrica;

    public PerfisPorContaTests(IdentidadeFactory fabrica) => _fabrica = fabrica;

    private static async Task<JsonElement> Corpo(HttpResponseMessage r) => JsonDocument.Parse(await r.Content.ReadAsStringAsync()).RootElement.Clone();

    private Task<HttpResponseMessage> Entrar(string email, string? area, string? perfil = null, bool ativarJogador = false, string senha = "Senha1234") =>
        _fabrica.CreateClient().PostAsJsonAsync("/api/identidade/autenticar", new { email, password = senha, area, perfil, ativarJogador });

    private static string[] PapeisDoToken(JsonElement resposta)
    {
        var jwt = IdentidadeFactory.Ler(resposta.GetProperty("accessToken").GetString()!);
        return jwt.Claims.Where(c => c.Type == "role").Select(c => c.Value).ToArray();
    }

    private async Task<string> ContaComTudo(Guid? associacao = null) =>
        await _fabrica.CriarUsuarioAsync("AdministradorDeAssociacao", associacoes: [associacao ?? Guid.NewGuid()], outrosPerfis: ["Arbitro", "Participante"]);

    // ------------------------------------------------------------------ gestão

    [Fact]
    public async Task Gestao_so_aceita_perfis_de_gestao_e_um_so_perfil_entra_direto()
    {
        if (SemBanco) return;
        var email = await ContaComTudo();   // Administrador de associação + Árbitro + Jogador

        var r = await Entrar(email, "gestao");
        r.StatusCode.Should().Be(HttpStatusCode.OK);
        var corpo = await Corpo(r);
        PapeisDoToken(corpo).Should().Equal(["AdministradorDeAssociacao"], "só um perfil de gestão: entra direto, sem escolha");
        corpo.GetProperty("userToken").GetProperty("perfil").GetString().Should().Be("AdministradorDeAssociacao");
    }

    [Fact]
    public async Task Conta_com_dois_perfis_de_gestao_recebe_a_escolha_e_entra_so_com_o_escolhido()
    {
        if (SemBanco) return;
        var email = await _fabrica.CriarUsuarioAsync("Administrador", associacoes: [Guid.NewGuid()], outrosPerfis: ["AdministradorDeAssociacao"]);

        var escolha = await Corpo(await Entrar(email, "gestao"));
        escolha.TryGetProperty("accessToken", out _).Should().BeFalse("sem perfil escolhido não sai token");
        escolha.GetProperty("escolherPerfil").GetBoolean().Should().BeTrue();
        escolha.GetProperty("perfis").EnumerateArray().Select(p => p.GetString()).Should().Equal("Administrador", "AdministradorDeAssociacao");

        var comoAssociacao = await Corpo(await Entrar(email, "gestao", "AdministradorDeAssociacao"));
        PapeisDoToken(comoAssociacao).Should().Equal("AdministradorDeAssociacao");
        comoAssociacao.GetProperty("userToken").GetProperty("perfisDaArea").EnumerateArray().Select(p => p.GetString())
            .Should().BeEquivalentTo("Administrador", "AdministradorDeAssociacao");
        IdentidadeFactory.Ler(comoAssociacao.GetProperty("accessToken").GetString()!).Claims.Should().Contain(c => c.Type == "area" && c.Value == "gestao");

        var comoAdmin = await Corpo(await Entrar(email, "gestao", "Administrador"));
        PapeisDoToken(comoAdmin).Should().Equal("Administrador");
    }

    [Fact]
    public async Task Nao_da_para_pedir_um_perfil_que_a_conta_nao_tem_ou_que_nao_e_da_area()
    {
        if (SemBanco) return;
        var email = await ContaComTudo();

        (await Entrar(email, "gestao", "Administrador")).StatusCode.Should().Be(HttpStatusCode.BadRequest, "a conta não é Administrador");
        (await Entrar(email, "gestao", "Arbitro")).StatusCode.Should().Be(HttpStatusCode.BadRequest, "Árbitro não é perfil da gestão");
        (await Entrar(email, "gestao", "Participante")).StatusCode.Should().Be(HttpStatusCode.BadRequest, "Jogador não entra na gestão");
        (await Entrar(email, "area-inventada")).StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task Arbitro_so_nao_entra_na_gestao_e_a_mensagem_aponta_a_area_dele()
    {
        if (SemBanco) return;
        var email = await _fabrica.CriarUsuarioAsync("Arbitro", associacoes: [Guid.NewGuid()]);

        var r = await Entrar(email, "gestao");
        r.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await r.Content.ReadAsStringAsync()).Should().Contain("/arbitros/entrar");
        (await Entrar(email, "arbitros")).StatusCode.Should().Be(HttpStatusCode.OK);
    }

    // ------------------------------------------------------------------ árbitros

    [Fact]
    public async Task Arbitros_conta_com_gestao_e_arbitro_escolhe_e_o_administrador_geral_entra_direto()
    {
        if (SemBanco) return;
        var email = await ContaComTudo();

        var escolha = await Corpo(await Entrar(email, "arbitros"));
        escolha.GetProperty("escolherPerfil").GetBoolean().Should().BeTrue();
        escolha.GetProperty("perfis").EnumerateArray().Select(p => p.GetString()).Should().Equal("AdministradorDeAssociacao", "Arbitro");

        PapeisDoToken(await Corpo(await Entrar(email, "arbitros", "Arbitro"))).Should().Equal("Arbitro");

        // O Administrador (geral) não escolhe: entra como Administrador, mesmo tendo também os outros perfis.
        var admin = await _fabrica.CriarUsuarioAsync("Administrador", outrosPerfis: ["AdministradorDeAssociacao", "Arbitro"]);
        PapeisDoToken(await Corpo(await Entrar(admin, "arbitros"))).Should().Equal("Administrador");
    }

    // ------------------------------------------------------------------ site

    [Fact]
    public async Task Site_entra_sempre_como_jogador_e_conta_de_equipe_pode_somar_o_perfil()
    {
        if (SemBanco) return;
        var email = await ContaComTudo();   // já é Jogador
        var comoJogador = await Corpo(await Entrar(email, "site"));
        PapeisDoToken(comoJogador).Should().Equal("Participante");

        // Equipe que ainda não é Jogador: a primeira resposta só oferece; com o pedido expresso, o perfil é somado.
        var soEquipe = await _fabrica.CriarUsuarioAsync("Arbitro", associacoes: [Guid.NewGuid()]);
        var oferta = await Corpo(await Entrar(soEquipe, "site"));
        oferta.GetProperty("podeAtivarJogador").GetBoolean().Should().BeTrue();
        oferta.TryGetProperty("accessToken", out _).Should().BeFalse();
        (await Entrar(soEquipe, "site", senha: "Errada9999")).StatusCode.Should().Be(HttpStatusCode.BadRequest, "sem a senha certa não há oferta nem ativação");

        var ativado = await Corpo(await Entrar(soEquipe, "site", ativarJogador: true));
        PapeisDoToken(ativado).Should().Equal("Participante");
        // Continua Árbitro na área dele.
        PapeisDoToken(await Corpo(await Entrar(soEquipe, "arbitros"))).Should().Equal("Arbitro");
    }

    [Fact]
    public async Task Conta_so_de_jogador_nao_entra_em_gestao_nem_arbitros_nem_vira_equipe()
    {
        if (SemBanco) return;
        var email = await _fabrica.CriarUsuarioAsync("Participante");

        foreach (var area in new[] { "gestao", "arbitros" })
        {
            var r = await Entrar(email, area);
            r.StatusCode.Should().Be(HttpStatusCode.BadRequest, area);
            (await r.Content.ReadAsStringAsync()).Should().Contain("site público");
        }
        // Pedir a "ativação" não dá a um jogador perfil nenhum de equipe.
        var site = await Corpo(await Entrar(email, "site", ativarJogador: true));
        PapeisDoToken(site).Should().Equal("Participante");
    }

    // ------------------------------------------------------------------ clientes antigos (sem área)

    [Fact]
    public async Task Sem_area_so_entra_quem_tem_um_perfil_so()
    {
        if (SemBanco) return;
        var umSo = await _fabrica.CriarUsuarioAsync("Arbitro", associacoes: [Guid.NewGuid()]);
        (await Entrar(umSo, null)).StatusCode.Should().Be(HttpStatusCode.OK);

        var varios = await ContaComTudo();
        var r = await Entrar(varios, null);
        r.StatusCode.Should().Be(HttpStatusCode.BadRequest, "com vários perfis é preciso dizer a área");
        (await r.Content.ReadAsStringAsync()).Should().Contain("área");
    }

    // ------------------------------------------------------------------ renovar e trocar de perfil

    private async Task<(HttpClient Cliente, JsonElement Resposta)> Logado(string email, string area, string? perfil = null)
    {
        var resposta = await Corpo(await Entrar(email, area, perfil));
        var cliente = _fabrica.CreateClient();
        cliente.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", resposta.GetProperty("accessToken").GetString());
        return (cliente, resposta);
    }

    [Fact]
    public async Task Renovar_mantem_o_perfil_e_a_area_da_sessao()
    {
        if (SemBanco) return;
        var email = await ContaComTudo();
        var (cliente, _) = await Logado(email, "arbitros", "Arbitro");

        var renovado = await Corpo(await cliente.PostAsync("/api/identidade/renovar", null));
        PapeisDoToken(renovado).Should().Equal("Arbitro");
        IdentidadeFactory.Ler(renovado.GetProperty("accessToken").GetString()!).Claims.Should().Contain(c => c.Type == "area" && c.Value == "arbitros");
    }

    [Fact]
    public async Task Trocar_perfil_so_vale_dentro_da_area_e_para_perfil_que_a_conta_tem()
    {
        if (SemBanco) return;
        var email = await ContaComTudo();
        var (cliente, _) = await Logado(email, "arbitros", "Arbitro");

        var troca = await cliente.PostAsJsonAsync("/api/identidade/trocar-perfil", new { perfil = "AdministradorDeAssociacao" });
        troca.StatusCode.Should().Be(HttpStatusCode.OK);
        var corpo = await Corpo(troca);
        PapeisDoToken(corpo).Should().Equal("AdministradorDeAssociacao");
        IdentidadeFactory.Ler(corpo.GetProperty("accessToken").GetString()!).Claims.Should().Contain(c => c.Type == "area" && c.Value == "arbitros");

        // De uma sessão de árbitros não se vai para Jogador nem para um perfil que a conta não tem.
        (await cliente.PostAsJsonAsync("/api/identidade/trocar-perfil", new { perfil = "Participante" })).StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await cliente.PostAsJsonAsync("/api/identidade/trocar-perfil", new { perfil = "Administrador" })).StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task Sessao_do_site_nao_troca_para_um_perfil_de_equipe()
    {
        if (SemBanco) return;
        var email = await ContaComTudo();
        var (cliente, _) = await Logado(email, "site");

        (await cliente.PostAsJsonAsync("/api/identidade/trocar-perfil", new { perfil = "Arbitro" })).StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await cliente.PostAsJsonAsync("/api/identidade/trocar-perfil", new { perfil = "AdministradorDeAssociacao" })).StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task Sessao_de_equipe_nao_aceita_termos_do_site_para_virar_sessao_de_jogador()
    {
        if (SemBanco) return;
        var email = await ContaComTudo();
        var (cliente, _) = await Logado(email, "gestao");

        var r = await cliente.PostAsJsonAsync("/api/identidade/aceitar-termos", new { versao = "1.0" });
        r.StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task Perfil_tirado_da_conta_encerra_a_sessao_na_renovacao()
    {
        if (SemBanco) return;
        var email = await ContaComTudo();
        var (cliente, _) = await Logado(email, "arbitros", "Arbitro");
        using (var escopo = _fabrica.Services.CreateScope())
        {
            var usuarios = escopo.ServiceProvider.GetRequiredService<Microsoft.AspNetCore.Identity.UserManager<Microsoft.AspNetCore.Identity.IdentityUser>>();
            await usuarios.RemoveFromRoleAsync((await usuarios.FindByEmailAsync(email))!, "Arbitro");
        }
        (await cliente.PostAsync("/api/identidade/renovar", null)).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    // ------------------------------------------------------------------ gestão de usuários

    private async Task<HttpClient> ComoAdministrador()
    {
        var (cliente, _) = await Logado(await _fabrica.CriarUsuarioAsync("Administrador"), "gestao");
        return cliente;
    }

    [Fact]
    public async Task Administrador_da_varios_perfis_a_uma_conta_e_o_de_jogador_nunca_e_tocado()
    {
        if (SemBanco) return;
        var admin = await ComoAdministrador();
        var assoc = Guid.NewGuid();
        var email = $"varios.{Guid.NewGuid():N}@teste.local";

        var criado = await admin.PostAsJsonAsync("/api/identidade/usuarios", new { nome = "Carla Menezes", email, perfis = new[] { "AdministradorDeAssociacao", "Arbitro" }, associacoes = new[] { assoc } });
        criado.StatusCode.Should().Be(HttpStatusCode.OK);
        var resumo = await Corpo(criado);
        resumo.GetProperty("perfis").EnumerateArray().Select(p => p.GetString()).Should().Equal("AdministradorDeAssociacao", "Arbitro");
        resumo.GetProperty("perfil").GetString().Should().Be("AdministradorDeAssociacao");
        resumo.GetProperty("jogador").GetBoolean().Should().BeFalse();

        // A pessoa soma o perfil de Jogador pelo site. Uma edição de equipe depois não o remove.
        using (var escopo = _fabrica.Services.CreateScope())
        {
            var usuarios = escopo.ServiceProvider.GetRequiredService<Microsoft.AspNetCore.Identity.UserManager<Microsoft.AspNetCore.Identity.IdentityUser>>();
            await usuarios.AddToRoleAsync((await usuarios.FindByEmailAsync(email))!, "Participante");
        }
        var id = resumo.GetProperty("id").GetString();
        var editado = await Corpo(await admin.PutAsJsonAsync($"/api/identidade/usuarios/{id}", new { nome = "Carla Menezes", perfis = new[] { "Arbitro" }, associacoes = new[] { assoc } }));
        editado.GetProperty("perfis").EnumerateArray().Select(p => p.GetString()).Should().Equal("Arbitro");
        editado.GetProperty("jogador").GetBoolean().Should().BeTrue("o perfil de Jogador é da pessoa, não da edição da equipe");
    }

    [Fact]
    public async Task Gestao_de_usuarios_nao_da_o_perfil_de_jogador_nem_perfil_inventado_nem_lista_vazia()
    {
        if (SemBanco) return;
        var admin = await ComoAdministrador();
        var assoc = Guid.NewGuid();
        foreach (var perfis in new[] { new[] { "Participante" }, new[] { "Arbitro", "Participante" }, new[] { "Inventado" }, Array.Empty<string>() })
            (await admin.PostAsJsonAsync("/api/identidade/usuarios", new { nome = "Pessoa Teste", email = $"x.{Guid.NewGuid():N}@teste.local", perfis, associacoes = new[] { assoc } }))
                .StatusCode.Should().Be(HttpStatusCode.BadRequest, string.Join(",", perfis));
    }

    [Fact]
    public async Task Admin_de_associacao_so_gerencia_conta_que_e_so_arbitro()
    {
        if (SemBanco) return;
        var assoc = Guid.NewGuid();
        var (gestor, _) = await Logado(await _fabrica.CriarUsuarioAsync("AdministradorDeAssociacao", associacoes: [assoc]), "gestao");

        // Conta que também é administradora de associação: fora do alcance dele (não aparece, 404 ao editar).
        var igual = await _fabrica.CriarUsuarioAsync("Arbitro", associacoes: [assoc], outrosPerfis: ["AdministradorDeAssociacao"]);
        var soArbitro = await _fabrica.CriarUsuarioAsync("Arbitro", associacoes: [assoc], outrosPerfis: ["Participante"]);

        var lista = (await Corpo(await gestor.GetAsync("/api/identidade/usuarios"))).EnumerateArray().Select(u => u.GetProperty("email").GetString()).ToList();
        lista.Should().Contain(soArbitro, "é só árbitro (e jogador) nas associações dele");
        lista.Should().NotContain(igual, "também é administradora de associação");
    }

    // ------------------------------------------------------------------ somar perfis a uma conta que já existe

    [Fact]
    public async Task Criar_com_email_de_conta_do_site_so_pergunta_e_confirmando_soma_os_perfis_sem_senha_nova()
    {
        if (SemBanco) return;
        var admin = await ComoAdministrador();
        var email = await _fabrica.CriarUsuarioAsync("Participante", nome: "Carla Menezes");
        var assoc = Guid.NewGuid();
        var pedido = new { nome = "Carla Menezes", email, perfis = new[] { "AdministradorDeAssociacao", "Arbitro" }, associacoes = new[] { assoc } };

        var pergunta = await admin.PostAsJsonAsync("/api/identidade/usuarios", pedido);
        pergunta.StatusCode.Should().Be(HttpStatusCode.OK);
        var corpo = await Corpo(pergunta);
        corpo.GetProperty("contaExistente").GetBoolean().Should().BeTrue();
        corpo.GetProperty("jogador").GetBoolean().Should().BeTrue();
        _fabrica.Emails.Enviados.Should().NotContain(e => e.Para == email, "perguntar não muda nada nem escreve à pessoa");
        (await Entrar(email, "gestao")).StatusCode.Should().Be(HttpStatusCode.BadRequest, "ainda é só Jogador");

        var feito = await admin.PostAsJsonAsync("/api/identidade/usuarios", new { pedido.nome, pedido.email, pedido.perfis, pedido.associacoes, somarAContaExistente = true });
        feito.StatusCode.Should().Be(HttpStatusCode.OK);
        var resumo = await Corpo(feito);
        resumo.GetProperty("perfis").EnumerateArray().Select(x => x.GetString()).Should().Equal("AdministradorDeAssociacao", "Arbitro");
        resumo.GetProperty("jogador").GetBoolean().Should().BeTrue("o perfil de Jogador continua");

        var aviso = _fabrica.Emails.Enviados.Single(e => e.Para == email && e.Assunto.Contains("ampliado"));
        aviso.Corpo.Should().NotContain("/redefinir-senha", "a pessoa já tem senha: não há link novo");

        // Entra com a senha que já tinha e escolhe o perfil; o site continua sendo de Jogador.
        PapeisDoToken(await Corpo(await Entrar(email, "gestao"))).Should().Equal("AdministradorDeAssociacao");   // só um perfil serve na gestão: entra direto
        var escolha = await Corpo(await Entrar(email, "arbitros"));
        escolha.GetProperty("escolherPerfil").GetBoolean().Should().BeTrue();
        escolha.GetProperty("perfis").EnumerateArray().Select(x => x.GetString()).Should().Equal("AdministradorDeAssociacao", "Arbitro");
        PapeisDoToken(await Corpo(await Entrar(email, "arbitros", "Arbitro"))).Should().Equal("Arbitro");
        PapeisDoToken(await Corpo(await Entrar(email, "site"))).Should().Equal("Participante");
    }

    [Fact]
    public async Task Somar_perfis_recusa_conta_da_equipe_desativada_ou_sem_email_confirmado()
    {
        if (SemBanco) return;
        var admin = await ComoAdministrador();
        async Task<(HttpStatusCode, string)> Somar(string email)
        {
            var r = await admin.PostAsJsonAsync("/api/identidade/usuarios", new { nome = "Fulano de Tal", email, perfis = new[] { "Arbitro" }, associacoes = new[] { Guid.NewGuid() }, somarAContaExistente = true });
            return (r.StatusCode, await r.Content.ReadAsStringAsync());
        }

        var equipe = await _fabrica.CriarUsuarioAsync("Arbitro", associacoes: [Guid.NewGuid()]);
        var (c1, m1) = await Somar(equipe);
        c1.Should().Be(HttpStatusCode.BadRequest);
        m1.Should().Contain("já é de um usuário da equipe");

        var desativada = await _fabrica.CriarUsuarioAsync("Participante", desativado: true);
        var (c2, m2) = await Somar(desativada);
        c2.Should().Be(HttpStatusCode.BadRequest);
        m2.Should().Contain("desativada");

        var semConfirmar = await _fabrica.CriarUsuarioAsync("Participante");
        using (var escopo = _fabrica.Services.CreateScope())
        {
            var usuarios = escopo.ServiceProvider.GetRequiredService<UserManager<IdentityUser>>();
            var u = (await usuarios.FindByEmailAsync(semConfirmar))!;
            u.EmailConfirmed = false;
            await usuarios.UpdateAsync(u);
        }
        var (c3, m3) = await Somar(semConfirmar);
        c3.Should().Be(HttpStatusCode.BadRequest);
        m3.Should().Contain("não confirmou o e-mail");
        (await Entrar(semConfirmar, "gestao")).StatusCode.Should().Be(HttpStatusCode.BadRequest, "nada foi somado");
    }

    [Fact]
    public async Task Administrador_de_associacao_so_soma_o_perfil_de_arbitro_e_so_nas_associacoes_dele()
    {
        if (SemBanco) return;
        var assoc = Guid.NewGuid();
        var (gestor, _) = await Logado(await _fabrica.CriarUsuarioAsync("AdministradorDeAssociacao", associacoes: [assoc]), "gestao");
        var email = await _fabrica.CriarUsuarioAsync("Participante");

        async Task<HttpStatusCode> Somar(string[] perfis, Guid a) =>
            (await gestor.PostAsJsonAsync("/api/identidade/usuarios", new { nome = "Fulano de Tal", email, perfis, associacoes = new[] { a }, somarAContaExistente = true })).StatusCode;

        (await Somar(["Administrador"], assoc)).Should().Be(HttpStatusCode.BadRequest);
        (await Somar(["AdministradorDeAssociacao"], assoc)).Should().Be(HttpStatusCode.BadRequest);
        (await Somar(["Arbitro"], Guid.NewGuid())).Should().Be(HttpStatusCode.BadRequest);
        (await Somar(["Arbitro"], assoc)).Should().Be(HttpStatusCode.OK);
    }
}
