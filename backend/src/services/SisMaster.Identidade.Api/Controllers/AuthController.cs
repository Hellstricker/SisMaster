using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using SisMaster.Identidade.Api.Email;
using SisMaster.Identidade.Api.Models;
using SisMaster.Identidade.Api.Services;
using SisMaster.WebApi.Core.Autorizacao;
using SisMaster.WebApi.Core.Controllers;
using SisMaster.WebApi.Core.Email;
using SisMaster.WebApi.Core.Identities;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;

namespace SisMaster.Identidade.Api.Controllers;

/// <summary>
/// Entrada no sistema. Não existe cadastro aberto: as contas são criadas por um administrador (gestão de usuários)
/// ou pelo administrador inicial definido na configuração (Bootstrap).
/// </summary>
[Route("api/identidade")]
public class AuthController : MainController
{
    private readonly UserManager<IdentityUser> _userManager;
    private readonly SignInManager<IdentityUser> _signInManager;
    private readonly JwtSettings _jwtSettings;
    private readonly IEnviadorDeEmail _email;
    private readonly ILogger<AuthController> _log;
    private readonly IConfiguration _configuracao;
    private readonly EmissorDeToken _emissor;

    public AuthController(UserManager<IdentityUser> userManager, SignInManager<IdentityUser> signInManager, IOptions<JwtSettings> jwtSettings,
        IEnviadorDeEmail email, ILogger<AuthController> log, IConfiguration configuracao, EmissorDeToken emissor)
    {
        _emissor = emissor;
        _email = email;
        _log = log;
        _configuracao = configuracao;
        _userManager = userManager;
        _signInManager = signInManager;
        _jwtSettings = jwtSettings.Value;
    }

    /// <summary>Entra com e-mail e senha. Cinco erros seguidos bloqueiam a conta por 15 minutos.</summary>
    [AllowAnonymous]
    [EnableRateLimiting("login")]
    [HttpPost("autenticar")]
    public async Task<IActionResult> Autenticar([FromBody] UsuarioLogin model)
    {
        if (!ModelState.IsValid) return CustomResponse(ModelState);

        var user = await _userManager.FindByEmailAsync(model.Email!);

        // Mensagem única para "não existe" e "senha errada": não revela quais e-mails têm conta.
        if (user is null)
        {
            // Gasta o mesmo tempo de uma conta que existe (calcular o hash), para o tempo da resposta não denunciar o e-mail.
            _userManager.PasswordHasher.HashPassword(new IdentityUser(), model.Password!);
            AdicionarErro("E-mail ou senha incorretos.");
            return CustomResponse();
        }

        var result = await _signInManager.CheckPasswordSignInAsync(user, model.Password!, lockoutOnFailure: true);

        if (result.IsLockedOut)
        {
            AdicionarErro("Acesso bloqueado por tentativas demais. Tente de novo em alguns minutos ou peça a um administrador para liberar.");
            return CustomResponse();
        }
        if (!result.Succeeded)
        {
            AdicionarErro("E-mail ou senha incorretos.");
            return CustomResponse();
        }

        // "Desativada" só é dito a quem acertou a senha (antes, qualquer pessoa descobria quais e-mails são de contas desativadas).
        if (await Desativado(user))
        {
            AdicionarErro("Esta conta está desativada. Fale com um administrador.");
            return CustomResponse();
        }

        // Conta do público: só entra depois de confirmar o e-mail (a senha já estava certa, então não revela nada a estranhos).
        if (!user.EmailConfirmed && await _userManager.IsInRoleAsync(user, Perfis.Participante))
        {
            AdicionarErro(MensagemEmailNaoConfirmado);
            return CustomResponse();
        }

        // Uma conta pode ter vários perfis; a sessão leva um só. A porta de entrada (área) decide entre quais.
        var perfisDaConta = (await _userManager.GetRolesAsync(user)).ToList();
        IReadOnlyList<string> opcoes;
        if (string.IsNullOrWhiteSpace(model.Area))
        {
            // Cliente antigo, sem área: só entra quem tem um perfil só.
            if (perfisDaConta.Count > 1)
            {
                AdicionarErro("Informe a área de acesso (site, gestão ou árbitros).");
                return CustomResponse();
            }
            opcoes = perfisDaConta;
        }
        else if (!Areas.Valida(model.Area))
        {
            AdicionarErro("Área de acesso inválida.");
            return CustomResponse();
        }
        else opcoes = Perfis.DaArea(model.Area, perfisDaConta);

        // Conta da equipe que entra pelo site sem ser Jogador ainda: oferece somar o perfil de Jogador (a pessoa já provou a senha).
        if (opcoes.Count == 0 && model.Area == Areas.Site && perfisDaConta.Any(p => Perfis.DaEquipeEmOrdem.Contains(p)))
        {
            if (!model.AtivarJogador) return CustomResponse(new { podeAtivarJogador = true });
            if (!user.EmailConfirmed)
            {
                AdicionarErro("Confirme o e-mail da conta antes de ativar o perfil de Jogador.");
                return CustomResponse();
            }
            await _userManager.AddToRoleAsync(user, Perfis.Participante);
            _log.LogInformation("Perfil de Jogador somado à conta {Conta} (já era da equipe)", user.Id);
            opcoes = [Perfis.Participante];
        }
        if (opcoes.Count == 0)
        {
            AdicionarErro(MensagemSemAcesso(model.Area, perfisDaConta));
            return CustomResponse();
        }

        string perfil;
        if (!string.IsNullOrWhiteSpace(model.Perfil))
        {
            if (!opcoes.Contains(model.Perfil))
            {
                AdicionarErro("Esta conta não pode entrar com esse perfil nesta área.");
                return CustomResponse();
            }
            perfil = model.Perfil;
        }
        else if (opcoes.Count == 1) perfil = opcoes[0];
        else return CustomResponse(new { escolherPerfil = true, perfis = opcoes });

        return CustomResponse(await _emissor.GerarAsync(user, perfil, Areas.Valida(model.Area) ? model.Area : null));
    }

