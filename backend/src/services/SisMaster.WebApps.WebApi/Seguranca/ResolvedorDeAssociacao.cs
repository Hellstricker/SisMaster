using Microsoft.EntityFrameworkCore;
using SisMaster.WebApps.WebApi.Data;

namespace SisMaster.WebApps.WebApi.Seguranca;

/// <summary>Descobre a qual associação pertence um recurso, a partir do id dele. Nulo = o recurso não existe. Lê sem o filtro global de associação, que esconderia justamente o recurso de fora.</summary>
public interface IResolvedorDeAssociacao
{
    Task<Guid?> AssociacaoDoAsync(Recurso recurso, Guid id, CancellationToken ct = default);
}

public sealed class ResolvedorDeAssociacao(CampeonatoDbContext db) : IResolvedorDeAssociacao
{
    public async Task<Guid?> AssociacaoDoAsync(Recurso recurso, Guid id, CancellationToken ct = default)
    {
        if (id == Guid.Empty) return null;

        switch (recurso)
        {
            case Recurso.Associacao:
                return await db.Associacoes.IgnoreQueryFilters().AsNoTracking().Where(a => a.Id == id).Select(a => (Guid?)a.Id).FirstOrDefaultAsync(ct);

            case Recurso.Campeonato:
                return await db.Campeonatos.IgnoreQueryFilters().AsNoTracking().Where(c => c.Id == id).Select(c => (Guid?)c.AssociacaoId).FirstOrDefaultAsync(ct);

            case Recurso.Categoria:
                return await db.Categorias.IgnoreQueryFilters().AsNoTracking().Where(c => c.Id == id).Select(c => (Guid?)c.AssociacaoId).FirstOrDefaultAsync(ct);

            case Recurso.Local:
                return await db.Locais.IgnoreQueryFilters().AsNoTracking().Where(l => l.Id == id).Select(l => (Guid?)l.AssociacaoId).FirstOrDefaultAsync(ct);

            case Recurso.Temporada:
                return await DaTemporada(db.Temporadas.IgnoreQueryFilters().Where(t => t.Id == id).Select(t => t.Id), ct);

            case Recurso.TemporadaCategoria:
                return await DaTemporada(db.TemporadaCategorias.IgnoreQueryFilters().Where(x => x.Id == id).Select(x => x.TemporadaId), ct);

            case Recurso.Inscricao:
                return await DaTemporada(db.Inscricoes.IgnoreQueryFilters().Where(x => x.Id == id).Select(x => x.TemporadaId), ct);

            case Recurso.InscricaoDeEquipe:
                return await DaTemporada(db.InscricoesDeEquipe.IgnoreQueryFilters().Where(x => x.Id == id).Select(x => x.TemporadaId), ct);

            case Recurso.InscricaoCategoria:
                return await DaTemporada(
                    db.TemporadaCategorias.IgnoreQueryFilters()
                        .Where(tc => db.InscricoesCategorias.IgnoreQueryFilters().Where(ic => ic.Id == id).Select(ic => ic.TemporadaCategoriaId).Contains(tc.Id))
                        .Select(tc => tc.TemporadaId), ct);

            case Recurso.Equipe:
                return await DaTemporada(
                    db.TemporadaCategorias.IgnoreQueryFilters()
                        .Where(tc => db.Equipes.IgnoreQueryFilters().Where(e => e.Id == id).Select(e => e.TemporadaCategoriaId).Contains(tc.Id))
                        .Select(tc => tc.TemporadaId), ct);

            case Recurso.Fase:
                return await DaTemporada(
                    db.TemporadaCategorias.IgnoreQueryFilters()
                        .Where(tc => db.Fases.IgnoreQueryFilters().Where(f => f.Id == id).Select(f => f.TemporadaCategoriaId).Contains(tc.Id))
                        .Select(tc => tc.TemporadaId), ct);

            case Recurso.Jogo:
                return await DaTemporada(db.Jogos.IgnoreQueryFilters().Where(j => j.Id == id).Select(j => j.TemporadaId), ct);

            case Recurso.Sumula:
                return await DaTemporada(
                    db.Jogos.IgnoreQueryFilters()
                        .Where(j => db.Sumulas.IgnoreQueryFilters().Where(s => s.Id == id).Select(s => s.JogoId).Contains(j.Id))
                        .Select(j => j.TemporadaId), ct);

            default:
                return null;
        }
    }

    /// <summary>temporada -> campeonato -> associação.</summary>
    private Task<Guid?> DaTemporada(IQueryable<Guid> temporadaIds, CancellationToken ct) =>
        (from t in db.Temporadas.IgnoreQueryFilters().AsNoTracking()
         where temporadaIds.Contains(t.Id)
         join c in db.Campeonatos.IgnoreQueryFilters().AsNoTracking() on t.CampeonatoId equals c.Id
         select (Guid?)c.AssociacaoId).FirstOrDefaultAsync(ct);
}
