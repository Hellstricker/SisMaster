using System.Text.RegularExpressions;
using System.Threading.Channels;
using Microsoft.EntityFrameworkCore;
using SisMaster.WebApps.WebApi.Data;
using SisMaster.WebApps.WebApi.Domain;
using SisMaster.WebApps.WebApi.Domain.Logs;

namespace SisMaster.WebApps.WebApi.Application.Logs;

/// <summary>Uma linha de log (aviso ou erro) à espera de ser gravada. Já limpa de dados pessoais e segredos.</summary>
public sealed record OcorrenciaDeLog(DateTime Em, GravidadeDoErro Gravidade, string Origem, string Modelo, string Mensagem, string? Detalhe, IReadOnlyList<Guid> Fichas);

/// <summary>Fila entre quem escreve o log (qualquer ponto do código, sem esperar o banco) e o gravador em segundo plano.</summary>
public sealed class FilaDeErros
{
    private readonly Channel<OcorrenciaDeLog> _canal = Channel.CreateBounded<OcorrenciaDeLog>(
        new BoundedChannelOptions(1000) { FullMode = BoundedChannelFullMode.DropOldest, SingleReader = true });

    public void Enfileirar(OcorrenciaDeLog o) => _canal.Writer.TryWrite(o);
    public ChannelReader<OcorrenciaDeLog> Leitor => _canal.Reader;
}

/// <summary>
/// Provedor de log que guarda no banco os avisos e erros escritos pelo próprio sistema (categorias SisMaster.WebApps.WebApi.*),
/// para a tela de logs. Os demais (EF, ASP.NET) continuam só no console do Docker.
/// </summary>
public sealed partial class ProvedorDeLogDeErros(FilaDeErros fila, IConfiguration configuracao) : ILoggerProvider
{
    private readonly bool _habilitado = configuracao.GetValue("Logs:ErrosHabilitado", true);

    public ILogger CreateLogger(string categoria) =>
        _habilitado && categoria.StartsWith("SisMaster.WebApps.WebApi.", StringComparison.Ordinal)
        && !categoria.StartsWith(typeof(GravadorDeErros).FullName!, StringComparison.Ordinal)
            ? new Logger(categoria, fila)
            : Microsoft.Extensions.Logging.Abstractions.NullLogger.Instance;

    public void Dispose() { }

    private sealed partial class Logger(string categoria, FilaDeErros fila) : ILogger
    {
        [GeneratedRegex(@"[0-9a-fA-F]{8}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{12}")] private static partial Regex Guid();

        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
        public bool IsEnabled(LogLevel nivel) => nivel >= LogLevel.Warning && nivel != LogLevel.None;

        public void Log<TState>(LogLevel nivel, EventId evento, TState estado, Exception? ex, Func<TState, Exception?, string> formatar)
        {
            if (!IsEnabled(nivel)) return;
            try
            {
                var mensagem = SanitizadorDeLog.Limpar(formatar(estado, ex));
                var modelo = mensagem;
                var fichas = new List<Guid>();
                if (estado is IEnumerable<KeyValuePair<string, object?>> pares)
                    foreach (var (chave, valor) in pares)
                    {
                        if (chave == "{OriginalFormat}" && valor is string m) modelo = SanitizadorDeLog.Limpar(m);
                        else if (chave.StartsWith("Ficha", StringComparison.Ordinal) && valor is not null)
                            foreach (Match g in Guid().Matches(valor.ToString() ?? "")) fichas.Add(System.Guid.Parse(g.Value));
                    }

                string? detalhe = null;
                if (ex is not null)
                {
                    var partes = new List<string>();
                    for (var e = ex; e is not null && partes.Count < 3; e = e.InnerException) partes.Add($"{e.GetType().Name}: {e.Message}");
                    detalhe = SanitizadorDeLog.Limpar(string.Join(" → ", partes));
                }

                fila.Enfileirar(new OcorrenciaDeLog(
                    Relogio.UtcAgora,
                    nivel >= LogLevel.Error ? GravidadeDoErro.Erro : GravidadeDoErro.Aviso,
                    OrigemDoErro.De(categoria, mensagem), modelo, mensagem, detalhe, fichas));
            }
            catch { /* o log nunca pode derrubar quem o chamou */ }
        }
    }
}

