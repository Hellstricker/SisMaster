using SisMaster.WebApps.WebApi.Domain;
using Microsoft.EntityFrameworkCore;
using SisMaster.Core.DomainObjects;
using SisMaster.WebApps.WebApi.Data;
using SisMaster.WebApps.WebApi.Domain.Auditoria;
using SisMaster.WebApps.WebApi.Domain.Participantes;

namespace SisMaster.WebApps.WebApi.Application.Services;

/// <summary>Onde o arquivo já foi usado antes: o mesmo comprovante em outro pagamento da diretoria.</summary>
public sealed record UsoAnteriorDoComprovante(string Pessoa, string Tipo, decimal Valor, DateOnly Data, bool Estornado);

/// <summary>Comprovante que a própria pessoa enviou pelo site e que ainda não foi ligado a um pagamento.</summary>
public sealed record ComprovanteAConferir(Guid Id, string Nome, int Tamanho, string TipoDoArquivo, DateTime EnviadoEm, decimal? ValorInformado, IReadOnlyList<UsoAnteriorDoComprovante> UsadoAntes);

public sealed record ComprovanteEnviado(Guid Id, string Nome, int Tamanho, string TipoDoArquivo, IReadOnlyList<UsoAnteriorDoComprovante> UsadoAntes);

/// <summary>
/// Guarda comprovantes de pagamento e liga um deles a um pagamento. Arquivo já usado em outro pagamento só passa com um motivo
/// (fica na auditoria): serve para avisar de comprovante repetido, mas a diretoria pode decidir, por exemplo, quando um Pix cobre duas pessoas.
/// </summary>
public class ComprovantesServico(CampeonatoDbContext contexto, IAuditoria auditoria)
{
    public const int MotivoMinimo = 5;

    public async Task<ComprovanteEnviado> EnviarAsync(Guid inscricaoId, byte[] dados, string nome, string? usuario, CancellationToken ct)
    {
        if (!await contexto.Inscricoes.AnyAsync(i => i.Id == inscricaoId, ct))
            throw new DomainException("Inscrição não encontrada");

        var comprovante = new ComprovanteDePagamento(inscricaoId, dados, nome, usuario, Relogio.UtcAgora);
        var usos = await UsosDoArquivoAsync(comprovante.Hash, ct);
        contexto.ComprovantesDePagamento.Add(comprovante);
        await contexto.SaveChangesAsync(ct);
        return new ComprovanteEnviado(comprovante.Id, comprovante.NomeOriginal, comprovante.Tamanho, comprovante.Tipo, usos);
    }

    /// <summary>Comprovante enviado pela própria pessoa, pelo site: fica "a conferir"; só a diretoria o liga a um pagamento.</summary>
    public async Task<ComprovanteEnviado> EnviarDaPessoaAsync(Guid inscricaoId, byte[] dados, string nome, string? usuario, decimal? valorInformado, CancellationToken ct)
    {
        var comprovante = new ComprovanteDePagamento(inscricaoId, dados, nome, usuario, Relogio.UtcAgora, enviadoPelaPessoa: true, valorInformado: valorInformado);
        var usos = await UsosDoArquivoAsync(comprovante.Hash, ct);
        contexto.ComprovantesDePagamento.Add(comprovante);
        await contexto.SaveChangesAsync(ct);
        return new ComprovanteEnviado(comprovante.Id, comprovante.NomeOriginal, comprovante.Tamanho, comprovante.Tipo, usos);
    }

    /// <summary>Liga o comprovante ao pagamento recém-criado (antes do Commit do chamador). Sem comprovante, não faz nada.</summary>
    public async Task AnexarAsync(PagamentoInscricao pagamento, Guid? comprovanteId, string? motivoDeReuso, CancellationToken ct, bool compartilhado = false)
    {
        if (comprovanteId is null) return;

        var comprovante = await contexto.ComprovantesDePagamento.AsNoTracking().FirstOrDefaultAsync(c => c.Id == comprovanteId, ct)
            ?? throw new DomainException("Comprovante não encontrado");
        // Comprovante da equipe (um Pix para vários atletas): vale para mais de um pagamento; o controller já conferiu que é da equipe.
        if (!compartilhado)
        {
            if (comprovante.InscricaoId != pagamento.InscricaoId)
                throw new DomainException("Este comprovante foi enviado para outra ficha");
            if (await contexto.PagamentosInscricao.AnyAsync(p => p.ComprovanteId == comprovante.Id, ct))
                throw new DomainException("Este comprovante já está ligado a outro pagamento");
        }

        var usos = await UsosDoArquivoAsync(comprovante.Hash, ct, exceto: comprovante.Id);
        if (usos.Count > 0)
        {
            if ((motivoDeReuso ?? string.Empty).Trim().Length < MotivoMinimo)
                throw new DomainException("Este arquivo de comprovante já foi usado em outro pagamento. Informe o motivo para registrar mesmo assim");
            auditoria.Registrar("ComprovanteRepetido", "Inscricao", pagamento.InscricaoId,
                $"Comprovante {comprovante.NomeOriginal} já usado em {usos.Count} pagamento(s). Motivo: {motivoDeReuso!.Trim()}");
        }

        pagamento.AnexarComprovante(comprovante.Id, comprovante.NomeOriginal);
    }

