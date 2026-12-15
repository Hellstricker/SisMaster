using SisMaster.Core.Data;
using SisMaster.Core.DomainObjects;

namespace SisMaster.WebApps.WebApi.Domain.Mailing;

/// <summary>
/// Ligação de uma associação com a conta dela no Mailchimp: a chave de API (guardada <b>criptografada</b>, nunca em texto), o público
/// (audiência) que recebe os contatos e o remetente das campanhas. Uma por associação.
/// </summary>
public class ConfiguracaoDeMailing : Entity, IAggregateRoot
{
    public const int TamanhoMaximoDoNome = 100;

    public Guid AssociacaoId { get; private set; }

    /// <summary>A chave de API, protegida por <c>ProtetorDeSegredos</c>. Nunca sai da API.</summary>
    public string ChaveProtegida { get; private set; } = string.Empty;

    /// <summary>Servidor do Mailchimp da conta (o sufixo da chave, por exemplo "us14").</summary>
    public string Servidor { get; private set; } = string.Empty;

    public string? IdDoPublico { get; private set; }
    public string NomeDoRemetente { get; private set; } = string.Empty;
    public string EmailDoRemetente { get; private set; } = string.Empty;
    public DateTime AtualizadaEm { get; private set; }

    /// <summary>Quando o botão "Atualizar situação dos e-mails" foi usado pela última vez.</summary>
    public DateTime? SaidasAtualizadasEm { get; private set; }

    protected ConfiguracaoDeMailing() { }

    public void MarcarSaidasAtualizadas(DateTime agora) => SaidasAtualizadasEm = agora;

    public ConfiguracaoDeMailing(Guid associacaoId, string chaveProtegida, string servidor, string? idDoPublico, string? nomeDoRemetente, string? emailDoRemetente, DateTime agora)
    {
        AssociacaoId = associacaoId;
        Definir(chaveProtegida, servidor, idDoPublico, nomeDoRemetente, emailDoRemetente, agora);
    }

    public void Definir(string chaveProtegida, string servidor, string? idDoPublico, string? nomeDoRemetente, string? emailDoRemetente, DateTime agora)
    {
        nomeDoRemetente = nomeDoRemetente?.Trim() ?? string.Empty;
        emailDoRemetente = emailDoRemetente?.Trim().ToLowerInvariant() ?? string.Empty;
        Validacoes.ValidarSeVazio(nomeDoRemetente, "Informe o nome do remetente");
        Validacoes.ValidarSeVerdadeiro(nomeDoRemetente.Length > TamanhoMaximoDoNome, $"O nome do remetente deve ter até {TamanhoMaximoDoNome} caracteres");
        Validacoes.ValidarSeFalso(ContatoDeMailing.EmailValido(emailDoRemetente), "Informe um e-mail de remetente válido");

        ChaveProtegida = chaveProtegida;
        Servidor = servidor;
        IdDoPublico = string.IsNullOrWhiteSpace(idDoPublico) ? null : idDoPublico.Trim();
        NomeDoRemetente = nomeDoRemetente;
        EmailDoRemetente = emailDoRemetente;
        AtualizadaEm = agora;
    }
}
