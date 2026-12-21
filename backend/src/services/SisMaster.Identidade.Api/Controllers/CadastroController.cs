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

public class NovoCadastro
{
    [Required(ErrorMessage = "Informe o nome completo."), MinLength(3, ErrorMessage = "O nome precisa de pelo menos 3 letras."), MaxLength(120)]
    public string? Nome { get; set; }

    [Required(ErrorMessage = "Informe o e-mail."), EmailAddress(ErrorMessage = "E-mail inválido."), MaxLength(200)]
    public string? Email { get; set; }

    [Required(ErrorMessage = "Informe a senha.")]
    public string? Senha { get; set; }

    /// <summary>Aceite dos Termos de uso e da Política de privacidade (obrigatório), com a versão que a pessoa viu.</summary>
    public bool AceiteTermos { get; set; }
    public string? VersaoTermos { get; set; }

    /// <summary>Caminho do site para onde voltar depois de confirmar o e-mail (ex.: /inscricao/abc). Só caminhos internos valem.</summary>
    public string? Voltar { get; set; }

    /// <summary>Campo-isca: invisível para pessoas; robôs preenchem. Preenchido, o cadastro é ignorado em silêncio.</summary>
    public string? Site { get; set; }
}

public class ConfirmacaoDeEmailPedido
{
    /// <summary>Id da conta: o que os links novos levam (o e-mail não vai mais na URL).</summary>
    public string? Usuario { get; set; }

    /// <summary>Links antigos, já enviados, ainda trazem o e-mail: seguem valendo.</summary>
    public string? Email { get; set; }

    [Required(ErrorMessage = "Link inválido: falta o código.")]
    public string? Token { get; set; }
}

public class AceiteDeTermosPedido
{
    [Required(ErrorMessage = "Informe a versão dos termos."), MaxLength(10, ErrorMessage = "Versão inválida.")]
    public string? Versao { get; set; }
}

public class ReenvioDeConfirmacaoPedido
{
    [Required(ErrorMessage = "Informe o e-mail."), EmailAddress(ErrorMessage = "E-mail inválido.")]
    public string? Email { get; set; }

    public string? Voltar { get; set; }
}

/// <summary>
/// Conta do público (perfil Participante): cadastro aberto, e-mail confirmado obrigatório. Nenhuma resposta revela se um e-mail já
/// tem conta; o cadastro tem limite por endereço e um campo-isca contra robôs.
/// </summary>
[Route("api/identidade")]
public class CadastroController : MainController
{
    public const string MensagemDeFalhaNoEnvio = "Algo deu errado. Tente novamente ou informe o problema à direção.";
    public const string MensagemDoCadastro = "Se o e-mail ainda não tiver conta, enviamos um link para confirmá-lo. Abra o e-mail e clique no link (vale por 24 horas).";
    public const string MensagemDoReenvio = "Se o e-mail tiver uma conta ainda não confirmada, enviamos um novo link.";
    public const string LinkInvalido = "Este link é inválido ou já venceu. Peça um novo na tela de entrada.";

    private readonly UserManager<IdentityUser> _userManager;
    private readonly IEnviadorDeEmail _email;
    private readonly EmissorDeToken _emissor;
    private readonly ILogger<CadastroController> _log;
    private readonly IConfiguration _configuracao;
    private readonly EnvioDaConfirmacao _envio;

    public CadastroController(UserManager<IdentityUser> userManager, IEnviadorDeEmail email, EmissorDeToken emissor, ILogger<CadastroController> log, IConfiguration configuracao, EnvioDaConfirmacao envio)
    {
        _envio = envio;
        _userManager = userManager;
        _email = email;
        _emissor = emissor;
        _log = log;
        _configuracao = configuracao;
    }

    private string RaizDoSite => (_configuracao["App:UrlPublica"] ?? "http://localhost:3000").TrimEnd('/');

