using Microsoft.EntityFrameworkCore;
using SisMaster.Core.DomainObjects;
using SisMaster.WebApps.WebApi.Data;
using SisMaster.WebApps.WebApi.Domain.Associacao;

namespace SisMaster.WebApps.WebApi.Application.Services;

public sealed record CargoItem(string? Cargo, Guid? PessoaId, string? Nome, DateOnly? Inicio, DateOnly? Fim);

/// <summary>
/// Mandatos (gestões eleitas, de duração livre) e a diretoria de cada um: cargos com a pessoa (do cadastro ou só o nome) e as datas do cargo.
/// Mandatos da mesma associação não se sobrepõem; os períodos de um mandato são seguidos e ficam dentro das datas dele.
/// </summary>
public class MandatosServico(CampeonatoDbContext contexto, PeriodosServico periodos)
{
    public const int MaximoDeCargos = 30;

    private async Task<Mandato> MandatoAsync(Guid associacaoId, Guid mandatoId, CancellationToken ct) =>
        await contexto.Mandatos.FirstOrDefaultAsync(m => m.Id == mandatoId && m.AssociacaoId == associacaoId, ct)
        ?? throw new DomainException("Mandato não encontrado");

    private static string Iso(DateOnly d) => d.ToString("yyyy-MM-dd");

    // ---- mandatos

    public async Task<IReadOnlyList<object>> ListarAsync(Guid associacaoId, CancellationToken ct)
    {
        var hoje = RelogioLocal.Hoje;
        var mandatos = await contexto.Mandatos.AsNoTracking().Where(m => m.AssociacaoId == associacaoId).OrderByDescending(m => m.Inicio).ToListAsync(ct);
        var doMandato = (await contexto.PeriodosDaAssociacao.AsNoTracking().Where(p => p.AssociacaoId == associacaoId && p.MandatoId != null)
            .OrderBy(p => p.Inicio).Select(p => new { p.MandatoId, p.Nome }).ToListAsync(ct))
            .GroupBy(p => p.MandatoId!.Value).ToDictionary(g => g.Key, g => g.Select(p => p.Nome).ToList());
        var cargos = await contexto.CargosDoMandato.AsNoTracking().Where(c => contexto.Mandatos.Any(m => m.Id == c.MandatoId && m.AssociacaoId == associacaoId))
            .GroupBy(c => c.MandatoId).Select(g => new { Id = g.Key, Quantos = g.Count() }).ToDictionaryAsync(x => x.Id, x => x.Quantos, ct);
        return mandatos.Select(m => (object)new
        {
            m.Id, m.Nome, Inicio = Iso(m.Inicio), Fim = Iso(m.Fim),
            Periodos = doMandato.GetValueOrDefault(m.Id) ?? [],
            Cargos = cargos.GetValueOrDefault(m.Id),
            Situacao = hoje < m.Inicio ? "Futuro" : hoje > m.Fim ? "Encerrado" : "EmAndamento"
        }).ToList();
    }

    public async Task<Mandato> CriarAsync(Guid associacaoId, string? nome, DateOnly inicio, DateOnly fim, CancellationToken ct)
    {
        if (!await contexto.Associacoes.AnyAsync(a => a.Id == associacaoId, ct)) throw new DomainException("Associação não encontrada");
        var mandato = new Mandato(associacaoId, nome ?? string.Empty, inicio, fim);
        await ConferirSemSobreposicaoAsync(associacaoId, mandato.Id, inicio, fim, ct);
        contexto.Mandatos.Add(mandato);
        await contexto.SaveChangesAsync(ct);
        return mandato;
    }

    public async Task<Mandato> AtualizarAsync(Guid associacaoId, Guid mandatoId, string? nome, DateOnly inicio, DateOnly fim, CancellationToken ct)
    {
        var mandato = await MandatoAsync(associacaoId, mandatoId, ct);
        mandato.Definir(nome ?? string.Empty, inicio, fim);
        await ConferirSemSobreposicaoAsync(associacaoId, mandato.Id, inicio, fim, ct);
        var doMandato = await contexto.PeriodosDaAssociacao.AsNoTracking().Where(p => p.MandatoId == mandatoId).ToListAsync(ct);
        mandato.ValidarPeriodos(doMandato.Select(p => (p.Nome, p.Inicio, p.Fim)));
        await contexto.SaveChangesAsync(ct);
        return mandato;
    }

    /// <summary>Só se exclui um mandato sem períodos; a diretoria dele vai junto.</summary>
    public async Task ExcluirAsync(Guid associacaoId, Guid mandatoId, CancellationToken ct)
    {
        var mandato = await MandatoAsync(associacaoId, mandatoId, ct);
        if (await contexto.PeriodosDaAssociacao.AnyAsync(p => p.MandatoId == mandatoId, ct))
            throw new DomainException("Este mandato tem períodos. Tire os períodos do mandato antes de excluí-lo");
        contexto.Mandatos.Remove(mandato);
        await contexto.SaveChangesAsync(ct);
    }

