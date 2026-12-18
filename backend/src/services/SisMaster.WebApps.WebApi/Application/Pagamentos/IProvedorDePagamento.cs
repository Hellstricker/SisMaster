using SisMaster.WebApps.WebApi.Domain.Pagamentos;

namespace SisMaster.WebApps.WebApi.Application.Pagamentos;

/// <summary>O que o sistema pede ao provedor para criar um link. Valor fixo, em reais; a data é só o dia (hora local da associação).</summary>
public sealed record PedidoDeLink(decimal Valor, DateOnly ExpiraEm, int Parcelas, FormasDePagamento Formas, string Descricao, string? Observacao, string CriadoPor);

public sealed record LinkCriado(string IdExterno, string Url);

/// <summary>A situação do link no provedor, já traduzida para os status do sistema.</summary>
public sealed record SituacaoDoLink(StatusDaCobranca Status, DateTime? PagaEmUtc, string? DetalheBruto);

/// <summary>
/// Contrato único com qualquer provedor de link de pagamento. O restante do sistema só conhece este contrato e os status normalizados:
/// trocar de provedor é escrever um adaptador novo e escolher o nome na configuração da associação. Tudo o que difere por provedor (validade máxima,
/// parcelas, formas, formato do identificador) fica dentro do adaptador.
/// </summary>
public interface IProvedorDePagamento
{
    /// <summary>Nome gravado na cobrança, para consultar depois no provedor certo mesmo que a configuração mude.</summary>
    string Nome { get; }

    /// <summary>Maior validade (em dias) que o provedor aceita para um link.</summary>
    int ValidadeMaximaEmDias { get; }

    /// <summary>Maior número de parcelas no cartão que o provedor aceita.</summary>
    int ParcelasMaximas { get; }

    /// <summary>O provedor está configurado (credenciais presentes) e pode ser usado.</summary>
    bool Configurado { get; }

    /// <summary>Está no ambiente de produção (dinheiro de verdade). Falso: simulador. Cada cobrança guarda o ambiente em que nasceu.</summary>
    bool Producao { get; }

    /// <summary>Confere se as credenciais são aceitas pelo provedor, sem criar nada. Falha com <see cref="ProvedorDePagamentoException"/>.</summary>
    Task TestarConexaoAsync(CancellationToken ct);

    Task<LinkCriado> CriarLinkAsync(PedidoDeLink pedido, CancellationToken ct);

    Task<SituacaoDoLink> ConsultarAsync(string idExterno, CancellationToken ct);

    /// <summary>Cancela um link ainda não pago.</summary>
    Task CancelarAsync(string idExterno, CancellationToken ct);
}

/// <summary>Traduz uma falha de rede para uma frase que a diretoria entende (o detalhe técnico fica no log).</summary>
public static class FalhaDeRede
{
    public static string Mensagem(string provedor, Exception ex)
    {
        var interna = ex;
        while (interna.InnerException is not null) interna = interna.InnerException;
        return (ex, interna) switch
        {
            (_, System.Security.Authentication.AuthenticationException) => $"Não foi possível abrir uma conexão segura com a {provedor} (certificado ou TLS).",
            (_, System.Net.Sockets.SocketException s) when s.SocketErrorCode is System.Net.Sockets.SocketError.HostNotFound or System.Net.Sockets.SocketError.TryAgain
                => $"O servidor não encontrou o endereço da {provedor} (DNS).",
            (_, System.Net.Sockets.SocketException) => $"Não foi possível conectar à {provedor} (conexão recusada ou bloqueada).",
            (TaskCanceledException, _) => $"A {provedor} não respondeu a tempo. Tente de novo em instantes.",
            _ => $"Não foi possível falar com a {provedor} agora. Tente de novo em instantes."
        };
    }
}

/// <summary>O provedor recusou ou falhou: a mensagem é segura para mostrar à diretoria.</summary>
/// <param name="status">Código HTTP do provedor, quando o erro veio de uma resposta dele (404 = o provedor não conhece o link).</param>
public sealed class ProvedorDePagamentoException(string mensagem, Exception? interna = null, int? status = null) : Exception(mensagem, interna)
{
    public int? Status { get; } = status;
}
