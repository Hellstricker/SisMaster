using SisMaster.Core.DomainObjects;
using SisMaster.WebApps.WebApi.Domain.Associacao;
using SisMaster.WebApps.WebApi.Domain.Participantes;

namespace SisMaster.WebApps.WebApi.Application.Services;

public sealed record CobrancaAtualDaFicha(decimal Total, decimal Desconto, decimal Final, decimal Saldo);

public sealed record CobrancaCalculadaDaFicha(decimal Total, decimal PorCombinacao, decimal PorIndicacao, decimal Individual, decimal Final);

/// <summary>
/// O que a cobrança de uma ficha seria hoje. <see cref="Motivo"/> diz por que não pode gerar/recalcular agora (nulo = pode);
/// <see cref="Muda"/> é falso quando a conta de hoje dá exatamente a cobrança que a ficha já tem.
/// </summary>
public sealed record PreviaDaCobrancaDaFicha(
    Guid InscricaoId, string Pessoa, bool JaTemCobranca, decimal Pago,
    CobrancaAtualDaFicha? Atual, CobrancaCalculadaDaFicha? Nova, bool Muda, string? Motivo);

/// <summary>
/// Gera (ou recalcula) a cobrança de UMA ficha, com a mesma conta e as mesmas travas da geração da temporada inteira:
/// inscrições desabilitadas, temporada não encerrada e valor em todas as categorias cobradas. Recalcular recusa quando
/// a ficha já pagou mais que o novo valor final. Não mexe em nenhum pagamento nem nas demais fichas.
/// </summary>
public sealed class CobrancaDaFichaServico(
    IInscricaoRepository fichas, ITemporadaRepository temporadas, IDescontoIndividualRepository descontos, Domain.Auditoria.IAuditoria auditoria)
{
    public async Task<PreviaDaCobrancaDaFicha?> PreviaAsync(Guid inscricaoId, CancellationToken ct)
    {
        var contexto = await CarregarAsync(inscricaoId, ct);
        return contexto is null ? null : Montar(contexto.Value.ficha, contexto.Value.temporada, contexto.Value.calculo, contexto.Value.erro);
    }

    /// <returns>A prévia do que foi gravado. Lança <see cref="DomainException"/> se a trava não deixa.</returns>
    public async Task<bool> GerarAsync(Guid inscricaoId, string? usuario, CancellationToken ct)
    {
        var c = await CarregarAsync(inscricaoId, ct);
        if (c is null) return false;
        var (ficha, _, calculo, erro) = c.Value;
        var previa = Montar(ficha, c.Value.temporada, calculo, erro);
        if (previa.Motivo is not null) throw new DomainException(previa.Motivo);

        var n = previa.Nova!;
        var tinha = ficha.CobrancaGerada;
        fichas.AdicionarLancamentos(ficha.GerarCobranca(n.Total, n.PorCombinacao, n.PorIndicacao, n.Individual));
        auditoria.Registrar(tinha ? "CobrancaDaFichaRecalculada" : "CobrancaDaFichaGerada", "Inscricao", ficha.Id,
            tinha ? $"Cobrança recalculada: valor final de {previa.Atual!.Final:N2} para {n.Final:N2} (por {usuario ?? "—"})"
                  : $"Cobrança gerada: valor final {n.Final:N2} (por {usuario ?? "—"})");
        await fichas.UnitOfWork.Commit();
        return true;
    }

    private async Task<(Inscricao ficha, Temporada temporada, CalculoDaCobranca.Resultado? calculo, string? erro)?> CarregarAsync(Guid inscricaoId, CancellationToken ct)
    {
        var ficha = await fichas.ObterPorIdAsync(inscricaoId, ct);
        if (ficha is null) return null;
        var temporada = await temporadas.ObterPorIdAsync(ficha.TemporadaId, ct);
        if (temporada is null) return null;
        try
        {
            temporada.ValidarPodeGerarCobranca();
            if (ficha.CategoriasCobradas.Count == 0) throw new DomainException("Esta ficha não tem categoria para cobrar");
            var todas = await fichas.ListarPorTemporadaAsync(temporada.Id, ct);
            var indicacoes = todas.Count(f => f.IndicadoPorInscricaoId == ficha.Id && f.ContaComoIndicacao);
            var individuais = await descontos.ListarPorFichasAsync([ficha.Id], ct);
            var calculo = CalculoDaCobranca.Calcular(temporada, ficha, indicacoes, individuais.GetValueOrDefault(ficha.Id) ?? []);
            return (ficha, temporada, calculo, null);
        }
        catch (DomainException ex) { return (ficha, temporada, null, ex.Message); }
    }

    private static PreviaDaCobrancaDaFicha Montar(Inscricao ficha, Temporada temporada, CalculoDaCobranca.Resultado? calculo, string? erro)
    {
        CobrancaAtualDaFicha? atual = ficha.CobrancaGerada
            ? new(ficha.ValorTotal ?? 0m, ficha.ValorDesconto ?? 0m, ficha.ValorFinal ?? 0m, ficha.Saldo ?? 0m) : null;
        if (calculo is null)
            return new(ficha.Id, ficha.Pessoa.Nome, ficha.CobrancaGerada, ficha.TotalPago, atual, null, false, erro);

        var desconto = Math.Min(calculo.PorCombinacao + calculo.PorIndicacao + calculo.Individual, calculo.Total);
        var nova = new CobrancaCalculadaDaFicha(calculo.Total, calculo.PorCombinacao, calculo.PorIndicacao, calculo.Individual, calculo.Total - desconto);
        var muda = atual is null || atual.Total != nova.Total || atual.Desconto != desconto;

        string? motivo = null;
        if (atual is not null && !muda) motivo = "A conta de hoje dá o mesmo valor: não há o que mudar";
        else if (atual is not null && ficha.TotalPago > nova.Final)
            motivo = $"Esta ficha já pagou {ficha.TotalPago:N2}, mais que o novo valor final ({nova.Final:N2}). Estorne o excesso antes de recalcular.";
        return new(ficha.Id, ficha.Pessoa.Nome, ficha.CobrancaGerada, ficha.TotalPago, atual, nova, muda, motivo);
    }
}
