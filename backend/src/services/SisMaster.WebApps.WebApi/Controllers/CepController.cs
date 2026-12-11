using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using SisMaster.WebApps.WebApi.Application.Services;

namespace SisMaster.WebApps.WebApi.Controllers;

/// <summary>Busca de endereço por CEP para os formulários (gestão e conta do público). Exige login e tem limite por conta.</summary>
[ApiController]
[Authorize(Policy = SisMaster.WebApi.Core.Autorizacao.Politicas.GestaoOuParticipante)]
[Route("api/cep")]
public class CepController(ConsultaDeCep consulta) : ControllerBase
{
    [HttpGet("{cep}")]
    [EnableRateLimiting("cep")]
    public async Task<ActionResult> Buscar(string cep, CancellationToken ct)
    {
        var normalizado = ConsultaDeCep.Normalizar(cep);
        if (normalizado is null) return BadRequest(new { erro = "CEP inválido: são 8 números." });
        var endereco = await consulta.ConsultarAsync(normalizado, ct);
        return endereco is null ? NotFound() : Ok(endereco);
    }
}
