using Microsoft.EntityFrameworkCore;
using SisMaster.Core.DomainObjects;
using SisMaster.WebApps.WebApi.Data;
using SisMaster.WebApps.WebApi.Domain.Associacao;

namespace SisMaster.WebApps.WebApi.Application.Services;

/// <summary>Períodos da associação: o ano dela (datas livres, padrão 1º de janeiro a 31 de dezembro), sem sobreposição entre si.</summary>
public class PeriodosServico(CampeonatoDbContext contexto)
{
    public async Task<IReadOnlyList<object>> ListarAsync(Guid associacaoId, CancellationToken ct)
    {
        var hoje = RelogioLocal.Hoje;
        var periodos = await contexto.PeriodosDaAssociacao.AsNoTracking().Where(p => p.AssociacaoId == associacaoId).OrderByDescending(p => p.Inicio).ToListAsync(ct);
        var contagem = await contexto.Temporadas.AsNoTracking().Where(t => t.PeriodoId != null && t.Periodo!.AssociacaoId == associacaoId)
            .GroupBy(t => t.PeriodoId!.Value).Select(g => new { Id = g.Key, Quantas = g.Count() }).ToDictionaryAsync(x => x.Id, x => x.Quantas, ct);
        return periodos.Select(p => (object)new
        {
            p.Id, p.Nome,
            Inicio = p.Inicio.ToString("yyyy-MM-dd"), Fim = p.Fim.ToString("yyyy-MM-dd"),
            p.Anuidade,
            Temporadas = contagem.GetValueOrDefault(p.Id),
            Situacao = hoje < p.Inicio ? "Futuro" : hoje > p.Fim ? "Encerrado" : "EmAndamento"
        }).ToList();
    }

    public async Task<PeriodoDaAssociacao> CriarAsync(Guid associacaoId, string? nome, DateOnly inicio, DateOnly fim, decimal? anuidade, CancellationToken ct)
    {
        if (!await contexto.Associacoes.AnyAsync(a => a.Id == associacaoId, ct)) throw new DomainException("Associação não encontrada");
        var periodo = new PeriodoDaAssociacao(associacaoId, nome ?? string.Empty, inicio, fim, anuidade);
        await ConferirSemSobreposicaoAsync(associacaoId, periodo.Id, inicio, fim, ct);
        contexto.PeriodosDaAssociacao.Add(periodo);
        await contexto.SaveChangesAsync(ct);
        return periodo;
    }

    public async Task<PeriodoDaAssociacao> AtualizarAsync(Guid associacaoId, Guid periodoId, string? nome, DateOnly inicio, DateOnly fim, decimal? anuidade, CancellationToken ct)
    {
        var periodo = await contexto.PeriodosDaAssociacao.FirstOrDefaultAsync(p => p.Id == periodoId && p.AssociacaoId == associacaoId, ct)
            ?? throw new DomainException("Período não encontrado");
        periodo.Definir(nome ?? string.Empty, inicio, fim, anuidade);
        await ConferirSemSobreposicaoAsync(associacaoId, periodo.Id, inicio, fim, ct);
        await contexto.SaveChangesAsync(ct);
        return periodo;
    }

    private async Task ConferirSemSobreposicaoAsync(Guid associacaoId, Guid ignorar, DateOnly inicio, DateOnly fim, CancellationToken ct)
    {
        var outro = await contexto.PeriodosDaAssociacao.AsNoTracking()
            .Where(p => p.AssociacaoId == associacaoId && p.Id != ignorar && p.Inicio <= fim && p.Fim >= inicio).FirstOrDefaultAsync(ct);
        if (outro is not null)
            throw new DomainException($"As datas se sobrepõem ao período {outro.Nome} ({outro.Inicio:dd/MM/yyyy} a {outro.Fim:dd/MM/yyyy})");
    }

    /// <summary>
    /// O período de uma temporada nova: o escolhido (se for desta associação) ou o que contém o meio do ano da temporada;
    /// se não há, cria o do ano (1º de janeiro a 31 de dezembro, sem anuidade até a diretoria definir).
    /// </summary>
    public async Task<Guid> ParaTemporadaAsync(Guid associacaoId, int ano, Guid? escolhido, CancellationToken ct)
    {
        if (escolhido is { } id)
        {
            if (!await contexto.PeriodosDaAssociacao.AnyAsync(p => p.Id == id && p.AssociacaoId == associacaoId, ct)) throw new DomainException("Período não encontrado nesta associação");
            return id;
        }
        var meio = new DateOnly(ano, 7, 1);
        var existente = await contexto.PeriodosDaAssociacao.AsNoTracking().Where(p => p.AssociacaoId == associacaoId && p.Inicio <= meio && p.Fim >= meio).Select(p => (Guid?)p.Id).FirstOrDefaultAsync(ct);
        if (existente is { } e) return e;
        return (await CriarAsync(associacaoId, ano.ToString(), new DateOnly(ano, 1, 1), new DateOnly(ano, 12, 31), null, ct)).Id;
    }
}
