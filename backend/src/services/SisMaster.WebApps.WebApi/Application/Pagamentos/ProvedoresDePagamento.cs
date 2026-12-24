using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using SisMaster.Core.DomainObjects;
using SisMaster.WebApps.WebApi.Application.Mailing;
using SisMaster.WebApps.WebApi.Data;

namespace SisMaster.WebApps.WebApi.Application.Pagamentos;

/// <summary>Credenciais da conta da associação na Rede. O PV (número de filiação) não é segredo, mas viaja junto.</summary>
public sealed record CredenciaisDaRede(string? ClientId, string? ClientSecret, string? Pv);

/// <summary>Credenciais da conta da associação na Asaas. O token do webhook é gerado pelo sistema e conferido no header <c>asaas-access-token</c> de cada aviso.</summary>
public sealed record CredenciaisDaAsaas(string? ChaveDeApi, string? TokenDoWebhook);

/// <summary>Credenciais da conta da associação na Stone. O texto na fatura do cartão (até 13 caracteres) não é segredo.</summary>
public sealed record CredenciaisDaStone(string? ChaveSecreta, string? DescritorNaFatura);

/// <summary>
/// Entrega o provedor de pagamento de cada associação. Cada associação tem a própria conta (Rede ou Stone), com credenciais criptografadas
/// no banco, e escolhe qual provedor gera os novos links. Uma cobrança já criada volta ao provedor que a criou, com as credenciais da conta
/// dela, mesmo que a associação troque de provedor depois. O provedor "Falso" (links de mentira) só existe quando o ambiente de dev ou de
/// teste o liga em <c>Pagamentos:Provedor</c>, para as associações que ainda não escolheram um provedor.
/// </summary>
public sealed class ProvedoresDePagamento(IConfiguration configuracao, IHttpClientFactory http, ILoggerFactory logs, CampeonatoDbContext db, ProtetorDeSegredos protetor)
{
    public const string Rede = "Rede";
    public const string Stone = "Stone";
    public const string Asaas = "Asaas";
    public const string Falso = "Falso";

    /// <summary>Os provedores que uma associação pode escolher.</summary>
    public static readonly IReadOnlyList<string> Disponiveis = [Rede, Stone, Asaas];

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    /// <summary>Contexto do segredo: a conta de uma associação num provedor (o mesmo para simulador e produção, para as contas já guardadas continuarem abrindo). Um segredo copiado para outra associação ou outro provedor não abre.</summary>
    public static string Contexto(Guid associacaoId, string provedor) => $"pagamento:{associacaoId}:{provedor.ToLowerInvariant()}";

    /// <summary>Ambiente de dev ou de teste com os links de mentira ligados (<c>Pagamentos:Provedor=Falso</c>).</summary>
    public bool FalsoDoAmbiente => string.Equals(configuracao["Pagamentos:Provedor"]?.Trim(), Falso, StringComparison.OrdinalIgnoreCase);

    public static string? NomeCanonico(string? nome) => Disponiveis.FirstOrDefault(p => string.Equals(p, nome?.Trim(), StringComparison.OrdinalIgnoreCase));

    /// <summary>O provedor que gera os novos links da associação; nulo se ela não escolheu um, se faltam credenciais ou se não consegue abri-las.</summary>
    public async Task<IProvedorDePagamento?> AtivoAsync(Guid associacaoId, CancellationToken ct)
    {
        var assoc = await db.Associacoes.AsNoTracking().Where(a => a.Id == associacaoId).Select(a => new { a.PagamentoOnlineProvedor, a.PagamentoOnlineProducao }).FirstOrDefaultAsync(ct);
        var escolhido = assoc?.PagamentoOnlineProvedor;
        if (escolhido is null || string.Equals(escolhido, Falso, StringComparison.OrdinalIgnoreCase)) return FalsoDoAmbiente ? new ProvedorFalso() : null;
        try
        {
            var p = await MontarDaContaAsync(associacaoId, escolhido, assoc!.PagamentoOnlineProducao, ct);
            return p is { Configurado: true } ? p : null;
        }
        catch (DomainException) { return null; }   // chave de proteção do servidor mudou ou não existe: sem provedor até regravar as credenciais
    }

