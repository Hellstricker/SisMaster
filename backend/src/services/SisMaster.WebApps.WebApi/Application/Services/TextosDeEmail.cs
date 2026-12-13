namespace SisMaster.WebApps.WebApi.Application.Services;

/// <summary>
/// Os textos dos e-mails de inscrição num lugar só: o e-mail enviado na hora e o reenvio pela diretoria usam as mesmas frases.
/// Linguagem sem gênero ("avisaremos você") e sempre com o caminho de volta (link do site) quando há o que fazer.
/// </summary>
public static class TextosDeEmail
{
    public static string LinkMinhasInscricoes(string site) => $"{site}/minhas-inscricoes";

    public static string RodapeDaFicha(string site) => $"\n\nAcompanhe tudo em Minhas inscrições: {LinkMinhasInscricoes(site)}";

    public static string InscricaoRecebida(string onde, string? associacao, string? protocolo) =>
        $"Recebemos o seu pedido de inscrição no {onde}.\n\n" +
        (associacao is not null ? $"Associação: {associacao}\n" : string.Empty) +
        (protocolo is not null ? $"Protocolo: #{protocolo}\n\n" : "\n") +
        "A diretoria vai analisar o pedido e avisaremos você a cada mudança de situação. Nada é cobrado agora: se for aprovado, a associação envia as instruções de pagamento.";

    /// <summary>"motivos": um item por pedido recusado (categoria e motivo).</summary>
    public static string Recusada(IReadOnlyList<(string Categoria, string? Motivo)> motivos, string site)
    {
        var corpo = motivos.Count == 1
            ? $"O seu pedido em {motivos[0].Categoria} foi recusado.\n\nMotivo: {motivos[0].Motivo}"
            : $"Pedidos recusados:\n{string.Join("\n", motivos.Select(m => $"- {m.Categoria}: {m.Motivo}"))}";
        return $"{corpo}\n\nNenhum valor foi cobrado. Se quiser, faça uma nova inscrição escolhendo outra categoria: {site}/campeonatos\n" +
               "Em caso de dúvida, fale com a diretoria da associação.";
    }

    public static string AssociacaoRecusada(string? motivo) =>
        $"O seu pedido de associação foi recusado.\n\nMotivo: {motivo}\n\nNenhum valor foi cobrado. Em caso de dúvida, fale com a diretoria da associação.";

    public static string TaxaConfirmada(IReadOnlyList<string> efetivadas, bool associacaoEfetivada, string site)
    {
        var texto = efetivadas.Count > 0
            ? $"Recebemos o pagamento da taxa de inscrição. Estão efetivados: {string.Join(", ", efetivadas)}."
            : associacaoEfetivada
                ? "Recebemos o pagamento da taxa de inscrição. A sua associação nesta temporada está efetivada."
                : "Recebemos o pagamento da taxa de inscrição.";
        return $"{texto}\n\nSe houver parcelas a pagar, você vê os valores e os vencimentos em Parcelas e pagamentos: {site}/minha-conta#parcelas";
    }

    /// <summary>O que aconteceu com os outros pedidos da mesma ficha, para a aprovação não parecer o resultado de tudo.</summary>
    public static string OutrosPedidos(IReadOnlyList<string> emAnalise, IReadOnlyList<(string Categoria, string? Motivo)> recusados)
    {
        var partes = new List<string>();
        if (emAnalise.Count > 0) partes.Add($"Ainda em análise pela diretoria: {string.Join(", ", emAnalise)}.");
        if (recusados.Count > 0) partes.Add($"Não aprovado: {string.Join("; ", recusados.Select(r => $"{r.Categoria} ({r.Motivo})"))}.");
        return partes.Count == 0 ? string.Empty : " " + string.Join(" ", partes);
    }
}
