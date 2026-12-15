using System.Text.RegularExpressions;

namespace SisMaster.WebApps.WebApi.Domain.Mailing;

/// <summary>Um contato da lista a enviar: e-mail (em minúsculas) e, se houver, o nome.</summary>
public sealed record ContatoDeMailing(string Email, string? Nome)
{
    private static readonly Regex Padrao = new(@"^[^@\s,;<>()\[\]\\""]+@[^@\s,;<>()\[\]\\""]+\.[^@\s,;<>()\[\]\\""]{2,}$", RegexOptions.Compiled | RegexOptions.CultureInvariant);

    public static bool EmailValido(string? email) =>
        !string.IsNullOrWhiteSpace(email) && email.Length <= 254 && Padrao.IsMatch(email.Trim());
}
