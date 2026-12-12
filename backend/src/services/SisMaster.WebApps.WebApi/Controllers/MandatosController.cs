using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SisMaster.Core.DomainObjects;
using SisMaster.WebApi.Core.Autorizacao;
using SisMaster.WebApi.Core.Controllers;
using SisMaster.WebApps.WebApi.Application.Services;
using SisMaster.WebApps.WebApi.Data;
using SisMaster.WebApps.WebApi.Domain.Auditoria;
using SisMaster.WebApps.WebApi.Seguranca;

namespace SisMaster.WebApps.WebApi.Controllers;

/// <summary>Mandatos (gestões eleitas) da associação e a diretoria de cada um. Só a gestão.</summary>
[Route("api/associacoes/{id:guid}/mandatos")]
[IdEh(Recurso.Associacao)]
[Authorize(Policy = Politicas.Gestao)]
public class MandatosController(MandatosServico mandatos, CampeonatoDbContext contexto, IAuditoria auditoria) : MainController
{
    public sealed record MandatoRequest(string? Nome, DateOnly Inicio, DateOnly Fim);
    public sealed record CargoRequest(string? Cargo, Guid? PessoaId, string? Nome, DateOnly? Inicio, DateOnly? Fim);
    public sealed record DiretoriaRequest(List<CargoRequest>? Cargos);

    private async Task<ActionResult> Executar(Func<Task<ActionResult>> acao)
    {
        try { return await acao(); }
        catch (DomainException ex) { AdicionarErro(ex.Message); return CustomResponse(); }
    }

    [HttpGet]
    public Task<ActionResult> Listar(Guid id, CancellationToken ct) =>
        Executar(async () => CustomResponse(await mandatos.ListarAsync(id, ct)));

    [HttpPost]
    public Task<ActionResult> Criar(Guid id, [FromBody] MandatoRequest corpo, CancellationToken ct) => Executar(async () =>
    {
        var m = await mandatos.CriarAsync(id, corpo.Nome, corpo.Inicio, corpo.Fim, ct);
        auditoria.Registrar("MandatoCriado", "Mandato", m.Id, $"{m.Nome}: {m.Inicio:dd/MM/yyyy} a {m.Fim:dd/MM/yyyy}");
        await contexto.Commit();
        return CustomResponse(new { m.Id });
    });

    [HttpPut("{mandatoId:guid}")]
    public Task<ActionResult> Atualizar(Guid id, Guid mandatoId, [FromBody] MandatoRequest corpo, CancellationToken ct) => Executar(async () =>
    {
        var m = await mandatos.AtualizarAsync(id, mandatoId, corpo.Nome, corpo.Inicio, corpo.Fim, ct);
        auditoria.Registrar("MandatoAlterado", "Mandato", m.Id, $"{m.Nome}: {m.Inicio:dd/MM/yyyy} a {m.Fim:dd/MM/yyyy}");
        await contexto.Commit();
        return NoContent();
    });

    [HttpDelete("{mandatoId:guid}")]
    public Task<ActionResult> Excluir(Guid id, Guid mandatoId, CancellationToken ct) => Executar(async () =>
    {
        await mandatos.ExcluirAsync(id, mandatoId, ct);
        auditoria.Registrar("MandatoExcluido", "Mandato", mandatoId, string.Empty);
        await contexto.Commit();
        return NoContent();
    });

    [HttpGet("{mandatoId:guid}/diretoria")]
    public Task<ActionResult> Diretoria(Guid id, Guid mandatoId, CancellationToken ct) =>
        Executar(async () => CustomResponse(await mandatos.DiretoriaAsync(id, mandatoId, ct)));

    /// <summary>Ponto de partida para o editor (não grava): a diretoria do mandato anterior.</summary>
    [HttpGet("{mandatoId:guid}/diretoria/modelo")]
    public Task<ActionResult> Modelo(Guid id, Guid mandatoId, CancellationToken ct) =>
        Executar(async () => CustomResponse(await mandatos.ModeloAsync(id, mandatoId, ct)));

    [HttpPut("{mandatoId:guid}/diretoria")]
    public Task<ActionResult> SalvarDiretoria(Guid id, Guid mandatoId, [FromBody] DiretoriaRequest corpo, CancellationToken ct) => Executar(async () =>
    {
        var itens = (corpo.Cargos ?? []).Select(c => new CargoItem(c.Cargo, c.PessoaId, c.Nome, c.Inicio, c.Fim)).ToList();
        await mandatos.SalvarDiretoriaAsync(id, mandatoId, itens, ct);
        auditoria.Registrar("DiretoriaDoMandatoSalva", "Mandato", mandatoId, $"{itens.Count} cargos");
        await contexto.Commit();
        return NoContent();
    });
}
