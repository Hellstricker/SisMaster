using Microsoft.EntityFrameworkCore;
using SisMaster.Core.Data;
using SisMaster.WebApps.WebApi.Domain.Associacao;
using SisMaster.WebApps.WebApi.Domain.Participantes;

namespace SisMaster.WebApps.WebApi.Data.Repositories;

public class DescontoIndividualRepository : IDescontoIndividualRepository
{
    private readonly CampeonatoDbContext _context;

    public DescontoIndividualRepository(CampeonatoDbContext context) => _context = context;

    public IUnitOfWork UnitOfWork => _context;

    public async Task<IReadOnlyList<TipoDeDescontoIndividual>> ListarTiposAsync(Guid temporadaId, CancellationToken ct = default) =>
        await _context.TiposDeDescontoIndividual.Where(t => t.TemporadaId == temporadaId).OrderBy(t => t.Nome).ToListAsync(ct);

    public async Task<TipoDeDescontoIndividual?> ObterTipoAsync(Guid tipoId, CancellationToken ct = default) =>
        await _context.TiposDeDescontoIndividual.FirstOrDefaultAsync(t => t.Id == tipoId, ct);

    public void AdicionarTipo(TipoDeDescontoIndividual tipo) => _context.TiposDeDescontoIndividual.Add(tipo);
    public void RemoverTipo(TipoDeDescontoIndividual tipo) => _context.TiposDeDescontoIndividual.Remove(tipo);

    public async Task<IReadOnlyDictionary<Guid, List<DescontoIndividual>>> ListarPorFichasAsync(IReadOnlyCollection<Guid> inscricaoIds, CancellationToken ct = default)
    {
        if (inscricaoIds.Count == 0) return new Dictionary<Guid, List<DescontoIndividual>>();
        var lista = await _context.DescontosIndividuais.Where(d => inscricaoIds.Contains(d.InscricaoId)).OrderBy(d => d.CriadoEm).ToListAsync(ct);
        return lista.GroupBy(d => d.InscricaoId).ToDictionary(g => g.Key, g => g.ToList());
    }

    public async Task<DescontoIndividual?> ObterAsync(Guid descontoId, CancellationToken ct = default) =>
        await _context.DescontosIndividuais.FirstOrDefaultAsync(d => d.Id == descontoId, ct);

    public void Adicionar(DescontoIndividual desconto) => _context.DescontosIndividuais.Add(desconto);
    public void Remover(DescontoIndividual desconto) => _context.DescontosIndividuais.Remove(desconto);
}
