using System.Globalization;
using System.Text;

namespace SisMaster.WebApps.WebApi.Application.Services;

/// <summary>
/// Protocolo das inscrições feitas pelo site: a sigla do campeonato, os dois últimos dígitos do ano e o número de ordem na temporada
/// (ex.: <c>CBM27-0001</c> para o Campeonato Baiano Master de 2027; <c>CBM27-E0001</c> para a inscrição de uma equipe). A sigla deixa claro, só
/// pelo número, de que torneio a pessoa está falando. Os protocolos já enviados antes (<c>2027-0001</c>, <c>E2027-0001</c>) continuam valendo como
/// estão: o protocolo é guardado como texto e nunca é recalculado.
/// </summary>
public static class ProtocoloDeInscricao
{
    private static readonly HashSet<string> Ligacoes = new(StringComparer.OrdinalIgnoreCase) { "de", "da", "do", "das", "dos", "e", "a", "o", "as", "os", "em", "para" };

    /// <summary>Sigla do campeonato: a inicial de cada palavra que importa (até 4); com uma palavra só, as 3 primeiras letras. Sem letras, "INS".</summary>
    public static string Sigla(string nomeDoCampeonato)
    {
        var palavras = SemAcentos(nomeDoCampeonato ?? string.Empty)
            .Split([' ', '-', '_', '/', '.', ',', '\''], StringSplitOptions.RemoveEmptyEntries)
            .Select(p => new string(p.Where(char.IsLetterOrDigit).ToArray()))
            .Where(p => p.Length > 0 && !Ligacoes.Contains(p))
            .ToList();
        if (palavras.Count == 0) return "INS";
        var sigla = palavras.Count == 1
            ? palavras[0][..Math.Min(3, palavras[0].Length)]
            : new string(palavras.Take(4).Select(p => p[0]).ToArray());
        return sigla.ToUpperInvariant();
    }

    /// <summary>Próximo número: o maior já usado nos protocolos informados (o que vem depois do último hífen, com ou sem o E da equipe) + 1. A contagem não serve: se uma ficha some, repete número.</summary>
    public static int ProximoNumero(IEnumerable<string> protocolos) =>
        protocolos.Select(p => int.TryParse(p[(p.LastIndexOf('-') + 1)..].TrimStart('E'), out var n) ? n : 0).DefaultIfEmpty(0).Max() + 1;

    /// <summary>Protocolo da inscrição individual: <c>CBM27-0001</c>.</summary>
    public static string Gerar(string nomeDoCampeonato, int ano, int numero) => $"{Prefixo(nomeDoCampeonato, ano)}-{numero:D4}";

    /// <summary>Protocolo da inscrição de equipe: <c>CBM27-E0001</c>.</summary>
    public static string GerarDeEquipe(string nomeDoCampeonato, int ano, int numero) => $"{Prefixo(nomeDoCampeonato, ano)}-E{numero:D4}";

    private static string Prefixo(string nomeDoCampeonato, int ano) => $"{Sigla(nomeDoCampeonato)}{ano % 100:D2}";

    private static string SemAcentos(string texto)
    {
        var sb = new StringBuilder(texto.Length);
        foreach (var c in texto.Normalize(NormalizationForm.FormD))
            if (CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark) sb.Append(c);
        return sb.ToString().Normalize(NormalizationForm.FormC);
    }
}
