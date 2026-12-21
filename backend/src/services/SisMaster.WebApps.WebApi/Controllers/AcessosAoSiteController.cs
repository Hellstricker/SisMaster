using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SisMaster.WebApi.Core.Autorizacao;
using SisMaster.WebApi.Core.Controllers;
using SisMaster.WebApps.WebApi.Application.Visitas;
using SisMaster.WebApps.WebApi.Data;
using SisMaster.WebApps.WebApi.Domain;

namespace SisMaster.WebApps.WebApi.Controllers;

/// <summary>Painel de acessos ao site público (visitas por dia, páginas mais vistas, por associação). Só o Administrador.</summary>
[Route("api/acessos-ao-site")]
[Authorize(Policy = Politicas.SomenteAdministrador)]
public class AcessosAoSiteController(CampeonatoDbContext contexto) : MainController
{
    private static readonly int[] Periodos = [7, 30, 90];
    private const int LimiteDePaginas = 15;

    [HttpGet]
    public async Task<ActionResult> Resumo([FromQuery] int dias = 30, [FromQuery] Guid? associacaoId = null, CancellationToken ct = default)
    {
        if (!Periodos.Contains(dias)) dias = 30;
        var hoje = Relogio.Hoje;
        var inicio = hoje.AddDays(-(dias - 1)).ToDateTime(TimeOnly.MinValue);
        var fim = hoje.ToDateTime(TimeOnly.MinValue);

        var visitas = contexto.VisitasAoSite.AsNoTracking().Where(v => v.Dia >= inicio && v.Dia <= fim);
        if (associacaoId is Guid a) visitas = visitas.Where(v => v.AssociacaoId == a);

        // Por associação e dia: visitas e visitantes distintos (o código só vale no dia, então somar os dias não conta a mesma pessoa duas vezes no mesmo dia).
        var porDiaEAssociacao = await visitas
            .GroupBy(v => new { v.AssociacaoId, v.Dia })
            .Select(g => new { g.Key.AssociacaoId, g.Key.Dia, Visitas = g.Count(), Visitantes = g.Select(x => x.Codigo).Distinct().Count() })
            .ToListAsync(ct);

        var serie = Enumerable.Range(0, dias).Select(i =>
        {
            var dia = inicio.AddDays(i);
            var doDia = porDiaEAssociacao.Where(x => x.Dia == dia).ToList();
            return new { dia = DateOnly.FromDateTime(dia), visitas = doDia.Sum(x => x.Visitas), visitantes = 0 };
        }).ToList();
        // Visitantes distintos por dia, com todas as associações escolhidas juntas (uma consulta própria: um visitante pode ter aberto mais de uma).
        var visitantesPorDia = await visitas.GroupBy(v => v.Dia).Select(g => new { Dia = g.Key, N = g.Select(x => x.Codigo).Distinct().Count() }).ToListAsync(ct);
        var serieFinal = serie.Select(s => new { s.dia, s.visitas, visitantes = visitantesPorDia.FirstOrDefault(x => DateOnly.FromDateTime(x.Dia) == s.dia)?.N ?? 0 }).ToList();

        var totalVisitas = serieFinal.Sum(s => s.visitas);
        var somaDeVisitantes = serieFinal.Sum(s => s.visitantes);

        var paginasBrutas = await visitas.GroupBy(v => v.Pagina).Select(g => new { Pagina = g.Key, N = g.Count() }).OrderByDescending(x => x.N).Take(200).ToListAsync(ct);
        var idsDeCampeonato = paginasBrutas.Where(p => p.Pagina.StartsWith("campeonato:")).Select(p => Guid.TryParse(p.Pagina[11..], out var id) ? id : Guid.Empty).Where(id => id != Guid.Empty).ToList();
        var nomes = await contexto.Campeonatos.AsNoTracking().Where(c => idsDeCampeonato.Contains(c.Id)).ToDictionaryAsync(c => c.Id, c => c.Nome, ct);
        var paginas = paginasBrutas.Select(p => new
        {
            pagina = p.Pagina.StartsWith("campeonato:")
                ? "Campeonato: " + (Guid.TryParse(p.Pagina[11..], out var id) && nomes.TryGetValue(id, out var nome) ? nome : "(removido)")
                : ClassificadorDePaginas.Rotulo(p.Pagina),
            visitas = p.N,
        }).OrderByDescending(p => p.visitas).Take(LimiteDePaginas).ToList();

        // Inscrições do período (dado que o sistema já tem), por associação.
        var inicioUtc = Relogio.ParaUtc(inicio);
        var inscricoes = await (from i in contexto.Inscricoes.AsNoTracking()
                                where i.DataEnvio >= inicioUtc
                                join t in contexto.Temporadas.AsNoTracking() on i.TemporadaId equals t.Id
                                join c in contexto.Campeonatos.AsNoTracking() on t.CampeonatoId equals c.Id
                                select c.AssociacaoId).ToListAsync(ct);
        if (associacaoId is Guid filtro) inscricoes = inscricoes.Where(x => x == filtro).ToList();

        var associacoes = await contexto.Associacoes.AsNoTracking().ToDictionaryAsync(x => x.Id, x => x.Sigla, ct);
        var porAssociacao = porDiaEAssociacao.GroupBy(x => x.AssociacaoId).Select(g => new
        {
            associacaoId = g.Key,
            sigla = associacoes.GetValueOrDefault(g.Key, "?"),
            visitas = g.Sum(x => x.Visitas),
            visitantesPorDia = (int)Math.Round(g.Sum(x => x.Visitantes) / (double)dias),
            inscricoes = inscricoes.Count(i => i == g.Key),
        }).OrderByDescending(x => x.visitas).ToList();

        return CustomResponse(new
        {
            dias,
            visitas = totalVisitas,
            visitantesPorDia = (int)Math.Round(somaDeVisitantes / (double)dias),
            visitantesNoPeriodo = somaDeVisitantes,
            inscricoes = inscricoes.Count,
            serie = serieFinal,
            paginas,
            porAssociacao,
        });
    }
}
