using Microsoft.EntityFrameworkCore;
using SisMaster.WebApps.WebApi.Data;
using SisMaster.WebApps.WebApi.Domain;

namespace SisMaster.WebApps.WebApi.Application.Services;

/// <summary>Autorizações (LGPD) de uma pessoa: o que aceitou, a versão do texto, quando e para qual período. Só consulta: o aceite vale para o período e não se revoga.</summary>
public class ConsentimentosServico(CampeonatoDbContext contexto)
{
    /// <summary>As autorizações da pessoa dona da ficha, da mais recente para a mais antiga.</summary>
    public async Task<IReadOnlyList<object>?> ListarDaFichaAsync(Guid inscricaoId, CancellationToken ct)
    {
        var pessoaId = await contexto.Inscricoes.AsNoTracking().Where(i => i.Id == inscricaoId).Select(i => (Guid?)i.PessoaId).FirstOrDefaultAsync(ct);
        if (pessoaId is null) return null;
        var periodos = await contexto.PeriodosDaAssociacao.AsNoTracking().ToDictionaryAsync(p => p.Id, p => p.Nome, ct);
        var lista = await contexto.ConsentimentosRegistrados.AsNoTracking().Where(c => c.PessoaId == pessoaId).OrderByDescending(c => c.ConcedidoEm).ToListAsync(ct);
        return lista.Select(c => (object)new
        {
            c.Id, c.InscricaoId, Finalidade = c.Finalidade.ToString(), c.Versao,
            ConcedidoEm = Relogio.DeUtc(c.ConcedidoEm), c.PeriodoId, PeriodoNome = periodos.GetValueOrDefault(c.PeriodoId)
        }).ToList();
    }
}
