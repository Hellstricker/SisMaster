using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SisMaster.WebApps.WebApi.Application.Pagamentos;

namespace SisMaster.WebApps.WebApi.Controllers;

/// <summary>
/// Avisos que os provedores de pagamento enviam ao sistema. Anônimo de propósito: quem chama é a Asaas, que não tem login. A autenticação é o token da
/// conta da associação (header <c>asaas-access-token</c>), conferido no serviço, e o aviso só dispara uma consulta à Asaas (não confia no conteúdo).
/// O parâmetro da rota não se chama associacaoId de propósito, para o filtro de escopo do admin não tratar esta rota como a de um usuário logado.
/// </summary>
[ApiController]
[AllowAnonymous]
[Route("api/webhooks/asaas/{associacao:guid}")]
public class WebhooksDePagamentoController(WebhookDaAsaasServico servico) : ControllerBase
{
    private const int TamanhoMaximo = 256 * 1024;

    [HttpPost]
    [RequestSizeLimit(TamanhoMaximo)]
    public async Task<ActionResult> Asaas(Guid associacao, CancellationToken ct)
    {
        using var leitor = new StreamReader(Request.Body, System.Text.Encoding.UTF8, leaveOpen: true);
        var corpo = await leitor.ReadToEndAsync(ct);
        var token = Request.Headers["asaas-access-token"].FirstOrDefault();

        // 401 sem explicação: quem erra o token não descobre se a associação existe nem o que faltou.
        return await servico.ReceberAsync(associacao, token, corpo, ct) == WebhookDaAsaasServico.Resultado.Aceito ? Ok() : Unauthorized();
    }
}
