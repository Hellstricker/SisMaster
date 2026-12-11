using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SisMaster.WebApi.Core.Autorizacao;
using SisMaster.WebApi.Core.Controllers;
using SisMaster.WebApps.WebApi.Application.Queries;

namespace SisMaster.WebApps.WebApi.Controllers;

/// <summary>Área de transmissão (/arbitros, perfil Transmissão): jogos em andamento e do dia, só leitura, das associações da pessoa.</summary>
[Route("api/transmissao")]
[Authorize(Policy = Politicas.Transmissao)]
public class TransmissaoController : MainController
{
    private readonly JogosDoArbitroQuery _jogosQuery;

    public TransmissaoController(JogosDoArbitroQuery jogosQuery) => _jogosQuery = jogosQuery;

    [HttpGet("jogos")]
    public async Task<ActionResult> Jogos(CancellationToken ct) => CustomResponse(await _jogosQuery.ExecutarAsync(ct, paraTransmissao: true));
}
