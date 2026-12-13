using SisMaster.Core.DomainObjects;

namespace SisMaster.WebApps.WebApi.Domain.Participantes;

public enum LadoDoLancamento { Debito, Credito }

public enum NaturezaDoLancamento
{
    /// <summary>Débito: total dos pedidos de categoria da cobrança final.</summary>
    Categorias,
    DescontoPorCombinacao,
    DescontoPorIndicacao,
    DescontoIndividual,

    // Movimento de dinheiro da ficha (geração 0: não pertencem a nenhuma geração da cobrança). Cada um liga-se ao pagamento de origem.
    /// <summary>Crédito: taxa de inscrição recebida (sem a anuidade).</summary>
    PagamentoDaTaxa,
    /// <summary>Crédito: valor recebido da cobrança final (abate o saldo).</summary>
    PagamentoDoSaldo,
    /// <summary>Crédito: anuidade do período recebida junto do pagamento. Não abate o valor final da ficha.</summary>
    PagamentoDaAnuidade,
    /// <summary>Débito: estorno de um pagamento de taxa (desfaz o crédito, que continua no histórico).</summary>
    EstornoDaTaxa,
    /// <summary>Débito: estorno de um pagamento do saldo.</summary>
    EstornoDoSaldo,
    /// <summary>Débito: estorno da anuidade paga.</summary>
    EstornoDaAnuidade
}

/// <summary>
/// Linha do razão da ficha: tudo o que move o dinheiro dela. Débitos e descontos de cada geração da cobrança final (as anteriores ficam como
/// histórico e só a mais recente vale), e os pagamentos recebidos e seus estornos (geração 0, ligados ao <see cref="PagamentoInscricao"/> de origem,
/// que segue guardando o comprovante, o excedente do provedor e os dados do estorno). Valor final, total pago, saldo e "pago a mais" são
/// calculados deste razão, não guardados na ficha.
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

    /// <summary>Pagamento que originou a linha (pagamentos e estornos). Nulo nas linhas da cobrança.</summary>
    public Guid? PagamentoId { get; private set; }

    /// <summary>Criada agora e ainda não gravada. Não vai para o banco: serve para o contexto gravá-la como nova quando a ficha já estava carregada.</summary>
    internal bool NaoGravada { get; private set; }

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
        NaoGravada = true;
    }

    /// <summary>Linha de pagamento ou de estorno: fora das gerações da cobrança (geração 0).</summary>
    internal static LancamentoDaFicha DoPagamento(Guid inscricaoId, Guid pagamentoId, LadoDoLancamento lado, NaturezaDoLancamento natureza, decimal valor, DateTime lancadoEm)
    {
        var l = new LancamentoDaFicha(inscricaoId, 0, lado, natureza, valor, lancadoEm) { PagamentoId = pagamentoId };
        return l;
    }
}
