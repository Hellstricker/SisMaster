using System.Diagnostics;
using System.Text;
using System.Threading.Channels;
using Microsoft.EntityFrameworkCore;
using SisMaster.WebApps.WebApi.Data;
using SisMaster.WebApps.WebApi.Domain;
using SisMaster.WebApps.WebApi.Domain.Logs;

namespace SisMaster.WebApps.WebApi.Application.Logs;

/// <summary>Uma chamada a um provedor de pagamento à espera de ser gravada. Já limpa de segredos e dados pessoais.</summary>
public sealed record ChamadaRegistrada(DateTime Em, string Provedor, string Operacao, string Metodo, string Url, int? StatusHttp, int DuracaoEmMs,
    bool Sucesso, string Requisicao, string Resposta, Guid? AssociacaoId);

/// <summary>Fila entre o cliente HTTP (que não espera o banco) e o gravador em segundo plano.</summary>
public sealed class FilaDeChamadas
{
    private readonly Channel<ChamadaRegistrada> _canal = Channel.CreateBounded<ChamadaRegistrada>(
        new BoundedChannelOptions(500) { FullMode = BoundedChannelFullMode.DropOldest, SingleReader = true });

    public void Enfileirar(ChamadaRegistrada c) => _canal.Writer.TryWrite(c);
    public ChannelReader<ChamadaRegistrada> Leitor => _canal.Reader;
}

/// <summary>
/// Handler dos clientes HTTP da Rede e da Stone: guarda o endereço, o que foi enviado e o que o provedor respondeu, de cada chamada
/// (inclusive o pedido de token e as que falham sem resposta). Segredos e dados pessoais são trocados por marcadores antes de enfileirar,
/// e nada aqui pode atrapalhar a chamada: qualquer problema ao registrar é engolido.
/// </summary>
public sealed class RegistradorDeChamadas(string provedor, FilaDeChamadas fila, bool habilitado) : DelegatingHandler
{
    /// <summary>A associação dona da conta, informada pelo provedor em cada requisição (o cliente HTTP é compartilhado entre todas).</summary>
    public static readonly HttpRequestOptionsKey<Guid?> Associacao = new("sismaster.associacao");

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage requisicao, CancellationToken ct)
    {
        if (!habilitado) return await base.SendAsync(requisicao, ct);

        var em = Relogio.UtcAgora;
        var inicio = Stopwatch.GetTimestamp();
        var enviado = await DescreverAsync(requisicao, ct);
        requisicao.Options.TryGetValue(Associacao, out var associacao);

        HttpResponseMessage resposta;
        try { resposta = await base.SendAsync(requisicao, ct); }
        catch (Exception ex) when (!ct.IsCancellationRequested)
        {
            Registrar(requisicao, em, inicio, null, enviado, $"(sem resposta: {ex.GetType().Name} — {SanitizadorDeLog.Limpar(ex.Message)})", associacao);
            throw;
        }

        string recebido;
        try
        {
            await resposta.Content.LoadIntoBufferAsync(ct);   // o provedor continua podendo ler o corpo depois
            recebido = SanitizadorDeLog.Limpar(await resposta.Content.ReadAsStringAsync(ct));
        }
        catch (Exception) { recebido = "(não foi possível ler a resposta)"; }
        Registrar(requisicao, em, inicio, (int)resposta.StatusCode, enviado, recebido, associacao);
        return resposta;
    }

    private void Registrar(HttpRequestMessage req, DateTime em, long inicio, int? status, string enviado, string recebido, Guid? associacao)
    {
        try
        {
            var ms = (int)Stopwatch.GetElapsedTime(inicio).TotalMilliseconds;
            var url = req.RequestUri?.ToString() ?? "";
            fila.Enfileirar(new ChamadaRegistrada(em, provedor, Operacao(provedor, req.Method, req.RequestUri), req.Method.Method, url, status, ms,
                status is >= 200 and < 300, enviado, recebido, associacao));
        }
        catch { /* o registro nunca pode derrubar a chamada */ }
    }

    /// <summary>Cabeçalhos (sem o Authorization, que vira "Esquema ***") e corpo da requisição, com dados pessoais e segredos ocultos.</summary>
    private static async Task<string> DescreverAsync(HttpRequestMessage req, CancellationToken ct)
    {
        try
        {
            var t = new StringBuilder();
            foreach (var h in req.Headers)
                t.Append(h.Key).Append(": ").AppendLine(h.Key.Equals("Authorization", StringComparison.OrdinalIgnoreCase) ? $"{req.Headers.Authorization?.Scheme} ***" : string.Join(", ", h.Value));
            if (req.Content is null) return t.ToString().TrimEnd() + "\n\n(sem corpo)";
            foreach (var h in req.Content.Headers.Where(h => !h.Key.Equals("Content-Length", StringComparison.OrdinalIgnoreCase)))
                t.Append(h.Key).Append(": ").AppendLine(string.Join(", ", h.Value));
            t.AppendLine().Append(SanitizadorDeLog.Limpar(await req.Content.ReadAsStringAsync(ct)));
            return t.ToString();
        }
        catch (Exception) { return "(não foi possível ler a requisição)"; }
    }

    /// <summary>Nome da operação, pelo método e pelo caminho (Rede: /v1/create, /v1/details, /v1/cancel; Stone: /paymentlinks).</summary>
    public static string Operacao(string provedor, HttpMethod metodo, Uri? uri)
    {
        var caminho = uri?.AbsolutePath.ToLowerInvariant() ?? "";
        if (caminho.Contains("/oauth2/token")) return "Pedir token";
        if (caminho.Contains("/cancel")) return "Cancelar link";
        if (metodo == HttpMethod.Post) return "Criar link";
        if (metodo == HttpMethod.Get)
        {
            if (caminho.Contains("/details/")) return "Consultar link";
            if (provedor == "Stone") return caminho.TrimEnd('/').EndsWith("/paymentlinks", StringComparison.Ordinal) ? "Testar conexão" : "Consultar link";
        }
        return "Outra chamada";
    }
}

