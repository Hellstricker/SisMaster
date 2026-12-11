using System.Security.Claims;
using Microsoft.AspNetCore.Identity;
using SisMaster.Identidade.Api.Email;
using SisMaster.WebApi.Core.Autorizacao;
using SisMaster.WebApi.Core.Email;

namespace SisMaster.Identidade.Api.Services;

/// <summary>O e-mail com o link de confirmação da conta do público: usado pelo cadastro, pelo reenvio e pela correção de e-mail feita pela gestão.</summary>
public class EnvioDaConfirmacao(UserManager<IdentityUser> usuarios, IEnviadorDeEmail email, IConfiguration configuracao, ILogger<EnvioDaConfirmacao> log)
{
    private string RaizDoSite => (configuracao["App:UrlPublica"] ?? "http://localhost:3000").TrimEnd('/');

    private async Task MarcarEnvioAsync(IdentityUser user)
    {
        foreach (var antiga in (await usuarios.GetClaimsAsync(user)).Where(c => c.Type == TiposDeClaim.ConfirmacaoEm).ToList())
            await usuarios.RemoveClaimAsync(user, antiga);
        await usuarios.AddClaimAsync(user, new Claim(TiposDeClaim.ConfirmacaoEm, DateTimeOffset.UtcNow.ToUnixTimeSeconds().ToString()));
    }

    /// <summary>Envia o link (vale 24 horas) e marca o instante do envio. Devolve false se o servidor de e-mail recusou.</summary>
    public async Task<bool> EnviarAsync(IdentityUser user, string? nome, string? voltar)
    {
        var ficha = await usuarios.GenerateEmailConfirmationTokenAsync(user);
        var link = $"{RaizDoSite}/confirmar-email?email={Uri.EscapeDataString(user.Email!)}&token={Uri.EscapeDataString(ficha)}" +
                   (voltar is null ? "" : $"&voltar={Uri.EscapeDataString(voltar)}");
        var saudacao = string.IsNullOrWhiteSpace(nome) ? "Olá!" : $"Olá, {nome.Split(' ')[0]}!";
        try
        {
            await email.EnviarAsync(user.Email!, "Confirme seu e-mail",
                $"{saudacao}\n\nPara ativar sua conta, confirme seu e-mail abrindo o link abaixo (vale por 24 horas e só pode ser usado uma vez):\n\n{link}\n\n" +
                "Se não foi você quem criou a conta, ignore este e-mail: nada será feito sem a confirmação.");
            await MarcarEnvioAsync(user);   // só depois de sair: um envio que falhou não faz a pessoa esperar o intervalo
            return true;
        }
        catch (Exception ex)
        {
            log.LogError(ex, "Falha ao enviar o e-mail de confirmação para {Email}", Mascarar.Email(user.Email));
            return false;
        }
    }
}
