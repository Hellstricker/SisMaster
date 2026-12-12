using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SisMaster.Core.DomainObjects;
using SisMaster.WebApi.Core.Autorizacao;
using SisMaster.WebApi.Core.Controllers;
using SisMaster.WebApi.Core.Usuarios;
using SisMaster.WebApps.WebApi.Application.Services;
using SisMaster.WebApps.WebApi.Data;
using SisMaster.WebApps.WebApi.Domain.Auditoria;
using SisMaster.WebApps.WebApi.Domain.Faturamento;

namespace SisMaster.WebApps.WebApi.Controllers;

/// <summary>Cobrança do uso do sistema por associado e período: custos, valor base, cobranças e pagamentos. Só o Administrador (global); a associação não vê nada daqui.</summary>
[Route("api/cobranca-sistema")]
[Authorize(Policy = Politicas.SomenteAdministrador)]
public class CobrancaDoSistemaController(CobrancaDoSistemaServico servico, CampeonatoDbContext contexto, IAuditoria auditoria, IAcessoDoUsuario acesso) : MainController
{
    public sealed record CustoRequest(string? Descricao, CategoriaDeCusto Categoria, PeriodicidadeDoCusto Periodicidade, decimal Valor, DateOnly? DataDoPagamento, DateOnly CompetenciaInicio, DateOnly? CompetenciaFim, string? Observacao);
    public sealed record ParametrosRequest(decimal MargemPercentual, int? AssociadosPrevistos);
    public sealed record CobrancaRequest(decimal? ValorCobrado, string? Observacao);
    public sealed record PagamentoRequest(DateOnly Data, FormaDePagamentoDoSistema Forma, decimal Valor, string? Observacao);
    public sealed record EstornoRequest(string? Motivo);

    private async Task<ActionResult> Executar(Func<Task<ActionResult>> acao)
    {
        try { return await acao(); }
        catch (DomainException ex) { AdicionarErro(ex.Message); return CustomResponse(); }
    }

    private static CustoItem Item(CustoRequest c) => new(c.Descricao, c.Categoria, c.Periodicidade, c.Valor, c.DataDoPagamento, c.CompetenciaInicio, c.CompetenciaFim, c.Observacao);

    [HttpGet("visao-geral")]
    public Task<ActionResult> VisaoGeral(CancellationToken ct) => Executar(async () => CustomResponse(await servico.VisaoGeralAsync(ct)));

    // ---- custos

    [HttpGet("custos")]
    public Task<ActionResult> Custos([FromQuery] Guid? periodoId, CancellationToken ct) => Executar(async () => CustomResponse(await servico.ListarCustosAsync(periodoId, ct)));

    [HttpPost("custos")]
    public Task<ActionResult> CriarCusto([FromBody] CustoRequest corpo, CancellationToken ct) => Executar(async () =>
    {
        var c = servico.CriarCusto(Item(corpo));
        auditoria.Registrar("CustoDoSistemaCriado", "CustoDoSistema", c.Id, $"{c.Descricao}: R$ {c.Valor:N2} ({c.Periodicidade})");
        await contexto.Commit();
        return CustomResponse(new { c.Id });
    });

    [HttpPut("custos/{custoId:guid}")]
    public Task<ActionResult> AtualizarCusto(Guid custoId, [FromBody] CustoRequest corpo, CancellationToken ct) => Executar(async () =>
    {
        var c = await servico.AtualizarCustoAsync(custoId, Item(corpo), ct);
        auditoria.Registrar("CustoDoSistemaAlterado", "CustoDoSistema", c.Id, $"{c.Descricao}: R$ {c.Valor:N2} ({c.Periodicidade})");
        await contexto.Commit();
        return NoContent();
    });

    [HttpDelete("custos/{custoId:guid}")]
    public Task<ActionResult> ExcluirCusto(Guid custoId, CancellationToken ct) => Executar(async () =>
    {
        var c = await servico.ExcluirCustoAsync(custoId, ct);
        auditoria.Registrar("CustoDoSistemaExcluido", "CustoDoSistema", c.Id, $"{c.Descricao}: R$ {c.Valor:N2}");
        await contexto.Commit();
        return NoContent();
    });

    // ---- período

    [HttpGet("periodos/{periodoId:guid}")]
    public Task<ActionResult> Periodo(Guid periodoId, CancellationToken ct) => Executar(async () => CustomResponse(await servico.ObterPeriodoAsync(periodoId, ct)));

    [HttpPut("periodos/{periodoId:guid}/parametros")]
    public Task<ActionResult> Parametros(Guid periodoId, [FromBody] ParametrosRequest corpo, CancellationToken ct) => Executar(async () =>
    {
        await servico.SalvarParametrosAsync(periodoId, corpo.MargemPercentual, corpo.AssociadosPrevistos, ct);
        auditoria.Registrar("ParametrosDeCobrancaSalvos", "PeriodoDaAssociacao", periodoId,
            $"margem {corpo.MargemPercentual:N2}%, associados previstos: {(corpo.AssociadosPrevistos?.ToString() ?? "apurados")}");
        await contexto.Commit();
        return NoContent();
    });

    [HttpPost("periodos/{periodoId:guid}/cobrancas")]
    public Task<ActionResult> GerarCobranca(Guid periodoId, [FromBody] CobrancaRequest corpo, CancellationToken ct) => Executar(async () =>
    {
        var c = await servico.GerarCobrancaAsync(periodoId, corpo.ValorCobrado, corpo.Observacao, acesso.Id, ct);
        auditoria.Registrar("CobrancaDoPeriodoGerada", "PeriodoDaAssociacao", periodoId,
            $"#{c.Numero}: {c.Quantidade} associados x R$ {c.ValorCobrado:N2} (base R$ {c.ValorBase:N2}) = R$ {c.Total:N2}");
        await contexto.Commit();
        return CustomResponse(new { c.Id, c.Numero });
    });

    [HttpPost("periodos/{periodoId:guid}/pagamentos")]
    public Task<ActionResult> RegistrarPagamento(Guid periodoId, [FromBody] PagamentoRequest corpo, CancellationToken ct) => Executar(async () =>
    {
        var p = await servico.RegistrarPagamentoAsync(periodoId, corpo.Data, corpo.Forma, corpo.Valor, corpo.Observacao, acesso.Id, ct);
        auditoria.Registrar("PagamentoDaCobrancaRegistrado", "PeriodoDaAssociacao", periodoId, $"R$ {p.Valor:N2} em {p.Data:dd/MM/yyyy} ({p.Forma})");
        await contexto.Commit();
        return CustomResponse(new { p.Id });
    });

    [HttpPost("pagamentos/{pagamentoId:guid}/estornar")]
    public Task<ActionResult> Estornar(Guid pagamentoId, [FromBody] EstornoRequest corpo, CancellationToken ct) => Executar(async () =>
    {
        var p = await servico.EstornarPagamentoAsync(pagamentoId, corpo.Motivo, ct);
        auditoria.Registrar("PagamentoDaCobrancaEstornado", "PeriodoDaAssociacao", p.PeriodoId, $"R$ {p.Valor:N2}: {p.MotivoEstorno}");
        await contexto.Commit();
        return NoContent();
    });
}