    private static string MensagemSemAcesso(string? area, IEnumerable<string> perfisDaConta)
    {
        var perfis = perfisDaConta.ToList();
        var deEquipe = perfis.Any(p => Perfis.DaEquipeEmOrdem.Contains(p));
        if (!deEquipe && perfis.Contains(Perfis.Participante) && area != Areas.Site)
            return "Esta conta é do site público. Entre pelo endereço /entrar do site (não pela gestão).";
        if (area == Areas.Gestao && perfis.Any(p => p is Perfis.Arbitro or Perfis.Transmissao))
            return "Esta conta é da área de árbitros. Entre pelo endereço /arbitros/entrar.";
        return "Esta conta não tem acesso a esta área.";
    }

    /// <summary>Mensagem do login de conta do público que ainda não confirmou o e-mail (a tela a reconhece para oferecer o reenvio).</summary>
    public const string MensagemEmailNaoConfirmado = "Você ainda não confirmou o e-mail desta conta. Abra o link que enviamos ou peça um novo.";

    /// <summary>
    /// "Esqueci minha senha": envia ao e-mail da conta um link de uso único (válido por 1 hora) para definir uma nova senha.
    /// A senha atual NÃO é alterada: quem só conhece o e-mail de outra pessoa não consegue tirá-la do sistema.
    /// A resposta é sempre a mesma, exista ou não a conta, e há um intervalo mínimo entre pedidos da mesma conta,
    /// para ninguém descobrir e-mails cadastrados nem lotar a caixa de outra pessoa.
    /// </summary>
    [AllowAnonymous]
    [EnableRateLimiting("login")]
    [HttpPost("esqueci-senha")]
    public async Task<IActionResult> EsqueciSenha([FromBody] EsqueciSenha model)
    {
        if (!ModelState.IsValid) return CustomResponse(ModelState);

        var user = await _userManager.FindByEmailAsync(model.Email!.Trim());
        if (user is not null && !await Desativado(user))
        {
            var claims = await _userManager.GetClaimsAsync(user);
            var ultimo = claims.FirstOrDefault(c => c.Type == TiposDeClaim.RecuperacaoEm)?.Value;
            var agora = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
            var liberado = !long.TryParse(ultimo, out var quando) || agora - quando >= IntervaloEntreRecuperacoes.TotalSeconds;
            if (liberado) await RecuperarAsync(user, claims, agora);
        }

        return CustomResponse(new { mensagem = "Se o e-mail estiver cadastrado, enviamos um link para definir uma nova senha." });
    }

