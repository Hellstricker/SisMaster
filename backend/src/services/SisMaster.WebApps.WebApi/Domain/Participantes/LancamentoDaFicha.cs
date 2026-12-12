using SisMaster.Core.DomainObjects;

namespace SisMaster.WebApps.WebApi.Domain.Participantes;

public enum LadoDoLancamento { Debito, Credito }

public enum NaturezaDoLancamento
{
    /// <summary>Débito: total dos pedidos de categoria da cobrança final.</summary>
    Categorias,
    DescontoPorCombinacao,
    DescontoPorIndicacao,
    DescontoIndividual
}

/// <summary>
/// Linha do razão da ficha: o que se cobra (débito) e o que abate (crédito de desconto). Os pagamentos recebidos são os outros créditos
/// (<see cref="PagamentoInscricao"/>, que guarda também o estorno e o excedente). Cada geração da cobrança grava um conjunto novo; as anteriores
/// ficam como histórico e só a mais recente vale. Valor final, saldo e "pago a mais" são calculados deste razão, não guardados na ficha.
/// </summary>
public class LancamentoDaFicha : Entity
{
    public Guid InscricaoId { get; private set; }

    /// <summary>1 na primeira cobrança gerada; cada recálculo (desconto individual, nova geração) traz o número seguinte.</summary>
    public int Geracao { get; private set; }

    public LadoDoLancamento Lado { get; private set; }
    public NaturezaDoLancamento Natureza { get; private set; }
    public decimal Valor { get; private set; }
    public DateTime LancadoEm { get; private set; }

    protected LancamentoDaFicha() { }

    internal LancamentoDaFicha(Guid inscricaoId, int geracao, LadoDoLancamento lado, NaturezaDoLancamento natureza, decimal valor, DateTime lancadoEm)
    {
        Validacoes.ValidarSeMenorQue(valor, 0m, "O valor do lançamento não pode ser negativo");
        InscricaoId = inscricaoId;
        Geracao = geracao;
        Lado = lado;
        Natureza = natureza;
        Valor = valor;
        LancadoEm = lancadoEm;
    }
}
