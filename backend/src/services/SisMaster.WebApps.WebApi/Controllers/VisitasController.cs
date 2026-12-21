using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using SisMaster.WebApps.WebApi.Application.Visitas;
using SisMaster.WebApps.WebApi.Data;
using SisMaster.WebApps.WebApi.Domain;

namespace SisMaster.WebApps.WebApi.Controllers;

public class NovaVisita
{
    public string? Sigla { get; set; }
    public string? Caminho { get; set; }
}

/// <summary>
/// Contagem anônima de acessos ao site público. Sem login e sem resposta útil (204 sempre, fora o limite de chamadas): quem chama não descobre se contou.
/// Só páginas públicas de uma lista fixa; robôs conhecidos e quem pediu para não ser rastreado (cabeçalho DNT) ficam de fora.
/// </summary>
[ApiController]
[AllowAnonymous]
[Route("api/publico/visitas")]
public class VisitasController(CampeonatoDbContext contexto, FilaDeVisitas fila, CodigoDeVisitante codigos, IMemoryCache cache) : ControllerBase
{
    [HttpPost]
    [EnableRateLimiting("visita")]
    public async Task<IActionResult> Registrar([FromBody] NovaVisita? model, CancellationToken ct)
    {
        if (model is null || string.IsNullOrWhiteSpace(model.Sigla) || model.Sigla.Length > 20) return NoContent();
        var agente = Request.Headers.UserAgent.ToString();
        if (FiltroDeRobos.Robo(agente) || Request.Headers["DNT"] == "1") return NoContent();

        var pagina = ClassificadorDePaginas.Chave(model.Caminho);
        if (pagina is null) return NoContent();

        var sigla = model.Sigla!.Trim();
        var associacao = await cache.GetOrCreateAsync("visitas:assoc:" + sigla.ToUpperInvariant(), async e =>
        {
            e.AbsoluteExpirationRelativeToNow = TimeSpan.FromMinutes(10);
            return await contexto.Associacoes.AsNoTracking().Where(a => a.Ativa && a.Sigla == sigla).Select(a => (Guid?)a.Id).FirstOrDefaultAsync(ct);
        });
        if (associacao is not Guid id) return NoContent();

        var dia = Relogio.Hoje.ToDateTime(TimeOnly.MinValue);
        fila.Enfileirar(new VisitaPendente(dia, id, pagina, codigos.Calcular(dia, HttpContext.Connection.RemoteIpAddress?.ToString(), agente)));
        return NoContent();
    }
}
