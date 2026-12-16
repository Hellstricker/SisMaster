using SisMaster.Core.Data;
using SisMaster.Core.DomainObjects;

namespace SisMaster.WebApps.WebApi.Domain.Pagamentos;

/// <summary>
/// Conta de uma associação em um provedor de link de pagamento (Rede ou Stone): as credenciais (guardadas <b>criptografadas</b>, nunca em
/// texto) e o ambiente (simulador ou produção). Uma por associação e por provedor; trocar o provedor em uso não apaga as contas, porque os
/// links que já saíram por um provedor continuam sendo consultados com as credenciais dele.
/// </summary>
public class ContaDePagamento : Entity, IAggregateRoot
{
    public Guid AssociacaoId { get; private set; }

    /// <summary>"Rede" ou "Stone" (o mesmo nome que cada cobrança guarda).</summary>
    public string Provedor { get; private set; } = string.Empty;

    /// <summary>JSON com as credenciais, protegido por <c>ProtetorDeSegredos</c>. Nunca sai da API.</summary>
    public string CredenciaisProtegidas { get; private set; } = string.Empty;

    /// <summary>Falso = simulador do provedor (testes); verdadeiro = produção, dinheiro de verdade.</summary>
    public bool Producao { get; private set; }

    public DateTime AtualizadaEm { get; private set; }

    /// <summary>Resultado do último "Testar conexão"; nulo enquanto as credenciais atuais não foram testadas.</summary>
    public DateTime? UltimoTesteEm { get; private set; }
    public bool? UltimoTesteOk { get; private set; }
    public string? UltimoTesteErro { get; private set; }

    protected ContaDePagamento() { }

    public ContaDePagamento(Guid associacaoId, string provedor, string credenciaisProtegidas, bool producao, DateTime agora)
    {
        Validacoes.ValidarSeVazio(provedor, "Informe o provedor de pagamento");
        AssociacaoId = associacaoId;
        Provedor = provedor;
        Definir(credenciaisProtegidas, producao, agora);
    }

    /// <summary>Guarda credenciais novas. Qualquer mudança invalida o último teste de conexão.</summary>
    public void Definir(string credenciaisProtegidas, bool producao, DateTime agora)
    {
        Validacoes.ValidarSeVazio(credenciaisProtegidas, "Informe as credenciais do provedor");
        CredenciaisProtegidas = credenciaisProtegidas;
        Producao = producao;
        AtualizadaEm = agora;
        UltimoTesteEm = null;
        UltimoTesteOk = null;
        UltimoTesteErro = null;
    }

    public void RegistrarTeste(bool ok, string? erro, DateTime agora)
    {
        UltimoTesteEm = agora;
        UltimoTesteOk = ok;
        UltimoTesteErro = ok ? null : erro is { Length: > 300 } ? erro[..300] : erro;
    }
}
