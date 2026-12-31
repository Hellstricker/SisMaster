using SisMaster.WebApps.WebApi.Domain;
using Microsoft.EntityFrameworkCore;
using SisMaster.Core.DomainObjects;
using SisMaster.WebApps.WebApi.Data;
using SisMaster.WebApps.WebApi.Domain.Associacao;
using SisMaster.WebApps.WebApi.Domain.Participantes;

namespace SisMaster.WebApps.WebApi.Application.Services;

public sealed record DespesaItem(Guid? TemporadaId, DateOnly Data, string? Descricao, CategoriaDeDespesa Categoria, decimal Valor, string? Referencia);

/// <summary>
/// Balanço do período. Receitas: pagamentos ativos (anuidade, taxa de torneio e cobrança final) das fichas das temporadas do período, (estornos não contam; o pagamento adiantado, antes de o período começar, também é do período). Despesas: lançadas à mão. Só a gestão vê.
/// </summary>
public class BalancoDoPeriodoServico(CampeonatoDbContext contexto, DevidoDaFichaServico devidoDaFicha)
{
    private async Task<PeriodoDaAssociacao> PeriodoAsync(Guid associacaoId, Guid periodoId, CancellationToken ct) =>
        await contexto.PeriodosDaAssociacao.AsNoTracking().FirstOrDefaultAsync(p => p.Id == periodoId && p.AssociacaoId == associacaoId, ct)
        ?? throw new DomainException("Período não encontrado");

