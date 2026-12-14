namespace SisMaster.WebApps.WebApi.Domain;

/// <summary>Fonte da hora. O padrão lê o relógio do servidor; os testes trocam por um relógio parado.</summary>
public interface IRelogio
{
    DateTime UtcAgora { get; }
}

public sealed class RelogioDoSistema : IRelogio
{
    public DateTime UtcAgora => DateTime.UtcNow;
}

/// <summary>Relógio parado (ou com avanço manual), para testes.</summary>
public sealed class RelogioFixo(DateTime utc) : IRelogio
{
    public DateTime UtcAgora { get; private set; } = DateTime.SpecifyKind(utc, DateTimeKind.Utc);

    public void Avancar(TimeSpan tempo) => UtcAgora = UtcAgora.Add(tempo);
}

/// <summary>
/// A hora do sistema, num ponto só: o domínio e os serviços não leem <c>DateTime.UtcNow</c> direto. Dá para trocar a fonte
/// (<see cref="Usar"/>, só na execução em curso, sem afetar testes em paralelo) e fixar a hora nos testes.
/// Também concentra o fuso do lugar onde a associação joga (por padrão a Bahia, America/Bahia, ou a variável de ambiente FUSO_HORARIO):
/// o servidor roda em UTC (Docker) e, sem isto, depois das 21h em Salvador o sistema já "viraria o dia".
/// </summary>
public static class Relogio
{
    private static readonly TimeZoneInfo Fuso = ResolverFuso();
    private static readonly AsyncLocal<IRelogio?> Local = new();
    private static readonly IRelogio Sistema = new RelogioDoSistema();

    private static TimeZoneInfo ResolverFuso()
    {
        var id = Environment.GetEnvironmentVariable("FUSO_HORARIO") ?? "America/Bahia";
        try { return TimeZoneInfo.FindSystemTimeZoneById(id); }
        catch (Exception ex) when (ex is TimeZoneNotFoundException or InvalidTimeZoneException)
        {
            // Servidor sem a base de fusos: usa o deslocamento fixo da Bahia (UTC−3, sem horário de verão).
            return TimeZoneInfo.CreateCustomTimeZone("Bahia", TimeSpan.FromHours(-3), "Bahia", "Bahia");
        }
    }

    private static IRelogio Atual => Local.Value ?? Sistema;

    /// <summary>O instante atual em UTC (é o que o banco guarda).</summary>
    public static DateTime UtcAgora => Atual.UtcAgora;

    /// <summary>A hora local do lugar da associação.</summary>
    public static DateTime Agora => TimeZoneInfo.ConvertTimeFromUtc(UtcAgora, Fuso);

    public static DateOnly Hoje => DateOnly.FromDateTime(Agora);

    /// <summary>Converte um instante gravado em UTC para a hora local, para mostrar à pessoa.</summary>
    public static DateTime DeUtc(DateTime utc) => TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(utc, DateTimeKind.Utc), Fuso);

    public static DateTime? DeUtc(DateTime? utc) => utc is null ? null : DeUtc(utc.Value);

    /// <summary>Converte uma hora local da associação para UTC (por exemplo, o fim do dia de validade de um link).</summary>
    public static DateTime ParaUtc(DateTime local) => TimeZoneInfo.ConvertTimeToUtc(DateTime.SpecifyKind(local, DateTimeKind.Unspecified), Fuso);

    /// <summary>Troca a fonte da hora até o fim do bloco <c>using</c> (vale só para o fluxo de execução atual).</summary>
    public static IDisposable Usar(IRelogio relogio)
    {
        var anterior = Local.Value;
        Local.Value = relogio;
        return new Restaurar(anterior);
    }

    /// <summary>Fixa a hora em um instante UTC até o fim do bloco <c>using</c>.</summary>
    public static IDisposable Fixar(DateTime utc) => Usar(new RelogioFixo(utc));

    private sealed class Restaurar(IRelogio? anterior) : IDisposable
    {
        public void Dispose() => Local.Value = anterior;
    }
}
