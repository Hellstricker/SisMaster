namespace SisMaster.WebApps.WebApi.Domain.Associacao;

/// <summary>"Pelo menos <see cref="Quantidade"/> atletas com <see cref="IdadeMinima"/> anos ou mais" (idade = ano da temporada − ano de nascimento).</summary>
public sealed record ExigenciaDeIdade(int IdadeMinima, int Quantidade)
{
    /// <summary>Formato guardado no banco: "60x1;50x2".</summary>
    public static string Serializar(IEnumerable<ExigenciaDeIdade> exigencias) =>
        string.Join(';', exigencias.Select(e => $"{e.IdadeMinima}x{e.Quantidade}"));

    public static IReadOnlyList<ExigenciaDeIdade> Ler(string? texto)
    {
        if (string.IsNullOrWhiteSpace(texto)) return [];
        return texto.Split(';', StringSplitOptions.RemoveEmptyEntries)
            .Select(p => p.Split('x'))
            .Where(p => p.Length == 2 && int.TryParse(p[0], out _) && int.TryParse(p[1], out _))
            .Select(p => new ExigenciaDeIdade(int.Parse(p[0]), int.Parse(p[1])))
            .ToList();
    }
}