    public async Task<object> ObterAsync(Guid associacaoId, Guid periodoId, Guid? temporadaId, CancellationToken ct)
    {
        var periodo = await PeriodoAsync(associacaoId, periodoId, ct);
        var temporadas = await contexto.Temporadas.AsNoTracking().Where(t => t.PeriodoId == periodoId)
            .Select(t => new { t.Id, Campeonato = t.Campeonato.Nome, Rotulo = t.Edicao == null ? t.Periodo.Nome : t.Periodo.Nome + " — " + t.Edicao }).ToListAsync(ct);
        if (temporadaId is { } tid && temporadas.All(t => t.Id != tid)) throw new DomainException("Esta temporada não é deste período");

        // ---- receitas
        var pagamentos = await contexto.Inscricoes.AsNoTracking()
            .Where(i => i.Temporada!.PeriodoId == periodoId && (temporadaId == null || i.TemporadaId == temporadaId))
            .SelectMany(i => i.Pagamentos)
            .Where(p => p.EstornadoEm == null)
            .Select(p => new { p.Tipo, p.Valor, p.ValorAnuidade }).ToListAsync(ct);
        // valor que o provedor recebeu a mais e ainda não foi devolvido nem compensado: não é receita, é a devolver
        var aDevolver = await contexto.Inscricoes.AsNoTracking()
            .Where(i => i.Temporada!.PeriodoId == periodoId && (temporadaId == null || i.TemporadaId == temporadaId))
            .SelectMany(i => i.Pagamentos).Where(p => p.EstornadoEm == null && p.ExcedenteRecebido > 0m && p.ExcedenteResolvidoEm == null)
            .SumAsync(p => (decimal?)p.ExcedenteRecebido, ct) ?? 0m;
        // a anuidade é receita do período, sem campeonato: no filtro por campeonato ela não entra
        var anuidades = temporadaId is null ? pagamentos.Where(p => p.ValorAnuidade > 0m).ToList() : [];
        // anuidade de quem se associou sem campeonato (pedido direto): é do período e não tem ficha
        var anuidadesDiretas = temporadaId is null
            ? await contexto.PagamentosDaAssociacao.AsNoTracking().Where(p => p.EstornadoEm == null && contexto.AssociacoesDoPeriodo.Any(a => a.Id == p.AssociacaoDoPeriodoId && a.PeriodoId == periodoId)).Select(p => p.Valor).ToListAsync(ct)
            : [];
        var taxas = pagamentos.Where(p => p.Tipo == TipoPagamento.Taxa && p.Valor - p.ValorAnuidade > 0m).ToList();
        var saldos = pagamentos.Where(p => p.Tipo == TipoPagamento.Saldo).ToList();
        var receitas = new[]
        {
            new { Origem = "Anuidades (associados)", Pagamentos = anuidades.Count + anuidadesDiretas.Count, Valor = anuidades.Sum(p => p.ValorAnuidade) + anuidadesDiretas.Sum() },
            new { Origem = "Taxas de torneio", Pagamentos = taxas.Count, Valor = taxas.Sum(p => p.Valor - p.ValorAnuidade) },
            new { Origem = "Cobrança final / parcelas", Pagamentos = saldos.Count, Valor = saldos.Sum(p => p.Valor) },
        };
        var totalReceitas = receitas.Sum(r => r.Valor);

        // ---- a receber: o saldo em aberto das fichas com cobrança final
        var comCobranca = await contexto.Inscricoes.AsNoTracking().Include(i => i.Pagamentos)
            .Where(i => i.Temporada!.PeriodoId == periodoId && (temporadaId == null || i.TemporadaId == temporadaId) && i.Lancamentos.Any())
            .ToListAsync(ct);
        var saldoAReceber = comCobranca.Sum(i => Math.Max(i.Saldo ?? 0m, 0m));

        // ---- a receber: taxa e anuidade das fichas aprovadas que ainda aguardam o pagamento da taxa
        var aguardando = await contexto.Inscricoes.AsNoTracking().Include(i => i.Pagamentos).Include(i => i.Categorias)
            .Where(i => i.Temporada!.PeriodoId == periodoId && !i.Lancamentos.Any(l => l.Geracao > 0)
                && (i.Adesao!.Status == StatusInscricaoCategoria.AguardandoPagamento || i.Categorias.Any(c => c.Status == StatusInscricaoCategoria.AguardandoPagamento)))
            .ToListAsync(ct);
        aguardando = aguardando.Where(i => !i.TaxaPaga).ToList();
        decimal taxasAReceber = 0m, anuidadesAReceber = 0m;
        // a anuidade é uma só por pessoa no período: se ela tem mais de uma ficha aguardando, a anuidade conta na primeira (por campeonato e ficha)
        var anuidadeJaContada = new HashSet<Guid>();
        var devidos = new Dictionary<Guid, DevidoDaFicha>();
        foreach (var grupo in aguardando.GroupBy(i => i.TemporadaId))
        {
            var temporada = await contexto.Temporadas.AsNoTracking().Include(t => t.Periodo).FirstAsync(t => t.Id == grupo.Key, ct);
            foreach (var par in await devidoDaFicha.CalcularEmLoteAsync(grupo.ToList(), temporada, ct)) devidos[par.Key] = par.Value;
        }
        foreach (var ficha in aguardando.OrderBy(i => i.TemporadaId).ThenBy(i => i.Id))
        {
            var d = devidos[ficha.Id];
            var anuidade = d.Anuidade > 0m && anuidadeJaContada.Add(ficha.PessoaId) ? d.Anuidade : 0m;
            if (temporadaId is { } alvo && ficha.TemporadaId != alvo) continue;
            taxasAReceber += d.Torneio;
            anuidadesAReceber += anuidade;
        }
        if (temporadaId is { } filtro) aguardando = aguardando.Where(i => i.TemporadaId == filtro).ToList();
        // pedidos diretos aprovados que aguardam o pagamento da anuidade
        if (temporadaId is null && periodo.Anuidade is > 0m)
            anuidadesAReceber += periodo.Anuidade.Value * await contexto.AssociacoesDoPeriodo.AsNoTracking().CountAsync(a => a.PeriodoId == periodoId && a.Direta && a.Status == StatusDaAssociacao.AguardandoPagamento, ct);
        var aReceber = saldoAReceber + taxasAReceber + anuidadesAReceber;

        // ---- despesas
        var despesas = await contexto.DespesasDoPeriodo.AsNoTracking()
            .Where(d => d.PeriodoId == periodoId && (temporadaId == null || d.TemporadaId == temporadaId))
            .OrderByDescending(d => d.Data).ThenBy(d => d.Descricao).ToListAsync(ct);
        var nomes = temporadas.ToDictionary(t => t.Id, t => $"{t.Campeonato} {t.Rotulo}");
        var porCategoria = Enum.GetValues<CategoriaDeDespesa>().Select(c => new
        {
            Categoria = c.ToString(), Lancamentos = despesas.Count(d => d.Categoria == c), Valor = despesas.Where(d => d.Categoria == c).Sum(d => d.Valor)
        }).ToList();
        var totalDespesas = despesas.Sum(d => d.Valor);
        var idsDasDespesas = despesas.Select(d => d.Id).ToList();
        var comprovantes = (await contexto.ComprovantesDeDespesa.AsNoTracking().Where(c => idsDasDespesas.Contains(c.DespesaId))
                .OrderBy(c => c.EnviadoEm).Select(c => new { c.DespesaId, c.Id, Nome = c.NomeOriginal, c.Tamanho, TipoDoArquivo = c.Tipo }).ToListAsync(ct))
            .GroupBy(c => c.DespesaId).ToDictionary(g => g.Key, g => g.Select(c => (object)new { c.Id, c.Nome, c.Tamanho, c.TipoDoArquivo }).ToList());

        return new
        {
            Periodo = new
            {
                periodo.Id, periodo.Nome, Inicio = periodo.Inicio.ToString("yyyy-MM-dd"), Fim = periodo.Fim.ToString("yyyy-MM-dd"),
                periodo.ContasFechadas, ContasFechadasEm = RelogioLocal.DeUtc(periodo.ContasFechadasEm), periodo.ContasFechadasPor
            },
            Temporadas = temporadas.Select(t => new { t.Id, Nome = nomes[t.Id] }).ToList(),
            TemporadaId = temporadaId,
            TotalReceitas = totalReceitas,
            TotalDespesas = totalDespesas,
            Resultado = totalReceitas - totalDespesas,
            AReceber = aReceber,
            AReceberDetalhe = new { Taxas = taxasAReceber, Anuidades = anuidadesAReceber, CobrancaFinal = saldoAReceber, Fichas = aguardando.Count },
            ADevolver = aDevolver,
            Receitas = receitas,
            DespesasPorCategoria = porCategoria,
            Despesas = despesas.Select(d => new
            {
                d.Id, d.TemporadaId, Campeonato = d.TemporadaId is { } t && nomes.TryGetValue(t, out var n) ? n : null,
                Data = d.Data.ToString("yyyy-MM-dd"), d.Descricao, Categoria = d.Categoria.ToString(), d.Valor, d.Referencia,
                Comprovantes = comprovantes.TryGetValue(d.Id, out var cs) ? cs : []
            }).ToList()
        };
    }

