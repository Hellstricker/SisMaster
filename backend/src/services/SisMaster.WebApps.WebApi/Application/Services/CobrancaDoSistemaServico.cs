using SisMaster.WebApps.WebApi.Domain;
using Microsoft.EntityFrameworkCore;
using SisMaster.Core.DomainObjects;
using SisMaster.WebApps.WebApi.Data;
using SisMaster.WebApps.WebApi.Domain.Associacao;
using SisMaster.WebApps.WebApi.Domain.Faturamento;

namespace SisMaster.WebApps.WebApi.Application.Services;

public sealed record CustoItem(string? Descricao, CategoriaDeCusto Categoria, PeriodicidadeDoCusto Periodicidade, decimal Valor, DateOnly? DataDoPagamento, DateOnly CompetenciaInicio, DateOnly? CompetenciaFim, string? Observacao);

/// <summary>
/// Cobrança do uso do sistema por associado em cada período (só o Administrador). O valor base sai dos custos do sistema no período, divididos pelos
/// associados (apurados ou previstos), mais a margem; a cobrança guarda uma cópia do cálculo e o valor cobrado pode ser diferente do base.
/// </summary>
public class CobrancaDoSistemaServico(CampeonatoDbContext contexto, PeriodosServico periodos)
{
    // ---- custos

    public async Task<object> ListarCustosAsync(Guid? periodoId, CancellationToken ct)
    {
        var custos = await contexto.CustosDoSistema.AsNoTracking().OrderBy(c => c.Descricao).ToListAsync(ct);
        PeriodoDaAssociacao? periodo = periodoId is { } p ? await contexto.PeriodosDaAssociacao.AsNoTracking().FirstOrDefaultAsync(x => x.Id == p, ct) : null;
        if (periodoId is not null && periodo is null) throw new DomainException("Período não encontrado");
        return new
        {
            Custos = custos.Select(c => new
            {
                c.Id, c.Descricao, Categoria = c.Categoria.ToString(), Periodicidade = c.Periodicidade.ToString(), c.Valor,
                DataDoPagamento = c.DataDoPagamento?.ToString("yyyy-MM-dd"), CompetenciaInicio = c.CompetenciaInicio.ToString("yyyy-MM-dd"), CompetenciaFim = c.CompetenciaFim?.ToString("yyyy-MM-dd"), c.Observacao,
                NoPeriodo = periodo is null ? (decimal?)null : c.ValorNoPeriodo(periodo.Inicio, periodo.Fim)
            }).ToList(),
            TotalNoPeriodo = periodo is null ? (decimal?)null : custos.Sum(c => c.ValorNoPeriodo(periodo.Inicio, periodo.Fim))
        };
    }

    public CustoDoSistema CriarCusto(CustoItem i)
    {
        var c = new CustoDoSistema(i.Descricao ?? string.Empty, i.Categoria, i.Periodicidade, i.Valor, i.DataDoPagamento, i.CompetenciaInicio, i.CompetenciaFim, i.Observacao);
        contexto.CustosDoSistema.Add(c);
        return c;
    }

    public async Task<CustoDoSistema> AtualizarCustoAsync(Guid id, CustoItem i, CancellationToken ct)
    {
        var c = await contexto.CustosDoSistema.FirstOrDefaultAsync(x => x.Id == id, ct) ?? throw new DomainException("Custo não encontrado");
        c.Definir(i.Descricao ?? string.Empty, i.Categoria, i.Periodicidade, i.Valor, i.DataDoPagamento, i.CompetenciaInicio, i.CompetenciaFim, i.Observacao);
        return c;
    }

    public async Task<CustoDoSistema> ExcluirCustoAsync(Guid id, CancellationToken ct)
    {
        var c = await contexto.CustosDoSistema.FirstOrDefaultAsync(x => x.Id == id, ct) ?? throw new DomainException("Custo não encontrado");
        contexto.CustosDoSistema.Remove(c);
        return c;
    }

    // ---- apuração e período

    private sealed record Apuracao(decimal Custo, int Apurados, int Usados, decimal MargemPercentual, int? Previstos, decimal CustoPorAssociado, decimal Margem, decimal? ValorBase);

    private async Task<PeriodoDaAssociacao> PeriodoAsync(Guid periodoId, CancellationToken ct) =>
        await contexto.PeriodosDaAssociacao.AsNoTracking().Include(p => p.Associacao).FirstOrDefaultAsync(p => p.Id == periodoId, ct)
        ?? throw new DomainException("Período não encontrado");

