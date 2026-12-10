using Microsoft.EntityFrameworkCore;
using SisMaster.Core.DomainObjects;
using SisMaster.WebApps.WebApi.Data;
using SisMaster.WebApps.WebApi.Domain.Associacao;

namespace SisMaster.WebApps.WebApi.Application.Services;

public sealed record CargoItem(string? Cargo, Guid? PessoaId, string? Nome, DateOnly? Inicio, DateOnly? Fim);

/// <summary>A diretoria de cada período (mandato): cargos com a pessoa (do cadastro ou só o nome) e as datas do mandato.</summary>
public class DiretoriaDoPeriodoServico(CampeonatoDbContext contexto, PeriodosServico periodos)
{
    public const int MaximoDeCargos = 30;

    private async Task<PeriodoDaAssociacao> PeriodoAsync(Guid associacaoId, Guid periodoId, CancellationToken ct) =>
        await contexto.PeriodosDaAssociacao.FirstOrDefaultAsync(p => p.Id == periodoId && p.AssociacaoId == associacaoId, ct)
        ?? throw new DomainException("Período não encontrado");

    public async Task<object> ListarAsync(Guid associacaoId, Guid periodoId, CancellationToken ct)
    {
        var periodo = await PeriodoAsync(associacaoId, periodoId, ct);
        var associados = await periodos.PessoasAssociadasAsync(associacaoId, periodoId, ct);
        var cargos = await contexto.CargosDoPeriodo.AsNoTracking().Where(c => c.PeriodoId == periodoId).OrderBy(c => c.Ordem).ToListAsync(ct);
        return new
        {
            Periodo = new { periodo.Id, periodo.Nome, Inicio = periodo.Inicio.ToString("yyyy-MM-dd"), Fim = periodo.Fim.ToString("yyyy-MM-dd") },
            Cargos = cargos.Select(c => new
            {
                c.Cargo, c.PessoaId, c.Nome,
                Inicio = c.Inicio.ToString("yyyy-MM-dd"), Fim = c.Fim.ToString("yyyy-MM-dd"),
                // só um aviso: quem está na diretoria não precisa ser associado no período
                AssociadoNoPeriodo = c.PessoaId is { } p && associados.Contains(p)
            }).ToList()
        };
    }

    /// <summary>Substitui a diretoria do período inteira (a ordem é a da lista). Mandato em branco = as datas do período.</summary>
    public async Task SalvarAsync(Guid associacaoId, Guid periodoId, IReadOnlyList<CargoItem> itens, CancellationToken ct)
    {
        var periodo = await PeriodoAsync(associacaoId, periodoId, ct);
        if (itens.Count > MaximoDeCargos) throw new DomainException($"A diretoria pode ter até {MaximoDeCargos} cargos");
        var ids = itens.Where(i => i.PessoaId is not null).Select(i => i.PessoaId!.Value).Distinct().ToList();
        var nomes = await contexto.Pessoas.AsNoTracking().Where(p => ids.Contains(p.Id)).ToDictionaryAsync(p => p.Id, p => p.Nome, ct);
        if (ids.Any(i => !nomes.ContainsKey(i))) throw new DomainException("Pessoa não encontrada");

        var novos = itens.Select((i, ordem) => new CargoDoPeriodo(periodoId, i.Cargo ?? string.Empty, i.PessoaId,
            i.PessoaId is { } p ? nomes[p] : i.Nome, i.Inicio ?? periodo.Inicio, i.Fim ?? periodo.Fim, ordem)).ToList();
        contexto.CargosDoPeriodo.RemoveRange(await contexto.CargosDoPeriodo.Where(c => c.PeriodoId == periodoId).ToListAsync(ct));
        contexto.CargosDoPeriodo.AddRange(novos);
    }

    /// <summary>Um ponto de partida para o editor (não grava): a diretoria do período anterior ou a lista da página pública do site.</summary>
    public async Task<IReadOnlyList<object>> ModeloAsync(Guid associacaoId, Guid periodoId, string origem, CancellationToken ct)
    {
        var periodo = await PeriodoAsync(associacaoId, periodoId, ct);
        if (origem == "pagina")
        {
            var pagina = await contexto.PaginasPublicas.AsNoTracking().Include(p => p.Diretoria).FirstOrDefaultAsync(p => p.AssociacaoId == associacaoId, ct);
            return (pagina?.Diretoria ?? []).OrderBy(m => m.Ordem).Select(m => (object)new { m.Cargo, PessoaId = (Guid?)null, m.Nome }).ToList();
        }
        var anterior = await contexto.PeriodosDaAssociacao.AsNoTracking()
            .Where(p => p.AssociacaoId == associacaoId && p.Fim < periodo.Inicio && contexto.CargosDoPeriodo.Any(c => c.PeriodoId == p.Id))
            .OrderByDescending(p => p.Fim).FirstOrDefaultAsync(ct);
        if (anterior is null) return [];
        return (await contexto.CargosDoPeriodo.AsNoTracking().Where(c => c.PeriodoId == anterior.Id).OrderBy(c => c.Ordem).ToListAsync(ct))
            .Select(c => (object)new { c.Cargo, c.PessoaId, c.Nome }).ToList();
    }
}