/// <summary>
/// Grava em segundo plano o que a fila recebeu e apaga, uma vez por dia, o que passou do prazo: chamadas com sucesso por
/// <c>Logs:RetencaoDeChamadasEmDias</c> (30) e chamadas que falharam por <c>Logs:RetencaoDeChamadasComFalhaEmDias</c> (90).
/// </summary>
public sealed class GravadorDeChamadas(FilaDeChamadas fila, IServiceScopeFactory escopos, IConfiguration configuracao, ILogger<GravadorDeChamadas> log) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken parar)
    {
        var limpeza = LimparPeriodicamenteAsync(parar);
        try
        {
            await foreach (var c in fila.Leitor.ReadAllAsync(parar))
            {
                try
                {
                    using var escopo = escopos.CreateScope();
                    var db = escopo.ServiceProvider.GetRequiredService<CampeonatoDbContext>();
                    db.RegistrosDeChamada.Add(new RegistroDeChamada(c.Em, c.Provedor, c.Operacao, c.Metodo, c.Url, c.StatusHttp, c.DuracaoEmMs, c.Sucesso, c.Requisicao, c.Resposta, c.AssociacaoId));
                    await db.SaveChangesAsync(parar);
                }
                catch (OperationCanceledException) when (parar.IsCancellationRequested) { return; }
                catch (Exception ex) { log.LogDebug(ex, "Não foi possível gravar o registro da chamada ao provedor"); }
            }
        }
        catch (OperationCanceledException) { }
        await limpeza;
    }

    private async Task LimparPeriodicamenteAsync(CancellationToken parar)
    {
        var diasComSucesso = Math.Max(1, configuracao.GetValue("Logs:RetencaoDeChamadasEmDias", 30));
        var diasComFalha = Math.Max(diasComSucesso, configuracao.GetValue("Logs:RetencaoDeChamadasComFalhaEmDias", 90));
        try { await Task.Delay(TimeSpan.FromSeconds(90), parar); } catch (OperationCanceledException) { return; }
        using var relogio = new PeriodicTimer(TimeSpan.FromHours(24));
        do
        {
            try
            {
                using var escopo = escopos.CreateScope();
                var db = escopo.ServiceProvider.GetRequiredService<CampeonatoDbContext>();
                var agora = Relogio.UtcAgora;
                var limiteSucesso = agora.AddDays(-diasComSucesso);
                var limiteFalha = agora.AddDays(-diasComFalha);
                var n = await db.RegistrosDeChamada.Where(r => (r.Sucesso && r.Em < limiteSucesso) || r.Em < limiteFalha).ExecuteDeleteAsync(parar);
                if (n > 0) log.LogInformation("Chamadas aos provedores: {Quantidade} registro(s) antigos apagados", n);
            }
            catch (OperationCanceledException) when (parar.IsCancellationRequested) { return; }
            catch (Exception ex) { log.LogDebug(ex, "Falha ao limpar os registros antigos de chamadas"); }
        }
        while (await ProximoAsync(relogio, parar));
    }

    private static async Task<bool> ProximoAsync(PeriodicTimer relogio, CancellationToken parar)
    {
        try { return await relogio.WaitForNextTickAsync(parar); } catch (OperationCanceledException) { return false; }
    }
}
