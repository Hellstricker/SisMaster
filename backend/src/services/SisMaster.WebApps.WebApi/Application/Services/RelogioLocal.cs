using SisMaster.WebApps.WebApi.Domain;

namespace SisMaster.WebApps.WebApi.Application.Services;

/// <summary>A hora do lugar onde a associação joga. A implementação mora em <see cref="Relogio"/> (domínio); esta classe só mantém o nome usado pelas telas e consultas.</summary>
public static class RelogioLocal
{
    public static DateTime Agora => Relogio.Agora;

    /// <summary>Converte um instante gravado em UTC (o banco guarda UtcNow) para a hora local, para mostrar à pessoa.</summary>
    public static DateTime DeUtc(DateTime utc) => Relogio.DeUtc(utc);

    public static DateTime? DeUtc(DateTime? utc) => Relogio.DeUtc(utc);

    public static DateOnly Hoje => Relogio.Hoje;
}
