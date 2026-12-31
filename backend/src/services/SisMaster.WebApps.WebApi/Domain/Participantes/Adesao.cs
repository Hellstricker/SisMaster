using SisMaster.WebApps.WebApi.Domain;
using SisMaster.Core.DomainObjects;

namespace SisMaster.WebApps.WebApi.Domain.Participantes;

/// <summary>
/// Pedido de associação de uma pessoa em um período (a ficha "só de associação"). Nasce Pendente; a gestão aprova (aguarda a taxa ou já efetiva)
/// ou recusa com motivo. Ao efetivar, a pessoa passa a ser associada no período (<see cref="AssociacaoDoPeriodo"/>). A ficha continua dona do dinheiro: o pagamento da taxa fica nela.
/// </summary>
public class Adesao : Entity
{
    public Guid InscricaoId { get; private set; }
    public Guid PessoaId { get; private set; }
    public Guid PeriodoId { get; private set; }
    public StatusInscricaoCategoria Status { get; private set; }

    /// <summary>Verdadeiro enquanto a ficha é só de associação; vira falso quando a diretoria inclui a pessoa em uma categoria.</summary>
    public bool SemCategoria { get; private set; }

    public DateTime? RecusadaEm { get; private set; }
    public string? MotivoRecusa { get; private set; }

    protected Adesao() { }

    public Adesao(Guid inscricaoId, Guid pessoaId, Guid periodoId)
    {
        InscricaoId = inscricaoId;
        PessoaId = pessoaId;
        PeriodoId = periodoId;
        Status = StatusInscricaoCategoria.Pendente;
        SemCategoria = true;
    }

    public bool Efetivada => Status == StatusInscricaoCategoria.Efetivada;

    public void Aprovar(bool taxaPaga, bool nadaADever)
    {
        if (Status != StatusInscricaoCategoria.Pendente)
            throw new DomainException("Só é possível aprovar uma associação pendente");
        Status = taxaPaga || nadaADever ? StatusInscricaoCategoria.Efetivada : StatusInscricaoCategoria.AguardandoPagamento;
    }

    public void Recusar(string motivo)
    {
        if (Status != StatusInscricaoCategoria.Pendente)
            throw new DomainException("Só é possível recusar uma associação pendente");
        Validacoes.ValidarSeVazio(motivo, "Informe o motivo da recusa");
        MotivoRecusa = motivo.Trim();
        RecusadaEm = Relogio.UtcAgora;
        Status = StatusInscricaoCategoria.Recusada;
    }

    public void DesfazerAprovacao()
    {
        if (Status is not (StatusInscricaoCategoria.AguardandoPagamento or StatusInscricaoCategoria.Efetivada))
            throw new DomainException("Só é possível desfazer a aprovação de uma associação aprovada");
        Status = StatusInscricaoCategoria.Pendente;
    }

    public void Reabrir()
    {
        if (Status != StatusInscricaoCategoria.Recusada)
            throw new DomainException("Só é possível reabrir uma associação recusada");
        Status = StatusInscricaoCategoria.Pendente;
    }

    public void Efetivar() => Status = StatusInscricaoCategoria.Efetivada;

    public void VoltarParaAguardandoPagamento()
    {
        if (Status == StatusInscricaoCategoria.Efetivada) Status = StatusInscricaoCategoria.AguardandoPagamento;
    }

    public void DeixarDeSerSoAssociacao() => SemCategoria = false;
}
