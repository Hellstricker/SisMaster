using SisMaster.WebApps.WebApi.Domain.Associacao;

namespace SisMaster.WebApps.WebApi.Application.Services;

/// <summary>
/// Máximo de parcelas no cartão de cada tipo de cobrança. A taxa de associação (anuidade do período) tem um limite só da associação; a taxa de torneio e os
/// custos finais têm o padrão da associação, que a temporada pode ajustar. Quando uma cobrança junta mais de um tipo, vale o menor entre os que ela carrega.
/// </summary>
public static class ParcelasNoCartao
{
    public static int DaAssociacao(Associacao a) => a.PagamentoOnlineParcelasAssociacao;

    public static int DoTorneio(Associacao a, Temporada t) => t.ParcelasNoCartaoTorneio ?? a.PagamentoOnlineParcelasTorneio;

    public static int DosCustosFinais(Associacao a, Temporada t) => t.ParcelasNoCartaoCustosFinais ?? a.PagamentoOnlineParcelasCustosFinais;

    /// <summary>
    /// A taxa da ficha pode reunir anuidade e taxa de torneio; vale o menor limite entre os componentes que ela cobra de fato
    /// (quem já é associado no período, ou o torneio aberto, não paga anuidade; torneio sem taxa não cobra taxa de torneio).
    /// </summary>
    public static int DaTaxa(Associacao a, Temporada t, DevidoDaFicha devido)
    {
        var limites = new List<int>(2);
        if (devido.Anuidade > 0m) limites.Add(DaAssociacao(a));
        if (devido.Torneio > 0m) limites.Add(DoTorneio(a, t));
        return limites.Count > 0 ? limites.Min() : DoTorneio(a, t);
    }
}
