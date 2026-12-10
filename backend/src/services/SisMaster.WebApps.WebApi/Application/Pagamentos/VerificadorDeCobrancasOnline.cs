using SisMaster.WebApps.WebApi.Application.Services;

namespace SisMaster.WebApps.WebApi.Application.Pagamentos;

/// <summary>
/// Consulta, de tempos em tempos, os links de pagamento que ainda esperam o provedor (a Rede não avisa o pagamento). Quando o provedor
/// confirma, o serviço dá baixa. Cada link guarda a hora da próxima consulta, então reiniciar o servidor não perde nenhum.
/// </summary>
public sealed class VerificadorDeCobrancasOnline(IServiceScopeFactory escopos, IConfiguration configuracao, ILogger<VerificadorDeCobrancasOnline> log) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken parar)
    {
        if (!configuracao.GetValue("Pagamentos:VerificadorHabilitado", true)) return;
        var segundos = Math.Max(5, configuracao.GetValue("Pagamentos:VerificadorIntervaloEmSegundos", 30));

        // Dá tempo de a API subir e aplicar as migrations antes da primeira consulta.
        try { await Task.Delay(TimeSpan.FromSeconds(20), parar); } catch (OperationCanceledException) { return; }

        using var relogio = new PeriodicTimer(TimeSpan.FromSeconds(segundos));
        do
        {
            try
            {
                using var escopo = escopos.CreateScope();
                await escopo.ServiceProvider.GetRequiredService<CobrancasOnlineServico>().VerificarPendentesAsync(parar);
            }
            catch (OperationCanceledException) when (parar.IsCancellationRequested) { return; }
            catch (Exception ex) { log.LogError(ex, "Falha no verificador de cobranças online"); }
        }
        while (await ProximoAsync(relogio, parar));
    }

    private static async Task<bool> ProximoAsync(PeriodicTimer relogio, CancellationToken parar)
    {
        try { return await relogio.WaitForNextTickAsync(parar); } catch (OperationCanceledException) { return false; }
    }
}
