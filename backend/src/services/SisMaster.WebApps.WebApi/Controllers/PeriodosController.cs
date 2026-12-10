using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SisMaster.Core.DomainObjects;
using SisMaster.WebApi.Core.Autorizacao;
using SisMaster.WebApi.Core.Controllers;
using SisMaster.WebApps.WebApi.Application.Services;
using SisMaster.WebApps.WebApi.Data;
using SisMaster.WebApps.WebApi.Domain.Associacao;
using SisMaster.WebApps.WebApi.Domain.Auditoria;
using SisMaster.WebApps.WebApi.Seguranca;

namespace SisMaster.WebApps.WebApi.Controllers;

/// <summary>Diretoria (mandato) e balanço (receitas e despesas) de um período da associação. Só a gestão.</summary>
[Route("api/associacoes/{id:guid}/periodos/{periodoId:guid}")]
[IdEh(Recurso.Associacao)]
[Authorize(Policy = Politicas.Gestao)]
public class PeriodosController(DiretoriaDoPeriodoServico diretoria, BalancoDoPeriodoServico balanco, CampeonatoDbContext contexto, IAuditoria auditoria) : MainController
{
    public sealed record CargoRequest(string? Cargo, Guid? PessoaId, string? Nome, DateOnly? Inicio, DateOnly? Fim);
    public sealed record DiretoriaRequest(List<CargoRequest>? Cargos);
    public sealed record DespesaRequest(Guid? TemporadaId, DateOnly Data, string? Descricao, CategoriaDeDespesa Categoria, decimal Valor, string? Referencia);

    private async Task<ActionResult> Executar(Func<Task<ActionResult>> acao)
    {
        try { return await acao(); }
        catch (DomainException ex) { AdicionarErro(ex.Message); return CustomResponse(); }
    }

    // ---- diretoria

    [HttpGet("diretoria")]
    public Task<ActionResult> ListarDiretoria(Guid id, Guid periodoId, CancellationToken ct) =>
        Executar(async () => CustomResponse(await diretoria.ListarAsync(id, periodoId, ct)));

    /// <summary>Ponto de partida para o editor (não grava): origem = anterior (diretoria do período anterior) ou pagina (lista da página pública).</summary>
    [HttpGet("diretoria/modelo")]
    public Task<ActionResult> Modelo(Guid id, Guid periodoId, [FromQuery] string? origem, CancellationToken ct) =>
        Executar(async () => CustomResponse(await diretoria.ModeloAsync(id, periodoId, origem == "pagina" ? "pagina" : "anterior", ct)));

    [HttpPut("diretoria")]
    public Task<ActionResult> SalvarDiretoria(Guid id, Guid periodoId, [FromBody] DiretoriaRequest corpo, CancellationToken ct) => Executar(async () =>
    {
        var itens = (corpo.Cargos ?? []).Select(c => new CargoItem(c.Cargo, c.PessoaId, c.Nome, c.Inicio, c.Fim)).ToList();
        await diretoria.SalvarAsync(id, periodoId, itens, ct);
        auditoria.Registrar("DiretoriaDoPeriodoSalva", "PeriodoDaAssociacao", periodoId, $"{itens.Count} cargos");
        await contexto.Commit();
        return NoContent();
    });

    // ---- balanço

    [HttpGet("balanco")]
    public Task<ActionResult> Balanco(Guid id, Guid periodoId, [FromQuery] Guid? temporadaId, CancellationToken ct) =>
        Executar(async () => CustomResponse(await balanco.ObterAsync(id, periodoId, temporadaId, ct)));

    private static DespesaItem Item(DespesaRequest c) => new(c.TemporadaId, c.Data, c.Descricao, c.Categoria, c.Valor, c.Referencia);

    [HttpPost("despesas")]
    public Task<ActionResult> CriarDespesa(Guid id, Guid periodoId, [FromBody] DespesaRequest corpo, CancellationToken ct) => Executar(async () =>
    {
        var d = await balanco.CriarDespesaAsync(id, periodoId, Item(corpo), ct);
        auditoria.Registrar("DespesaLancada", "DespesaDoPeriodo", d.Id, $"{d.Descricao}: R$ {d.Valor:N2} em {d.Data:dd/MM/yyyy}");
        await contexto.Commit();
        return CustomResponse(new { d.Id });
    });

    [HttpPut("despesas/{despesaId:guid}")]
    public Task<ActionResult> AtualizarDespesa(Guid id, Guid periodoId, Guid despesaId, [FromBody] DespesaRequest corpo, CancellationToken ct) => Executar(async () =>
    {
        var d = await balanco.AtualizarDespesaAsync(id, periodoId, despesaId, Item(corpo), ct);
        auditoria.Registrar("DespesaAlterada", "DespesaDoPeriodo", d.Id, $"{d.Descricao}: R$ {d.Valor:N2} em {d.Data:dd/MM/yyyy}");
        await contexto.Commit();
        return NoContent();
    });

    [HttpDelete("despesas/{despesaId:guid}")]
    public Task<ActionResult> ExcluirDespesa(Guid id, Guid periodoId, Guid despesaId, CancellationToken ct) => Executar(async () =>
    {
        var d = await balanco.ExcluirDespesaAsync(id, periodoId, despesaId, ct);
        auditoria.Registrar("DespesaExcluida", "DespesaDoPeriodo", d.Id, $"{d.Descricao}: R$ {d.Valor:N2} em {d.Data:dd/MM/yyyy}");
        await contexto.Commit();
        return NoContent();
    });
}
