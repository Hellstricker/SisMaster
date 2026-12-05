using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace SisMaster.WebApps.WebApi.Controllers;

/// <summary>
/// Versão do sistema em execução (número do arquivo VERSION e commit do Git), definida pelo script de implantação.
/// Anônimo de propósito: não tem dado de pessoa nem de associação; serve para saber o que está no ar.
/// </summary>
[ApiController]
[AllowAnonymous]
[Route("api/versao")]
public class VersaoController : ControllerBase
{
    private readonly IConfiguration _configuracao;

    public VersaoController(IConfiguration configuracao) => _configuracao = configuracao;

    [HttpGet]
    public ActionResult Obter()
    {
        Response.Headers.CacheControl = "no-store";
        return Ok(new
        {
            Versao = _configuracao["SISMASTER_VERSAO"] ?? "desenvolvimento",
            Commit = _configuracao["SISMASTER_COMMIT"] ?? "local"
        });
    }
}
