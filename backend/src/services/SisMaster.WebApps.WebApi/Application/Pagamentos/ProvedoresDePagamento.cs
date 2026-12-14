using Microsoft.Extensions.Options;

namespace SisMaster.WebApps.WebApi.Application.Pagamentos;

/// <summary>
/// Escolhe o provedor de pagamento do ambiente (<c>Pagamentos:Provedor</c>: "Rede", "Stone" ou "Falso"; vazio = nenhum) e devolve o provedor certo
/// de uma cobrança já criada, pelo nome gravado nela. Trocar de provedor é acrescentar um adaptador aqui e mudar a configuração.
/// </summary>
public sealed class ProvedoresDePagamento(IConfiguration configuracao, IHttpClientFactory http, IOptions<OpcoesDaRede> rede, IOptions<OpcoesDaStone> stone, ILoggerFactory logs)
{
    public string? NomeAtivo => string.IsNullOrWhiteSpace(configuracao["Pagamentos:Provedor"]) ? null : configuracao["Pagamentos:Provedor"]!.Trim();

    /// <summary>O provedor configurado para novas cobranças; nulo se não houver ou se faltarem credenciais.</summary>
    public IProvedorDePagamento? Ativo()
    {
        var nome = NomeAtivo;
        if (nome is null) return null;
        var p = Obter(nome);
        return p.Configurado ? p : null;
    }

    public IProvedorDePagamento Obter(string nome) => nome.ToLowerInvariant() switch
    {
        "rede" => new ProvedorRede(http, rede, logs.CreateLogger<ProvedorRede>()),
        "stone" => new ProvedorStone(http, stone, logs.CreateLogger<ProvedorStone>()),
        "falso" => new ProvedorFalso(),
        _ => throw new InvalidOperationException($"Provedor de pagamento desconhecido: {nome}")
    };
}
