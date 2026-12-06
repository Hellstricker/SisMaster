namespace SisMaster.WebApi.Core.Email;

/// <summary>Esconde parte de dados pessoais antes de irem para o log (o log não deve guardar o e-mail inteiro de ninguém).</summary>
public static class Mascarar
{
    /// <summary>"maria.silva@exemplo.com" vira "m***@exemplo.com".</summary>
    public static string Email(string? email)
    {
        if (string.IsNullOrWhiteSpace(email)) return "(sem e-mail)";
        var arroba = email.IndexOf('@');
        if (arroba <= 0) return "***";
        return email[0] + "***" + email[arroba..];
    }
}
