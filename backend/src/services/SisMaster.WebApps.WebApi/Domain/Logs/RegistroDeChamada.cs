using SisMaster.Core.DomainObjects;

namespace SisMaster.WebApps.WebApi.Domain.Logs;

/// <summary>
/// Uma chamada do sistema à API de um provedor de pagamento (Rede ou Stone): o endereço, o que foi enviado e o que o provedor respondeu.
/// Gravada já sem segredos (Client Secret, token, Authorization) nem dados pessoais. Guardada por um tempo limitado e apagada sozinha.
/// Só leitura pela tela de logs.
/// </summary>
public class RegistroDeChamada : Entity
{
    public const int LimiteDoTexto = 4000;

    public DateTime Em { get; private set; }
    public string Provedor { get; private set; } = string.Empty;
    public string Operacao { get; private set; } = string.Empty;
    public string Metodo { get; private set; } = string.Empty;
    public string Url { get; private set; } = string.Empty;

    /// <summary>Código HTTP da resposta; nulo quando não houve resposta (falha de rede, tempo esgotado).</summary>
    public int? StatusHttp { get; private set; }

    public int DuracaoEmMs { get; private set; }
    public bool Sucesso { get; private set; }
    public string Requisicao { get; private set; } = string.Empty;
    public string Resposta { get; private set; } = string.Empty;
    public Guid? AssociacaoId { get; private set; }

    protected RegistroDeChamada() { }

    public RegistroDeChamada(DateTime em, string provedor, string operacao, string metodo, string url, int? statusHttp, int duracaoEmMs,
        bool sucesso, string requisicao, string resposta, Guid? associacaoId)
    {
        Em = em;
        Provedor = provedor;
        Operacao = operacao;
        Metodo = metodo;
        Url = Cortar(url, 500)!;
        StatusHttp = statusHttp;
        DuracaoEmMs = duracaoEmMs;
        Sucesso = sucesso;
        Requisicao = Cortar(requisicao, LimiteDoTexto)!;
        Resposta = Cortar(resposta, LimiteDoTexto)!;
        AssociacaoId = associacaoId;
    }

    private static string? Cortar(string? texto, int max) => texto is null ? null : texto.Length > max ? texto[..max] + (max >= LimiteDoTexto ? " …[cortado]" : "") : texto;
}