    /// <summary>Cria a conta do participante e envia o link de confirmação do e-mail. A resposta é sempre a mesma.</summary>
    [AllowAnonymous]
    [EnableRateLimiting("cadastro")]
    [HttpPost("cadastrar")]
    public async Task<IActionResult> Cadastrar([FromBody] NovoCadastro model)
    {
        if (!ModelState.IsValid) return CustomResponse(ModelState);
        if (!model.AceiteTermos)
        {
            AdicionarErro("É preciso aceitar os Termos de uso e a Política de privacidade para criar a conta.");
            return CustomResponse();
        }

        // Robô: preencheu o campo invisível. Responde igual, mas não cria nada nem envia e-mail.
        if (!string.IsNullOrWhiteSpace(model.Site)) return CustomResponse(new { mensagem = MensagemDoCadastro });

        // A senha é conferida antes de ver se o e-mail existe: o erro dela não revela nada sobre a conta.
        var erros = new List<string>();
        foreach (var validador in _userManager.PasswordValidators)
        {
            var r = await validador.ValidateAsync(_userManager, new IdentityUser { UserName = model.Email, Email = model.Email }, model.Senha!);
            if (!r.Succeeded) erros.AddRange(r.Errors.Select(e => e.Description));
        }
        if (erros.Count > 0)
        {
            AdicionarErros(erros.Distinct().ToArray());
            return CustomResponse();
        }

        var endereco = model.Email!.Trim();
        var voltar = RegrasDaContaDoPublico.CaminhoDeRetornoSeguro(model.Voltar);
        var existente = await _userManager.FindByEmailAsync(endereco);
        if (existente is not null)
        {
            await AvisarQueJaTemContaAsync(existente);
            return CustomResponse(new { mensagem = MensagemDoCadastro });
        }

        var agora = DateTimeOffset.UtcNow.ToUnixTimeSeconds().ToString();
        var usuario = new IdentityUser { UserName = endereco, Email = endereco, EmailConfirmed = false };
        var criado = await _userManager.CreateAsync(usuario, model.Senha!);
        if (!criado.Succeeded)
        {
            // Corrida entre dois cadastros do mesmo e-mail: a resposta continua a mesma.
            _log.LogWarning("Cadastro recusado: {Erros}", string.Join("; ", criado.Errors.Select(e => e.Code)));
            return CustomResponse(new { mensagem = MensagemDoCadastro });
        }
        await _userManager.AddToRoleAsync(usuario, Perfis.Participante);
        await _userManager.AddClaimsAsync(usuario,
        [
            new(TiposDeClaim.Nome, model.Nome!.Trim()),
            new(TiposDeClaim.CriadaEm, agora),
            new(TiposDeClaim.TermosVersao, string.IsNullOrWhiteSpace(model.VersaoTermos) ? "?" : model.VersaoTermos!.Trim()),
            new(TiposDeClaim.TermosEm, agora),
        ]);
        if (!await EnviarConfirmacaoAsync(usuario, model.Nome!.Trim(), voltar))
        {
            // O e-mail não saiu: a conta nova ainda não tem nada, então é desfeita para a pessoa poder tentar de novo sem cair em "já tem conta".
            await _userManager.DeleteAsync(usuario);
            AdicionarErro(MensagemDeFalhaNoEnvio);
            return CustomResponse();
        }
        return CustomResponse(new { mensagem = MensagemDoCadastro });
    }

    /// <summary>
    /// A conta do público aceita a versão vigente dos Termos e da Política (depois de uma mudança relevante). Registra a versão e o
    /// instante e devolve um token novo, que já traz a versão aceita. Só o perfil Participante.
    /// </summary>
    [Authorize]
    [HttpPost("aceitar-termos")]
    public async Task<IActionResult> AceitarTermos([FromBody] AceiteDeTermosPedido model)
    {
        if (!ModelState.IsValid) return CustomResponse(ModelState);
        var id = User.FindFirstValue("sub");
        var usuario = id is null ? null : await _userManager.FindByIdAsync(id);
        // Só a sessão de Jogador: uma conta da equipe que também é Jogador não pode, por aqui, trocar o token de equipe por um de Jogador.
        if (usuario is null || !User.IsInRole(Perfis.Participante) || !await _userManager.IsInRoleAsync(usuario, Perfis.Participante)) return Forbid();

        var versao = model.Versao!.Trim();
        if (versao.Length == 0 || !versao.All(c => char.IsDigit(c) || c == '.'))
        {
            AdicionarErro("Versão inválida.");
            return CustomResponse();
        }

        var claims = await _userManager.GetClaimsAsync(usuario);
        foreach (var antiga in claims.Where(c => c.Type is TiposDeClaim.TermosVersao or TiposDeClaim.TermosEm).ToList())
            await _userManager.RemoveClaimAsync(usuario, antiga);
        await _userManager.AddClaimsAsync(usuario,
        [
            new(TiposDeClaim.TermosVersao, versao),
            new(TiposDeClaim.TermosEm, DateTimeOffset.UtcNow.ToUnixTimeSeconds().ToString()),
        ]);
        return CustomResponse(await _emissor.GerarAsync(usuario, Perfis.Participante, Areas.Site));
    }

