using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Channels;
using Microsoft.EntityFrameworkCore;
using SisMaster.WebApps.WebApi.Data;
using SisMaster.WebApps.WebApi.Domain;
using SisMaster.WebApps.WebApi.Domain.Visitas;

namespace SisMaster.WebApps.WebApi.Application.Visitas;

/// <summary>Só as páginas públicas entram na contagem, e só pela chave daqui: o texto que o navegador manda nunca é gravado como veio.</summary>
public static partial class ClassificadorDePaginas
{
    private static readonly Dictionary<string, string> Fixas = new(StringComparer.OrdinalIgnoreCase)
    {
        ["/"] = "inicio",
        ["/campeonatos"] = "campeonatos",
        ["/noticias"] = "noticias",
        ["/a-associacao"] = "a-associacao",
        ["/contato"] = "contato",
        ["/privacidade"] = "privacidade",
        ["/termos"] = "termos",
        ["/entrar"] = "entrar",
        ["/esqueci-senha"] = "entrar",
    };

    [GeneratedRegex(@"^/campeonatos/(?<id>[0-9a-fA-F]{8}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{12})$")] private static partial Regex Campeonato();
    [GeneratedRegex(@"^/jogos/[0-9a-fA-F-]{36}$")] private static partial Regex Jogo();
    [GeneratedRegex(@"^/noticias/[0-9a-fA-F-]{36}$")] private static partial Regex Noticia();

    /// <summary>A chave da página, ou nulo se o caminho não é de uma página pública contada (área logada, lixo, endereço estranho).</summary>
    public static string? Chave(string? caminho)
    {
        if (string.IsNullOrWhiteSpace(caminho) || caminho.Length > 200) return null;
        var c = caminho.Split('?', '#')[0];
        if (c.Length > 1) c = c.TrimEnd('/');
        if (Fixas.TryGetValue(c, out var fixa)) return fixa;
        if (Campeonato().Match(c) is { Success: true } m) return "campeonato:" + m.Groups["id"].Value.ToLowerInvariant();
        if (Jogo().IsMatch(c)) return "jogos";
        if (Noticia().IsMatch(c)) return "noticias";
        return null;
    }

    public static string Rotulo(string chave) => chave switch
    {
        "inicio" => "Início",
        "campeonatos" => "Campeonatos",
        "jogos" => "Jogos (resultado e súmula)",
        "noticias" => "Notícias",
        "a-associacao" => "A associação",
        "contato" => "Contato",
        "privacidade" => "Política de privacidade",
        "termos" => "Termos de uso",
        "entrar" => "Entrar / criar conta",
        _ => chave,
    };
}

