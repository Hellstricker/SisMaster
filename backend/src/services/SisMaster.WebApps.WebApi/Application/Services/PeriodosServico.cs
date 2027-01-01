using Microsoft.EntityFrameworkCore;
using SisMaster.Core.DomainObjects;
using SisMaster.WebApps.WebApi.Data;
using SisMaster.WebApps.WebApi.Domain.Associacao;
using SisMaster.WebApps.WebApi.Domain.Participantes;

namespace SisMaster.WebApps.WebApi.Application.Services;

/// <summary>Períodos da associação: o ano dela (datas livres, padrão 1º de janeiro a 31 de dezembro), sem sobreposição entre si.</summary>
public class PeriodosServico(CampeonatoDbContext contexto)
{
    public async Task<IReadOnlyList<object>> ListarAsync(Guid associacaoId, CancellationToken ct)
    {
        var hoje = RelogioLocal.Hoje;
        var periodos = await contexto.PeriodosDaAssociacao.AsNoTracking().Where(p => p.AssociacaoId == associacaoId).OrderByDescending(p => p.Inicio).ToListAsync(ct);
        var mandatos = await contexto.Mandatos.AsNoTracking().Where(m => m.AssociacaoId == associacaoId).ToDictionaryAsync(m => m.Id, m => m.Nome, ct);
        var contagem = await contexto.Temporadas.AsNoTracking().Where(t => t.Periodo.AssociacaoId == associacaoId)
            .GroupBy(t => t.PeriodoId).Select(g => new { Id = g.Key, Quantas = g.Count() }).ToDictionaryAsync(x => x.Id, x => x.Quantas, ct);
        var idsDosPeriodos = periodos.Select(p => p.Id).ToList();
        var associados = await contexto.AssociadosEfetivados.AsNoTracking().Where(v => idsDosPeriodos.Contains(v.PeriodoId))
            .GroupBy(v => v.PeriodoId).Select(g => new { Id = g.Key, Quantos = g.Count() }).ToDictionaryAsync(x => x.Id, x => x.Quantos, ct);
        var pedidosPendentes = await contexto.AssociacoesDoPeriodo.AsNoTracking().Where(a => idsDosPeriodos.Contains(a.PeriodoId) && a.Direta && a.Status == StatusDaAssociacao.Pendente)
            .GroupBy(a => a.PeriodoId).Select(g => new { Id = g.Key, Quantos = g.Count() }).ToDictionaryAsync(x => x.Id, x => x.Quantos, ct);
        return periodos.Select(p => (object)new
        {
            p.Id, p.Nome,
            Inicio = p.Inicio.ToString("yyyy-MM-dd"), Fim = p.Fim.ToString("yyyy-MM-dd"),
            p.Anuidade, p.OcultoNoAssocieSe,
            p.MandatoId, MandatoNome = p.MandatoId is { } mid ? mandatos.GetValueOrDefault(mid) : null,
            p.ContasFechadas, ContasFechadasEm = RelogioLocal.DeUtc(p.ContasFechadasEm),
            Temporadas = contagem.GetValueOrDefault(p.Id),
            Associados = associados.GetValueOrDefault(p.Id),
            PedidosDeAssociacaoPendentes = pedidosPendentes.GetValueOrDefault(p.Id),
            Situacao = hoje < p.Inicio ? "Futuro" : hoje > p.Fim ? "Encerrado" : "EmAndamento"
        }).ToList();
    }

    /// <summary>
    /// Fichas que sustentam a associação: de temporada de associados, com algum pedido de categoria efetivado.
    /// A associação em si é gravada à parte (<see cref="AssociacaoDoPeriodo"/>) e mantida em dia a cada gravação; estas fichas servem para detalhar origem e valores.
    /// </summary>
    private IQueryable<Inscricao> FichasDeAssociadosDaAssociacao(Guid associacaoId) =>
        contexto.Inscricoes.AsNoTracking().Where(i => i.Temporada!.Periodo.AssociacaoId == associacaoId
            && i.Temporada!.Publico != TipoDePublico.Aberto
            && i.Categorias.Any(c => c.Status == StatusInscricaoCategoria.Efetivada));

