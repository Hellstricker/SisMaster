using Microsoft.EntityFrameworkCore;
using SisMaster.Core.DomainObjects;
using SisMaster.WebApps.WebApi.Data;
using SisMaster.WebApps.WebApi.Domain.Associacao;
using SisMaster.WebApps.WebApi.Domain.Auditoria;
using SisMaster.WebApps.WebApi.Domain.Pagamentos;
using SisMaster.WebApps.WebApi.Domain.Participantes;

namespace SisMaster.WebApps.WebApi.Application.Services;

public sealed record FichaParaConverter(Guid InscricaoId, string Nome, string? Protocolo, string Situacao, decimal PagoDeAnuidade, int LinksAbertos, string? Impedimento);
public sealed record ResultadoDaConversao(int Convertidas, IReadOnlyList<FichaParaConverter> NaoConvertidas);

/// <summary>
/// Converte as fichas "só associação" antigas de um período em pedidos diretos de associação (a associação passa a ser o registro; a ficha some).
/// Leva a situação, o motivo da recusa e os pagamentos de anuidade; cancela os links online ainda abertos da ficha; o aceite de dados da pessoa
/// fica (sem a ficha). Não converte quando a pessoa já tem pedido direto no período ou inscrição em campeonato (a associação já vem dela): essas
/// ficam listadas para a diretoria resolver. Só o Administrador; cada ficha é gravada à parte e a auditoria guarda nome, protocolo, situação e valor.
/// </summary>
public class ConversaoDeFichasSoAssociacao(CampeonatoDbContext contexto, CobrancasOnlineServico cobrancas, IAuditoria auditoria)
{
    private IQueryable<Inscricao> Fichas(Guid periodoId) =>
        contexto.Inscricoes.Include(i => i.Pessoa).Include(i => i.Pagamentos).Include(i => i.Adesao)
            .Where(i => i.Adesao != null && i.Adesao.SemCategoria && i.Adesao.PeriodoId == periodoId)
            .OrderBy(i => i.Pessoa.Nome);

    private async Task ConferirPeriodoAsync(Guid associacaoId, Guid periodoId, CancellationToken ct)
    {
        if (!await contexto.PeriodosDaAssociacao.AsNoTracking().AnyAsync(p => p.Id == periodoId && p.AssociacaoId == associacaoId, ct))
            throw new DomainException("Período não encontrado");
    }

    private async Task<FichaParaConverter> DescreverAsync(Inscricao f, Guid periodoId, CancellationToken ct)
    {
        string? impedimento = null;
        if (await contexto.AssociacoesDoPeriodo.AsNoTracking().AnyAsync(a => a.PessoaId == f.PessoaId && a.PeriodoId == periodoId && a.Direta, ct))
            impedimento = "A pessoa já tem um pedido direto neste período";
        else if (await contexto.Inscricoes.AsNoTracking().AnyAsync(i => i.Id != f.Id && i.PessoaId == f.PessoaId && i.Temporada!.PeriodoId == periodoId
                     && i.Temporada!.Publico != TipoDePublico.Aberto && i.Categorias.Any(), ct))
            impedimento = "A pessoa também tem inscrição em campeonato neste período; a associação já vem dela";
        var abertos = await contexto.CobrancasOnline.AsNoTracking().CountAsync(c => c.Status == StatusDaCobranca.Criada && c.Itens.Any(x => x.InscricaoId == f.Id), ct);
        var pago = f.Pagamentos.Where(p => p.Ativo && p.Tipo == TipoPagamento.Taxa).Sum(p => p.ValorAnuidade);
        return new FichaParaConverter(f.Id, f.Pessoa.Nome, f.Protocolo, f.StatusAssociacao.ToString(), pago, abertos, impedimento);
    }

    public async Task<IReadOnlyList<FichaParaConverter>> PrevisaoAsync(Guid associacaoId, Guid periodoId, CancellationToken ct)
    {
        await ConferirPeriodoAsync(associacaoId, periodoId, ct);
        var fichas = await Fichas(periodoId).AsNoTracking().ToListAsync(ct);
        var itens = new List<FichaParaConverter>();
        foreach (var f in fichas) itens.Add(await DescreverAsync(f, periodoId, ct));
        return itens;
    }

