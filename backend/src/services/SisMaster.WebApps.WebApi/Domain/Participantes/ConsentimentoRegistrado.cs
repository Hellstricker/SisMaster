using SisMaster.WebApps.WebApi.Domain;
using SisMaster.Core.DomainObjects;

namespace SisMaster.WebApps.WebApi.Domain.Participantes;

public enum FinalidadeDoConsentimento
{
    /// <summary>Tratamento dos dados pessoais para a inscrição e a gestão do campeonato (LGPD).</summary>
    TratamentoDeDados,

    /// <summary>Uso de imagem e dados para divulgação (separado do tratamento).</summary>
    UsoDeImagem
}

/// <summary>
/// Autorização dada por uma pessoa, com finalidade, versão do texto aceito e instante. Pode ser revogada (o registro continua: prova do que foi
/// aceito e de quando deixou de valer). Nasce junto da ficha em que a pessoa deu o aceite.
/// </summary>
public class ConsentimentoRegistrado : Entity
{
    public Guid PessoaId { get; private set; }

    /// <summary>A ficha em que o aceite foi dado (nulo nos de origem anterior ao registro).</summary>
    public Guid? InscricaoId { get; private set; }

    public FinalidadeDoConsentimento Finalidade { get; private set; }
    public string Versao { get; private set; }
    public DateTime ConcedidoEm { get; private set; }

    public DateTime? RevogadoEm { get; private set; }
    public string? MotivoDaRevogacao { get; private set; }
    public string? RevogadoPor { get; private set; }

    public bool Vigente => RevogadoEm is null;

    protected ConsentimentoRegistrado() { Versao = string.Empty; }

    public ConsentimentoRegistrado(Guid pessoaId, Guid? inscricaoId, FinalidadeDoConsentimento finalidade, string versao, DateTime concedidoEm)
    {
        PessoaId = pessoaId;
        InscricaoId = inscricaoId;
        Finalidade = finalidade;
        Versao = string.IsNullOrWhiteSpace(versao) ? "?" : versao.Trim();
        ConcedidoEm = concedidoEm;
    }

    public void Revogar(string motivo, string? por)
    {
        if (!Vigente) throw new DomainException("Esta autorização já foi revogada");
        Validacoes.ValidarSeVazio(motivo, "Informe o motivo da revogação (pedido do titular, por exemplo)");
        Validacoes.ValidarSeVerdadeiro(motivo.Trim().Length > 200, "O motivo deve ter até 200 caracteres");
        RevogadoEm = Relogio.UtcAgora;
        MotivoDaRevogacao = motivo.Trim();
        RevogadoPor = por;
    }
}
