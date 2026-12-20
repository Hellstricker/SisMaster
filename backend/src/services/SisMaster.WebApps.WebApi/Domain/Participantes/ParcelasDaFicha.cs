using SisMaster.WebApps.WebApi.Domain.Associacao;

namespace SisMaster.WebApps.WebApi.Domain.Participantes;

public enum SituacaoDaParcela { Paga, Parcial, AVencer, Atrasada }

public sealed record ParcelaDaFicha(int Numero, DateOnly Vencimento, decimal Valor, decimal Pago, SituacaoDaParcela Situacao, int DiasEmAtraso);

/// <summary>
/// Parcelas da cobrança final de uma ficha, calculadas a partir do plano da ficha (se tiver um próprio) ou do da temporada (não ficam guardadas, então
/// acompanham descontos e recálculos). O que se parcela é o valor final menos a taxa de inscrição (a taxa é paga à vista
/// e abatida). O que a pessoa já pagou do saldo quita as parcelas em ordem: pagar adiantado quita as seguintes.
/// </summary>
public static class ParcelasDaFicha
{
    public static IReadOnlyList<ParcelaDaFicha> Calcular(Temporada temporada, Inscricao ficha, DateOnly hoje)
    {
        if (!ficha.CobrancaGerada) return [];
        var individual = ficha.TemPlanoIndividual;
        if (!individual && !temporada.TemPlanoDePagamento) return [];

        var taxa = temporada.TaxaInscricao ?? 0m;
        var baseParcelavel = Math.Max(0m, (ficha.ValorFinal ?? 0m) - taxa);
        if (baseParcelavel <= 0m) return [];

        var n = individual ? ficha.PlanoNumeroParcelas!.Value : temporada.PlanoNumeroParcelas!.Value;
        var primeira = individual ? ficha.PlanoPrimeiraParcela!.Value : temporada.PlanoPrimeiraParcela!.Value;
        var dia = individual ? ficha.PlanoDiaVencimento!.Value : temporada.PlanoDiaVencimento!.Value;

        var valorBase = Math.Round(baseParcelavel / n, 2, MidpointRounding.ToZero);
        var restante = ficha.Pagamentos.Where(p => p.Ativo && p.Tipo == TipoPagamento.Saldo).Sum(p => p.Valor);
        var lista = new List<ParcelaDaFicha>(n);
        for (var k = 0; k < n; k++)
        {
            // A última parcela leva a diferença do arredondamento, para a soma fechar no valor exato.
            var valor = k == n - 1 ? baseParcelavel - valorBase * (n - 1) : valorBase;
            var mes = primeira.AddMonths(k);
            var vencimento = new DateOnly(mes.Year, mes.Month, dia);
            var pago = Math.Min(valor, restante);
            restante -= pago;
            var situacao = pago >= valor ? SituacaoDaParcela.Paga
                : vencimento < hoje ? SituacaoDaParcela.Atrasada
                : pago > 0m ? SituacaoDaParcela.Parcial
                : SituacaoDaParcela.AVencer;
            var dias = situacao == SituacaoDaParcela.Atrasada ? hoje.DayNumber - vencimento.DayNumber : 0;
            lista.Add(new ParcelaDaFicha(k + 1, vencimento, valor, pago, situacao, dias));
        }
        return lista;
    }
}
