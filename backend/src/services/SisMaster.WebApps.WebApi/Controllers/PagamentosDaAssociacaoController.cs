using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SisMaster.Core.DomainObjects;
using SisMaster.WebApi.Core.Autorizacao;
using SisMaster.WebApi.Core.Controllers;
using SisMaster.WebApps.WebApi.Application.Pagamentos;
using SisMaster.WebApps.WebApi.Domain.Associacao;

namespace SisMaster.WebApps.WebApi.Controllers;

/// <summary>
/// A conta da associação em cada provedor de link de pagamento (Rede ou Stone), em cada ambiente (simulador e produção), e o provedor e ambiente que geram os novos links. As credenciais são
/// guardadas criptografadas e nunca voltam na resposta. O acesso por associação é conferido pelo filtro de escopo a partir de {associacaoId}.
/// </summary>
[Route("api/associacoes/{associacaoId:guid}/pagamentos")]
[Authorize(Policy = Politicas.Gestao)]
public class PagamentosDaAssociacaoController(PagamentosDaAssociacaoServico servico, IAssociacaoRepository associacoes) : MainController
{
    public sealed record ContaRequest(bool Producao, string? ClientId, string? ClientSecret, string? Pv, string? ChaveSecreta, string? DescritorNaFatura, string? ChaveDeApi = null);
    public sealed record EmUsoRequest(string? Provedor, bool Producao, bool CancelarLinksAbertos);

    private async Task<ActionResult> ExecutarAsync(Guid associacaoId, Func<Task<object?>> acao)
    {
        if (await associacoes.ObterPorIdAsync(associacaoId, HttpContext.RequestAborted) is null) return NotFound();
        try { return CustomResponse(await acao()); }
        catch (DomainException ex) { AdicionarErro(ex.Message); return CustomResponse(); }
    }

    [HttpGet]
    public Task<ActionResult> Situacao(Guid associacaoId, CancellationToken ct) =>
        ExecutarAsync(associacaoId, async () => await servico.SituacaoAsync(associacaoId, ct));

    [HttpPut("provedores/{provedor}")]
    public Task<ActionResult> SalvarConta(Guid associacaoId, string provedor, [FromBody] ContaRequest corpo, CancellationToken ct) =>
        ExecutarAsync(associacaoId, async () =>
        {
            await servico.SalvarContaAsync(associacaoId, provedor, new DadosDaConta(corpo.Producao, corpo.ClientId, corpo.ClientSecret, corpo.Pv, corpo.ChaveSecreta, corpo.DescritorNaFatura, corpo.ChaveDeApi), ct);
            return null;
        });

    [HttpPost("provedores/{provedor}/testar")]
    public Task<ActionResult> Testar(Guid associacaoId, string provedor, [FromQuery] bool producao, CancellationToken ct) =>
        ExecutarAsync(associacaoId, async () => await servico.TestarAsync(associacaoId, provedor, producao, ct));

    /// <summary>Endereço e token dos avisos da Asaas (segredo: cada consulta é auditada).</summary>
    [HttpGet("provedores/Asaas/webhook")]
    public Task<ActionResult> DadosDoWebhook(Guid associacaoId, [FromQuery] bool producao, CancellationToken ct) =>
        ExecutarAsync(associacaoId, async () => await servico.DadosDoWebhookAsync(associacaoId, producao, ct));

    [HttpPost("provedores/{provedor}/cancelar-links")]
    public Task<ActionResult> CancelarLinksAbertos(Guid associacaoId, string provedor, [FromQuery] bool producao, CancellationToken ct) =>
        ExecutarAsync(associacaoId, async () => await servico.CancelarLinksAbertosAsync(associacaoId, provedor, producao, User.FindFirst(TiposDeClaim.Nome)?.Value, ct));

    [HttpPut("provedor-em-uso")]
    public Task<ActionResult> DefinirEmUso(Guid associacaoId, [FromBody] EmUsoRequest corpo, CancellationToken ct) =>
        ExecutarAsync(associacaoId, async () => await servico.DefinirEmUsoAsync(associacaoId, corpo.Provedor, corpo.Producao, corpo.CancelarLinksAbertos, User.FindFirst(TiposDeClaim.Nome)?.Value, ct));
}
