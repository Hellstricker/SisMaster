using Microsoft.EntityFrameworkCore;
using SisMaster.Core.Data;
using SisMaster.WebApps.WebApi.Domain.Noticias;

namespace SisMaster.WebApps.WebApi.Data.Repositories;

public class NoticiaRepository : INoticiaRepository
{
    private readonly CampeonatoDbContext _context;

    public NoticiaRepository(CampeonatoDbContext context) => _context = context;

    public IUnitOfWork UnitOfWork => _context;

    public async Task<Noticia?> ObterPorIdAsync(Guid id, CancellationToken ct = default) =>
        await _context.Noticias.FirstOrDefaultAsync(n => n.Id == id, ct);

    public void Adicionar(Noticia noticia) => _context.Noticias.Add(noticia);

    public void Remover(Noticia noticia) => _context.Noticias.Remove(noticia);
}
