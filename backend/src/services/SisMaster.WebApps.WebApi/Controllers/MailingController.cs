using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SisMaster.Core.DomainObjects;
using SisMaster.WebApi.Core.Autorizacao;
using SisMaster.WebApi.Core.Controllers;
using SisMaster.WebApps.WebApi.Application.Mailing;
using SisMaster.WebApps.WebApi.Domain.Associacao;
using SisMaster.WebApps.WebApi.Domain.Mailing;

namespace SisMaster.WebApps.WebApi.Controllers;

/// <summary>
/// Mailing da associação (gestão): conecta a conta dela no Mailchimp, envia a lista de contatos e cria, testa e dispara campanhas.
/// O acesso por associação é conferido pelo filtro de escopo a partir de {associacaoId}.
/// </summary>
[Route("api/associacoes/{associacaoId:guid}/mailing")]
[Authorize(Policy = Politicas.Gestao)]
public class MailingController(MailingServico servico, IAssociacaoRepository associacoes) : MainController
{
    public sealed record ConfiguracaoRequest(string? ChaveApi, string? IdDoPublico, string? NomeDoRemetente, string? EmailDoRemetente);
    public sealed record CampanhaRequest(string? Assunto, string? Mensagem, string? TextoDoBotao, string? Destino, string? EnderecoDoDestino);
    public sealed record TesteRequest(string? Email);
    public sealed record DisparoRequest(string? Confirmacao);

    private string? NomeDoUsuario => User.FindFirst(TiposDeClaim.Nome)?.Value;

    private async Task<ActionResult> ExecutarAsync(Guid associacaoId, Func<Task<object?>> acao)
    {
        if (await associacoes.ObterPorIdAsync(associacaoId, HttpContext.RequestAborted) is null) return NotFound();
        try { return CustomResponse(await acao()); }
        catch (DomainException ex) { AdicionarErro(ex.Message); return CustomResponse(); }
        catch (ErroDoMailchimp ex) { AdicionarErro(ex.Message); return CustomResponse(); }
    }

    [HttpGet("situacao")]
    public Task<ActionResult> Situacao(Guid associacaoId, CancellationToken ct) =>
        ExecutarAsync(associacaoId, async () => await servico.SituacaoAsync(associacaoId, ct));

    [HttpGet("publicos")]
    public Task<ActionResult> Publicos(Guid associacaoId, CancellationToken ct) =>
        ExecutarAsync(associacaoId, async () => await servico.ListarPublicosAsync(associacaoId, ct));

    [HttpPut("configuracao")]
    public Task<ActionResult> SalvarConfiguracao(Guid associacaoId, [FromBody] ConfiguracaoRequest corpo, CancellationToken ct) =>
        ExecutarAsync(associacaoId, async () =>
            new { PrecisaEscolherPublico = await servico.SalvarConfiguracaoAsync(associacaoId, new DadosDaConfiguracao(corpo.ChaveApi, corpo.IdDoPublico, corpo.NomeDoRemetente, corpo.EmailDoRemetente), ct) });

    /// <summary>Lê o CSV e mostra o resumo (válidos, duplicados, inválidos) sem enviar nada ao Mailchimp.</summary>
    [HttpPost("contatos/analisar")]
    [RequestSizeLimit(LeitorDeContatos.MaximoDeBytes + 100 * 1024)]
    public Task<ActionResult> Analisar(Guid associacaoId, IFormFile? arquivo, CancellationToken ct) =>
        ExecutarAsync(associacaoId, async () => await servico.AnalisarContatosAsync(associacaoId, await LerArquivoAsync(arquivo, ct), ct));

    /// <summary>Botão "Atualizar situação dos e-mails": lê no Mailchimp quem saiu e atualiza a lista de saídas da associação.</summary>
    [HttpPost("saidas/atualizar")]
    public Task<ActionResult> AtualizarSaidas(Guid associacaoId, CancellationToken ct) =>
        ExecutarAsync(associacaoId, async () => await servico.AtualizarSaidasAsync(associacaoId, ct));

