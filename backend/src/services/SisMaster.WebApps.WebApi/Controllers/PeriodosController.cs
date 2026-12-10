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
public class PeriodosController(DiretoriaDoPeriodoServico diretoria, BalancoDoPeriodoServico balanco, CampeonatoDbContext contexto, IAuditoria auditoria,
    SisMaster.WebApi.Core.Usuarios.IAcessoDoUsuario acesso) : MainController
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

    /// <summary>Anexa um comprovante (JPG, PNG ou PDF, até 5 MB) à despesa; até 5 por despesa.</summary>
    [HttpPost("despesas/{despesaId:guid}/comprovantes")]
    [RequestSizeLimit(Domain.Participantes.ComprovanteDePagamento.TamanhoMaximo + 100 * 1024)]
    public Task<ActionResult> EnviarComprovante(Guid id, Guid periodoId, Guid despesaId, IFormFile? arquivo, CancellationToken ct) => Executar(async () =>
    {
        if (arquivo is null || arquivo.Length == 0) { AdicionarErro("Escolha um arquivo"); return CustomResponse(); }
        if (arquivo.Length > Domain.Participantes.ComprovanteDePagamento.TamanhoMaximo) { AdicionarErro("O comprovante deve ter até 5 MB"); return CustomResponse(); }
        using var memoria = new MemoryStream();
        await arquivo.CopyToAsync(memoria, ct);
        var c = await balanco.EnviarComprovanteAsync(id, periodoId, despesaId, memoria.ToArray(), arquivo.FileName, acesso.Id, ct);
        auditoria.Registrar("ComprovanteDeDespesaEnviado", "DespesaDoPeriodo", despesaId, $"{c.NomeOriginal} ({c.Tamanho / 1024} KB)");
        await contexto.Commit();
        return CustomResponse(new { c.Id, Nome = c.NomeOriginal, c.Tamanho, TipoDoArquivo = c.Tipo });
    });

    [HttpGet("despesas/{despesaId:guid}/comprovantes/{comprovanteId:guid}")]
    public async Task<ActionResult> ObterComprovante(Guid id, Guid periodoId, Guid despesaId, Guid comprovanteId, CancellationToken ct)
    {
        try
        {
            var c = await balanco.ObterComprovanteAsync(id, periodoId, despesaId, comprovanteId, ct);
            Response.Headers.CacheControl = "private, no-store";
            Response.Headers.XContentTypeOptions = "nosniff";
            return File(c.Dados, c.Tipo);
        }
        catch (DomainException) { return NotFound(); }
    }

    [HttpDelete("despesas/{despesaId:guid}/comprovantes/{comprovanteId:guid}")]
    public Task<ActionResult> ExcluirComprovante(Guid id, Guid periodoId, Guid despesaId, Guid comprovanteId, CancellationToken ct) => Executar(async () =>
    {
        var c = await balanco.ExcluirComprovanteAsync(id, periodoId, despesaId, comprovanteId, ct);
        auditoria.Registrar("ComprovanteDeDespesaExcluido", "DespesaDoPeriodo", despesaId, c.NomeOriginal);
        await contexto.Commit();
        return NoContent();
    });

    /// <summary>Fecha as contas do período: depois disso as despesas e os comprovantes não mudam e o período não é editado.</summary>
    [HttpPost("fechar-contas")]
    public Task<ActionResult> FecharContas(Guid id, Guid periodoId, CancellationToken ct) => Executar(async () =>
    {
        var p = await balanco.FecharContasAsync(id, periodoId, acesso.Id, ct);
        auditoria.Registrar("ContasFechadas", "PeriodoDaAssociacao", p.Id, $"Contas do período {p.Nome} fechadas");
        await contexto.Commit();
        return NoContent();
    });

    public sealed record ReabrirRequest(string? Motivo);

    [HttpPost("reabrir-contas")]
    public Task<ActionResult> ReabrirContas(Guid id, Guid periodoId, [FromBody] ReabrirRequest corpo, CancellationToken ct) => Executar(async () =>
    {
        var motivo = corpo.Motivo?.Trim() ?? string.Empty;
        if (motivo.Length < 5) throw new DomainException("Informe o motivo de reabrir as contas (pelo menos 5 letras)");
        var p = await balanco.ReabrirContasAsync(id, periodoId, ct);
        auditoria.Registrar("ContasReabertas", "PeriodoDaAssociacao", p.Id, $"Contas do período {p.Nome} reabertas. Motivo: {motivo}");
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
