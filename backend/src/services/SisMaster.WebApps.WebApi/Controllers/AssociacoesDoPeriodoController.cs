using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SisMaster.Core.DomainObjects;
using SisMaster.WebApi.Core.Autorizacao;
using SisMaster.WebApi.Core.Controllers;
using SisMaster.WebApps.WebApi.Application.Services;
using SisMaster.WebApps.WebApi.Data;
using SisMaster.WebApps.WebApi.Domain;
using SisMaster.WebApps.WebApi.Domain.Associacao;
using SisMaster.WebApps.WebApi.Domain.Auditoria;
using SisMaster.WebApps.WebApi.Domain.Participantes;
using SisMaster.WebApps.WebApi.Seguranca;

namespace SisMaster.WebApps.WebApi.Controllers;

/// <summary>
/// As associações de um período. Quem pediu só a associação (sem campeonato, sem ficha) é aprovado, recusado e pago aqui;
/// quem veio de inscrição em campeonato aparece na lista, mas segue na ficha. Só a gestão.
/// </summary>
[Route("api/associacoes/{id:guid}/periodos/{periodoId:guid}/associacoes")]
[IdEh(Recurso.Associacao)]
[Authorize(Policy = Politicas.Gestao)]
public class AssociacoesDoPeriodoController(CampeonatoDbContext contexto, IAuditoria auditoria, CobrancasOnlineServico cobrancas, AvisosDeAssociacao avisos, ILogger<AssociacoesDoPeriodoController> log) : MainController
{
    public sealed record NovoPedidoRequest(string? Nome, string? Cpf, DateOnly Nascimento, Sexo Sexo, string? Email, string? Telefone, bool TelefoneWhatsapp, bool ConsentimentoLgpd);
    public sealed record RecusarRequest(string? Motivo);
    public sealed record DesfazerRequest(string? Motivo);
    public sealed record PagamentoRequest(DateOnly? Data, decimal? Valor);
    public sealed record EstornoRequest(string? Motivo);

    private async Task<ActionResult> Executar(Func<Task<ActionResult>> acao)
    {
        try { return await acao(); }
        catch (DomainException ex) { AdicionarErro(ex.Message); return CustomResponse(); }
    }

    private async Task<PeriodoDaAssociacao> PeriodoAsync(Guid id, Guid periodoId, CancellationToken ct) =>
        await contexto.PeriodosDaAssociacao.AsNoTracking().FirstOrDefaultAsync(p => p.Id == periodoId && p.AssociacaoId == id, ct)
        ?? throw new DomainException("Período não encontrado");

    private async Task<(AssociacaoDoPeriodo Associacao, string Nome, decimal Anuidade)> CarregarAsync(Guid id, Guid periodoId, Guid associacaoDoPeriodoId, CancellationToken ct)
    {
        var periodo = await PeriodoAsync(id, periodoId, ct);
        var a = await contexto.AssociacoesDoPeriodo.Include(x => x.Pagamentos).FirstOrDefaultAsync(x => x.Id == associacaoDoPeriodoId && x.PeriodoId == periodoId, ct)
            ?? throw new DomainException("Associação não encontrada neste período");
        var nome = await contexto.Pessoas.AsNoTracking().Where(p => p.Id == a.PessoaId).Select(p => p.Nome).FirstAsync(ct);
        return (a, nome, periodo.Anuidade ?? 0m);
    }

