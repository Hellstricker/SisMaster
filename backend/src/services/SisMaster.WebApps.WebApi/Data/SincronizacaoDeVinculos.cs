using Microsoft.EntityFrameworkCore;
using SisMaster.WebApps.WebApi.Application.Services;
using SisMaster.WebApps.WebApi.Domain.Associacao;
using SisMaster.WebApps.WebApi.Domain.Participantes;

namespace SisMaster.WebApps.WebApi.Data;

/// <summary>
/// Mantém o <see cref="Vinculo"/> de cada pessoa e período em dia com as fichas: depois de gravar qualquer mudança em ficha, pedido de categoria,
/// adesão ou pagamento, refaz o vínculo das pessoas e períodos afetados. A regra é uma só: a pessoa é associada no período quando tem ficha
/// em campeonato de associados com algum pedido efetivado ou com a adesão efetivada. O vínculo some quando nada mais a sustenta.
/// </summary>
internal static class SincronizacaoDeVinculos
{
    /// <summary>Fichas (e, das removidas, pessoa e temporada) que a gravação em andamento altera.</summary>
    public sealed record Afetados(HashSet<Guid> Fichas, HashSet<(Guid PessoaId, Guid TemporadaId)> Removidas)
    {
        public bool Vazio => Fichas.Count == 0 && Removidas.Count == 0;
    }

    public static Afetados Coletar(DbContext contexto)
    {
        var fichas = new HashSet<Guid>();
        var removidas = new HashSet<(Guid, Guid)>();
        foreach (var e in contexto.ChangeTracker.Entries())
        {
            if (e.State is not (EntityState.Added or EntityState.Modified or EntityState.Deleted)) continue;
            switch (e.Entity)
            {
                case Inscricao i when e.State == EntityState.Deleted: removidas.Add((i.PessoaId, i.TemporadaId)); break;
                case Inscricao i: fichas.Add(i.Id); break;
                case InscricaoCategoria c: fichas.Add(c.InscricaoId); break;
                case Adesao a: fichas.Add(a.InscricaoId); break;
                case PagamentoInscricao p: fichas.Add(p.InscricaoId); break;
            }
        }
        return new Afetados(fichas, removidas);
    }

    public static async Task<bool> SincronizarAsync(CampeonatoDbContext db, Afetados afetados, CancellationToken ct)
    {
        var pares = new HashSet<(Guid PessoaId, Guid PeriodoId)>();
        if (afetados.Fichas.Count > 0)
        {
            var ids = afetados.Fichas.ToList();
            foreach (var f in await db.Inscricoes.AsNoTracking().Where(i => ids.Contains(i.Id)).Select(i => new { i.PessoaId, i.Temporada!.PeriodoId }).ToListAsync(ct))
                pares.Add((f.PessoaId, f.PeriodoId));
        }
        foreach (var (pessoaId, temporadaId) in afetados.Removidas)
        {
            var periodo = await db.Temporadas.AsNoTracking().Where(t => t.Id == temporadaId).Select(t => (Guid?)t.PeriodoId).FirstOrDefaultAsync(ct);
            if (periodo is { } p) pares.Add((pessoaId, p));
        }
        if (pares.Count == 0) return false;

        var mudou = false;
        foreach (var (pessoaId, periodoId) in pares)
        {
            var fichas = await db.Inscricoes.AsNoTracking()
                .Where(i => i.PessoaId == pessoaId && i.Temporada!.PeriodoId == periodoId && i.Temporada!.Publico != TipoDePublico.Aberto
                    && (i.Adesao!.Status == StatusInscricaoCategoria.Efetivada || i.Categorias.Any(c => c.Status == StatusInscricaoCategoria.Efetivada)))
                .Include(i => i.Pagamentos).Include(i => i.Categorias).AsSplitQuery().ToListAsync(ct);
            var vinculo = await db.Vinculos.FirstOrDefaultAsync(v => v.PessoaId == pessoaId && v.PeriodoId == periodoId, ct);

            if (fichas.Count == 0)
            {
                if (vinculo is not null) { db.Vinculos.Remove(vinculo); mudou = true; }
                continue;
            }

            var origem = fichas.Any(f => f.Categorias.Any(c => c.Status == StatusInscricaoCategoria.Efetivada)) ? OrigemDoVinculo.Categoria : OrigemDoVinculo.Adesao;
            if (vinculo is null)
            {
                var taxas = fichas.SelectMany(f => f.Pagamentos).Where(p => p.Ativo && p.Tipo == TipoPagamento.Taxa).Select(p => p.Data).ToList();
                var desde = taxas.Count > 0 ? taxas.Min() : DateOnly.FromDateTime(RelogioLocal.Agora);
                db.Vinculos.Add(new Vinculo(pessoaId, periodoId, desde, origem));
                mudou = true;
            }
            else if (vinculo.Origem != origem && vinculo.Origem != OrigemDoVinculo.Migracao)
            {
                vinculo.AtualizarOrigem(origem);
                mudou = true;
            }
        }
        return mudou;
    }
}
