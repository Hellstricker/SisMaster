namespace SisMaster.Identidade.Api.Services;

/// <summary>Domínios de e-mail comuns no Brasil e a detecção de erro de digitação (gmial.com, hotmal.com…).</summary>
public static class DominiosDeEmail
{
    public static readonly string[] Comuns =
        ["gmail.com", "hotmail.com", "outlook.com", "yahoo.com", "yahoo.com.br", "icloud.com", "uol.com.br", "bol.com.br", "terra.com.br", "live.com", "msn.com", "ig.com.br", "globo.com"];

    /// <summary>Se o domínio não é um dos comuns mas está a até 2 letras de um, devolve o e-mail com o domínio corrigido; senão, nulo.</summary>
    public static string? SugerirCorrecao(string? email)
    {
        var arroba = email?.LastIndexOf('@') ?? -1;
        if (email is null || arroba <= 0 || arroba == email.Length - 1) return null;
        var dominio = email[(arroba + 1)..].Trim().ToLowerInvariant();
        if (Comuns.Contains(dominio)) return null;
        var melhor = Comuns.Select(c => (Dominio: c, Distancia: Distancia(dominio, c))).Where(x => x.Distancia <= 2).OrderBy(x => x.Distancia).FirstOrDefault();
        return melhor.Dominio is null ? null : email[..(arroba + 1)] + melhor.Dominio;
    }

    private static int Distancia(string a, string b)
    {
        var d = new int[a.Length + 1, b.Length + 1];
        for (var i = 0; i <= a.Length; i++) d[i, 0] = i;
        for (var j = 0; j <= b.Length; j++) d[0, j] = j;
        for (var i = 1; i <= a.Length; i++)
            for (var j = 1; j <= b.Length; j++)
                d[i, j] = Math.Min(Math.Min(d[i - 1, j] + 1, d[i, j - 1] + 1), d[i - 1, j - 1] + (a[i - 1] == b[j - 1] ? 0 : 1));
        return d[a.Length, b.Length];
    }
}