    /// <summary>
    /// Conclui a recuperação: com o link recebido por e-mail (e-mail + token) a pessoa define a nova senha.
    /// Libera conta bloqueada e tira a marca de senha temporária. Link inválido, vencido ou já usado dá sempre a mesma mensagem.
    /// </summary>
    [AllowAnonymous]
    [EnableRateLimiting("login")]
    [HttpPost("redefinir-senha")]
    public async Task<IActionResult> RedefinirSenha([FromBody] RedefinirSenha model)
    {
        if (!ModelState.IsValid) return CustomResponse(ModelState);

        const string linkInvalido = "Este link é inválido ou já venceu. Peça um novo em \"Esqueci minha senha\".";
        if (string.IsNullOrWhiteSpace(model.Usuario) && string.IsNullOrWhiteSpace(model.Email))
        {
            AdicionarErro(linkInvalido);
            return CustomResponse();
        }
        var user = !string.IsNullOrWhiteSpace(model.Usuario)
            ? await _userManager.FindByIdAsync(model.Usuario.Trim())
            : await _userManager.FindByEmailAsync(model.Email!.Trim());
        if (user is null || await Desativado(user))
        {
            AdicionarErro(linkInvalido);
            return CustomResponse();
        }

        var tokenDeRedefinicao = model.Token!;
        if (model.Primeiro)
        {
            // Link do primeiro acesso (gestão cadastrou a conta): valida o código de 3 dias e troca por um código interno de redefinição.
            if (!await _userManager.VerifyUserTokenAsync(user, ProvedorDoTokenDePrimeiroAcesso.Nome, ProvedorDoTokenDePrimeiroAcesso.Nome, model.Token!))
            {
                AdicionarErro(linkInvalido);
                return CustomResponse();
            }
            tokenDeRedefinicao = await _userManager.GeneratePasswordResetTokenAsync(user);
        }

        var resultado = await _userManager.ResetPasswordAsync(user, tokenDeRedefinicao, model.NovaSenha!);
        if (!resultado.Succeeded)
        {
            // Erros da regra de senha (tamanho, letra e número) a pessoa precisa ler; os de token viram a mensagem única.
            var daSenha = resultado.Errors.Where(e => !e.Code.StartsWith("InvalidToken")).Select(e => e.Description).ToArray();
            if (daSenha.Length > 0) AdicionarErros(daSenha); else AdicionarErro(linkInvalido);
            return CustomResponse();
        }

        foreach (var marca in (await _userManager.GetClaimsAsync(user)).Where(c => c.Type is TiposDeClaim.TrocarSenha or TiposDeClaim.RecuperacaoEm).ToList())
            await _userManager.RemoveClaimAsync(user, marca);
        await _userManager.SetLockoutEndDateAsync(user, null);
        await _userManager.ResetAccessFailedCountAsync(user);
        // Quem abriu o link recebido no e-mail provou que controla esse e-mail: a conta do público fica confirmada.
        if (!user.EmailConfirmed && await _userManager.IsInRoleAsync(user, Perfis.Participante))
        {
            user.EmailConfirmed = true;
            await _userManager.UpdateAsync(user);
        }

        return CustomResponse(new { mensagem = "Senha alterada. Entre com a nova senha." });
    }