    [HttpGet]
    public Task<ActionResult> Listar(Guid id, Guid periodoId, CancellationToken ct) => Executar(async () =>
    {
        var periodo = await PeriodoAsync(id, periodoId, ct);
        var itens = await contexto.AssociacoesDoPeriodo.AsNoTracking().Where(a => a.PeriodoId == periodoId).Include(a => a.Pagamentos).ToListAsync(ct);
        var pessoaIds = itens.Select(a => a.PessoaId).ToList();
        var pessoas = await contexto.Pessoas.AsNoTracking().Where(p => pessoaIds.Contains(p.Id)).Select(p => new { p.Id, p.Nome, Cpf = p.Cpf.Numero }).ToDictionaryAsync(p => p.Id, ct);
        var hoje = RelogioLocal.Hoje;
        var idsDasAssociacoes = itens.Select(a => a.Id).ToList();
        var links = (await contexto.CobrancasOnline.AsNoTracking().Where(c => c.AssociacaoDoPeriodoId != null && idsDasAssociacoes.Contains(c.AssociacaoDoPeriodoId.Value) && c.Status == Domain.Pagamentos.StatusDaCobranca.Criada && c.ExpiraEm >= hoje).ToListAsync(ct))
            .GroupBy(c => c.AssociacaoDoPeriodoId!.Value).ToDictionary(g => g.Key, g => g.OrderByDescending(c => c.CriadaEm).First());
        var provedorAtivo = await contexto.Associacoes.AsNoTracking().Where(x => x.Id == id).Select(x => x.PagamentoOnlineHabilitado).FirstOrDefaultAsync(ct);
        return CustomResponse(new
        {
            Periodo = new { periodo.Id, periodo.Nome, periodo.Anuidade },
            Associacoes = itens.OrderBy(a => pessoas[a.PessoaId].Nome).Select(a => new
            {
                a.Id, a.PessoaId, Nome = pessoas[a.PessoaId].Nome, Cpf = pessoas[a.PessoaId].Cpf,
                Status = a.Status.ToString(), Origem = a.Origem.ToString(), a.Direta,
                Desde = a.Desde?.ToString("yyyy-MM-dd"), a.MotivoRecusa, CriadaEm = RelogioLocal.DeUtc(a.CriadaEm),
                Pago = a.TotalPago,
                PodeGerarLink = provedorAtivo && a.Direta && a.Status == StatusDaAssociacao.AguardandoPagamento,
                Link = links.TryGetValue(a.Id, out var lk) ? new { lk.Id, lk.Url, ExpiraEm = lk.ExpiraEm.ToString("yyyy-MM-dd"), lk.Valor } : null,
                Pagamentos = a.Pagamentos.OrderBy(p => p.Data).Select(p => new { p.Id, p.Valor, Data = p.Data.ToString("yyyy-MM-dd"), p.Ativo, p.MotivoEstorno }).ToList()
            }).ToList()
        });
    });

    /// <summary>A diretoria cadastra um pedido de associação sem campeonato (a pessoa é reconhecida pelo CPF; se já existir, os dados cadastrados são mantidos).</summary>
    [HttpPost]
    public Task<ActionResult> Criar(Guid id, Guid periodoId, [FromBody] NovoPedidoRequest corpo, CancellationToken ct) => Executar(async () =>
    {
        await PeriodoAsync(id, periodoId, ct);
        if (string.IsNullOrWhiteSpace(corpo.Nome) || string.IsNullOrWhiteSpace(corpo.Cpf) || string.IsNullOrWhiteSpace(corpo.Email))
            throw new DomainException("Informe nome, CPF e e-mail");
        if (!corpo.ConsentimentoLgpd) throw new DomainException("A autorização para o tratamento dos dados pessoais é necessária");

        var cpf = Cpf.RemoverFormatacao(corpo.Cpf);
        var pessoa = await contexto.Pessoas.FirstOrDefaultAsync(p => p.Cpf.Numero == cpf, ct);
        var nova = pessoa is null;
        pessoa ??= new Pessoa(corpo.Nome, corpo.Cpf, corpo.Nascimento, corpo.Sexo, corpo.Email, corpo.Telefone, corpo.TelefoneWhatsapp);

        if (!nova)
        {
            var existente = await contexto.AssociacoesDoPeriodo.AsNoTracking().FirstOrDefaultAsync(a => a.PessoaId == pessoa.Id && a.PeriodoId == periodoId, ct);
            if (existente is not null)
                throw new DomainException(existente.Direta
                    ? $"{pessoa.Nome} já tem um pedido de associação neste período ({existente.Status}). Use a lista para continuar"
                    : $"{pessoa.Nome} já tem associação neste período, vinda de uma inscrição em campeonato. Siga pela ficha da inscrição");
        }

        var associacao = AssociacaoDoPeriodo.NovoPedidoDireto(pessoa.Id, periodoId);
        if (nova) contexto.Pessoas.Add(pessoa);
        contexto.AssociacoesDoPeriodo.Add(associacao);
        contexto.ConsentimentosRegistrados.Add(new ConsentimentoRegistrado(pessoa.Id, periodoId, null, FinalidadeDoConsentimento.TratamentoDeDados, "diretoria", Relogio.UtcAgora));
        auditoria.Registrar("AssociacaoPedida", "AssociacaoDoPeriodo", associacao.Id, $"Pedido de associação de {pessoa.Nome} cadastrado pela diretoria");
        await contexto.Commit();
        return CustomResponse(new { associacao.Id });
    });

