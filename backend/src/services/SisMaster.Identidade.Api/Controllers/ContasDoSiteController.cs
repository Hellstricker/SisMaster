using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using SisMaster.Identidade.Api.Services;
using SisMaster.WebApi.Core.Autorizacao;
using SisMaster.WebApi.Core.Controllers;
using SisMaster.WebApi.Core.Email;
using SisMaster.WebApi.Core.Usuarios;

namespace SisMaster.Identidade.Api.Controllers;

public class CorrecaoDeEmailDaConta
{
    [Required(ErrorMessage = "Informe o e-mail correto."), EmailAddress(ErrorMessage = "E-mail inválido."), MaxLength(200)]
    public string? Email { get; set; }
}

/// <summary>
/// As contas do público (perfil Participante) vistas pelo Administrador: situação do e-mail, último acesso, e a correção de e-mail das que nunca confirmaram.
/// E-mails saem com o meio escondido. Só leitura, exceto reenviar o link e corrigir o e-mail de conta não confirmada.
/// </summary>
[Authorize(Policy = Politicas.SomenteAdministrador)]
[Route("api/identidade/contas-do-site")]
public class ContasDoSiteController(UserManager<IdentityUser> usuarios, EnvioDaConfirmacao envio, IAcessoDoUsuario acesso, ILogger<ContasDoSiteController> log) : MainController
{
    private static DateTimeOffset? Quando(IEnumerable<System.Security.Claims.Claim> claims, string tipo) =>
        long.TryParse(claims.FirstOrDefault(c => c.Type == tipo)?.Value, out var s) ? DateTimeOffset.FromUnixTimeSeconds(s) : null;

    [HttpGet]
    public async Task<IActionResult> Listar([FromQuery] bool semConfirmar = false)
    {
        var agora = DateTimeOffset.UtcNow;
        var itens = new List<object>();
        int semConfirmarTotal = 0, maisDeUmDia = 0, vencemEmBreve = 0;
        foreach (var u in (await usuarios.GetUsersInRoleAsync(Perfis.Participante)).OrderBy(u => u.Email))
        {
            var claims = await usuarios.GetClaimsAsync(u);
            var criada = Quando(claims, TiposDeClaim.CriadaEm);
            var apagadaEm = u.EmailConfirmed ? null : criada?.AddDays(RegrasDaContaDoPublico.DiasParaApagarNaoConfirmada);
            if (!u.EmailConfirmed)
            {
                semConfirmarTotal++;
                if (criada is { } c && agora - c > TimeSpan.FromDays(1)) maisDeUmDia++;
                if (apagadaEm is { } a && a - agora <= TimeSpan.FromDays(2)) vencemEmBreve++;
            }
            if (semConfirmar && u.EmailConfirmed) continue;
            itens.Add(new
            {
                u.Id,
                Nome = claims.FirstOrDefault(c => c.Type == TiposDeClaim.Nome)?.Value ?? "",
                Email = Mascarar.Email(u.Email),
                Confirmada = u.EmailConfirmed,
                CriadaEm = criada,
                UltimoLink = Quando(claims, TiposDeClaim.ConfirmacaoEm),
                UltimoAcesso = Quando(claims, TiposDeClaim.UltimoAcesso),
                ApagadaEm = apagadaEm,
                TermosVersao = claims.FirstOrDefault(c => c.Type == TiposDeClaim.TermosVersao)?.Value,
                Desativada = claims.Any(c => c.Type == TiposDeClaim.Desativado && c.Value == "1"),
                DominioSuspeito = DominiosDeEmail.SugerirCorrecao(u.Email) is not null,
            });
        }
        return CustomResponse(new { Resumo = new { SemConfirmar = semConfirmarTotal, MaisDeUmDia = maisDeUmDia, VencemEmBreve = vencemEmBreve }, Contas = itens });
    }

    private async Task<IdentityUser?> NaoConfirmadaAsync(string id)
    {
        var u = await usuarios.FindByIdAsync(id);
        if (u is null || u.EmailConfirmed || !await usuarios.IsInRoleAsync(u, Perfis.Participante)) return null;
        return u;
    }

    [HttpPost("{id}/reenviar-confirmacao")]
    public async Task<IActionResult> Reenviar(string id)
    {
        var u = await NaoConfirmadaAsync(id);
        if (u is null) return NotFound();
        var claims = await usuarios.GetClaimsAsync(u);
        if (Quando(claims, TiposDeClaim.ConfirmacaoEm) is { } ultimo && DateTimeOffset.UtcNow - ultimo < RegrasDaContaDoPublico.IntervaloEntreConfirmacoes)
        {
            AdicionarErro($"Um link já foi enviado há pouco. Aguarde {RegrasDaContaDoPublico.IntervaloEntreConfirmacoes.TotalMinutes:0} minutos entre os envios.");
            return CustomResponse();
        }
        log.LogInformation("Administrador {Admin} reenviou o link de confirmação da conta {Conta}", acesso.Id, u.Id);
        if (!await envio.EnviarAsync(u, claims.FirstOrDefault(c => c.Type == TiposDeClaim.Nome)?.Value, null))
        {
            AdicionarErro(CadastroController.MensagemDeFalhaNoEnvio);
            return CustomResponse();
        }
        return CustomResponse(new { mensagem = "Link reenviado." });
    }

    [HttpPost("{id}/corrigir-email")]
    public async Task<IActionResult> CorrigirEmail(string id, [FromBody] CorrecaoDeEmailDaConta model)
    {
        if (!ModelState.IsValid) return CustomResponse(ModelState);
        var u = await NaoConfirmadaAsync(id);
        if (u is null) return NotFound();

        var novo = model.Email!.Trim();
        var dono = await usuarios.FindByEmailAsync(novo);
        if (dono is not null && dono.Id != u.Id)
        {
            AdicionarErro("Já existe uma conta com esse e-mail.");
            return CustomResponse();
        }
        var usaOEmailComoLogin = string.Equals(u.UserName, u.Email, StringComparison.OrdinalIgnoreCase);
        var r = await usuarios.SetEmailAsync(u, novo);
        if (r.Succeeded && usaOEmailComoLogin) r = await usuarios.SetUserNameAsync(u, novo);
        if (!r.Succeeded)
        {
            AdicionarErros(r.Errors.Select(e => e.Description).ToArray());
            return CustomResponse();
        }
        log.LogWarning("Administrador {Admin} corrigiu o e-mail da conta não confirmada {Conta}", acesso.Id, u.Id);
        var claims = await usuarios.GetClaimsAsync(u);
        if (!await envio.EnviarAsync(u, claims.FirstOrDefault(c => c.Type == TiposDeClaim.Nome)?.Value, null))
        {
            AdicionarErro(CadastroController.MensagemDeFalhaNoEnvio + " O e-mail foi corrigido: use Reenviar link.");
            return CustomResponse();
        }
        return CustomResponse(new { mensagem = "E-mail corrigido e link enviado." });
    }
}
