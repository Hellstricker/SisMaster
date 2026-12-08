using SisMaster.Core.Data;

namespace SisMaster.WebApps.WebApi.Domain.Noticias;

public interface INoticiaRepository : IRepository<Noticia>
{
    Task<Noticia?> ObterPorIdAsync(Guid id, CancellationToken ct = default);
    void Adicionar(Noticia noticia);
    void Remover(Noticia noticia);
}
