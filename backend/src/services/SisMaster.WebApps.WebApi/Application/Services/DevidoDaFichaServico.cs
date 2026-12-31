using Microsoft.EntityFrameworkCore;
using SisMaster.WebApps.WebApi.Data;
using SisMaster.WebApps.WebApi.Domain.Associacao;
using SisMaster.WebApps.WebApi.Domain.Participantes;

namespace SisMaster.WebApps.WebApi.Application.Services;

/// <summary>O que uma ficha deve para ser efetivada: a anuidade do período (só em temporada de associados e só de quem ainda não é associado nele) e a taxa do torneio.</summary>
public sealed record DevidoDaFicha(decimal Anuidade, decimal Torneio, bool JaAssociado)
{
    public decimal Total => Anuidade + Torneio;

    /// <summary>
    /// Nada a pagar porque a pessoa já é associada no período e o torneio não tem taxa: aprovar já efetiva. Temporada sem nenhuma taxa definida
    /// (ainda sem configuração) não entra aqui: ela espera a taxa, como sempre.
    /// </summary>
    public bool NadaADever => Total <= 0m && JaAssociado;
}

/// <summary>
/// Regra do período: participar de um campeonato de associados torna a pessoa associada no período do campeonato e a anuidade é paga uma vez por período.
/// Num segundo campeonato de associados do mesmo período a pessoa já é associada: não paga anuidade de novo, só a taxa do torneio (se houver).
/// Campeonato aberto não cria vínculo nem cobra anuidade.
/// </summary>
public class DevidoDaFichaServico(CampeonatoDbContext contexto)
{
    /// <summary>Quando só se tem a ficha: carrega a temporada (com o período) dela.</summary>
    public async Task<DevidoDaFicha> CalcularAsync(Inscricao ficha, CancellationToken ct)
    {
        var temporada = await contexto.Temporadas.Include(t => t.Periodo).FirstAsync(t => t.Id == ficha.TemporadaId, ct);
        return await CalcularAsync(ficha, temporada, ct);
    }

    public async Task<DevidoDaFicha> CalcularAsync(Inscricao ficha, Temporada temporada, CancellationToken ct)
    {
        var torneio = TaxaDoTorneioDaFicha(ficha, temporada);
        var anuidade = 0m;
        var jaAssociado = false;
        if (temporada.Publico != TipoDePublico.Aberto)
        {
            var periodoId = temporada.PeriodoId;
            var valor = temporada.Periodo?.Anuidade
                ?? (await contexto.PeriodosDaAssociacao.AsNoTracking().Where(p => p.Id == periodoId).Select(p => p.Anuidade).FirstOrDefaultAsync(ct));
            jaAssociado = await JaAssociadoAsync(ficha.PessoaId, periodoId, ficha.Id, ct);
            if (valor is > 0m && !jaAssociado) anuidade = valor.Value;
        }
        return new DevidoDaFicha(anuidade, torneio, jaAssociado);
    }

    /// <summary>O devido de várias fichas da mesma temporada, com uma consulta só para saber quem já é associado no período.</summary>
    public async Task<Dictionary<Guid, DevidoDaFicha>> CalcularEmLoteAsync(IReadOnlyCollection<Inscricao> fichas, Temporada temporada, CancellationToken ct)
    {
        var resultado = new Dictionary<Guid, DevidoDaFicha>(fichas.Count);
        if (temporada.Publico == TipoDePublico.Aberto)
        {
            foreach (var f in fichas) resultado[f.Id] = new DevidoDaFicha(0m, TaxaDoTorneioDaFicha(f, temporada), false);
            return resultado;
        }
        var periodoId = temporada.PeriodoId;
        var anuidade = temporada.Periodo?.Anuidade
            ?? await contexto.PeriodosDaAssociacao.AsNoTracking().Where(p => p.Id == periodoId).Select(p => p.Anuidade).FirstOrDefaultAsync(ct);
        var pessoas = fichas.Select(f => f.PessoaId).Distinct().ToList();
        // Quem já é associado no período, pelo vínculo (a própria ficha incluída: para quem já pagou, o "devido" já não importa).
        var associados = (await contexto.AssociadosEfetivados.AsNoTracking()
            .Where(v => pessoas.Contains(v.PessoaId) && v.PeriodoId == periodoId)
            .Select(v => v.PessoaId).ToListAsync(ct)).ToHashSet();
        foreach (var f in fichas)
        {
            var ja = associados.Contains(f.PessoaId);
            resultado[f.Id] = new DevidoDaFicha(anuidade is > 0m && !ja ? anuidade.Value : 0m, TaxaDoTorneioDaFicha(f, temporada), ja);
        }
        return resultado;
    }

