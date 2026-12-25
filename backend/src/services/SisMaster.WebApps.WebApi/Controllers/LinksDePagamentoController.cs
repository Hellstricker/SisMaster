using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SisMaster.Core.DomainObjects;
using SisMaster.WebApi.Core.Autorizacao;
using SisMaster.WebApi.Core.Controllers;
using SisMaster.WebApi.Core.Usuarios;
using SisMaster.WebApps.WebApi.Application.Pagamentos;
using SisMaster.WebApps.WebApi.Application.Services;
using SisMaster.WebApps.WebApi.Domain.Pagamentos;
using SisMaster.WebApps.WebApi.Domain.Participantes;

namespace SisMaster.WebApps.WebApi.Controllers;

public sealed record EstornarLinkRequest(string? Motivo);

public sealed record GerarLinkRequest(string Tipo, decimal? Valor, int Parcelas = 1, bool Cartao = true, bool Pix = true, int? ValidadeEmDias = null, bool AvisarPorEmail = false);

internal static class LinksDePagamentoAjuda
{
    public static FormasDePagamento Formas(bool cartao, bool pix) =>
        (cartao ? FormasDePagamento.Cartao : 0) | (pix ? FormasDePagamento.Pix : 0);

    public static bool TentarTipo(string? texto, out TipoPagamento tipo) => Enum.TryParse(texto, true, out tipo) && Enum.IsDefined(tipo);
}

/// <summary>Links de pagamento de uma ficha, para a diretoria (o escopo por associação vem de {inscricaoId}).</summary>
[Route("api/inscricoes/{inscricaoId:guid}/links-de-pagamento")]
[Authorize(Policy = Politicas.Gestao)]
public class LinksDePagamentoController(CobrancasOnlineServico servico, IAcessoDoUsuario acesso, ProvedoresDePagamento provedores) : MainController
{
    [HttpGet]
    public async Task<ActionResult> Listar(Guid inscricaoId, CancellationToken ct) => CustomResponse(new
    {
        Config = await servico.ConfiguracaoDaFichaAsync(inscricaoId, ct),
        Links = await servico.ListarDaFichaAsync(inscricaoId, ct)
    });

    [HttpPost]
    public async Task<ActionResult> Gerar(Guid inscricaoId, [FromBody] GerarLinkRequest corpo, CancellationToken ct)
    {
        if (!LinksDePagamentoAjuda.TentarTipo(corpo.Tipo, out var tipo)) { AdicionarErro("Escolha taxa ou saldo"); return CustomResponse(); }
        try
        {
            var c = await servico.CriarAsync(new PedidoDeCobranca([new ItemPedido(inscricaoId, tipo, corpo.Valor)], corpo.Parcelas,
                LinksDePagamentoAjuda.Formas(corpo.Cartao, corpo.Pix), corpo.ValidadeEmDias, corpo.AvisarPorEmail, null, acesso.Id, PorDiretoria: true), ct);
            return CustomResponse(CobrancasOnlineServico.Resumo(c, RelogioLocal.Hoje));
        }
        catch (DomainException ex) { AdicionarErro(ex.Message); return CustomResponse(); }
    }

    /// <summary>Consulta o provedor agora (sem esperar o verificador).</summary>
    [HttpPost("{cobrancaId:guid}/atualizar")]
    public async Task<ActionResult> Atualizar(Guid inscricaoId, Guid cobrancaId, CancellationToken ct)
    {
        try
        {
            if (!await servico.PertenceAFichaAsync(cobrancaId, inscricaoId, ct)) return NotFound();
            var c = await servico.AtualizarAsync(cobrancaId, CobrancasOnlineServico.OrigemManual, ct);
            return CustomResponse(CobrancasOnlineServico.Resumo(c, RelogioLocal.Hoje));
        }
        catch (DomainException ex) { AdicionarErro(ex.Message); return CustomResponse(); }
    }

    /// <summary>Quem pediu, para o texto do aviso e a auditoria: o nome da conta (ou o e-mail); o identificador só se não houver nenhum dos dois.</summary>
    private string? QuemPediu => User.FindFirst(TiposDeClaim.Nome)?.Value ?? User.FindFirst("email")?.Value ?? acesso.Id;

    /// <summary>Pede ao provedor o estorno integral de um link já pago (a baixa é desfeita quando o provedor confirma).</summary>
    [HttpPost("{cobrancaId:guid}/estornar")]
    public async Task<ActionResult> Estornar(Guid inscricaoId, Guid cobrancaId, [FromBody] EstornarLinkRequest? corpo, CancellationToken ct)
    {
        try
        {
            if (!await servico.PertenceAFichaAsync(cobrancaId, inscricaoId, ct)) return NotFound();
            await servico.EstornarAsync(cobrancaId, corpo?.Motivo, QuemPediu, ct);
            return NoContent();
        }
        catch (DomainException ex) { AdicionarErro(ex.Message); return CustomResponse(); }
    }

    [HttpPost("{cobrancaId:guid}/cancelar")]
    public async Task<ActionResult> Cancelar(Guid inscricaoId, Guid cobrancaId, CancellationToken ct)
    {
        try
        {
            if (!await servico.PertenceAFichaAsync(cobrancaId, inscricaoId, ct)) return NotFound();
            await servico.CancelarAsync(cobrancaId, QuemPediu, ct);
            return NoContent();
        }
        catch (DomainException ex) { AdicionarErro(ex.Message); return CustomResponse(); }
    }
}

/// <summary>A pessoa gera o link de uma ficha dela no site (se a associação permitir).</summary>
[Route("api/participante/inscricoes/{inscricaoId:guid}/links-de-pagamento")]
[Authorize(Policy = Politicas.Participante)]
public class LinksDePagamentoDaPessoaController(CobrancasOnlineServico servico, IAcessoDoUsuario acesso) : MainController
{
    [HttpPost]
    public async Task<ActionResult> Gerar(Guid inscricaoId, [FromBody] GerarLinkRequest corpo, CancellationToken ct)
    {
        if (acesso.Id is null) return Unauthorized();
        if (!LinksDePagamentoAjuda.TentarTipo(corpo.Tipo, out var tipo)) { AdicionarErro("Escolha taxa ou saldo"); return CustomResponse(); }
        try
        {
            var c = await servico.CriarDaPessoaAsync(acesso.Id, inscricaoId, tipo, corpo.Valor, corpo.Parcelas,
                LinksDePagamentoAjuda.Formas(corpo.Cartao, corpo.Pix), corpo.ValidadeEmDias, ct);
            return CustomResponse(CobrancasOnlineServico.Resumo(c, RelogioLocal.Hoje));
        }
        catch (DomainException ex) { AdicionarErro(ex.Message); return CustomResponse(); }
    }

    [HttpGet]
    public async Task<ActionResult> Listar(Guid inscricaoId, CancellationToken ct)
    {
        if (acesso.Id is null) return Unauthorized();
        try { var links = await servico.ListarDaPessoaAsync(acesso.Id, inscricaoId, ct); return CustomResponse(new { Config = await servico.ConfiguracaoDaFichaAsync(inscricaoId, ct), Links = links }); }
        catch (DomainException ex) { AdicionarErro(ex.Message); return CustomResponse(); }
    }
}