    [HttpPost("{associacaoId:guid}/aprovar")]
    public Task<ActionResult> Aprovar(Guid id, Guid periodoId, Guid associacaoId, CancellationToken ct) => Executar(async () =>
    {
        var (a, nome, anuidade) = await CarregarAsync(id, periodoId, associacaoId, ct);
        a.Aprovar(anuidade);
        auditoria.Registrar("AssociacaoAprovada", "AssociacaoDoPeriodo", a.Id, $"Associação de {nome} aprovada");
        await contexto.Commit();
        if (a.Status == StatusDaAssociacao.AguardandoPagamento) await AvisarAprovacaoAsync(a, anuidade, ct);
        return NoContent();
    });

    [HttpPost("{associacaoId:guid}/recusar")]
    public Task<ActionResult> Recusar(Guid id, Guid periodoId, Guid associacaoId, [FromBody] RecusarRequest corpo, CancellationToken ct) => Executar(async () =>
    {
        var (a, nome, _) = await CarregarAsync(id, periodoId, associacaoId, ct);
        a.Recusar(corpo.Motivo ?? string.Empty);
        auditoria.Registrar("AssociacaoRecusada", "AssociacaoDoPeriodo", a.Id, $"Associação de {nome} recusada. Motivo: {a.MotivoRecusa}");
        await contexto.Commit();
        await cobrancas.CancelarLinksAbertosDaAnuidadeAsync(a.Id, "diretoria", ct);
        if (await contexto.Pessoas.AsNoTracking().FirstOrDefaultAsync(p => p.Id == a.PessoaId, ct) is { } pessoa)
            await avisos.RecusadaAsync(pessoa, (await PeriodoAsync(id, periodoId, ct)).Nome, a.MotivoRecusa, ct);
        return NoContent();
    });

    [HttpPost("{associacaoId:guid}/reabrir")]
    public Task<ActionResult> Reabrir(Guid id, Guid periodoId, Guid associacaoId, CancellationToken ct) => Executar(async () =>
    {
        var (a, nome, _) = await CarregarAsync(id, periodoId, associacaoId, ct);
        var motivoAntes = a.MotivoRecusa;
        a.Reabrir();
        auditoria.Registrar("AssociacaoReaberta", "AssociacaoDoPeriodo", a.Id, $"Associação recusada de {nome} reaberta. Motivo da recusa anterior: {motivoAntes}");
        await contexto.Commit();
        return NoContent();
    });

    [HttpPost("{associacaoId:guid}/desfazer-aprovacao")]
    public Task<ActionResult> DesfazerAprovacao(Guid id, Guid periodoId, Guid associacaoId, [FromBody] DesfazerRequest corpo, CancellationToken ct) => Executar(async () =>
    {
        if (string.IsNullOrWhiteSpace(corpo.Motivo)) throw new DomainException("Informe o motivo para desfazer a aprovação");
        var (a, nome, _) = await CarregarAsync(id, periodoId, associacaoId, ct);
        a.DesfazerAprovacao();
        auditoria.Registrar("DesfazerAprovacaoDeAssociacao", "AssociacaoDoPeriodo", a.Id, $"Associação de {nome} voltou para Pendente. Motivo: {corpo.Motivo.Trim()}");
        await contexto.Commit();
        await cobrancas.CancelarLinksAbertosDaAnuidadeAsync(a.Id, "diretoria", ct);
        return NoContent();
    });

    /// <summary>Registra o pagamento da anuidade (sem valor informado, vale a anuidade do período). A pessoa fica associada.</summary>
    [HttpPost("{associacaoId:guid}/pagamentos")]
    public Task<ActionResult> RegistrarPagamento(Guid id, Guid periodoId, Guid associacaoId, [FromBody] PagamentoRequest corpo, CancellationToken ct) => Executar(async () =>
    {
        var (a, nome, anuidade) = await CarregarAsync(id, periodoId, associacaoId, ct);
        var valor = corpo.Valor ?? anuidade;
        var data = corpo.Data ?? DateOnly.FromDateTime(RelogioLocal.Agora);
        var pagamento = a.RegistrarPagamento(valor, data);
        contexto.PagamentosDaAssociacao.Add(pagamento);   // filho novo de agregado já rastreado: Add explícito (ver nota do projeto sobre Update)
        auditoria.Registrar("PagamentoDeAssociacaoRegistrado", "AssociacaoDoPeriodo", a.Id, $"Anuidade de {nome}: R$ {valor:N2} em {data:dd/MM/yyyy}");
        await contexto.Commit();
        await cobrancas.CancelarLinksAbertosDaAnuidadeAsync(a.Id, "diretoria", ct);   // pagou à mão: o link aberto não pode cobrar de novo
        if (await contexto.Pessoas.AsNoTracking().FirstOrDefaultAsync(p => p.Id == a.PessoaId, ct) is { } pessoa)
            await avisos.PagamentoConfirmadoAsync(pessoa, (await PeriodoAsync(id, periodoId, ct)).Nome, valor, ct);
        return NoContent();
    });

