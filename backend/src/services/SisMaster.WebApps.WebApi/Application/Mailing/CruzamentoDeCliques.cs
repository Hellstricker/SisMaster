using SisMaster.WebApps.WebApi.Domain;
using SisMaster.WebApps.WebApi.Domain.Participantes;

namespace SisMaster.WebApps.WebApi.Application.Mailing;

/// <summary>Uma ficha da pessoa no período, reduzida ao que o cruzamento precisa.</summary>
/// <param name="EnviadaEmUtc">Quando a inscrição foi enviada (UTC).</param>
/// <param name="StatusDaAdesao">Andamento do pedido só de associação; nulo se a ficha não tem adesão.</param>
/// <param name="StatusDasCategorias">Andamento de cada pedido de categoria da ficha.</param>
public sealed record FichaParaCruzar(DateTime EnviadaEmUtc, StatusInscricaoCategoria? StatusDaAdesao, IReadOnlyList<StatusInscricaoCategoria> StatusDasCategorias);

/// <param name="Codigo">Ver <see cref="CruzamentoDeCliques"/>.</param>
/// <param name="PediuEm">Quando a pessoa enviou o pedido depois do clique (UTC).</param>
/// <param name="AssociadoDesde">Início do vínculo no período, quando existe.</param>
public sealed record DepoisDoClique(string Codigo, DateTime? PediuEm, DateOnly? AssociadoDesde);

/// <summary>
/// Cruza quem clicou na campanha com o quadro do período: o que a pessoa fez depois do primeiro clique.
/// Situações: <c>Associado</c> (pediu depois do clique e hoje tem vínculo no período), <c>AguardandoPagamento</c>, <c>EmAnalise</c>,
/// <c>Recusada</c> (pediu depois do clique, e tudo foi recusado), <c>JaEraAssociado</c> (vínculo anterior ao clique e nenhum pedido depois),
/// <c>NaoSolicitou</c>.
/// </summary>
public static class CruzamentoDeCliques
{
    public const string Associado = "Associado", AguardandoPagamento = "AguardandoPagamento", EmAnalise = "EmAnalise",
        Recusada = "Recusada", JaEraAssociado = "JaEraAssociado", NaoSolicitou = "NaoSolicitou";

    public static DepoisDoClique Classificar(DateTime primeiroCliqueUtc, DateOnly? vinculoDesde, IEnumerable<FichaParaCruzar> fichas)
    {
        var depois = fichas.Where(f => f.EnviadaEmUtc >= primeiroCliqueUtc).OrderBy(f => f.EnviadaEmUtc).ToList();
        var diaDoClique = DateOnly.FromDateTime(Relogio.DeUtc(primeiroCliqueUtc));

        // quem já era associado antes do clique não entra na conta da campanha, mesmo que tenha feito outra inscrição depois
        if (vinculoDesde is not null && vinculoDesde < diaDoClique) return new DepoisDoClique(JaEraAssociado, null, vinculoDesde);

        if (depois.Count == 0)
            return vinculoDesde is null
                ? new DepoisDoClique(NaoSolicitou, null, null)
                : new DepoisDoClique(Associado, null, vinculoDesde); // virou associado depois do clique por outro caminho (ex.: diretoria)

        var pediuEm = depois[0].EnviadaEmUtc;
        if (vinculoDesde is not null) return new DepoisDoClique(Associado, pediuEm, vinculoDesde);

        var status = depois.SelectMany(f => f.StatusDasCategorias.Concat(f.StatusDaAdesao is { } a ? [a] : [])).ToList();
        if (status.Contains(StatusInscricaoCategoria.AguardandoPagamento)) return new DepoisDoClique(AguardandoPagamento, pediuEm, null);
        if (status.Contains(StatusInscricaoCategoria.Efetivada)) return new DepoisDoClique(Associado, pediuEm, null);
        if (status.Contains(StatusInscricaoCategoria.Pendente) || status.Count == 0) return new DepoisDoClique(EmAnalise, pediuEm, null);
        return new DepoisDoClique(Recusada, pediuEm, null);
    }
}
