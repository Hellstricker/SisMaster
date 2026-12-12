using SisMaster.WebApps.WebApi.Domain;
using SisMaster.Core.DomainObjects;

namespace SisMaster.WebApps.WebApi.Domain.Participantes;

public enum TipoPagamento
{
    /// <summary>Primeiro pagamento (taxa fixa da temporada), feito ao ter a inscrição aceita.</summary>
    Taxa,

    /// <summary>Pagamento do valor final cobrado após o fim das inscrições (abate o saldo).</summary>
    Saldo
}

public class PagamentoInscricao : Entity
{
    public Guid InscricaoId { get; private set; }
    public TipoPagamento Tipo { get; private set; }
    public decimal Valor { get; private set; }

    /// <summary>Quanto de <see cref="Valor"/> é anuidade do período (associação), e não da inscrição no torneio: não abate o valor final da ficha.</summary>
    public decimal ValorAnuidade { get; private set; }
    public DateOnly Data { get; private set; }

    /// <summary>
    /// Quanto o provedor recebeu além do que a ficha devia no momento da baixa (ex.: o link foi gerado antes de a anuidade ser paga por outra ficha).
    /// Não conta como pagamento da ficha nem como receita: é dinheiro a devolver ou compensar, até a diretoria marcar como resolvido.
    /// </summary>
    public decimal ExcedenteRecebido { get; private set; }
    public DateTime? ExcedenteResolvidoEm { get; private set; }
    public string? ExcedenteNota { get; private set; }
    public bool ExcedenteEmAberto => Ativo && ExcedenteRecebido > 0m && ExcedenteResolvidoEm is null;

    public void RegistrarExcedente(decimal valor)
    {
        if (valor <= 0m) return;
        ExcedenteRecebido = Math.Round(valor, 2, MidpointRounding.AwayFromZero);
        ExcedenteResolvidoEm = null;
        ExcedenteNota = null;
    }

    internal void ResolverExcedente(string nota)
    {
        if (ExcedenteRecebido <= 0m) throw new DomainException("Este pagamento não tem valor pago a mais");
        if (ExcedenteResolvidoEm is not null) throw new DomainException("O valor pago a mais já foi marcado como resolvido");
        Validacoes.ValidarSeVazio(nota, "Informe como o valor pago a mais foi resolvido (devolvido, compensado...)");
        Validacoes.ValidarSeVerdadeiro(nota.Trim().Length > 200, "A observação deve ter até 200 caracteres");
        ExcedenteResolvidoEm = Relogio.UtcAgora;
        ExcedenteNota = nota.Trim();
    }

    /// <summary>Pagamento estornado: continua no histórico, mas deixa de contar no total pago.</summary>
    public DateTime? EstornadoEm { get; private set; }
    public string? MotivoEstorno { get; private set; }
    public string? EstornadoPor { get; private set; }

    public bool Ativo => EstornadoEm is null;

    /// <summary>Comprovante guardado deste pagamento (opcional). Continua ligado mesmo depois de um estorno.</summary>
    public Guid? ComprovanteId { get; private set; }
    public string? ComprovanteNome { get; private set; }

    internal void AnexarComprovante(Guid comprovanteId, string nome)
    {
        ComprovanteId = comprovanteId;
        ComprovanteNome = nome;
    }

    /// <summary>Item da cobrança online que originou este lançamento (baixa automática). Nulo nos lançamentos manuais.</summary>
    public Guid? ItemDaCobrancaId { get; private set; }

    public void VincularItemDaCobranca(Guid itemId) => ItemDaCobrancaId = itemId;

    protected PagamentoInscricao() { }

    internal PagamentoInscricao(Guid inscricaoId, TipoPagamento tipo, decimal valor, DateOnly data, decimal valorAnuidade = 0m)
    {
        Validacoes.ValidarSeMenorQue(valor, 0.01m, "Valor do pagamento deve ser maior que zero");
        Validacoes.ValidarSeVerdadeiro(valorAnuidade < 0m || valorAnuidade > valor, "A anuidade não pode ser maior que o valor do pagamento");
        ValorAnuidade = valorAnuidade;
        InscricaoId = inscricaoId;
        Tipo = tipo;
        Valor = valor;
        Data = data;
    }

    internal void Estornar(string motivo, string? usuario)
    {
        if (!Ativo)
            throw new DomainException("Este pagamento já foi estornado");
        Validacoes.ValidarSeVazio(motivo, "Informe o motivo do estorno");
        EstornadoEm = Relogio.UtcAgora;
        MotivoEstorno = motivo.Trim();
        EstornadoPor = usuario;
    }
}