    /// <summary>As pessoas associadas no período, sem precisar da associação (o período já a define).</summary>
    public async Task<HashSet<Guid>> PessoasAssociadasDoPeriodoAsync(Guid periodoId, CancellationToken ct) =>
        (await contexto.AssociadosEfetivados.AsNoTracking().Where(v => v.PeriodoId == periodoId).Select(v => v.PessoaId).ToListAsync(ct)).ToHashSet();

    /// <summary>As pessoas associadas no período (quem tem ficha efetivada em campeonato de associados dele).</summary>
    public async Task<HashSet<Guid>> PessoasAssociadasAsync(Guid associacaoId, Guid periodoId, CancellationToken ct) =>
        (await contexto.AssociadosEfetivados.AsNoTracking().Where(v => v.PeriodoId == periodoId && contexto.PeriodosDaAssociacao.Any(p => p.Id == v.PeriodoId && p.AssociacaoId == associacaoId))
            .Select(v => v.PessoaId).ToListAsync(ct)).ToHashSet();

    /// <summary>O quadro de associados de um período: cada pessoa uma vez, desde o primeiro pagamento da taxa e com onde se associou.</summary>
    public async Task<object?> AssociadosAsync(Guid associacaoId, Guid periodoId, CancellationToken ct)
    {
        var periodo = await contexto.PeriodosDaAssociacao.AsNoTracking().FirstOrDefaultAsync(p => p.Id == periodoId && p.AssociacaoId == associacaoId, ct);
        if (periodo is null) return null;
        var fichas = await FichasDeAssociadosDaAssociacao(associacaoId).Where(i => i.Temporada!.PeriodoId == periodoId)
            .Include(i => i.Pessoa).Include(i => i.Pagamentos).Include(i => i.Categorias).Include(i => i.Temporada!).ThenInclude(t => t.Campeonato).AsSplitQuery().ToListAsync(ct);
        // Antiguidade: o primeiro período em que cada pessoa foi associada (todos os períodos da associação).
        var doPeriodo = await contexto.AssociadosEfetivados.AsNoTracking().Where(v => v.PeriodoId == periodoId).ToDictionaryAsync(v => v.PessoaId, ct);
        var periodosDaAssociacao = await contexto.PeriodosDaAssociacao.AsNoTracking().Where(p => p.AssociacaoId == associacaoId).ToDictionaryAsync(p => p.Id, ct);
        var idsDosPeriodos = periodosDaAssociacao.Keys.ToList();
        var vinculos = (await contexto.AssociadosEfetivados.AsNoTracking().Where(v => idsDosPeriodos.Contains(v.PeriodoId)).ToListAsync(ct))
            .Select(v => new { v.PessoaId, v.PeriodoId, periodosDaAssociacao[v.PeriodoId].Inicio, periodosDaAssociacao[v.PeriodoId].Nome })
            .GroupBy(v => v.PessoaId).ToDictionary(g => g.Key, g => g.OrderBy(v => v.Inicio).ToList());
        // quem se associou direto (sem campeonato, sem ficha) também é associado do período
        var diretas = await contexto.AssociacoesDoPeriodo.AsNoTracking().Include(a => a.Pagamentos)
            .Where(a => a.PeriodoId == periodoId && a.Direta && a.Status == StatusDaAssociacao.Efetivada).ToListAsync(ct);
        var nomesDiretos = diretas.Select(a => a.PessoaId).ToList();
        var pessoasDiretas = await contexto.Pessoas.AsNoTracking().Where(p => nomesDiretos.Contains(p.Id)).ToDictionaryAsync(p => p.Id, ct);
        var associados = fichas.GroupBy(f => f.PessoaId).Where(g => doPeriodo.ContainsKey(g.Key)).Select(g =>
        {
            var primeiro = vinculos[g.Key][0];
            var pessoa = g.First().Pessoa;
            var taxas = g.SelectMany(f => f.Pagamentos).Where(p => p.Ativo && p.Tipo == TipoPagamento.Taxa).ToList();
            return new
            {
                PessoaId = g.Key, Nome = pessoa.Nome, Cpf = pessoa.Cpf.Numero,
                // Associado desde o primeiro período; "Renovou" quando já era associado em período anterior a este.
                PrimeiroPeriodo = primeiro.Nome, Renovou = primeiro.PeriodoId != periodoId,
                Desde = (doPeriodo[g.Key].Desde?.ToString("yyyy-MM-dd") ?? string.Empty),
                // só a ficha com categoria efetivada liga a pessoa a um campeonato; quem só se associou aparece como "Somente associação"
                Origem = string.Join(", ", g.Select(f => f.Categorias.Any(c => c.Status == StatusInscricaoCategoria.Efetivada) ? f.Temporada!.Campeonato.Nome : "Somente associação").Distinct().OrderBy(n => n)),
                Pago = taxas.Sum(p => p.Valor),
                InscricaoIds = g.Select(f => f.Id).ToList()
            };
        }).ToList();
        foreach (var d in diretas.Where(d => associados.All(x => x.PessoaId != d.PessoaId) && doPeriodo.ContainsKey(d.PessoaId)))
        {
            var pessoa = pessoasDiretas[d.PessoaId];
            var primeiro = vinculos[d.PessoaId][0];
            associados.Add(new
            {
                PessoaId = d.PessoaId, Nome = pessoa.Nome, Cpf = pessoa.Cpf.Numero,
                PrimeiroPeriodo = primeiro.Nome, Renovou = primeiro.PeriodoId != periodoId,
                Desde = (doPeriodo[d.PessoaId].Desde?.ToString("yyyy-MM-dd") ?? string.Empty),
                Origem = "Somente associação",
                Pago = d.TotalPago,
                InscricaoIds = new List<Guid>()
            });
        }
        associados = associados.OrderBy(a => a.Nome).ToList();
        // A renovar: associados do período anterior mais recente que tem quadro e que ainda não estão neste.
        var ids = associados.Select(a => a.PessoaId).ToHashSet();
        var anterior = vinculos.Values.SelectMany(v => v).Where(v => v.Inicio < periodo.Inicio).GroupBy(v => v.PeriodoId)
            .Select(g => g.First()).OrderByDescending(v => v.Inicio).FirstOrDefault();
        object? aRenovar = null;
        if (anterior is not null)
        {
            var faltam = vinculos.Where(kv => kv.Value.Any(v => v.PeriodoId == anterior.PeriodoId) && !ids.Contains(kv.Key)).Select(kv => kv.Key).ToList();
            var pessoas = await contexto.Pessoas.AsNoTracking().Where(p => faltam.Contains(p.Id)).OrderBy(p => p.Nome)
                .Select(p => new { PessoaId = p.Id, p.Nome, Cpf = p.Cpf.Numero, p.Email, p.Telefone }).ToListAsync(ct);
            aRenovar = new { PeriodoAnterior = anterior.Nome, Pessoas = pessoas };
        }
        return new
        {
            Periodo = new { periodo.Id, periodo.Nome, Inicio = periodo.Inicio.ToString("yyyy-MM-dd"), Fim = periodo.Fim.ToString("yyyy-MM-dd"), periodo.Anuidade },
            Associados = associados,
            ARenovar = aRenovar
        };
    }