/// <summary>Robôs de busca, verificadores e ferramentas de linha de comando conhecidos não entram na conta (o número nunca fica exato).</summary>
public static partial class FiltroDeRobos
{
    [GeneratedRegex(@"bot|crawl|spider|slurp|preview|headless|lighthouse|monitor|uptime|pingdom|curl/|wget|python|java/|go-http|okhttp|facebookexternalhit|whatsapp|telegram|discord|scrapy|httpclient|axios|node-fetch|postman",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex Conhecidos();

    public static bool Robo(string? agente) => string.IsNullOrWhiteSpace(agente) || Conhecidos().IsMatch(agente);
}

/// <summary>
/// Código do visitante que só vale no dia: HMAC do dia, do endereço e do navegador com uma chave do servidor. Nada disso é guardado,
/// e sem a chave não dá para voltar ao endereço. Amanhã o mesmo visitante tem outro código, então ninguém é seguido de um dia ao outro.
/// </summary>
public sealed class CodigoDeVisitante
{
    private readonly byte[] _chave;

    public CodigoDeVisitante(IConfiguration configuracao)
    {
        var base64 = configuracao["Seguranca:ChaveDeSegredos"];
        byte[]? chave = null;
        try { if (!string.IsNullOrWhiteSpace(base64)) chave = Convert.FromBase64String(base64.Trim()); } catch (FormatException) { }
        // Sem chave configurada (ambiente de teste), usa uma aleatória da execução: os códigos só deixam de casar depois de reiniciar.
        _chave = chave is { Length: > 0 } ? chave : RandomNumberGenerator.GetBytes(32);
    }

    public string Calcular(DateTime dia, string? endereco, string? agente)
    {
        using var hmac = new HMACSHA256(_chave);
        var bruto = hmac.ComputeHash(Encoding.UTF8.GetBytes($"visitas|{dia:yyyyMMdd}|{endereco}|{agente}"));
        return Convert.ToHexString(bruto, 0, 8).ToLowerInvariant();
    }
}

public sealed record VisitaPendente(DateTime Dia, Guid AssociacaoId, string Pagina, string Codigo);

/// <summary>Fila entre o endpoint (que responde na hora) e o gravador em segundo plano. Se encher, descarta: contar visita nunca derruba o site.</summary>
public sealed class FilaDeVisitas
{
    private readonly Channel<VisitaPendente> _canal = Channel.CreateBounded<VisitaPendente>(
        new BoundedChannelOptions(5000) { FullMode = BoundedChannelFullMode.DropWrite, SingleReader = true });

    public bool Enfileirar(VisitaPendente v) => _canal.Writer.TryWrite(v);
    public ChannelReader<VisitaPendente> Leitor => _canal.Reader;
}

/// <summary>Grava as visitas em lotes e, uma vez por dia, apaga as com mais de <c>Visitas:RetencaoEmMeses</c> meses (24 por padrão).</summary>
public sealed class GravadorDeVisitas(FilaDeVisitas fila, IServiceScopeFactory escopos, IConfiguration configuracao, ILogger<GravadorDeVisitas> log) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken parar)
    {
        var limpeza = LimparPeriodicamenteAsync(parar);
        var lote = new List<VisitaPendente>();
        try
        {
            while (await fila.Leitor.WaitToReadAsync(parar))
            {
                lote.Clear();
                while (lote.Count < 200 && fila.Leitor.TryRead(out var v)) lote.Add(v);
                if (lote.Count == 0) continue;
                try
                {
                    using var escopo = escopos.CreateScope();
                    var db = escopo.ServiceProvider.GetRequiredService<CampeonatoDbContext>();
                    db.VisitasAoSite.AddRange(lote.Select(v => new VisitaAoSite(v.Dia, v.AssociacaoId, v.Pagina, v.Codigo)));
                    await db.SaveChangesAsync(parar);
                }
                catch (OperationCanceledException) when (parar.IsCancellationRequested) { break; }
                catch (Exception ex) { log.LogDebug(ex, "Não foi possível gravar um lote de visitas"); }
                await Task.Delay(TimeSpan.FromSeconds(2), parar);   // agrupa o que chegar nesse meio tempo
            }
        }
        catch (OperationCanceledException) { }
        await limpeza;
    }

    private async Task LimparPeriodicamenteAsync(CancellationToken parar)
    {
        var meses = Math.Max(1, configuracao.GetValue("Visitas:RetencaoEmMeses", 24));
        try { await Task.Delay(TimeSpan.FromSeconds(90), parar); } catch (OperationCanceledException) { return; }
        using var relogio = new PeriodicTimer(TimeSpan.FromHours(24));
        do
        {
            try
            {
                using var escopo = escopos.CreateScope();
                var db = escopo.ServiceProvider.GetRequiredService<CampeonatoDbContext>();
                var limite = Relogio.Hoje.AddMonths(-meses).ToDateTime(TimeOnly.MinValue);
                var n = await db.VisitasAoSite.Where(v => v.Dia < limite).ExecuteDeleteAsync(parar);
                if (n > 0) log.LogInformation("Visitas ao site: {Quantidade} registro(s) com mais de {Meses} meses apagados", n, meses);
            }
            catch (OperationCanceledException) when (parar.IsCancellationRequested) { return; }
            catch (Exception ex) { log.LogDebug(ex, "Falha ao limpar as visitas antigas"); }
        }
        while (await ProximoAsync(relogio, parar));
    }

    private static async Task<bool> ProximoAsync(PeriodicTimer relogio, CancellationToken parar)
    {
        try { return await relogio.WaitForNextTickAsync(parar); } catch (OperationCanceledException) { return false; }
    }
}
