using System.Text.RegularExpressions;

namespace SisMaster.WebApps.WebApi.Application.Logs;

/// <summary>
/// Tira de um texto de log o que não pode ser guardado: e-mail, CPF, telefone, chaves, senhas e tokens. O log de erros só deve ter
/// o motivo da falha, nunca dado pessoal nem segredo.
/// </summary>
public static partial class SanitizadorDeLog
{
    [GeneratedRegex(@"[A-Za-z0-9._%+\-]+@[A-Za-z0-9.\-]+\.[A-Za-z]{2,}")] private static partial Regex Email();
    [GeneratedRegex(@"(?<!\d)\d{3}\.?\d{3}\.?\d{3}-?\d{2}(?!\d)")] private static partial Regex Cpf();
    [GeneratedRegex(@"(?<!\d)(?:\+?55\s?)?\(?\d{2}\)?\s?9?\d{4}-?\d{4}(?!\d)")] private static partial Regex Telefone();
    [GeneratedRegex(@"eyJ[\w\-]+\.[\w\-]+\.[\w\-]+")] private static partial Regex Jwt();
    [GeneratedRegex(@"Bearer\s+\S+", RegexOptions.IgnoreCase)] private static partial Regex Bearer();
    [GeneratedRegex(@"\b(?:sk|pk|rk)_(?:test|live)_\w+", RegexOptions.IgnoreCase)] private static partial Regex ChaveDeProvedor();
    [GeneratedRegex(@"(?<chave>senha|password|secret|client_?secret|token|authorization|api[_\-]?key|chave)(?<sep>[""']?\s*[:=]\s*[""']?)[^\s""',;}&]+", RegexOptions.IgnoreCase)] private static partial Regex ParSegredo();
    [GeneratedRegex(@"(?<![\w\-])[A-Za-z0-9+/_]{40,}={0,2}(?![\w\-])")] private static partial Regex Longo();

    public static string Limpar(string? texto)
    {
        if (string.IsNullOrEmpty(texto)) return string.Empty;
        var t = Jwt().Replace(texto, "[token]");
        t = Bearer().Replace(t, "Bearer [token]");
        t = ChaveDeProvedor().Replace(t, "[chave]");
        t = ParSegredo().Replace(t, m => $"{m.Groups["chave"].Value}{m.Groups["sep"].Value}[oculto]");
        t = Email().Replace(t, "[e-mail]");
        t = Cpf().Replace(t, "[CPF]");
        t = Telefone().Replace(t, "[telefone]");
        t = Longo().Replace(t, "[oculto]");
        return t;
    }
}
