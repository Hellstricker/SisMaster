using SisMaster.Core.Data;
using SisMaster.WebApps.WebApi.Domain.Associacao;

namespace SisMaster.WebApps.WebApi.Domain.Participantes;

public interface IDescontoIndividualRepository : IRepository<DescontoIndividual>
{
    Task<IReadOnlyList<TipoDeDescontoIndividual>> ListarTiposAsync(Guid temporadaId, CancellationToken ct = default);
    Task<TipoDeDescontoIndividual?> ObterTipoAsync(Guid tipoId, CancellationToken ct = default);
    void AdicionarTipo(TipoDeDescontoIndividual tipo);
    void RemoverTipo(TipoDeDescontoIndividual tipo);

    /// <summary>Descontos individuais das fichas (rastreados), agrupados por ficha.</summary>
    Task<IReadOnlyDictionary<Guid, List<DescontoIndividual>>> ListarPorFichasAsync(IReadOnlyCollection<Guid> inscricaoIds, CancellationToken ct = default);

    Task<DescontoIndividual?> ObterAsync(Guid descontoId, CancellationToken ct = default);
    void Adicionar(DescontoIndividual desconto);
    void Remover(DescontoIndividual desconto);
}
