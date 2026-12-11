using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SisMaster.Core.DomainObjects;
using SisMaster.WebApi.Core.Autorizacao;
using SisMaster.WebApi.Core.Controllers;
using SisMaster.WebApps.WebApi.Application.Services;
using SisMaster.WebApps.WebApi.Domain.Participantes;
using SisMaster.WebApps.WebApi.Seguranca;

namespace SisMaster.WebApps.WebApi.Controllers;

/// <summary>Pedidos de correção de nome, nascimento e sexo feitos pelas pessoas: a diretoria da associação aprova ou recusa.</summary>
[Route("api/associacoes/{id:guid}/pedidos-de-correcao")]
[IdEh(Recurso.Associacao)]
[Authorize(Policy = Politicas.Gestao)]
public class PedidosDeCorrecaoController(CorrecaoDeDadosDaPessoaServico servico) : MainController
{
    public sealed record AprovacaoRequest(bool ConfirmarImpacto);
    public sealed record RecusaRequest(string? Motivo);

    private string? Quem => User.FindFirst("email")?.Value ?? User.FindFirst("sub")?.Value;

    private async Task<ActionResult> Executar(Func<Task<ActionResult>> acao)
    {
        try { return await acao(); }
        catch (DomainException ex) { AdicionarErro(ex.Message); return CustomResponse(); }
    }

    [HttpGet]
    public Task<ActionResult> Listar(Guid id, [FromQuery] SituacaoDoPedidoDeCorrecao? situacao, CancellationToken ct) =>
        Executar(async () => CustomResponse(await servico.ListarAsync(id, situacao, ct)));

    [HttpPost("{pedidoId:guid}/aprovar")]
    public Task<ActionResult> Aprovar(Guid id, Guid pedidoId, [FromBody] AprovacaoRequest? corpo, CancellationToken ct) =>
        Executar(async () => { await servico.AprovarAsync(id, pedidoId, corpo?.ConfirmarImpacto ?? false, Quem, ct); return NoContent(); });

    [HttpPost("{pedidoId:guid}/recusar")]
    public Task<ActionResult> Recusar(Guid id, Guid pedidoId, [FromBody] RecusaRequest corpo, CancellationToken ct) =>
        Executar(async () => { await servico.RecusarAsync(id, pedidoId, corpo.Motivo, Quem, ct); return NoContent(); });
}