    private async Task<DespesaDoPeriodo> ValidarEMontarAsync(PeriodoDaAssociacao periodo, DespesaItem item, DespesaDoPeriodo? existente, CancellationToken ct)
    {
        periodo.ExigirContasAbertas();
        if (item.Data < periodo.Inicio || item.Data > periodo.Fim)
            throw new DomainException($"A data da despesa deve cair dentro do período ({periodo.Inicio:dd/MM/yyyy} a {periodo.Fim:dd/MM/yyyy})");
        if (item.TemporadaId is { } t && !await contexto.Temporadas.AnyAsync(x => x.Id == t && x.PeriodoId == periodo.Id, ct))
            throw new DomainException("A temporada da despesa não é deste período");
        if (existente is null) return new DespesaDoPeriodo(periodo.Id, item.TemporadaId, item.Data, item.Descricao ?? string.Empty, item.Categoria, item.Valor, item.Referencia);
        existente.Definir(item.TemporadaId, item.Data, item.Descricao ?? string.Empty, item.Categoria, item.Valor, item.Referencia);
        return existente;
    }

    public async Task<DespesaDoPeriodo> CriarDespesaAsync(Guid associacaoId, Guid periodoId, DespesaItem item, CancellationToken ct)
    {
        var d = await ValidarEMontarAsync(await PeriodoAsync(associacaoId, periodoId, ct), item, null, ct);
        contexto.DespesasDoPeriodo.Add(d);
        return d;
    }

    public async Task<DespesaDoPeriodo> AtualizarDespesaAsync(Guid associacaoId, Guid periodoId, Guid despesaId, DespesaItem item, CancellationToken ct)
    {
        var periodo = await PeriodoAsync(associacaoId, periodoId, ct);
        var d = await contexto.DespesasDoPeriodo.FirstOrDefaultAsync(x => x.Id == despesaId && x.PeriodoId == periodoId, ct)
            ?? throw new DomainException("Despesa não encontrada");
        return await ValidarEMontarAsync(periodo, item, d, ct);
    }

