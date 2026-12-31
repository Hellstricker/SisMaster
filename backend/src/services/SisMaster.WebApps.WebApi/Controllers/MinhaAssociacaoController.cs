using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using SisMaster.Core.DomainObjects;
using SisMaster.WebApi.Core.Autorizacao;
using SisMaster.WebApi.Core.Controllers;
using SisMaster.WebApi.Core.Usuarios;
using SisMaster.WebApps.WebApi.Application.Services;
using SisMaster.WebApps.WebApi.Data;
using SisMaster.WebApps.WebApi.Domain;
using SisMaster.WebApps.WebApi.Domain.Auditoria;
using SisMaster.WebApps.WebApi.Domain.Participantes;
using SisMaster.WebApps.WebApi.Seguranca;

namespace SisMaster.WebApps.WebApi.Controllers;

/// <summary>
/// A associação da própria pessoa, sem depender de campeonato: os períodos em que dá para se associar, a situação de cada pedido
/// e o pedido novo. Quem se inscreve em campeonato de associados continua se associando pela inscrição.
/// </summary>
[Route("api/participante/associacao")]
[Authorize(Policy = Politicas.Participante)]
public class MinhaAssociacaoController(CampeonatoDbContext contexto, IPessoaRepository pessoas, IAcessoDoUsuario acesso, IAuditoria auditoria) : MainController
{
    public sealed record PedidoRequest(bool AceiteDados);

    private Pessoa? _pessoa;
    private async Task<Pessoa?> PessoaAsync(CancellationToken ct) =>
        _pessoa ??= acesso.Id is null ? null : await pessoas.ObterPorContaAsync(acesso.Id, ct);

    /// <summary>Períodos que ainda não terminaram, com a anuidade e a situação da pessoa em cada um (nulo = ainda não pediu).</summary>
    [HttpGet("periodos")]
    public async Task<ActionResult> Periodos(CancellationToken ct)
    {
        if (acesso.Id is null) return Unauthorized();
        var hoje = RelogioLocal.Hoje;
        var pessoa = await PessoaAsync(ct);
        var periodos = await contexto.PeriodosDaAssociacao.AsNoTracking().Where(p => p.Fim >= hoje).OrderBy(p => p.Inicio).ToListAsync(ct);
        var nomes = await contexto.Associacoes.AsNoTracking().Select(a => new { a.Id, a.Nome }).ToDictionaryAsync(a => a.Id, a => a.Nome, ct);
        var minhas = pessoa is null
            ? new Dictionary<Guid, AssociacaoDoPeriodo>()
            : (await contexto.AssociacoesDoPeriodo.AsNoTracking().Include(a => a.Pagamentos).Where(a => a.PessoaId == pessoa.Id).ToListAsync(ct)).ToDictionary(a => a.PeriodoId);
        return CustomResponse(new
        {
            Vinculada = pessoa is not null,
            Periodos = periodos.Select(p =>
            {
                minhas.TryGetValue(p.Id, out var m);
                return new
                {
                    PeriodoId = p.Id, Periodo = p.Nome, Associacao = nomes.GetValueOrDefault(p.AssociacaoId, string.Empty),
                    Inicio = p.Inicio.ToString("yyyy-MM-dd"), Fim = p.Fim.ToString("yyyy-MM-dd"), p.Anuidade,
                    PodePedir = p.Anuidade is > 0m && m is null,
                    Minha = m is null ? null : new
                    {
                        Status = m.Status.ToString(), Origem = m.Origem.ToString(), m.Direta,
                        Desde = m.Desde?.ToString("yyyy-MM-dd"), m.MotivoRecusa, Pago = m.TotalPago
                    }
                };
            }).ToList()
        });
    }

    /// <summary>Pede a associação no período. A diretoria aprova; depois a pessoa combina o pagamento da anuidade com ela.</summary>
    [EnableRateLimiting("vinculo")]
    [HttpPost("periodos/{periodoId:guid}/pedido")]
    public async Task<ActionResult> Pedir(Guid periodoId, [FromBody] PedidoRequest corpo, CancellationToken ct)
    {
        if (acesso.Id is null) return Unauthorized();
        try
        {
            var pessoa = await PessoaAsync(ct) ?? throw new DomainException("Complete seu cadastro antes de pedir a associação");
            var periodo = await contexto.PeriodosDaAssociacao.AsNoTracking().FirstOrDefaultAsync(p => p.Id == periodoId, ct)
                ?? throw new DomainException("Período não encontrado");
            if (periodo.Fim < RelogioLocal.Hoje) throw new DomainException("Este período já terminou");
            if (periodo.Anuidade is not > 0m) throw new DomainException("A anuidade deste período ainda não foi definida. Fale com a diretoria");
            if (!corpo.AceiteDados) throw new DomainException("É preciso autorizar o tratamento dos seus dados pessoais para pedir a associação");

            var existente = await contexto.AssociacoesDoPeriodo.AsNoTracking().FirstOrDefaultAsync(a => a.PessoaId == pessoa.Id && a.PeriodoId == periodoId, ct);
            if (existente is not null)
                throw new DomainException(existente.Status == StatusDaAssociacao.Efetivada ? "Você já é associado(a) neste período" : "Você já tem um pedido de associação neste período");

            var associacao = AssociacaoDoPeriodo.NovoPedidoDireto(pessoa.Id, periodoId);
            contexto.AssociacoesDoPeriodo.Add(associacao);
            contexto.ConsentimentosRegistrados.Add(new ConsentimentoRegistrado(pessoa.Id, periodoId, null, FinalidadeDoConsentimento.TratamentoDeDados, "site", Relogio.UtcAgora));
            auditoria.Registrar("AssociacaoPedida", "AssociacaoDoPeriodo", associacao.Id, $"{pessoa.Nome} pediu a associação pelo site");
            await contexto.Commit();
            return CustomResponse(new { associacao.Id });
        }
        catch (DomainException ex) { AdicionarErro(ex.Message); return CustomResponse(); }
    }
}
