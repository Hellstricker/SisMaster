using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using SisMaster.Identidade.Api.Email;
using SisMaster.Identidade.Api.Services;
using SisMaster.WebApi.Core.Autorizacao;
using SisMaster.WebApi.Core.Controllers;
using SisMaster.WebApi.Core.Email;

namespace SisMaster.Identidade.Api.Controllers;

public class SolicitacaoDeTrocaDeEmail
{
    [Required(ErrorMessage = "Informe o novo e-mail."), EmailAddress(ErrorMessage = "E-mail inválido."), MaxLength(150, ErrorMessage = "E-mail muito longo.")]
    public string? NovoEmail { get; set; }

    [Required(ErrorMessage = "Informe a senha atual.")]
    public string? SenhaAtual { get; set; }
}

public class ConfirmacaoDeTrocaDeEmail
{
    [Required(ErrorMessage = "Link inválido: falta a conta.")]
    public string? Id { get; set; }

    /// <summary>Links antigos, já enviados, trazem o e-mail novo; os atuais não (o endereço fica guardado na conta).</summary>
    public string? NovoEmail { get; set; }

    [Required(ErrorMessage = "Link inválido: falta o código.")]
    public string? Token { get; set; }
}

/// <summary>
/// A própria pessoa (conta do público) troca o e-mail de entrada em dois passos: pede com a senha atual; o link vai para o e-mail NOVO (vale 1 hora)
/// e o e-mail ANTIGO é avisado. Só ao abrir o link a troca vale. Nenhuma resposta revela se o e-mail novo já tem conta.
/// </summary>
[Route("api/identidade/trocar-email")]
public class TrocaDeEmailController : MainController
{
    public const string MensagemDaSolicitacao = "Se o e-mail puder ser usado, enviamos um link de confirmação para ele (vale por 1 hora). A troca só vale depois de você abrir o link.";
    public const string LinkInvalido = "Este link é inválido ou já venceu. Faça um novo pedido em Minha conta.";

    private readonly UserManager<IdentityUser> _userManager;
    private readonly IEnviadorDeEmail _email;
    private readonly ILogger<TrocaDeEmailController> _log;
    private readonly IConfiguration _configuracao;

    public TrocaDeEmailController(UserManager<IdentityUser> userManager, IEnviadorDeEmail email, ILogger<TrocaDeEmailController> log, IConfiguration configuracao)
    {
        _userManager = userManager;
        _email = email;
        _log = log;
        _configuracao = configuracao;
    }

    private string RaizDoSite => (_configuracao["App:UrlPublica"] ?? "http://localhost:3000").TrimEnd('/');

    [Authorize]
    [EnableRateLimiting("cadastro")]
    [HttpPost("solicitar")]
    public async Task<IActionResult> Solicitar([FromBody] SolicitacaoDeTrocaDeEmail model)
    {
        if (!ModelState.IsValid) return CustomResponse(ModelState);

        var id = User.FindFirstValue("sub");
        var user = id is null ? null : await _userManager.FindByIdAsync(id);
        if (user is null || await Desativado(user) || await _userManager.IsLockedOutAsync(user) || await CarimboMudou(user)) return Unauthorized();
        // Conta da equipe (mesmo que também seja Jogador): o e-mail de entrada é o do acesso à gestão, e só o Administrador o altera.
        var perfisDaConta = await _userManager.GetRolesAsync(user);
        if (!perfisDaConta.Contains(Perfis.Participante) || perfisDaConta.Any(p => Perfis.DaEquipeEmOrdem.Contains(p)))
        {
            AdicionarErro("O e-mail da equipe é alterado pelo Administrador.");
            return CustomResponse();
        }

        var novo = model.NovoEmail!.Trim();
        if (string.Equals(novo, user.Email, StringComparison.OrdinalIgnoreCase))
        {
            AdicionarErro("O novo e-mail é igual ao atual.");
            return CustomResponse();
        }
        if (!await _userManager.CheckPasswordAsync(user, model.SenhaAtual!))
        {
            await _userManager.AccessFailedAsync(user);
            AdicionarErro("Senha atual incorreta.");
            return CustomResponse();
        }
        await _userManager.ResetAccessFailedCountAsync(user);

        var dono = await _userManager.FindByEmailAsync(novo);
        if (dono is not null)
        {
            _log.LogWarning("Troca de e-mail pedida para um endereço que já tem conta (conta {Conta})", user.Id);
            return CustomResponse(new { mensagem = MensagemDaSolicitacao });
        }

        var antigo = user.Email!;
        var token = await _userManager.GenerateChangeEmailTokenAsync(user, novo);
        var saudacao = Saudacao.Para((await _userManager.GetClaimsAsync(user)).FirstOrDefault(c => c.Type == TiposDeClaim.Nome)?.Value);
        await GuardarPendenteAsync(user, novo);
        var link = $"{RaizDoSite}/confirmar-troca-de-email?u={Uri.EscapeDataString(user.Id)}&token={Uri.EscapeDataString(token)}";
        try
        {
            await _email.EnviarAsync(novo, "Confirme o novo e-mail da sua conta",
                $"{saudacao}\n\nRecebemos um pedido para trocar o e-mail de entrada da conta {antigo} por este endereço.\n\nPara confirmar, abra o link abaixo (vale por 1 hora e só pode ser usado uma vez):\n\n{link}\n\n" +
                "Se não foi você quem pediu, ignore este e-mail: nada será alterado sem a confirmação.");
            await _email.EnviarAsync(antigo, "Pediram para trocar o e-mail da sua conta",
                $"{saudacao}\n\nRecebemos um pedido para trocar o e-mail de entrada da sua conta para {novo}. A troca só vale se o link enviado para o novo endereço for aberto.\n\n" +
                $"Se não foi você, troque a sua senha agora: {RaizDoSite}/esqueci-senha");
        }
        catch (Exception ex)
        {
            _log.LogError(ex, "Falha ao enviar os e-mails da troca de e-mail da conta {Conta}", user.Id);
        }
        return CustomResponse(new { mensagem = MensagemDaSolicitacao });
    }

