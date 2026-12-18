using System.Collections.Concurrent;
using SisMaster.WebApps.WebApi.Domain.Pagamentos;

namespace SisMaster.WebApps.WebApi.Application.Pagamentos;

/// <summary>
/// Provedor de mentira para desenvolvimento e testes: guarda os links na memória e deixa o teste "pagar", recusar, estornar ou cancelar.
/// Nunca é o provedor de produção (só os ambientes de dev e de teste ligam o "Falso", por Pagamentos:Provedor).
/// </summary>
public sealed class ProvedorFalso : IProvedorDePagamento
{
    private sealed record Registro(PedidoDeLink Pedido, StatusDaCobranca Status, DateTime? PagaEmUtc);

    // Estático: o provedor é criado a cada requisição, mas os links precisam sobreviver entre elas.
    private static readonly ConcurrentDictionary<string, Registro> Links = new();

    public const string MarcadorDeFalha = "#falha-no-link";

    public string Nome => "Falso";
    public bool Producao => false;
    public int ValidadeMaximaEmDias => 15;
    public int ParcelasMaximas => 12;
    public bool Configurado => true;

    public Task TestarConexaoAsync(CancellationToken ct) => Task.CompletedTask;

    public Task<LinkCriado> CriarLinkAsync(PedidoDeLink pedido, CancellationToken ct)
    {
        if (pedido.Valor <= 0m) throw new ProvedorDePagamentoException("Valor inválido");
        // Só para testes: uma descrição com este marcador simula o provedor recusando a criação do link (ex.: campeonato "Torneio #falha-no-link").
        if (pedido.Descricao.Contains(MarcadorDeFalha, StringComparison.OrdinalIgnoreCase)) throw new ProvedorDePagamentoException("Falha simulada pelo provedor de teste");
        var id = Guid.NewGuid().ToString();
        Links[id] = new Registro(pedido, StatusDaCobranca.Criada, null);
        return Task.FromResult(new LinkCriado(id, $"https://pagamento.falso.local/pagar/{id}"));
    }

    public Task<SituacaoDoLink> ConsultarAsync(string idExterno, CancellationToken ct)
    {
        if (!Links.TryGetValue(idExterno, out var r)) throw new ProvedorDePagamentoException("Link não encontrado no provedor", null, 404);
        return Task.FromResult(new SituacaoDoLink(r.Status, r.PagaEmUtc, $"{{\"falso\":true,\"status\":\"{r.Status}\"}}"));
    }

    public Task CancelarAsync(string idExterno, CancellationToken ct)
    {
        if (!Links.TryGetValue(idExterno, out var r)) throw new ProvedorDePagamentoException("Link não encontrado no provedor", null, 404);
        if (r.Status == StatusDaCobranca.Paga) throw new ProvedorDePagamentoException("Link já pago não pode ser cancelado");
        Links[idExterno] = r with { Status = StatusDaCobranca.Cancelada };
        return Task.CompletedTask;
    }

    // ---- só para testes: simula o que a pessoa faz na página do provedor

    public static void Pagar(string idExterno, DateTime? quandoUtc = null) => Trocar(idExterno, StatusDaCobranca.Paga, quandoUtc ?? DateTime.UtcNow);
    public static void Rejeitar(string idExterno) => Trocar(idExterno, StatusDaCobranca.Rejeitada, null);
    public static void Estornar(string idExterno) => Trocar(idExterno, StatusDaCobranca.Estornada, null);

    private static void Trocar(string idExterno, StatusDaCobranca status, DateTime? pagaEm)
    {
        if (!Links.TryGetValue(idExterno, out var r)) throw new InvalidOperationException("Link não existe no provedor falso");
        Links[idExterno] = r with { Status = status, PagaEmUtc = pagaEm ?? r.PagaEmUtc };
    }

    public static PedidoDeLink? PedidoDe(string idExterno) => Links.TryGetValue(idExterno, out var r) ? r.Pedido : null;
}
