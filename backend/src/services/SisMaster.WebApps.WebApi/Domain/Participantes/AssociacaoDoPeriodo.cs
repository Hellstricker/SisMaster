using SisMaster.Core.DomainObjects;

namespace SisMaster.WebApps.WebApi.Domain.Participantes;

public enum StatusDaAssociacao
{
    Pendente,
    AguardandoPagamento,
    Efetivada,
    Recusada
}

public enum OrigemDaAssociacao
{
    /// <summary>A pessoa pediu só a associação (sem campeonato).</summary>
    PedidoDireto,

    /// <summary>A associação nasceu da inscrição em campeonato para associados.</summary>
    Inscricao
}

/// <summary>
/// A associação de uma pessoa em um período (uma por pessoa e período): o cadastro central da opção "associação do período".
/// Nesta etapa ela é uma cópia mantida em dia a partir das fichas (ver <c>SincronizacaoDeVinculos</c>); nas próximas passa a ser a fonte
/// do pedido, da aprovação e da cobrança da anuidade, e a Adesão e o Vínculo deixam de existir.
/// </summary>
public class AssociacaoDoPeriodo : Entity
{
    public Guid PessoaId { get; private set; }
    public Guid PeriodoId { get; private set; }
    public StatusDaAssociacao Status { get; private set; }
    public OrigemDaAssociacao Origem { get; private set; }

    /// <summary>Desde quando é associada: o primeiro pagamento de taxa, ou o dia em que se efetivou. Vazio enquanto não efetivada.</summary>
    public DateOnly? Desde { get; private set; }

    public string? MotivoRecusa { get; private set; }
    public DateTime CriadaEm { get; private set; }

    protected AssociacaoDoPeriodo() { }

    public AssociacaoDoPeriodo(Guid pessoaId, Guid periodoId, StatusDaAssociacao status, OrigemDaAssociacao origem, DateOnly? desde, string? motivoRecusa)
    {
        PessoaId = pessoaId;
        PeriodoId = periodoId;
        CriadaEm = Relogio.UtcAgora;
        Atualizar(status, origem, desde, motivoRecusa);
    }

    /// <summary>Devolve verdadeiro se algo mudou.</summary>
    public bool Atualizar(StatusDaAssociacao status, OrigemDaAssociacao origem, DateOnly? desde, string? motivoRecusa)
    {
        var motivo = status == StatusDaAssociacao.Recusada ? motivoRecusa : null;
        var data = status == StatusDaAssociacao.Efetivada ? Desde ?? desde : null;
        if (Status == status && Origem == origem && Desde == data && MotivoRecusa == motivo && CriadaEm != default) return false;
        Status = status;
        Origem = origem;
        Desde = data;
        MotivoRecusa = motivo;
        return true;
    }
}