    public async Task<PeriodoDaAssociacao> CriarAsync(Guid associacaoId, string? nome, DateOnly inicio, DateOnly fim, decimal? anuidade, CancellationToken ct, Guid? mandatoId = null, bool ocultoNoAssocieSe = false)
    {
        if (!await contexto.Associacoes.AnyAsync(a => a.Id == associacaoId, ct)) throw new DomainException("Associação não encontrada");
        var periodo = new PeriodoDaAssociacao(associacaoId, nome ?? string.Empty, inicio, fim, anuidade);
        periodo.DefinirMandato(mandatoId);
        periodo.DefinirOcultoNoAssocieSe(ocultoNoAssocieSe);
        await ConferirSemSobreposicaoAsync(associacaoId, periodo.Id, inicio, fim, ct);
        await ConferirMandatoAsync(associacaoId, periodo.Id, periodo.Nome, periodo.MandatoId, inicio, fim, ct);
        contexto.PeriodosDaAssociacao.Add(periodo);
        await contexto.SaveChangesAsync(ct);
        return periodo;
    }

    public async Task<PeriodoDaAssociacao> AtualizarAsync(Guid associacaoId, Guid periodoId, string? nome, DateOnly inicio, DateOnly fim, decimal? anuidade, Guid? mandatoId, CancellationToken ct, bool ocultoNoAssocieSe = false)
    {
        var periodo = await contexto.PeriodosDaAssociacao.FirstOrDefaultAsync(p => p.Id == periodoId && p.AssociacaoId == associacaoId, ct)
            ?? throw new DomainException("Período não encontrado");
        periodo.Definir(nome ?? string.Empty, inicio, fim, anuidade);
        periodo.DefinirMandato(mandatoId);
        periodo.DefinirOcultoNoAssocieSe(ocultoNoAssocieSe);
        await ConferirSemSobreposicaoAsync(associacaoId, periodo.Id, inicio, fim, ct);
        await ConferirMandatoAsync(associacaoId, periodo.Id, periodo.Nome, periodo.MandatoId, inicio, fim, ct);
        await contexto.SaveChangesAsync(ct);
        return periodo;
    }

