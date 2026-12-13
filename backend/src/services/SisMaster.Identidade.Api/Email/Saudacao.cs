namespace SisMaster.Identidade.Api.Email;

/// <summary>Abertura padrão dos e-mails da conta: "Olá, Maria!" quando o nome é conhecido, "Olá!" quando não.</summary>
public static class Saudacao
{
    public static string Para(string? nome) =>
        string.IsNullOrWhiteSpace(nome) ? "Olá!" : $"Olá, {nome.Trim().Split(' ')[0]}!";
}