    public async Task<ResultadoDaConversao> ConverterAsync(Guid associacaoId, Guid periodoId, string? usuario, CancellationToken ct)
    {
        await ConferirPeriodoAsync(associacaoId, periodoId, ct);
        var ids = await Fichas(periodoId).AsNoTracking().Select(i => i.Id).ToListAsync(ct);
        var convertidas = 0;
        var naoConvertidas = new List<FichaParaConverter>();
        foreach (var id in ids)
        {
            contexto.ChangeTracker.Clear();
            var ficha = await Fichas(periodoId).AsSplitQuery().FirstAsync(i => i.Id == id, ct);
            var d = await DescreverAsync(ficha, periodoId, ct);
            if (d.Impedimento is not null) { naoConvertidas.Add(d); continue; }

            // links online ainda abertos da ficha: cancelados no provedor antes de a ficha sumir
            var abertos = await contexto.CobrancasOnline.AsNoTracking().Where(c => c.Status == StatusDaCobranca.Criada && c.Itens.Any(x => x.InscricaoId == id)).Select(c => c.Id).ToListAsync(ct);
            try { foreach (var cobrancaId in abertos) await cobrancas.CancelarAsync(cobrancaId, usuario, ct); }
            catch (DomainException ex) { naoConvertidas.Add(d with { Impedimento = $"Não foi possível cancelar um link de pagamento aberto: {ex.Message}" }); continue; }

            contexto.ChangeTracker.Clear();
            ficha = await Fichas(periodoId).AsSplitQuery().FirstAsync(i => i.Id == id, ct);
            var adesao = ficha.Adesao!;
            var associacao = await contexto.AssociacoesDoPeriodo.Include(a => a.Pagamentos).FirstOrDefaultAsync(a => a.PessoaId == ficha.PessoaId && a.PeriodoId == periodoId, ct);
            if (associacao is null)
            {
                var status = adesao.Status switch
                {
                    StatusInscricaoCategoria.Efetivada => StatusDaAssociacao.Efetivada,
                    StatusInscricaoCategoria.AguardandoPagamento => StatusDaAssociacao.AguardandoPagamento,
                    StatusInscricaoCategoria.Recusada => StatusDaAssociacao.Recusada,
                    _ => StatusDaAssociacao.Pendente
                };
                var taxas = ficha.Pagamentos.Where(p => p.Ativo && p.Tipo == TipoPagamento.Taxa).Select(p => p.Data).ToList();
                DateOnly? desde = status == StatusDaAssociacao.Efetivada ? (taxas.Count > 0 ? taxas.Min() : DateOnly.FromDateTime(RelogioLocal.Agora)) : null;
                associacao = new AssociacaoDoPeriodo(ficha.PessoaId, periodoId, status, OrigemDaAssociacao.PedidoDireto, desde, status == StatusDaAssociacao.Recusada ? adesao.MotivoRecusa : null);
                contexto.AssociacoesDoPeriodo.Add(associacao);
            }
            associacao.ConverterEmPedidoDireto();
            foreach (var p in ficha.Pagamentos.Where(p => p.Ativo && p.Tipo == TipoPagamento.Taxa && p.ValorAnuidade > 0m))
                contexto.PagamentosDaAssociacao.Add(associacao.AdicionarPagamentoConvertido(p.ValorAnuidade, p.Data));
            foreach (var c in await contexto.ConsentimentosRegistrados.Where(c => c.InscricaoId == id).ToListAsync(ct)) c.DesligarDaFicha();
            auditoria.Registrar("FichaSoAssociacaoConvertida", "AssociacaoDoPeriodo", associacao.Id,
                $"Ficha só associação de {ficha.Pessoa.Nome} (protocolo {ficha.Protocolo ?? "sem protocolo"}, {ficha.StatusAssociacao}, anuidade paga R$ {d.PagoDeAnuidade:N2}) convertida em pedido direto por {usuario ?? "administrador"}");
            await contexto.SaveChangesAsync(ct);

            contexto.Inscricoes.Remove(ficha);
            await contexto.SaveChangesAsync(ct);
            convertidas++;
        }
        return new ResultadoDaConversao(convertidas, naoConvertidas);
    }
}
