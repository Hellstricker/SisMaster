using Microsoft.EntityFrameworkCore;
using SisMaster.Core.DomainObjects;
using SisMaster.WebApps.WebApi.Data;
using SisMaster.WebApps.WebApi.Domain.Participantes;

namespace SisMaster.WebApps.WebApi.Application.Services;

/// <summary>
/// "Parcelas" da Minha conta: a pessoa vê a cobrança das próprias fichas (valor, saldo, parcelas) e envia o comprovante de um pagamento.
/// O comprovante enviado por ela fica "a conferir": só a diretoria registra o pagamento (e liga o arquivo a ele). Nada aqui dá baixa.
/// </summary>
public class ParcelasDaMinhaContaServico(CampeonatoDbContext contexto, IPessoaRepository pessoas, ComprovantesServico comprovantes)
{
    /// <summary>Quantos comprovantes "a conferir" cada ficha pode ter ao mesmo tempo (a diretoria resolve e abre espaço).</summary>
    public const int MaximoAConferir = 5;

    public async Task<object> ListarAsync(string contaId, DateOnly hoje, CancellationToken ct)
    {
        var pessoa = await pessoas.ObterPorContaAsync(contaId, ct);
        if (pessoa is null) return new { Fichas = Array.Empty<object>() };

        var fichas = await contexto.Inscricoes.AsNoTracking().AsSplitQuery()
            .Include(i => i.Pagamentos)
            .Include(i => i.Temporada!).ThenInclude(t => t.Campeonato)
            .Where(i => i.PessoaId == pessoa.Id && i.Lancamentos.Any(l => l.Geracao > 0))
            .OrderByDescending(i => i.DataEnvio)
            .ToListAsync(ct);

        var ids = fichas.Select(f => f.Id).ToList();
        var enviados = await contexto.ComprovantesDePagamento.AsNoTracking()
            .Where(c => ids.Contains(c.InscricaoId) && c.EnviadoPelaPessoa)
            .Select(c => new { c.Id, c.InscricaoId, c.NomeOriginal, c.EnviadoEm, c.ValorInformado })
            .ToListAsync(ct);
        var usados = (await contexto.PagamentosInscricao.AsNoTracking()
            .Where(p => ids.Contains(p.InscricaoId) && p.ComprovanteId != null)
            .Select(p => p.ComprovanteId!.Value).ToListAsync(ct)).ToHashSet();

        var itens = fichas.Select(f =>
        {
            var t = f.Temporada!;
            var parcelas = ParcelasDaFicha.Calcular(t, f, hoje);
            var meus = enviados.Where(c => c.InscricaoId == f.Id).OrderByDescending(c => c.EnviadoEm).ToList();
            return new
            {
                f.Id,
                Campeonato = t.Campeonato.Nome,
                Ano = t.Ano,
                ValorFinal = f.ValorFinal,
                Pago = f.TotalPago,
                f.Saldo,
                Parcelas = parcelas.Select(p => new
                {
                    p.Numero,
                    Vencimento = p.Vencimento.ToString("yyyy-MM-dd"),
                    p.Valor,
                    p.Pago,
                    Situacao = p.Situacao.ToString(),
                    p.DiasEmAtraso
                }),
                Comprovantes = meus.Select(c => new
                {
                    c.Id,
                    Nome = c.NomeOriginal,
                    EnviadoEm = RelogioLocal.DeUtc(c.EnviadoEm),
                    c.ValorInformado,
                    // "A conferir" enquanto a diretoria não registrar o pagamento com este arquivo.
                    Situacao = usados.Contains(c.Id) ? "Conferido" : "AConferir"
                }),
                PodeEnviar = f.Saldo > 0m && meus.Count(c => !usados.Contains(c.Id)) < MaximoAConferir
            };
        }).ToList();

        return new { Fichas = itens };
    }

    public async Task<ComprovanteEnviado> EnviarComprovanteAsync(string contaId, Guid inscricaoId, byte[] dados, string nome, decimal? valorInformado, CancellationToken ct)
    {
        var pessoa = await pessoas.ObterPorContaAsync(contaId, ct) ?? throw new DomainException("Cadastro não encontrado");
        var ficha = await contexto.Inscricoes.AsNoTracking().FirstOrDefaultAsync(i => i.Id == inscricaoId && i.PessoaId == pessoa.Id, ct)
            ?? throw new DomainException("Inscrição não encontrada");   // de outra conta: igual a inexistente
        if (!ficha.CobrancaGerada) throw new DomainException("Esta inscrição ainda não tem cobrança");
        if (valorInformado is <= 0m or > 1_000_000m) throw new DomainException("Informe um valor válido ou deixe em branco");

        var usados = contexto.PagamentosInscricao.Where(p => p.InscricaoId == inscricaoId && p.ComprovanteId != null).Select(p => p.ComprovanteId!.Value);
        var aConferir = await contexto.ComprovantesDePagamento.CountAsync(c => c.InscricaoId == inscricaoId && c.EnviadoPelaPessoa && !usados.Contains(c.Id), ct);
        if (aConferir >= MaximoAConferir)
            throw new DomainException("Você já tem comprovantes esperando conferência. Aguarde a diretoria registrar os pagamentos");

        return await comprovantes.EnviarDaPessoaAsync(inscricaoId, dados, nome, contaId, valorInformado, ct);
    }
}
