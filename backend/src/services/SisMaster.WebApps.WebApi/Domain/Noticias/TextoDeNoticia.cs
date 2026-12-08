using System.Net;
using System.Text;
using System.Text.RegularExpressions;

namespace SisMaster.WebApps.WebApi.Domain.Noticias;

/// <summary>
/// Limpa o HTML de uma notícia: só sobram negrito, itálico, título de seção, parágrafos, quebras de linha, listas e links
/// (http, https ou mailto). Toda outra tag e todo atributo somem; texto é sempre reescapado. O que entra de um editor ou de
/// um "colar" nunca chega ao site com script, estilo, imagem ou evento.
/// </summary>
public static partial class TextoDeNoticia
{
    private static readonly HashSet<string> Permitidas = new(StringComparer.OrdinalIgnoreCase)
        { "p", "br", "b", "strong", "i", "em", "h3", "ul", "ol", "li", "a" };

    private static readonly Dictionary<string, string> Equivalentes = new(StringComparer.OrdinalIgnoreCase)
        { ["h1"] = "h3", ["h2"] = "h3", ["h3"] = "h3", ["h4"] = "h3", ["h5"] = "h3", ["h6"] = "h3", ["div"] = "p" };

    [GeneratedRegex(@"<\s*(script|style|iframe|object|embed|noscript|template|svg|math)\b[\s\S]*?<\s*/\s*\1\s*>", RegexOptions.IgnoreCase)]
    private static partial Regex BlocosPerigosos();

    [GeneratedRegex(@"<!--[\s\S]*?-->")]
    private static partial Regex Comentarios();

    [GeneratedRegex("<\\s*(/?)\\s*([a-zA-Z][a-zA-Z0-9]*)((?:\"[^\"]*\"|'[^']*'|[^>\"'])*)>")]
    private static partial Regex Tag();

    [GeneratedRegex("\\bhref\\s*=\\s*(?:\"([^\"]*)\"|'([^']*)'|([^\\s>]+))", RegexOptions.IgnoreCase)]
    private static partial Regex Href();

    /// <summary>Texto puro (sem tags), para checar se há conteúdo.</summary>
    public static string ApenasTexto(string? html) =>
        WebUtility.HtmlDecode(Tag().Replace(html ?? string.Empty, " ")).Trim();

    public static string Sanear(string? html)
    {
        if (string.IsNullOrWhiteSpace(html)) return string.Empty;
        html = Comentarios().Replace(BlocosPerigosos().Replace(html, string.Empty), string.Empty);

        var saida = new StringBuilder();
        var abertos = new Stack<string>();
        var posicao = 0;
        foreach (Match m in Tag().Matches(html))
        {
            saida.Append(Escapar(WebUtility.HtmlDecode(html[posicao..m.Index])));
            posicao = m.Index + m.Length;

            var nome = m.Groups[2].Value.ToLowerInvariant();
            if (Equivalentes.TryGetValue(nome, out var eq)) nome = eq;
            if (!Permitidas.Contains(nome)) continue;
            var fechando = m.Groups[1].Value == "/";

            if (fechando)
            {
                if (nome == "br" || !abertos.Contains(nome)) continue;
                while (abertos.Count > 0)
                {
                    var topo = abertos.Pop();
                    saida.Append($"</{topo}>");
                    if (topo == nome) break;
                }
                continue;
            }

            if (nome == "br") { saida.Append("<br>"); continue; }
            if (nome == "a")
            {
                var h = Href().Match(m.Groups[3].Value);
                var bruto = h.Groups[1].Success ? h.Groups[1].Value : h.Groups[2].Success ? h.Groups[2].Value : h.Groups[3].Value;
                var destino = WebUtility.HtmlDecode(bruto).Trim();
                if (!h.Success || !LinkPermitido(destino)) continue;
                abertos.Push("a");
                saida.Append($"<a href=\"{Escapar(destino)}\" rel=\"noopener noreferrer nofollow\" target=\"_blank\">");
                continue;
            }
            abertos.Push(nome);
            saida.Append($"<{nome}>");
        }
        saida.Append(Escapar(WebUtility.HtmlDecode(html[posicao..])));
        while (abertos.Count > 0) saida.Append($"</{abertos.Pop()}>");
        return saida.ToString().Trim();
    }

    /// <summary>Escapa só o que importa em HTML (acentos ficam como estão).</summary>
    private static string Escapar(string texto) =>
        texto.Replace("&", "&amp;").Replace("<", "&lt;").Replace(">", "&gt;").Replace("\"", "&quot;");

    private static bool LinkPermitido(string destino)
    {
        if (destino.Length is 0 or > 500 || destino.Any(char.IsControl)) return false;
        if (!Uri.TryCreate(destino, UriKind.Absolute, out var uri)) return false;
        return uri.Scheme is "http" or "https" or "mailto";
    }
}