    private async Task<Apuracao> ApurarAsync(PeriodoDaAssociacao periodo, CancellationToken ct)
    {
        var custos = await contexto.CustosDoSistema.AsNoTracking().ToListAsync(ct);
        var custo = custos.Sum(c => c.ValorNoPeriodo(periodo.Inicio, periodo.Fim));
        var apurados = (await periodos.PessoasAssociadasAsync(periodo.AssociacaoId, periodo.Id, ct)).Count;
        var parametros = await contexto.ParametrosDeCobranca.AsNoTracking().FirstOrDefaultAsync(p => p.PeriodoId == periodo.Id, ct);
        var margem = parametros?.MargemPercentual ?? 0m;
        var usados = parametros?.AssociadosPrevistos ?? apurados;
        if (usados <= 0) return new Apuracao(custo, apurados, 0, margem, parametros?.AssociadosPrevistos, 0m, 0m, null);
        var cpa = Math.Round(custo / usados, 2, MidpointRounding.AwayFromZero);
        var baseValor = Math.Round(custo / usados * (1m + margem / 100m), 2, MidpointRounding.AwayFromZero);
        return new Apuracao(custo, apurados, usados, margem, parametros?.AssociadosPrevistos, cpa, baseValor - cpa, baseValor);
    }

    private static string Situacao(decimal cobrado, decimal pago) =>
        cobrado <= 0m ? "SemCobranca" : pago >= cobrado ? "Paga" : pago > 0m ? "PagaParcialmente" : "Cobrada";

    public async Task<object> ObterPeriodoAsync(Guid periodoId, CancellationToken ct)
    {
        var periodo = await PeriodoAsync(periodoId, ct);
        var a = await ApurarAsync(periodo, ct);
        var cobrancas = await contexto.CobrancasDoPeriodo.AsNoTracking().Where(c => c.PeriodoId == periodoId).OrderBy(c => c.Numero).ToListAsync(ct);
        var pagamentos = await contexto.PagamentosDaCobranca.AsNoTracking().Where(p => p.PeriodoId == periodoId).OrderBy(p => p.Data).ThenBy(p => p.Id).ToListAsync(ct);
        var cobrado = cobrancas.Sum(c => c.Total);
        var pago = pagamentos.Where(p => p.Ativo).Sum(p => p.Valor);
        var jaCobrados = cobrancas.Sum(c => c.Quantidade);
        return new
        {
            Periodo = new
            {
                periodo.Id, periodo.Nome, Inicio = periodo.Inicio.ToString("yyyy-MM-dd"), Fim = periodo.Fim.ToString("yyyy-MM-dd"),
                AssociacaoId = periodo.AssociacaoId, Associacao = periodo.Associacao.Nome
            },
            Parametros = new { MargemPercentual = a.MargemPercentual, AssociadosPrevistos = a.Previstos },
            Apuracao = new
            {
                CustoDoPeriodo = a.Custo, AssociadosApurados = a.Apurados, AssociadosUsados = a.Usados,
                CustoPorAssociado = a.CustoPorAssociado, MargemPorAssociado = a.Margem, ValorBase = a.ValorBase
            },
            AssociadosJaCobrados = jaCobrados,
            AssociadosACobrar = Math.Max(a.Apurados - jaCobrados, 0),
            Cobrancas = cobrancas.Select(c => new
            {
                c.Id, c.Numero, Complementar = c.Numero > 1, GeradaEm = RelogioLocal.DeUtc(c.GeradaEm), c.GeradaPor, c.CustoDoPeriodo, c.AssociadosUsados,
                c.MargemPercentual, c.ValorBase, c.ValorCobrado, c.Quantidade, c.Total, c.Observacao
            }).ToList(),
            Pagamentos = pagamentos.Select(p => new
            {
                p.Id, Data = p.Data.ToString("yyyy-MM-dd"), Forma = p.Forma.ToString(), p.Valor, p.Observacao, p.RegistradoPor, p.Ativo,
                EstornadoEm = RelogioLocal.DeUtc(p.EstornadoEm), p.MotivoEstorno
            }).ToList(),
            Resumo = new { Cobrado = cobrado, Pago = pago, Saldo = cobrado - pago, Situacao = Situacao(cobrado, pago) }
        };
    }