    /// <summary>Intervalo mínimo entre dois pedidos de recuperação da mesma conta.</summary>
    public static readonly TimeSpan IntervaloEntreRecuperacoes = TimeSpan.FromMinutes(10);

    private async Task RecuperarAsync(IdentityUser user, IList<Claim> claims, long agora)
    {
        var ficha = await _userManager.GeneratePasswordResetTokenAsync(user);
        foreach (var antiga in claims.Where(c => c.Type == TiposDeClaim.RecuperacaoEm).ToList())
            await _userManager.RemoveClaimAsync(user, antiga);
        await _userManager.AddClaimAsync(user, new Claim(TiposDeClaim.RecuperacaoEm, agora.ToString()));

        var raiz = (_configuracao["App:UrlPublica"] ?? "http://localhost:3000").TrimEnd('/');
        var area = (await _userManager.GetRolesAsync(user)).Any(p => Perfis.DaEquipeEmOrdem.Contains(p)) ? "/admin" : "";   // quem é só participante usa o site; quem é da equipe, a gestão
        var link = $"{raiz}{area}/redefinir-senha?u={Uri.EscapeDataString(user.Id)}&token={Uri.EscapeDataString(ficha)}";

        try
        {
            await _email.EnviarAsync(user.Email!, "Recuperação de senha",
                $"{Saudacao.Para(claims.FirstOrDefault(c => c.Type == TiposDeClaim.Nome)?.Value)}\n\nRecebemos um pedido para redefinir a senha de {user.Email}.\n\nPara definir uma nova senha, abra o link abaixo (vale por 1 hora e só pode ser usado uma vez):\n\n{link}\n\n" +
                "Se não foi você quem pediu, ignore este e-mail: a sua senha atual continua valendo e nada foi alterado.");
        }
        catch (Exception ex)
        {
            _log.LogError(ex, "Falha ao enviar o e-mail de recuperação de senha para {Email}", Mascarar.Email(user.Email));
        }
    }

    /// <summary>Renova o token de quem já está autenticado (o front chama enquanto o administrador usa o sistema).</summary>
    [Authorize]
    [HttpPost("renovar")]
    public async Task<IActionResult> Renovar()
    {
        var id = User.FindFirstValue("sub");
        var user = id is null ? null : await _userManager.FindByIdAsync(id);
        if (user is null || await Desativado(user) || await _userManager.IsLockedOutAsync(user) || await CarimboMudou(user))
            return Unauthorized();
        // A renovação mantém o perfil e a área da sessão. Se a conta perdeu esse perfil nesse meio tempo, a sessão acaba.
        var perfil = PerfilDoToken;
        if (perfil is null || !await _userManager.IsInRoleAsync(user, perfil)) return Unauthorized();

        var inicio = InicioDaSessao();
        if (inicio is null) return Unauthorized();

        return CustomResponse(await _emissor.GerarAsync(user, perfil, AreaDoToken, inicio));
    }

    /// <summary>
    /// Troca o perfil da sessão por outro da mesma área (por exemplo, de Administrador da associação para Árbitro), sem pedir a senha de novo.
    /// O servidor confere se a conta tem o perfil e se ele pertence à área em que a sessão começou; o token novo leva só o perfil escolhido.
    /// </summary>
    [Authorize]
    [HttpPost("trocar-perfil")]
    public async Task<IActionResult> TrocarPerfil([FromBody] TrocaDePerfil model)
    {
        if (!ModelState.IsValid) return CustomResponse(ModelState);

        var id = User.FindFirstValue("sub");
        var user = id is null ? null : await _userManager.FindByIdAsync(id);
        if (user is null || await Desativado(user) || await _userManager.IsLockedOutAsync(user) || await CarimboMudou(user)) return Unauthorized();
        var inicio = InicioDaSessao();
        if (inicio is null) return Unauthorized();

        var area = AreaDoToken;
        if (!Areas.Valida(area))
        {
            AdicionarErro("Esta sessão não permite trocar de perfil. Entre de novo.");
            return CustomResponse();
        }
        var opcoes = Perfis.DaArea(area, await _userManager.GetRolesAsync(user));
        if (!opcoes.Contains(model.Perfil!))
        {
            AdicionarErro("Esta conta não pode usar esse perfil nesta área.");
            return CustomResponse();
        }
        return CustomResponse(await _emissor.GerarAsync(user, model.Perfil!, area, inicio));
    }

