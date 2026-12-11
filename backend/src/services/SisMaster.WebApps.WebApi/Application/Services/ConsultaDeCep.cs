using System.Text.Json;
using Microsoft.Extensions.Caching.Memory;

namespace SisMaster.WebApps.WebApi.Application.Services;

public sealed record EnderecoDoCep(string Cep, string? Logradouro, string? Bairro, string? Cidade, string? Uf);

/// <summary>
/// Busca de endereço por CEP no ViaCEP (gratuito, sem chave). A consulta sai do servidor: o navegador não fala com o serviço (a política de
/// segurança do site só permite a própria origem) e só o CEP digitado vai para fora, nunca dado da pessoa. Falha ou CEP inexistente = nulo:
/// o endereço continua podendo ser digitado.
/// </summary>
public class ConsultaDeCep(HttpClient http, IMemoryCache cache, ILogger<ConsultaDeCep> log)
{
    public static string? Normalizar(string? cep)
    {
        var d = new string((cep ?? string.Empty).Where(char.IsDigit).ToArray());
        return d.Length == 8 ? d : null;
    }

    public async Task<EnderecoDoCep?> ConsultarAsync(string cepNormalizado, CancellationToken ct)
    {
        if (cache.TryGetValue(cepNormalizado, out EnderecoDoCep? guardado)) return guardado;
        try
        {
            using var resposta = await http.GetAsync($"ws/{cepNormalizado}/json/", ct);
            if (!resposta.IsSuccessStatusCode) return null;
            using var doc = JsonDocument.Parse(await resposta.Content.ReadAsStringAsync(ct));
            var raiz = doc.RootElement;
            if (raiz.ValueKind != JsonValueKind.Object || raiz.TryGetProperty("erro", out _)) { cache.Set(cepNormalizado, (EnderecoDoCep?)null, TimeSpan.FromHours(1)); return null; }
            string? Texto(string nome) => raiz.TryGetProperty(nome, out var v) && v.ValueKind == JsonValueKind.String && !string.IsNullOrWhiteSpace(v.GetString()) ? v.GetString()!.Trim() : null;
            var endereco = new EnderecoDoCep(cepNormalizado, Texto("logradouro"), Texto("bairro"), Texto("localidade"), Texto("uf")?.ToUpperInvariant());
            cache.Set(cepNormalizado, endereco, TimeSpan.FromDays(1));
            return endereco;
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or JsonException)
        {
            log.LogWarning(ex, "Consulta de CEP indisponível");
            return null;
        }
    }
}