    private async Task ConferirSemSobreposicaoAsync(Guid associacaoId, Guid ignorar, DateOnly inicio, DateOnly fim, CancellationToken ct)
    {
        var outros = await contexto.Mandatos.AsNoTracking().Where(m => m.AssociacaoId == associacaoId && m.Id != ignorar).ToListAsync(ct);
        var outro = outros.FirstOrDefault(m => m.SobrepoeCom(inicio, fim));
        if (outro is not null)
            throw new DomainException($"As datas se sobrepõem ao mandato {outro.Nome} ({outro.Inicio:dd/MM/yyyy} a {outro.Fim:dd/MM/yyyy})");
    }

    // ---- diretoria

    public async Task<object> DiretoriaAsync(Guid associacaoId, Guid mandatoId, CancellationToken ct)
    {
        var mandato = await MandatoAsync(associacaoId, mandatoId, ct);
        var doMandato = await contexto.PeriodosDaAssociacao.AsNoTracking().Where(p => p.MandatoId == mandatoId).ToListAsync(ct);
        var associadosIds = new HashSet<Guid>();
        foreach (var p in doMandato) associadosIds.UnionWith(await periodos.PessoasAssociadasAsync(associacaoId, p.Id, ct));
        var associados = await contexto.Pessoas.AsNoTracking().Where(p => associadosIds.Contains(p.Id)).OrderBy(p => p.Nome)
            .Select(p => new { PessoaId = p.Id, p.Nome }).ToListAsync(ct);
        var cargos = await contexto.CargosDoMandato.AsNoTracking().Where(c => c.MandatoId == mandatoId).OrderBy(c => c.Ordem).ToListAsync(ct);
        return new
        {
            Mandato = new { mandato.Id, mandato.Nome, Inicio = Iso(mandato.Inicio), Fim = Iso(mandato.Fim) },
            Associados = associados,
            Cargos = cargos.Select(c => new
            {
                c.Cargo, c.PessoaId, c.Nome, Inicio = Iso(c.Inicio), Fim = Iso(c.Fim),
                // só um aviso: quem está na diretoria não precisa ser associado
                AssociadoNoMandato = c.PessoaId is { } p && associadosIds.Contains(p)
            }).ToList()
        };
    }

    /// <summary>Substitui a diretoria do mandato inteira (a ordem é a da lista). Cargo sem datas = as datas do mandato.</summary>
    public async Task SalvarDiretoriaAsync(Guid associacaoId, Guid mandatoId, IReadOnlyList<CargoItem> itens, CancellationToken ct)
    {
        var mandato = await MandatoAsync(associacaoId, mandatoId, ct);
        if (itens.Count > MaximoDeCargos) throw new DomainException($"A diretoria pode ter até {MaximoDeCargos} cargos");
        var ids = itens.Where(i => i.PessoaId is not null).Select(i => i.PessoaId!.Value).Distinct().ToList();
        var nomes = await contexto.Pessoas.AsNoTracking().Where(p => ids.Contains(p.Id)).ToDictionaryAsync(p => p.Id, p => p.Nome, ct);
        if (ids.Any(i => !nomes.ContainsKey(i))) throw new DomainException("Pessoa não encontrada");

        var novos = itens.Select((i, ordem) => new CargoDoMandato(mandatoId, i.Cargo ?? string.Empty, i.PessoaId,
            i.PessoaId is { } p ? nomes[p] : i.Nome, i.Inicio ?? mandato.Inicio, i.Fim ?? mandato.Fim, ordem)).ToList();
        contexto.CargosDoMandato.RemoveRange(await contexto.CargosDoMandato.Where(c => c.MandatoId == mandatoId).ToListAsync(ct));
        contexto.CargosDoMandato.AddRange(novos);
    }

    /// <summary>Um ponto de partida para o editor (não grava): a diretoria do mandato anterior que tem cargos.</summary>
    public async Task<IReadOnlyList<object>> ModeloAsync(Guid associacaoId, Guid mandatoId, CancellationToken ct)
    {
        var mandato = await MandatoAsync(associacaoId, mandatoId, ct);
        var anterior = await contexto.Mandatos.AsNoTracking()
            .Where(m => m.AssociacaoId == associacaoId && m.Fim < mandato.Inicio && contexto.CargosDoMandato.Any(c => c.MandatoId == m.Id))
            .OrderByDescending(m => m.Fim).FirstOrDefaultAsync(ct);
        if (anterior is null) return [];
        return (await contexto.CargosDoMandato.AsNoTracking().Where(c => c.MandatoId == anterior.Id).OrderBy(c => c.Ordem).ToListAsync(ct))
            .Select(c => (object)new { c.Cargo, c.PessoaId, c.Nome }).ToList();
    }
}