    [AllowAnonymous]
    [EnableRateLimiting("cadastro")]
    [HttpPost("confirmar")]
    public async Task<IActionResult> Confirmar([FromBody] ConfirmacaoDeTrocaDeEmail model)
    {
        if (!ModelState.IsValid) return CustomResponse(ModelState);

        var user = await _userManager.FindByIdAsync(model.Id!);
        if (user is null || await Desativado(user) || !await _userManager.IsInRoleAsync(user, Perfis.Participante))
            return Invalido();
        // Links novos não trazem o e-mail: o endereço pedido fica guardado na conta. Links antigos (já enviados) trazem e seguem valendo.
        var pendente = (await _userManager.GetClaimsAsync(user)).FirstOrDefault(c => c.Type == TiposDeClaim.TrocaDeEmailPendente)?.Value;
        var novo = (string.IsNullOrWhiteSpace(model.NovoEmail) ? pendente : model.NovoEmail)?.Trim();
        if (string.IsNullOrWhiteSpace(novo)) return Invalido();
        var dono = await _userManager.FindByEmailAsync(novo);
        if (dono is not null && dono.Id != user.Id) return Invalido();

        var antigo = user.Email!;
        var usaOEmailComoLogin = string.Equals(user.UserName, antigo, StringComparison.OrdinalIgnoreCase);
        var resultado = await _userManager.ChangeEmailAsync(user, novo, model.Token!);
        if (!resultado.Succeeded) return Invalido();
        if (usaOEmailComoLogin) await _userManager.SetUserNameAsync(user, novo);
        await LimparPendenteAsync(user);

        try
        {
            await _email.EnviarAsync(antigo, "O e-mail da sua conta foi alterado",
                $"{Saudacao.Para((await _userManager.GetClaimsAsync(user)).FirstOrDefault(c => c.Type == TiposDeClaim.Nome)?.Value)}\n\nO e-mail de entrada da sua conta foi trocado para {novo}.\n\nSe não foi você, troque a sua senha agora ({RaizDoSite}/esqueci-senha) e fale com a diretoria da associação.");
        }
        catch (Exception ex)
        {
            _log.LogError(ex, "Falha ao avisar o e-mail antigo da conta {Conta}", user.Id);
        }
        return CustomResponse(new { mensagem = "E-mail alterado. Entre de novo com o novo e-mail e a mesma senha." });
    }

    private async Task GuardarPendenteAsync(IdentityUser user, string novo)
    {
        await LimparPendenteAsync(user);
        await _userManager.AddClaimAsync(user, new Claim(TiposDeClaim.TrocaDeEmailPendente, novo));
    }

    private async Task LimparPendenteAsync(IdentityUser user)
    {
        var antigas = (await _userManager.GetClaimsAsync(user)).Where(c => c.Type == TiposDeClaim.TrocaDeEmailPendente).ToList();
        if (antigas.Count > 0) await _userManager.RemoveClaimsAsync(user, antigas);
    }

    private IActionResult Invalido()
    {
        AdicionarErro(LinkInvalido);
        return CustomResponse();
    }

    private async Task<bool> CarimboMudou(IdentityUser user)
    {
        var doToken = User.FindFirstValue(TiposDeClaim.Carimbo);
        return doToken is not null && doToken != await _userManager.GetSecurityStampAsync(user);
    }

    private async Task<bool> Desativado(IdentityUser user) =>
        (await _userManager.GetClaimsAsync(user)).Any(c => c.Type == TiposDeClaim.Desativado && c.Value == "1");
}