/// <summary>
/// Grava em segundo plano o que a fila recebeu (descobrindo a associação pela ficha, quando o log cita uma) e apaga, uma vez por dia,
/// o que passou do prazo de guarda (<c>Logs:RetencaoDeErrosEmDias</c>, 90 por padrão).
/// </summary>
public sealed class GravadorDeErros(FilaDeErros fila, IServiceScopeFactory escopos, IConfiguration configuracao, ILogger<GravadorDeErros> log) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken parar)
    {
        var limpeza = LimparPeriodicamenteAsync(parar);
        try
        {
            await foreach (var o in fila.Leitor.ReadAllAsync(parar))
            {
                try { await GravarAsync(o, parar); }
                catch (OperationCanceledException) when (parar.IsCancellationRequested) { return; }
                catch (Exception ex) { log.LogDebug(ex, "Não foi possível gravar o log de erro"); }
            }
        }
        catch (OperationCanceledException) { }
        await limpeza;
    }

    private async Task GravarAsync(OcorrenciaDeLog o, CancellationToken ct)
    {
        using var escopo = escopos.CreateScope();
        var db = escopo.ServiceProvider.GetRequiredService<CampeonatoDbContext>();
        Guid? associacao = null;
        if (o.Fichas.Count > 0)
        {
            var ids = o.Fichas.Distinct().ToList();
            var assoc = await (from i in db.Inscricoes.AsNoTracking()
                               where ids.Contains(i.Id)
                               join t in db.Temporadas.AsNoTracking() on i.TemporadaId equals t.Id
                               join c in db.Campeonatos.AsNoTracking() on t.CampeonatoId equals c.Id
                               select c.AssociacaoId).Distinct().Take(2).ToListAsync(ct);
            if (assoc.Count == 1) associacao = assoc[0];   // fichas de associações diferentes não acontecem; na dúvida, fica sem associação
        }
        db.RegistrosDeErro.Add(new RegistroDeErro(o.Em, o.Gravidade, o.Origem, o.Modelo, o.Mensagem, o.Detalhe, associacao));
        await db.SaveChangesAsync(ct);
    }

    private async Task LimparPeriodicamenteAsync(CancellationToken parar)
    {
        var dias = Math.Max(1, configuracao.GetValue("Logs:RetencaoDeErrosEmDias", 90));
        try { await Task.Delay(TimeSpan.FromSeconds(60), parar); } catch (OperationCanceledException) { return; }
        using var relogio = new PeriodicTimer(TimeSpan.FromHours(24));
        do
        {
            try
            {
                using var escopo = escopos.CreateScope();
                var db = escopo.ServiceProvider.GetRequiredService<CampeonatoDbContext>();
                var limite = Relogio.UtcAgora.AddDays(-dias);
                var n = await db.RegistrosDeErro.Where(r => r.Em < limite).ExecuteDeleteAsync(parar);
                if (n > 0) log.LogInformation("Logs de erro: {Quantidade} registro(s) com mais de {Dias} dias apagados", n, dias);
            }
            catch (OperationCanceledException) when (parar.IsCancellationRequested) { return; }
            catch (Exception ex) { log.LogDebug(ex, "Falha ao limpar os logs de erro antigos"); }
        }
        while (await ProximoAsync(relogio, parar));
    }

    private static async Task<bool> ProximoAsync(PeriodicTimer relogio, CancellationToken parar)
    {
        try { return await relogio.WaitForNextTickAsync(parar); } catch (OperationCanceledException) { return false; }
    }
}