    /// <summary>O período de um mandato tem de ser da mesma associação, ficar dentro das datas dele e ser seguido aos demais períodos do mandato.</summary>
    private async Task ConferirMandatoAsync(Guid associacaoId, Guid periodoId, string nome, Guid? mandatoId, DateOnly inicio, DateOnly fim, CancellationToken ct)
    {
        if (mandatoId is not { } id) return;
        var mandato = await contexto.Mandatos.AsNoTracking().FirstOrDefaultAsync(m => m.Id == id && m.AssociacaoId == associacaoId, ct)
            ?? throw new DomainException("Mandato não encontrado nesta associação");
        var outros = await contexto.PeriodosDaAssociacao.AsNoTracking().Where(p => p.MandatoId == id && p.Id != periodoId).ToListAsync(ct);
        mandato.ValidarPeriodos(outros.Select(p => (p.Nome, p.Inicio, p.Fim)).Append((nome, inicio, fim)));
    }

    private async Task ConferirSemSobreposicaoAsync(Guid associacaoId, Guid ignorar, DateOnly inicio, DateOnly fim, CancellationToken ct)
    {
        // A regra mora no domínio (SobrepoeCom); a associação tem poucos períodos, então a conferência é feita em memória.
        var periodos = await contexto.PeriodosDaAssociacao.AsNoTracking().Where(p => p.AssociacaoId == associacaoId && p.Id != ignorar).ToListAsync(ct);
        var outro = periodos.FirstOrDefault(p => p.SobrepoeCom(inicio, fim));
        if (outro is not null)
            throw new DomainException($"As datas se sobrepõem ao período {outro.Nome} ({outro.Inicio:dd/MM/yyyy} a {outro.Fim:dd/MM/yyyy})");
    }

    /// <summary>
    /// O período de uma temporada nova: o escolhido (se for desta associação) ou o que contém o meio do ano da temporada;
    /// se não há, cria o do ano (1º de janeiro a 31 de dezembro, sem anuidade até a diretoria definir).
    /// </summary>
    public async Task<(Guid Id, int AnoDoInicio)> ParaTemporadaAsync(Guid associacaoId, int ano, Guid? escolhido, CancellationToken ct)
    {
        if (escolhido is { } id)
        {
            var doEscolhido = await contexto.PeriodosDaAssociacao.AsNoTracking().Where(p => p.Id == id && p.AssociacaoId == associacaoId).Select(p => new { p.Id, p.Inicio }).FirstOrDefaultAsync(ct)
                ?? throw new DomainException("Período não encontrado nesta associação");
            return (doEscolhido.Id, doEscolhido.Inicio.Year);
        }
        var meio = new DateOnly(ano, 7, 1);
        var existente = await contexto.PeriodosDaAssociacao.AsNoTracking().Where(p => p.AssociacaoId == associacaoId && p.Inicio <= meio && p.Fim >= meio).Select(p => new { p.Id, p.Inicio }).FirstOrDefaultAsync(ct);
        if (existente is not null) return (existente.Id, existente.Inicio.Year);
        var criado = await CriarAsync(associacaoId, ano.ToString(), new DateOnly(ano, 1, 1), new DateOnly(ano, 12, 31), null, ct);
        return (criado.Id, ano);
    }
}
