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
/// Autorização dada por uma pessoa, com finalidade, versão do texto aceito e instante. Vale para o período da ficha em que foi dada e não é
/// revogável: é a prova do que foi aceito e de quando. Em um período novo, a pessoa dá o aceite de novo ao se inscrever. Nasce junto da ficha.
/// </summary>
public class ConsentimentoRegistrado : Entity
{
    public Guid PessoaId { get; private set; }

    /// <summary>O período para o qual o aceite vale (o da temporada da ficha).</summary>
    public Guid PeriodoId { get; private set; }

    /// <summary>A ficha em que o aceite foi dado.</summary>
    public Guid? InscricaoId { get; private set; }

    public FinalidadeDoConsentimento Finalidade { get; private set; }
    public string Versao { get; private set; }
    public DateTime ConcedidoEm { get; private set; }

    protected ConsentimentoRegistrado() { Versao = string.Empty; }

    /// <summary>A ficha em que o aceite foi dado deixou de existir (conversão da ficha "só associação"): o aceite continua valendo para a pessoa e o período.</summary>
    internal void DesligarDaFicha() => InscricaoId = null;

    public ConsentimentoRegistrado(Guid pessoaId, Guid periodoId, Guid? inscricaoId, FinalidadeDoConsentimento finalidade, string versao, DateTime concedidoEm)
    {
        PessoaId = pessoaId;
        PeriodoId = periodoId;
        InscricaoId = inscricaoId;
        Finalidade = finalidade;
        Versao = string.IsNullOrWhiteSpace(versao) ? "?" : versao.Trim();
        ConcedidoEm = concedidoEm;
    }
}