    /// <summary>Os comprovantes que a pessoa enviou pelo site e a diretoria ainda não ligou a um pagamento (mais antigos primeiro).</summary>
    public async Task<IReadOnlyList<ComprovanteAConferir>> ListarAConferirAsync(Guid inscricaoId, CancellationToken ct)
    {
        var usados = contexto.PagamentosInscricao.Where(p => p.InscricaoId == inscricaoId && p.ComprovanteId != null).Select(p => p.ComprovanteId!.Value);
        var lista = await contexto.ComprovantesDePagamento.AsNoTracking()
            .Where(c => c.InscricaoId == inscricaoId && c.EnviadoPelaPessoa && !usados.Contains(c.Id))
            .OrderBy(c => c.EnviadoEm)
            .Select(c => new { c.Id, c.NomeOriginal, c.Tamanho, c.Tipo, c.EnviadoEm, c.ValorInformado, c.Hash })
            .ToListAsync(ct);
        var resultado = new List<ComprovanteAConferir>(lista.Count);
        foreach (var c in lista)
            resultado.Add(new ComprovanteAConferir(c.Id, c.NomeOriginal, c.Tamanho, c.Tipo, c.EnviadoEm, c.ValorInformado, await UsosDoArquivoAsync(c.Hash, ct, exceto: c.Id)));
        return resultado;
    }

    /// <summary>Quantos comprovantes enviados pela pessoa esperam conferência, por ficha (só as que têm algum).</summary>
    public async Task<IReadOnlyDictionary<Guid, int>> ContarAConferirAsync(IReadOnlyCollection<Guid> inscricaoIds, CancellationToken ct)
    {
        var usados = contexto.PagamentosInscricao.Where(p => p.ComprovanteId != null).Select(p => p.ComprovanteId!.Value);
        return await contexto.ComprovantesDePagamento.AsNoTracking()
            .Where(c => c.EnviadoPelaPessoa && inscricaoIds.Contains(c.InscricaoId) && !usados.Contains(c.Id))
            .GroupBy(c => c.InscricaoId)
            .Select(g => new { Id = g.Key, Quantos = g.Count() })
            .ToDictionaryAsync(x => x.Id, x => x.Quantos, ct);
    }

    /// <summary>Guarda o comprovante de um pagamento de equipe: fica na ficha de um dos atletas e serve para todos os que forem pagos junto.</summary>
    public Task<ComprovanteEnviado> EnviarDaEquipeAsync(IReadOnlySet<Guid> fichasDaEquipe, byte[] dados, string nome, string? usuario, CancellationToken ct)
    {
        if (fichasDaEquipe.Count == 0) throw new DomainException("A equipe ainda não tem atletas confirmados");
        return EnviarAsync(fichasDaEquipe.Order().First(), dados, nome, usuario, ct);
    }

    /// <summary>O comprovante foi guardado na ficha de algum atleta desta equipe?</summary>
    public Task<bool> EhDaEquipeAsync(Guid comprovanteId, IReadOnlySet<Guid> fichasDaEquipe, CancellationToken ct) =>
        contexto.ComprovantesDePagamento.AsNoTracking().AnyAsync(c => c.Id == comprovanteId && fichasDaEquipe.Contains(c.InscricaoId), ct);

    /// <summary>Pagamentos que já usam um comprovante com o mesmo conteúdo (estornados também: o arquivo continua usado).</summary>
    private async Task<IReadOnlyList<UsoAnteriorDoComprovante>> UsosDoArquivoAsync(string hash, CancellationToken ct, Guid? exceto = null)
    {
        var consulta =
            from p in contexto.PagamentosInscricao.AsNoTracking()
            join c in contexto.ComprovantesDePagamento.AsNoTracking() on p.ComprovanteId equals c.Id
            join i in contexto.Inscricoes.AsNoTracking() on p.InscricaoId equals i.Id
            where c.Hash == hash && (exceto == null || c.Id != exceto)
            select new { Pessoa = i.Pessoa.Nome, p.Tipo, p.Valor, p.Data, Estornado = p.EstornadoEm != null };
        var lista = await consulta.ToListAsync(ct);
        return lista.Select(x => new UsoAnteriorDoComprovante(x.Pessoa, x.Tipo.ToString(), x.Valor, x.Data, x.Estornado)).ToList();
    }
}