    /// <summary>A taxa do torneio é de quem participa do campeonato: a ficha só de associação (sem categoria) deve apenas a anuidade do período.</summary>
    private static decimal TaxaDoTorneioDaFicha(Inscricao ficha, Temporada temporada) =>
        ficha.SoAssociacao ? 0m : temporada.TaxaInscricao ?? 0m;

    /// <summary>
    /// Depois de a pessoa se associar no período, as outras fichas dela aprovadas e ainda sem pagar que ficaram sem nada a dever são efetivadas
    /// (ex.: dois campeonatos de associados no mesmo período, sem taxa de torneio: uma anuidade vale para os dois). Grava junto com quem chamou.
    /// </summary>
    public async Task EfetivarOutrasFichasSemDevidoAsync(Inscricao ficha, CancellationToken ct)
    {
        var temporada = await contexto.Temporadas.Include(t => t.Periodo).FirstAsync(t => t.Id == ficha.TemporadaId, ct);
        if (temporada.Publico == TipoDePublico.Aberto) return;
        var periodoId = temporada.PeriodoId;
        var outras = await contexto.Inscricoes.Include(i => i.Categorias).Include(i => i.Pagamentos)
            .Where(i => i.PessoaId == ficha.PessoaId && i.Id != ficha.Id && i.Temporada!.PeriodoId == periodoId && i.Temporada!.Publico != TipoDePublico.Aberto
                && (i.Adesao!.Status == StatusInscricaoCategoria.AguardandoPagamento || i.Categorias.Any(c => c.Status == StatusInscricaoCategoria.AguardandoPagamento)))
            .AsSplitQuery().ToListAsync(ct);
        foreach (var outra in outras)
        {
            // A ficha que acabou de ser efetivada ainda não está gravada, então o vínculo dela não aparece na consulta: aqui ele já vale.
            var devido = await CalcularAsync(outra, ct);
            if (devido.Torneio <= 0m) outra.EfetivarPorNadaADever();
        }
    }

    /// <summary>
    /// Outras fichas da pessoa, efetivadas em campeonato de associados do mesmo período: são as que a anuidade desta ficha sustenta
    /// (a pessoa participa porque é associada). Carregadas para alteração.
    /// </summary>
    public async Task<List<Inscricao>> OutrasFichasEfetivadasNoPeriodoAsync(Inscricao ficha, CancellationToken ct)
    {
        var temporada = await contexto.Temporadas.FirstAsync(t => t.Id == ficha.TemporadaId, ct);
        if (temporada.Publico == TipoDePublico.Aberto) return [];
        var periodoId = temporada.PeriodoId;
        return await contexto.Inscricoes.Include(i => i.Categorias).Include(i => i.Pagamentos).Include(i => i.Temporada).ThenInclude(t => t!.Campeonato)
            .Where(i => i.PessoaId == ficha.PessoaId && i.Id != ficha.Id && i.Temporada!.PeriodoId == periodoId && i.Temporada!.Publico != TipoDePublico.Aberto
                && (i.Adesao!.Status == StatusInscricaoCategoria.Efetivada || i.Categorias.Any(c => c.Status == StatusInscricaoCategoria.Efetivada)))
            .AsSplitQuery().ToListAsync(ct);
    }

    /// <summary>
    /// A pessoa já é associada no período: tem vínculo nele (a fonte da verdade da associação) e, quando se pergunta por uma ficha, o vínculo
    /// não se apoia só nela — outra ficha dela, em campeonato de associados do período, já foi efetivada. Sem vínculo, a resposta é não, sem olhar as fichas.
    /// </summary>
    public async Task<bool> JaAssociadoAsync(Guid pessoaId, Guid periodoId, Guid? exetoFichaId, CancellationToken ct)
    {
        // pedido direto efetivado (sem ficha): quem se associou assim já está associado, sem depender de outra ficha
        if (await contexto.AssociacoesDoPeriodo.AsNoTracking().AnyAsync(a => a.PessoaId == pessoaId && a.PeriodoId == periodoId && a.Direta && a.Status == StatusDaAssociacao.Efetivada, ct)) return true;
        var temVinculo = await contexto.AssociadosEfetivados.AsNoTracking().AnyAsync(v => v.PessoaId == pessoaId && v.PeriodoId == periodoId, ct);
        if (!temVinculo) return false;
        if (exetoFichaId is null) return true;
        return await contexto.Inscricoes.AsNoTracking().AnyAsync(i => i.PessoaId == pessoaId && i.Id != exetoFichaId
            && i.Temporada!.PeriodoId == periodoId && i.Temporada!.Publico != TipoDePublico.Aberto
            && (i.Adesao!.Status == StatusInscricaoCategoria.Efetivada || i.Categorias.Any(c => c.Status == StatusInscricaoCategoria.Efetivada)), ct);
    }
}
