using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SisMaster.WebApi.Core.Autorizacao;
using SisMaster.WebApi.Core.Controllers;
using SisMaster.WebApps.WebApi.Data;

namespace SisMaster.WebApps.WebApi.Controllers;

/// <summary>Apoio à lista "Contas do site" (Administrador): de uma lista de contas, quais já têm cadastro (ficha de pessoa) ligado.</summary>
[Route("api/contas-do-site")]
[Authorize(Policy = Politicas.SomenteAdministrador)]
public class ContasDoSiteController(CampeonatoDbContext contexto) : MainController
{
    public sealed record ContasRequest(List<string>? Ids);

    [HttpPost("com-ficha")]
    public async Task<ActionResult> ComFicha([FromBody] ContasRequest corpo, CancellationToken ct)
    {
        var ids = (corpo.Ids ?? []).Where(i => !string.IsNullOrWhiteSpace(i)).Distinct().Take(2000).ToList();
        var comFicha = await contexto.Pessoas.AsNoTracking().Where(p => p.ContaId != null && ids.Contains(p.ContaId)).Select(p => p.ContaId!).ToListAsync(ct);
        return CustomResponse(comFicha);
    }
}