    /// <summary>
    /// Confirma o e-mail com o link recebido. Link de uso único e válido por 24 horas. Dá certo: a pessoa já sai conectada.
    /// Link inválido, vencido ou já usado dá sempre a mesma mensagem.
    /// </summary>
    [AllowAnonymous]
    [EnableRateLimiting("login")]
    [HttpPost("confirmar-email")]
    public async Task<IActionResult> Confirmar([FromBody] ConfirmacaoDeEmailPedido model)
    {
        if (!ModelState.IsValid) return CustomResponse(ModelState);

        if (string.IsNullOrWhiteSpace(model.Usuario) && string.IsNullOrWhiteSpace(model.Email))
        {
            AdicionarErro(LinkInvalido);
            return CustomResponse();
        }
        var user = !string.IsNullOrWhiteSpace(model.Usuario)
            ? await _userManager.FindByIdAsync(model.Usuario.Trim())
            : await _userManager.FindByEmailAsync(model.Email!.Trim());
        if (user is null || user.EmailConfirmed || !await _userManager.IsInRoleAsync(user, Perfis.Participante) || await Desativado(user))
        {
            AdicionarErro(LinkInvalido);
            return CustomResponse();
        }

        var resultado = await _userManager.ConfirmEmailAsync(user, model.Token!);
        if (!resultado.Succeeded)
        {
            AdicionarErro(LinkInvalido);
            return CustomResponse();
        }
        return CustomResponse(await _emissor.GerarAsync(user, Perfis.Participante, Areas.Site));
    }

    /// <summary>Reenvia o link de confirmação (no máximo um a cada 10 minutos por conta). A resposta é sempre a mesma.</summary>
    [AllowAnonymous]
    [EnableRateLimiting("cadastro")]
    [HttpPost("reenviar-confirmacao")]
    public async Task<IActionResult> Reenviar([FromBody] ReenvioDeConfirmacaoPedido model)
    {
        if (!ModelState.IsValid) return CustomResponse(ModelState);

        var user = await _userManager.FindByEmailAsync(model.Email!.Trim());
        if (user is not null && !user.EmailConfirmed && await _userManager.IsInRoleAsync(user, Perfis.Participante) && !await Desativado(user))
        {
            var claims = await _userManager.GetClaimsAsync(user);
            var ultimo = claims.FirstOrDefault(c => c.Type == TiposDeClaim.ConfirmacaoEm)?.Value;
            var agora = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
            if (!long.TryParse(ultimo, out var quando) || agora - quando >= RegrasDaContaDoPublico.IntervaloEntreConfirmacoes.TotalSeconds)
                await EnviarConfirmacaoAsync(user, claims.FirstOrDefault(c => c.Type == TiposDeClaim.Nome)?.Value, RegrasDaContaDoPublico.CaminhoDeRetornoSeguro(model.Voltar));
        }
        return CustomResponse(new { mensagem = MensagemDoReenvio });
    }

    private Task<bool> EnviarConfirmacaoAsync(IdentityUser user, string? nome, string? voltar) => _envio.EnviarAsync(user, nome, voltar);

    /// <summary>Quem tenta criar conta com um e-mail que já tem uma recebe, no lugar do link, o caminho para entrar ou recuperar a senha.</summary>
    private async Task AvisarQueJaTemContaAsync(IdentityUser existente)
    {
        try
        {
            await _email.EnviarAsync(existente.Email!, "Você já tem uma conta",
                $"{Saudacao.Para((await _userManager.GetClaimsAsync(existente)).FirstOrDefault(c => c.Type == TiposDeClaim.Nome)?.Value)}\n\nRecebemos um pedido para criar uma conta com este e-mail, mas ele já está cadastrado.\n\nPara entrar: {RaizDoSite}/entrar?aba=entrar\nSe esqueceu a senha: {RaizDoSite}/esqueci-senha\n\n" +
                "Se não foi você quem pediu, ignore este e-mail: nada foi alterado.");
        }
        catch (Exception ex)
        {
            _log.LogError(ex, "Falha ao avisar {Email} de cadastro repetido", Mascarar.Email(existente.Email));
        }
    }

    private async Task<bool> Desativado(IdentityUser user) =>
        (await _userManager.GetClaimsAsync(user)).Any(c => c.Type == TiposDeClaim.Desativado && c.Value == "1");
}
