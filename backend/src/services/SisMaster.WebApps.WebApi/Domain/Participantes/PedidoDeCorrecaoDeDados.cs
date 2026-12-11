using SisMaster.Core.DomainObjects;

namespace SisMaster.WebApps.WebApi.Domain.Participantes;

public enum CampoCorrigivel { Nome, Nascimento, Sexo }
public enum SituacaoDoPedidoDeCorrecao { EmAnalise, Aprovado, Recusado }

/// <summary>
/// Pedido da própria pessoa para corrigir nome, nascimento ou sexo (dados que definem a categoria e aparecem na súmula): só vale depois que a
/// diretoria aprova. Guarda o valor de antes e o pedido, em texto (nascimento em ISO, sexo pelo nome do enum).
/// </summary>
public class PedidoDeCorrecaoDeDados : Entity
{
    public Guid PessoaId { get; private set; }
    public CampoCorrigivel Campo { get; private set; }
    public string ValorAtual { get; private set; } = string.Empty;
    public string ValorNovo { get; private set; } = string.Empty;
    public string Motivo { get; private set; } = string.Empty;
    public DateTime CriadoEm { get; private set; }
    public SituacaoDoPedidoDeCorrecao Situacao { get; private set; }
    public DateTime? DecididoEm { get; private set; }
    public string? DecididoPor { get; private set; }
    public string? MotivoDaDecisao { get; private set; }

    protected PedidoDeCorrecaoDeDados() { }

    public PedidoDeCorrecaoDeDados(Guid pessoaId, CampoCorrigivel campo, string valorAtual, string valorNovo, string? motivo, DateTime agoraUtc)
    {
        Validacoes.ValidarSeVerdadeiro(!Enum.IsDefined(campo), "Escolha o que corrigir");
        Validacoes.ValidarSeVazio(valorNovo, "Informe o valor correto");
        Validacoes.ValidarSeVazio(motivo!, "Informe o motivo da correção");
        Validacoes.ValidarSeVerdadeiro(motivo!.Trim().Length > 300, "O motivo deve ter até 300 caracteres");
        Validacoes.ValidarSeVerdadeiro(valorNovo.Trim() == valorAtual, "O valor correto é igual ao atual");
        PessoaId = pessoaId;
        Campo = campo;
        ValorAtual = valorAtual;
        ValorNovo = valorNovo.Trim();
        Motivo = motivo.Trim();
        CriadoEm = agoraUtc;
        Situacao = SituacaoDoPedidoDeCorrecao.EmAnalise;
    }

    public void Aprovar(DateTime agoraUtc, string? por)
    {
        Validacoes.ValidarSeVerdadeiro(Situacao != SituacaoDoPedidoDeCorrecao.EmAnalise, "Este pedido já foi decidido");
        Situacao = SituacaoDoPedidoDeCorrecao.Aprovado;
        DecididoEm = agoraUtc;
        DecididoPor = por;
    }

    public void Recusar(DateTime agoraUtc, string? por, string? motivo)
    {
        Validacoes.ValidarSeVerdadeiro(Situacao != SituacaoDoPedidoDeCorrecao.EmAnalise, "Este pedido já foi decidido");
        Validacoes.ValidarSeVazio(motivo!, "Informe o motivo da recusa");
        Validacoes.ValidarSeVerdadeiro(motivo!.Trim().Length > 300, "O motivo deve ter até 300 caracteres");
        Situacao = SituacaoDoPedidoDeCorrecao.Recusado;
        DecididoEm = agoraUtc;
        DecididoPor = por;
        MotivoDaDecisao = motivo.Trim();
    }
}