    /// <summary>Gera (ou reaproveita) o link de pagamento online da anuidade do pedido aprovado.</summary>
    [HttpPost("{associacaoId:guid}/link")]
    public Task<ActionResult> GerarLink(Guid id, Guid periodoId, Guid associacaoId, CancellationToken ct) => Executar(async () =>
    {
        await CarregarAsync(id, periodoId, associacaoId, ct);
        try
        {
            var c = await cobrancas.GarantirLinkDaAnuidadeAsync(associacaoId, porDiretoria: true, "diretoria", ct);
            return CustomResponse(new { c.Id, c.Url, ExpiraEm = c.ExpiraEm.ToString("yyyy-MM-dd"), c.Valor });
        }
        catch (LinkDePagamentoNaoGeradoException ex) { AdicionarErro(ex.Message); return CustomResponse(); }
    });

    /// <summary>Consulta agora o provedor (sem esperar a consulta automática) e dá a baixa se o link foi pago.</summary>
    [HttpPost("{associacaoId:guid}/link/{cobrancaId:guid}/atualizar")]
    public Task<ActionResult> AtualizarLink(Guid id, Guid periodoId, Guid associacaoId, Guid cobrancaId, CancellationToken ct) => Executar(async () =>
    {
        await CarregarAsync(id, periodoId, associacaoId, ct);
        if (!await contexto.CobrancasOnline.AnyAsync(c => c.Id == cobrancaId && c.AssociacaoDoPeriodoId == associacaoId, ct)) throw new DomainException("Link não encontrado neste pedido");
        var c = await cobrancas.AtualizarAsync(cobrancaId, CobrancasOnlineServico.OrigemManual, ct);
        return CustomResponse(new { Status = c.Status.ToString() });
    });

    [HttpPost("{associacaoId:guid}/link/{cobrancaId:guid}/cancelar")]
    public Task<ActionResult> CancelarLink(Guid id, Guid periodoId, Guid associacaoId, Guid cobrancaId, CancellationToken ct) => Executar(async () =>
    {
        await CarregarAsync(id, periodoId, associacaoId, ct);
        if (!await contexto.CobrancasOnline.AnyAsync(c => c.Id == cobrancaId && c.AssociacaoDoPeriodoId == associacaoId, ct)) throw new DomainException("Link não encontrado neste pedido");
        await cobrancas.CancelarAsync(cobrancaId, "diretoria", ct);
        return NoContent();
    });

    /// <summary>Aprovado: avisa a pessoa por e-mail, com o link de pagamento online quando o provedor está pronto (sem ele, o aviso manda combinar com a diretoria).</summary>
    private async Task AvisarAprovacaoAsync(AssociacaoDoPeriodo a, decimal anuidade, CancellationToken ct)
    {
        string? url = null; DateOnly? expira = null;
        try
        {
            var c = await cobrancas.GarantirLinkDaAnuidadeAsync(a.Id, porDiretoria: true, "sistema", ct);
            url = c.Url; expira = c.ExpiraEm;
        }
        catch (Exception ex) when (ex is DomainException or LinkDePagamentoNaoGeradoException)
        {
            log.LogInformation("Aprovação da associação {Id} sem link online: {Motivo}", a.Id, ex.Message);
        }
        var pessoa = await contexto.Pessoas.AsNoTracking().FirstAsync(p => p.Id == a.PessoaId, ct);
        var periodo = await contexto.PeriodosDaAssociacao.AsNoTracking().Where(p => p.Id == a.PeriodoId).Select(p => p.Nome).FirstAsync(ct);
        await avisos.AprovadaAsync(pessoa, periodo, anuidade, url, expira, ct);
    }

    [HttpPost("{associacaoId:guid}/pagamentos/{pagamentoId:guid}/estornar")]
    public Task<ActionResult> Estornar(Guid id, Guid periodoId, Guid associacaoId, Guid pagamentoId, [FromBody] EstornoRequest corpo, CancellationToken ct) => Executar(async () =>
    {
        var (a, nome, _) = await CarregarAsync(id, periodoId, associacaoId, ct);
        a.EstornarPagamento(pagamentoId, corpo.Motivo ?? string.Empty);
        auditoria.Registrar("PagamentoDeAssociacaoEstornado", "AssociacaoDoPeriodo", a.Id, $"Pagamento da anuidade de {nome} estornado. Motivo: {corpo.Motivo?.Trim()}");
        await contexto.Commit();
        return NoContent();
    });
}