    private async Task<DespesaDoPeriodo> DespesaAsync(Guid associacaoId, Guid periodoId, Guid despesaId, CancellationToken ct, bool alterando = false)
    {
        var periodo = await PeriodoAsync(associacaoId, periodoId, ct);
        if (alterando) periodo.ExigirContasAbertas();
        return await contexto.DespesasDoPeriodo.AsNoTracking().FirstOrDefaultAsync(x => x.Id == despesaId && x.PeriodoId == periodoId, ct)
            ?? throw new DomainException("Despesa não encontrada");
    }

    public async Task<ComprovanteDeDespesa> EnviarComprovanteAsync(Guid associacaoId, Guid periodoId, Guid despesaId, byte[] dados, string nome, string? usuario, CancellationToken ct)
    {
        var despesa = await DespesaAsync(associacaoId, periodoId, despesaId, ct, alterando: true);
        if (await contexto.ComprovantesDeDespesa.CountAsync(c => c.DespesaId == despesa.Id, ct) >= ComprovanteDeDespesa.MaximoPorDespesa)
            throw new DomainException($"Cada despesa aceita até {ComprovanteDeDespesa.MaximoPorDespesa} comprovantes");
        var c = new ComprovanteDeDespesa(despesa.Id, dados, nome, usuario, Relogio.UtcAgora);
        await contexto.ComprovantesDeDespesa.AddAsync(c, ct);
        return c;
    }

    public async Task<ComprovanteDeDespesa> ObterComprovanteAsync(Guid associacaoId, Guid periodoId, Guid despesaId, Guid comprovanteId, CancellationToken ct)
    {
        var despesa = await DespesaAsync(associacaoId, periodoId, despesaId, ct);
        return await contexto.ComprovantesDeDespesa.AsNoTracking().FirstOrDefaultAsync(c => c.Id == comprovanteId && c.DespesaId == despesa.Id, ct)
            ?? throw new DomainException("Comprovante não encontrado");
    }

    public async Task<ComprovanteDeDespesa> ExcluirComprovanteAsync(Guid associacaoId, Guid periodoId, Guid despesaId, Guid comprovanteId, CancellationToken ct)
    {
        var despesa = await DespesaAsync(associacaoId, periodoId, despesaId, ct, alterando: true);
        var c = await contexto.ComprovantesDeDespesa.FirstOrDefaultAsync(x => x.Id == comprovanteId && x.DespesaId == despesa.Id, ct)
            ?? throw new DomainException("Comprovante não encontrado");
        contexto.ComprovantesDeDespesa.Remove(c);
        return c;
    }

    private async Task<PeriodoDaAssociacao> PeriodoParaAlterarAsync(Guid associacaoId, Guid periodoId, CancellationToken ct) =>
        await contexto.PeriodosDaAssociacao.FirstOrDefaultAsync(p => p.Id == periodoId && p.AssociacaoId == associacaoId, ct)
        ?? throw new DomainException("Período não encontrado");

    public async Task<PeriodoDaAssociacao> FecharContasAsync(Guid associacaoId, Guid periodoId, string? usuario, CancellationToken ct)
    {
        var periodo = await PeriodoParaAlterarAsync(associacaoId, periodoId, ct);
        periodo.FecharContas(Relogio.UtcAgora, usuario);
        return periodo;
    }

    public async Task<PeriodoDaAssociacao> ReabrirContasAsync(Guid associacaoId, Guid periodoId, CancellationToken ct)
    {
        var periodo = await PeriodoParaAlterarAsync(associacaoId, periodoId, ct);
        periodo.ReabrirContas();
        return periodo;
    }

    public async Task<DespesaDoPeriodo> ExcluirDespesaAsync(Guid associacaoId, Guid periodoId, Guid despesaId, CancellationToken ct)
    {
        (await PeriodoAsync(associacaoId, periodoId, ct)).ExigirContasAbertas();
        var d = await contexto.DespesasDoPeriodo.FirstOrDefaultAsync(x => x.Id == despesaId && x.PeriodoId == periodoId, ct)
            ?? throw new DomainException("Despesa não encontrada");
        contexto.DespesasDoPeriodo.Remove(d);
        return d;
    }
}
