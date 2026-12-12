namespace SisMaster.WebApps.WebApi.Domain.Participantes;

public enum TipoSanguineo
{
    APositivo, ANegativo, BPositivo, BNegativo, ABPositivo, ABNegativo, OPositivo, ONegativo,

    /// <summary>A pessoa não sabe o tipo (diferente de não ter informado).</summary>
    NaoSei
}

/// <summary>O texto de cada tipo (A+, A-, ..., NaoSei) é o que o banco guarda e o que a API troca.</summary>
public static class TiposSanguineos
{
    private static readonly (TipoSanguineo Tipo, string Texto)[] Tabela =
    [
        (TipoSanguineo.APositivo, "A+"), (TipoSanguineo.ANegativo, "A-"), (TipoSanguineo.BPositivo, "B+"), (TipoSanguineo.BNegativo, "B-"),
        (TipoSanguineo.ABPositivo, "AB+"), (TipoSanguineo.ABNegativo, "AB-"), (TipoSanguineo.OPositivo, "O+"), (TipoSanguineo.ONegativo, "O-"),
        (TipoSanguineo.NaoSei, "NaoSei")
    ];

    public static IReadOnlyList<string> Textos { get; } = Tabela.Select(t => t.Texto).ToArray();

    public static string ComoTexto(this TipoSanguineo tipo) => Tabela.First(t => t.Tipo == tipo).Texto;

    public static TipoSanguineo? DoTexto(string? texto) =>
        texto is null ? null : Tabela.Where(t => t.Texto == texto).Select(t => (TipoSanguineo?)t.Tipo).FirstOrDefault()
            ?? throw new ArgumentException($"Tipo sanguíneo desconhecido: {texto}", nameof(texto));
}
