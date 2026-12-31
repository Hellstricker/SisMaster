using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SisMaster.Core.DomainObjects;
using SisMaster.WebApi.Core.Autorizacao;
using SisMaster.WebApi.Core.Controllers;
using SisMaster.WebApi.Core.Usuarios;
using SisMaster.WebApps.WebApi.Application.Services;
using SisMaster.WebApps.WebApi.Seguranca;

namespace SisMaster.WebApps.WebApi.Controllers;

/// <summary>Conversão única das fichas "só associação" antigas em pedidos diretos de associação. Só o Administrador.</summary>
[Route("api/associacoes/{id:guid}/periodos/{periodoId:guid}/conversao-so-associacao")]
[IdEh(Recurso.Associacao)]
[Authorize(Policy = Politicas.SomenteAdministrador)]
public class ConversaoDeFichasSoAssociacaoController(ConversaoDeFichasSoAssociacao conversao, IAcessoDoUsuario acesso) : MainController
{
    /// <summary>O que seria convertido (e o que não seria, com o motivo). Não altera nada.</summary>
    [HttpGet]
    public async Task<ActionResult> Previsao(Guid id, Guid periodoId, CancellationToken ct)
    {
        try { return CustomResponse(new { Fichas = await conversao.PrevisaoAsync(id, periodoId, ct) }); }
        catch (DomainException ex) { AdicionarErro(ex.Message); return CustomResponse(); }
    }

    [HttpPost]
    public async Task<ActionResult> Converter(Guid id, Guid periodoId, CancellationToken ct)
    {
        try
        {
            var r = await conversao.ConverterAsync(id, periodoId, acesso.Id, ct);
            return CustomResponse(new { r.Convertidas, r.NaoConvertidas });
        }
        catch (DomainException ex) { AdicionarErro(ex.Message); return CustomResponse(); }
    }
}