    public async Task SalvarParametrosAsync(Guid periodoId, decimal margem, int? previstos, CancellationToken ct)
    {
        await PeriodoAsync(periodoId, ct);
        var p = await contexto.ParametrosDeCobranca.FirstOrDefaultAsync(x => x.PeriodoId == periodoId, ct);
        if (p is null) contexto.ParametrosDeCobranca.Add(new ParametrosDeCobranca(periodoId, margem, previstos));
        else p.Definir(margem, previstos);
    }

    public async Task<CobrancaDoPeriodo> GerarCobrancaAsync(Guid periodoId, decimal? valorCobrado, string? observacao, string? usuario, CancellationToken ct)
    {
        var periodo = await PeriodoAsync(periodoId, ct);
        var a = await ApurarAsync(periodo, ct);
        var existentes = await contexto.CobrancasDoPeriodo.AsNoTracking().Where(c => c.PeriodoId == periodoId).Select(c => new { c.Numero, c.Quantidade }).ToListAsync(ct);
        var quantidade = a.Apurados - existentes.Sum(c => c.Quantidade);
        if (a.Apurados == 0 || a.ValorBase is null) throw new DomainException("O período ainda não tem associados para cobrar");
        if (quantidade <= 0) throw new DomainException("Todos os associados apurados já foram cobrados");
        var cobranca = new CobrancaDoPeriodo(periodoId, existentes.Count == 0 ? 1 : existentes.Max(c => c.Numero) + 1, Relogio.UtcAgora, usuario, a.Custo, a.Usados,
            a.MargemPercentual, a.ValorBase.Value, valorCobrado ?? a.ValorBase.Value, quantidade, observacao);
        contexto.CobrancasDoPeriodo.Add(cobranca);
        return cobranca;
    }

    public async Task<PagamentoDaCobranca> RegistrarPagamentoAsync(Guid periodoId, DateOnly data, FormaDePagamentoDoSistema forma, decimal valor, string? observacao, string? usuario, CancellationToken ct)
    {
        await PeriodoAsync(periodoId, ct);
        var pagamento = new PagamentoDaCobranca(periodoId, data, forma, valor, observacao, usuario);
        contexto.PagamentosDaCobranca.Add(pagamento);
        return pagamento;
    }

    public async Task<PagamentoDaCobranca> EstornarPagamentoAsync(Guid pagamentoId, string? motivo, CancellationToken ct)
    {
        var p = await contexto.PagamentosDaCobranca.FirstOrDefaultAsync(x => x.Id == pagamentoId, ct) ?? throw new DomainException("Pagamento não encontrado");
        p.Estornar(Relogio.UtcAgora, motivo);
        return p;
    }

    // ---- visão geral

    public async Task<object> VisaoGeralAsync(CancellationToken ct)
    {
        var todos = await contexto.PeriodosDaAssociacao.AsNoTracking().Include(p => p.Associacao).OrderByDescending(p => p.Inicio).ToListAsync(ct);
        var cobrancas = (await contexto.CobrancasDoPeriodo.AsNoTracking().ToListAsync(ct)).GroupBy(c => c.PeriodoId).ToDictionary(g => g.Key, g => g.ToList());
        var pagamentos = (await contexto.PagamentosDaCobranca.AsNoTracking().Where(p => p.EstornadoEm == null).ToListAsync(ct)).GroupBy(p => p.PeriodoId).ToDictionary(g => g.Key, g => g.Sum(p => p.Valor));
        var linhas = new List<object>();
        decimal totalCobrado = 0m, totalPago = 0m;
        foreach (var p in todos)
        {
            var a = await ApurarAsync(p, ct);
            var cs = cobrancas.GetValueOrDefault(p.Id) ?? [];
            var cobrado = cs.Sum(c => c.Total);
            var pago = pagamentos.GetValueOrDefault(p.Id);
            var ultima = cs.OrderByDescending(c => c.Numero).FirstOrDefault();
            totalCobrado += cobrado; totalPago += pago;
            linhas.Add(new
            {
                PeriodoId = p.Id, Periodo = p.Nome, AssociacaoId = p.AssociacaoId, Associacao = p.Associacao.Nome,
                Associados = a.Apurados, ValorBase = a.ValorBase, ValorCobrado = ultima?.ValorCobrado,
                Cobrado = cobrado, Pago = pago, Saldo = cobrado - pago, Situacao = Situacao(cobrado, pago)
            });
        }
        return new { TotalCobrado = totalCobrado, TotalPago = totalPago, EmAberto = totalCobrado - totalPago, Periodos = linhas };
    }
}
