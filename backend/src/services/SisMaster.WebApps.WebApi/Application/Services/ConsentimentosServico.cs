using Microsoft.EntityFrameworkCore;
using SisMaster.Core.DomainObjects;
using SisMaster.WebApps.WebApi.Data;
using SisMaster.WebApps.WebApi.Domain.Auditoria;
using SisMaster.WebApps.WebApi.Domain.Participantes;

namespace SisMaster.WebApps.WebApi.Application.Services;

/// <summary>Autorizações (LGPD) de uma pessoa: o que aceitou, a versão do texto e quando, e a revogação a pedido do titular.</summary>
public class ConsentimentosServico(CampeonatoDbContext contexto, IAuditoria auditoria)
{
    /// <summary>As autorizações da pessoa dona da ficha, da mais recente para a mais antiga.</summary>
    public async Task<IReadOnlyList<object>?> ListarDaFichaAsync(Guid inscricaoId, CancellationToken ct)
    {
        var pessoaId = await contexto.Inscricoes.AsNoTracking().Where(i => i.Id == inscricaoId).Select(i => (Guid?)i.PessoaId).FirstOrDefaultAsync(ct);
        if (pessoaId is null) return null;
        var lista = await contexto.ConsentimentosRegistrados.AsNoTracking().Where(c => c.PessoaId == pessoaId).OrderByDescending(c => c.ConcedidoEm).ToListAsync(ct);
        return lista.Select(c => (object)new
        {
            c.Id, c.InscricaoId, Finalidade = c.Finalidade.ToString(), c.Versao,
            ConcedidoEm = RelogioLocal.DeUtc(c.ConcedidoEm), Vigente = c.Vigente,
            RevogadoEm = RelogioLocal.DeUtc(c.RevogadoEm), c.MotivoDaRevogacao, c.RevogadoPor
        }).ToList();
    }

    public async Task RevogarAsync(Guid inscricaoId, Guid consentimentoId, string motivo, string? usuario, CancellationToken ct)
    {
        var pessoaId = await contexto.Inscricoes.AsNoTracking().Where(i => i.Id == inscricaoId).Select(i => (Guid?)i.PessoaId).FirstOrDefaultAsync(ct)
            ?? throw new DomainException("Inscrição não encontrada");
        var consentimento = await contexto.ConsentimentosRegistrados.FirstOrDefaultAsync(c => c.Id == consentimentoId && c.PessoaId == pessoaId, ct)
            ?? throw new DomainException("Autorização não encontrada para esta pessoa");
        consentimento.Revogar(motivo, usuario);
        auditoria.Registrar("RevogacaoDeConsentimento", "Inscricao", inscricaoId,
            $"Autorização de {consentimento.Finalidade} (versão {consentimento.Versao}) revogada. Motivo: {consentimento.MotivoDaRevogacao}");
        await contexto.SaveChangesAsync(ct);
    }
}