    private string? PerfilDoToken => User.FindFirst(TiposDeClaim.Papel)?.Value ?? User.FindFirst(ClaimTypes.Role)?.Value;

    private string? AreaDoToken => User.FindFirst(TiposDeClaim.Area)?.Value;

    /// <summary>
    /// Teto da sessão: a renovação (e a troca de perfil) mantém o início da sessão original e para depois de HorasMaximasDeSessao.
    /// Token de antes desta regra (sem a marca) ganha uma sessão nova, uma única vez. Nulo = a sessão passou do teto.
    /// </summary>
    private DateTimeOffset? InicioDaSessao()
    {
        var agora = DateTimeOffset.UtcNow;
        var inicio = long.TryParse(User.FindFirstValue(TiposDeClaim.SessaoIniciadaEm), out var segundos)
            ? DateTimeOffset.FromUnixTimeSeconds(segundos) : agora;
        return agora - inicio > TimeSpan.FromHours(_jwtSettings.HorasMaximasDeSessao) ? null : inicio;
    }

    /// <summary>
    /// A própria pessoa troca a senha (exige a atual). Tira a marca de "senha temporária" e devolve um token novo, sem a marca.
    /// </summary>
    [Authorize]
    [HttpPost("trocar-senha")]
    public async Task<IActionResult> TrocarSenha([FromBody] TrocarSenha model)
    {
        if (!ModelState.IsValid) return CustomResponse(ModelState);

        var id = User.FindFirstValue("sub");
        var user = id is null ? null : await _userManager.FindByIdAsync(id);
        if (user is null || await Desativado(user) || await CarimboMudou(user)) return Unauthorized();

        if (model.NovaSenha == model.SenhaAtual)
        {
            AdicionarErro("A nova senha deve ser diferente da atual.");
            return CustomResponse();
        }

        var resultado = await _userManager.ChangePasswordAsync(user, model.SenhaAtual!, model.NovaSenha!);
        if (!resultado.Succeeded)
        {
            AdicionarErros(resultado.Errors.Select(e => e.Code == "PasswordMismatch" ? "Senha atual incorreta." : e.Description).ToArray());
            return CustomResponse();
        }

        foreach (var marca in (await _userManager.GetClaimsAsync(user)).Where(c => c.Type == TiposDeClaim.TrocarSenha).ToList())
            await _userManager.RemoveClaimAsync(user, marca);

        var perfil = PerfilDoToken;
        if (perfil is null || !await _userManager.IsInRoleAsync(user, perfil)) return Unauthorized();
        return CustomResponse(await _emissor.GerarAsync(user, perfil, AreaDoToken));
    }

    /// <summary>
    /// A senha ou o e-mail da conta mudou depois deste token ter sido emitido: a sessão não pode mais ser renovada (o token vale até vencer, no máximo alguns minutos).
    /// Token de antes desta regra (sem o carimbo) é aceito uma vez e a renovação já traz o carimbo.
    /// </summary>
    private async Task<bool> CarimboMudou(IdentityUser user)
    {
        var doToken = User.FindFirstValue(TiposDeClaim.Carimbo);
        return doToken is not null && doToken != await _userManager.GetSecurityStampAsync(user);
    }

    private async Task<bool> Desativado(IdentityUser user) =>
        (await _userManager.GetClaimsAsync(user)).Any(c => c.Type == TiposDeClaim.Desativado && c.Value == "1");
}