    [HttpPost("contatos/enviar")]
    [RequestSizeLimit(LeitorDeContatos.MaximoDeBytes + 100 * 1024)]
    public Task<ActionResult> EnviarContatos(Guid associacaoId, IFormFile? arquivo, [FromForm] bool baseLegal, CancellationToken ct) =>
        ExecutarAsync(associacaoId, async () => await servico.EnviarContatosAsync(associacaoId, await LerArquivoAsync(arquivo, ct), baseLegal, ct));

    [HttpGet("campanhas")]
    public Task<ActionResult> Campanhas(Guid associacaoId, CancellationToken ct) =>
        ExecutarAsync(associacaoId, async () => await servico.ListarCampanhasAsync(associacaoId, ct));

    [HttpGet("campanhas/{campanhaId:guid}")]
    public async Task<ActionResult> Campanha(Guid associacaoId, Guid campanhaId, CancellationToken ct)
    {
        var c = await servico.ObterCampanhaAsync(associacaoId, campanhaId, ct);
        return c is null ? NotFound() : CustomResponse(c);
    }

    [HttpPost("previa")]
    public Task<ActionResult> Previa(Guid associacaoId, [FromBody] CampanhaRequest corpo, CancellationToken ct) =>
        ExecutarAsync(associacaoId, async () => new { Html = await servico.PreviaAsync(associacaoId, Dados(corpo), ct) });

    [HttpPost("campanhas")]
    public Task<ActionResult> CriarCampanha(Guid associacaoId, [FromBody] CampanhaRequest corpo, CancellationToken ct) =>
        ExecutarAsync(associacaoId, async () => new { Id = await servico.SalvarCampanhaAsync(associacaoId, null, Dados(corpo), ct) });

    [HttpPut("campanhas/{campanhaId:guid}")]
    public Task<ActionResult> AtualizarCampanha(Guid associacaoId, Guid campanhaId, [FromBody] CampanhaRequest corpo, CancellationToken ct) =>
        ExecutarAsync(associacaoId, async () => new { Id = await servico.SalvarCampanhaAsync(associacaoId, campanhaId, Dados(corpo), ct) });

    [HttpGet("campanhas/{campanhaId:guid}/destinatarios")]
    public Task<ActionResult> Destinatarios(Guid associacaoId, Guid campanhaId, [FromQuery] Guid? periodoId, CancellationToken ct) =>
        ExecutarAsync(associacaoId, async () => await servico.DestinatariosAsync(associacaoId, campanhaId, periodoId, ct));

    [HttpPost("campanhas/{campanhaId:guid}/teste")]
    public Task<ActionResult> EnviarTeste(Guid associacaoId, Guid campanhaId, [FromBody] TesteRequest corpo, CancellationToken ct) =>
        ExecutarAsync(associacaoId, async () => { await servico.EnviarTesteAsync(associacaoId, campanhaId, corpo.Email, ct); return null; });

    [HttpPost("campanhas/{campanhaId:guid}/disparar")]
    public Task<ActionResult> Disparar(Guid associacaoId, Guid campanhaId, [FromBody] DisparoRequest corpo, CancellationToken ct) =>
        ExecutarAsync(associacaoId, async () => { await servico.DispararAsync(associacaoId, campanhaId, corpo.Confirmacao, NomeDoUsuario, ct); return null; });

    private static DadosDaCampanha Dados(CampanhaRequest c) =>
        new(c.Assunto, c.Mensagem, c.TextoDoBotao, Enum.TryParse<DestinoDoConvite>(c.Destino, true, out var d) ? d : 0, c.EnderecoDoDestino);

    private static async Task<byte[]> LerArquivoAsync(IFormFile? arquivo, CancellationToken ct)
    {
        if (arquivo is null || arquivo.Length == 0) throw new DomainException("Escolha o arquivo CSV com a lista de contatos");
        if (arquivo.Length > LeitorDeContatos.MaximoDeBytes) throw new DomainException("O arquivo deve ter até 2 MB");
        using var memoria = new MemoryStream();
        await arquivo.CopyToAsync(memoria, ct);
        return memoria.ToArray();
    }
}