    /// <summary>O provedor com que uma cobrança foi criada, com as credenciais da conta da associação dela.</summary>
    public async Task<IProvedorDePagamento> ObterAsync(Guid associacaoId, string provedor, bool producao, CancellationToken ct)
    {
        if (string.Equals(provedor, Falso, StringComparison.OrdinalIgnoreCase)) return new ProvedorFalso();
        try
        {
            return await MontarDaContaAsync(associacaoId, provedor, producao, ct)
                ?? throw new ProvedorDePagamentoException($"A conta da {provedor} ({(producao ? "produção" : "simulador")}) desta associação não está mais configurada: salve as credenciais de novo para continuar acompanhando os links.");
        }
        catch (DomainException ex) { throw new ProvedorDePagamentoException(ex.Message); }
    }

    /// <summary>Monta o provedor com as credenciais guardadas da associação naquele ambiente (nulo se ela não tem conta nele).</summary>
    public async Task<IProvedorDePagamento?> MontarDaContaAsync(Guid associacaoId, string provedor, bool producao, CancellationToken ct)
    {
        var conta = await db.ContasDePagamento.AsNoTracking().FirstOrDefaultAsync(c => c.AssociacaoId == associacaoId && c.Provedor == provedor && c.Producao == producao, ct);
        if (conta is null) return null;
        var texto = protetor.Revelar(conta.CredenciaisProtegidas, Contexto(associacaoId, provedor));
        return Montar(provedor, texto, conta.Producao, associacaoId);
    }

    /// <summary>Monta o adaptador a partir do JSON das credenciais e do ambiente (simulador ou produção). A associação, quando informada, identifica de quem são as chamadas no registro dos logs.</summary>
    public IProvedorDePagamento Montar(string provedor, string credenciaisEmJson, bool producao, Guid? associacaoId = null)
    {
        switch (NomeCanonico(provedor))
        {
            case Rede:
                var r = JsonSerializer.Deserialize<CredenciaisDaRede>(credenciaisEmJson, Json) ?? new CredenciaisDaRede(null, null, null);
                var opcoesDaRede = new OpcoesDaRede { ClientId = r.ClientId, ClientSecret = r.ClientSecret, CompanyNumber = r.Pv };
                if (producao) { opcoesDaRede.BaseUrl = OpcoesDaRede.BaseUrlDeProducao; opcoesDaRede.TokenUrl = OpcoesDaRede.TokenUrlDeProducao; }
                return new ProvedorRede(http, Options.Create(opcoesDaRede), logs.CreateLogger<ProvedorRede>()) { AssociacaoId = associacaoId };
            case Stone:
                var s = JsonSerializer.Deserialize<CredenciaisDaStone>(credenciaisEmJson, Json) ?? new CredenciaisDaStone(null, null);
                var opcoesDaStone = new OpcoesDaStone { ChaveSecreta = s.ChaveSecreta, DescritorNaFatura = s.DescritorNaFatura, BaseUrl = producao ? OpcoesDaStone.BaseUrlDeProducao : OpcoesDaStone.BaseUrlDoSimulador };
                return new ProvedorStone(http, Options.Create(opcoesDaStone), logs.CreateLogger<ProvedorStone>()) { AssociacaoId = associacaoId };
            case Asaas:
                var a = JsonSerializer.Deserialize<CredenciaisDaAsaas>(credenciaisEmJson, Json) ?? new CredenciaisDaAsaas(null, null);
                var opcoesDaAsaas = new OpcoesDaAsaas { ChaveDeApi = a.ChaveDeApi, BaseUrl = producao ? OpcoesDaAsaas.BaseUrlDeProducao : OpcoesDaAsaas.BaseUrlDoSandbox };
                return new ProvedorAsaas(http, Options.Create(opcoesDaAsaas), logs.CreateLogger<ProvedorAsaas>()) { AssociacaoId = associacaoId };
            default:
                throw new DomainException($"Provedor de pagamento desconhecido: {provedor}");
        }
    }

    public static string Serializar(CredenciaisDaRede c) => JsonSerializer.Serialize(c, Json);
    public static string Serializar(CredenciaisDaStone c) => JsonSerializer.Serialize(c, Json);
    public static string Serializar(CredenciaisDaAsaas c) => JsonSerializer.Serialize(c, Json);
    public static CredenciaisDaAsaas? LerDaAsaas(string json) => JsonSerializer.Deserialize<CredenciaisDaAsaas>(json, Json);
    public static CredenciaisDaRede? LerDaRede(string json) => JsonSerializer.Deserialize<CredenciaisDaRede>(json, Json);
    public static CredenciaisDaStone? LerDaStone(string json) => JsonSerializer.Deserialize<CredenciaisDaStone>(json, Json);
}
