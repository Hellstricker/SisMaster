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
    public sealed record Afetados(HashSet<Guid> Fichas, HashSet<(Guid PessoaId, Guid TemporadaId)> Removidas, HashSet<Guid> Associacoes)
    {
        public bool Vazio => Fichas.Count == 0 && Removidas.Count == 0 && Associacoes.Count == 0;
    }

    public static Afetados Coletar(DbContext contexto)
    {
        var fichas = new HashSet<Guid>();
        var removidas = new HashSet<(Guid, Guid)>();
        var associacoes = new HashSet<Guid>();
        foreach (var e in contexto.ChangeTracker.Entries())
        {
            if (e.State is not (EntityState.Added or EntityState.Modified or EntityState.Deleted)) continue;
            switch (e.Entity)
            {
                case Inscricao i when e.State == EntityState.Deleted: removidas.Add((i.PessoaId, i.TemporadaId)); break;
                case Inscricao i:
                    fichas.Add(i.Id);
                    // ficha que mudou de pessoa (união de cadastros): a pessoa de origem também precisa ser refeita
                    if (e.State == EntityState.Modified && e.Property(nameof(Inscricao.PessoaId)).OriginalValue is Guid antiga && antiga != i.PessoaId)
                        removidas.Add((antiga, i.TemporadaId));
                    break;
                case InscricaoCategoria c: fichas.Add(c.InscricaoId); break;
                case Adesao a: fichas.Add(a.InscricaoId); break;
                case PagamentoInscricao p: fichas.Add(p.InscricaoId); break;
                // pedido direto (sem ficha): a gestão mexe na própria associação ou no pagamento dela
                case AssociacaoDoPeriodo a when a.Direta: associacoes.Add(a.Id); break;
                case PagamentoDaAssociacao pa: associacoes.Add(pa.AssociacaoDoPeriodoId); break;
            }
        }
        return new Afetados(fichas, removidas, associacoes);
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
        if (afetados.Associacoes.Count > 0)
        {
            var ids = afetados.Associacoes.ToList();
            foreach (var a in await db.AssociacoesDoPeriodo.AsNoTracking().IgnoreQueryFilters().Where(a => ids.Contains(a.Id)).Select(a => new { a.PessoaId, a.PeriodoId }).ToListAsync(ct))
                pares.Add((a.PessoaId, a.PeriodoId));
        }
        if (pares.Count == 0) return false;

        var mudou = false;
        foreach (var (pessoaId, periodoId) in pares)
        {
            if (await AtualizarAssociacaoAsync(db, pessoaId, periodoId, ct)) mudou = true;
            var diretaEfetivada = await db.AssociacoesDoPeriodo.AsNoTracking()
                .Where(a => a.PessoaId == pessoaId && a.PeriodoId == periodoId && a.Direta && a.Status == StatusDaAssociacao.Efetivada)
                .Select(a => a.Desde).ToListAsync(ct);
            var fichas = await db.Inscricoes.AsNoTracking()
                .Where(i => i.PessoaId == pessoaId && i.Temporada!.PeriodoId == periodoId && i.Temporada!.Publico != TipoDePublico.Aberto
                    && (i.Adesao!.Status == StatusInscricaoCategoria.Efetivada || i.Categorias.Any(c => c.Status == StatusInscricaoCategoria.Efetivada)))
                .Include(i => i.Pagamentos).Include(i => i.Categorias).AsSplitQuery().ToListAsync(ct);
            var vinculo = await db.Vinculos.FirstOrDefaultAsync(v => v.PessoaId == pessoaId && v.PeriodoId == periodoId, ct);

            if (fichas.Count == 0)
            {
                // sem ficha que a sustente, só o pedido direto efetivado mantém o vínculo
                if (diretaEfetivada.Count > 0)
                {
                    if (vinculo is null)
                    {
                        db.Vinculos.Add(new Vinculo(pessoaId, periodoId, diretaEfetivada[0] ?? DateOnly.FromDateTime(RelogioLocal.Agora), OrigemDoVinculo.Adesao));
                        mudou = true;
                    }
                }
                else if (vinculo is not null) { db.Vinculos.Remove(vinculo); mudou = true; }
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

    /// <summary>
    /// Situação da associação de uma pessoa em um período, a partir das fichas dela em campeonatos de associados: efetivada se algum pedido (de categoria
    /// ou a adesão) está efetivado; senão aguardando pagamento; senão pendente; recusada só quando o único que existe é uma adesão recusada.
    /// Sem nenhum pedido que a sustente, não há associação.
    /// </summary>
    internal static (StatusDaAssociacao Status, OrigemDaAssociacao Origem, DateOnly? Desde, string? Motivo)? Derivar(IReadOnlyList<Inscricao> fichas)
    {
        var estados = new List<StatusInscricaoCategoria>();
        foreach (var f in fichas)
        {
            if (f.Adesao is not null) estados.Add(f.Adesao.Status);
            estados.AddRange(f.Categorias.Select(c => c.Status));
        }
        StatusDaAssociacao status;
        if (estados.Contains(StatusInscricaoCategoria.Efetivada)) status = StatusDaAssociacao.Efetivada;
        else if (estados.Contains(StatusInscricaoCategoria.AguardandoPagamento)) status = StatusDaAssociacao.AguardandoPagamento;
        else if (estados.Contains(StatusInscricaoCategoria.Pendente)) status = StatusDaAssociacao.Pendente;
        else if (fichas.Any(f => f.Adesao is { Status: StatusInscricaoCategoria.Recusada })) status = StatusDaAssociacao.Recusada;
        else return null;

        var origem = fichas.Any(f => f.Categorias.Count > 0) ? OrigemDaAssociacao.Inscricao : OrigemDaAssociacao.PedidoDireto;
        DateOnly? desde = null;
        if (status == StatusDaAssociacao.Efetivada)
        {
            var taxas = fichas.SelectMany(f => f.Pagamentos).Where(p => p.Ativo && p.Tipo == TipoPagamento.Taxa).Select(p => p.Data).ToList();
            desde = taxas.Count > 0 ? taxas.Min() : DateOnly.FromDateTime(RelogioLocal.Agora);
        }
        var motivo = status == StatusDaAssociacao.Recusada ? fichas.Select(f => f.Adesao?.MotivoRecusa).FirstOrDefault(m => m is not null) : null;
        return (status, origem, desde, motivo);
    }

    /// <summary>Refaz a associação da pessoa no período (cria, atualiza ou remove). Devolve verdadeiro se algo mudou.</summary>
    public static async Task<bool> AtualizarAssociacaoAsync(CampeonatoDbContext db, Guid pessoaId, Guid periodoId, CancellationToken ct)
    {
        var fichas = await db.Inscricoes.AsNoTracking()
            .Where(i => i.PessoaId == pessoaId && i.Temporada!.PeriodoId == periodoId && i.Temporada!.Publico != TipoDePublico.Aberto)
            .Include(i => i.Pagamentos).Include(i => i.Categorias).AsSplitQuery().ToListAsync(ct);
        var derivada = Derivar(fichas);
        var atual = await db.AssociacoesDoPeriodo.FirstOrDefaultAsync(a => a.PessoaId == pessoaId && a.PeriodoId == periodoId, ct);
        if (atual is { Direta: true })
        {
            // o pedido direto manda; só deixa de mandar quando uma ficha efetivada o supera (a pessoa se associou pela inscrição em campeonato)
            if (derivada is not { Status: StatusDaAssociacao.Efetivada } || atual.Status == StatusDaAssociacao.Efetivada) return false;
            atual.PassarAContarComAsFichas();
            var (s, o, d, m) = derivada.Value;
            atual.Atualizar(s, o, d, m);
            return true;
        }
        if (derivada is null)
        {
            if (atual is null) return false;
            db.AssociacoesDoPeriodo.Remove(atual);
            return true;
        }
        var (status, origem, desde, motivo) = derivada.Value;
        if (atual is null)
        {
            db.AssociacoesDoPeriodo.Add(new AssociacaoDoPeriodo(pessoaId, periodoId, status, origem, desde, motivo));
            return true;
        }
        return atual.Atualizar(status, origem, desde, motivo);
    }

    /// <summary>Confere todas as associações de uma vez (na subida da API): cria as que faltam, corrige as que divergem e tira as que nada sustenta.</summary>
    public static async Task<int> ReconciliarTudoAsync(CampeonatoDbContext db, CancellationToken ct)
    {
        var pares = await db.Inscricoes.AsNoTracking().IgnoreQueryFilters()
            .Where(i => i.Temporada!.Publico != TipoDePublico.Aberto)
            .Select(i => new { i.PessoaId, i.Temporada!.PeriodoId }).Distinct().ToListAsync(ct);
        var conjunto = pares.Select(p => (p.PessoaId, p.PeriodoId)).ToHashSet();
        foreach (var a in await db.AssociacoesDoPeriodo.AsNoTracking().IgnoreQueryFilters().Select(a => new { a.PessoaId, a.PeriodoId }).ToListAsync(ct))
            conjunto.Add((a.PessoaId, a.PeriodoId));

        var mudancas = 0;
        foreach (var (pessoaId, periodoId) in conjunto)
            if (await AtualizarAssociacaoAsync(db, pessoaId, periodoId, ct)) mudancas++;
        if (mudancas > 0) await db.SaveChangesAsync(ct);
        return mudancas;
    }
}
