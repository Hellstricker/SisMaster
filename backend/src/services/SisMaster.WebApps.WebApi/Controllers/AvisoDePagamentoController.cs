using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SisMaster.Core.DomainObjects;
using SisMaster.WebApi.Core.Autorizacao;
using SisMaster.WebApi.Core.Controllers;
using SisMaster.WebApps.WebApi.Application.Services;
using SisMaster.WebApps.WebApi.Domain.Associacao;
using SisMaster.WebApps.WebApi.Domain.Participantes;

namespace SisMaster.WebApps.WebApi.Controllers;

/// <summary>
/// Aviso de pagamento de uma ficha: link de pagamento individual, pré-visualização da mensagem (com o endereço do wa.me) e reenvio por e-mail.
/// O WhatsApp é aberto pela diretoria (clique manual); o sistema só monta o texto e registra na auditoria. A baixa do pagamento continua manual.
/// </summary>
[Route("api/inscricoes/{inscricaoId:guid}")]
[Authorize(Policy = Politicas.Gestao)]
public class AvisoDePagamentoController(IInscricaoRepository fichas, ITemporadaRepository temporadas, MensagensDePagamento mensagens,
    AvisosDeInscricao avisos, Domain.Auditoria.IAuditoria auditoria) : MainController
{
    public sealed record LinkRequest(string? Link);
    public sealed record AvisoRequest(TipoDeAviso Tipo);

    private async Task<(Inscricao? ficha, ActionResult? erro)> Carregar(Guid id, CancellationToken ct, bool alterando)
    {
        var ficha = await fichas.ObterPorIdAsync(id, ct);
        if (ficha is null) return (null, NotFound());
        if (alterando)
        {
            var t = await temporadas.ObterPorIdAsync(ficha.TemporadaId, ct);
            if (t is null) return (null, NotFound());
            t.ValidarPermiteAlterarInscricoes();
        }
        return (ficha, null);
    }

    /// <summary>Informa, troca ou remove (vazio) o link de pagamento só desta ficha.</summary>
    [HttpPut("link-de-pagamento")]
    public async Task<ActionResult> DefinirLink(Guid inscricaoId, [FromBody] LinkRequest corpo, CancellationToken ct)
    {
        try
        {
            var (ficha, erro) = await Carregar(inscricaoId, ct, alterando: true);
            if (ficha is null) return erro!;
            ficha.DefinirLinkDePagamento(corpo.Link);
            auditoria.Registrar("LinkDePagamentoDefinido", "Inscricao", ficha.Id,
                ficha.LinkDePagamento is null ? $"Link de pagamento de {ficha.Pessoa.Nome} removido" : $"Link de pagamento de {ficha.Pessoa.Nome} definido");
            await fichas.UnitOfWork.Commit();
            return CustomResponse(new { ficha.LinkDePagamento });
        }
        catch (DomainException ex) { AdicionarErro(ex.Message); return CustomResponse(); }
    }

    /// <summary>Mensagem pronta: assunto, texto, e-mail do destinatário e, se o telefone for válido, o endereço do wa.me já com o texto.</summary>
    [HttpGet("aviso")]
    public async Task<ActionResult> Montar(Guid inscricaoId, [FromQuery] TipoDeAviso tipo, CancellationToken ct)
    {
        try
        {
            var (ficha, erro) = await Carregar(inscricaoId, ct, alterando: false);
            if (ficha is null) return erro!;
            AvisoMontado aviso;
            try { aviso = await mensagens.MontarAsync(ficha, tipo, ct); }
            catch (LinkDePagamentoNaoGeradoException ex) { AdicionarErro($"{ex.Message} A mensagem não foi montada."); return CustomResponse(); }
            var fone = ficha.Pessoa.TelefoneWhatsapp ? MensagensDePagamento.TelefoneParaWhatsapp(ficha.Pessoa.Telefone) : null;
            var texto = MensagensDePagamento.TextoDoWhatsapp(ficha, aviso);
            return CustomResponse(new
            {
                aviso.Tipo,
                aviso.Assunto,
                aviso.Texto,
                Email = ficha.Pessoa.Email,
                Telefone = ficha.Pessoa.Telefone,
                TelefoneWhatsapp = ficha.Pessoa.TelefoneWhatsapp,
                UrlWhatsapp = fone is null ? null : $"https://wa.me/{fone}?text={Uri.EscapeDataString(texto)}"
            });
        }
        catch (DomainException ex) { AdicionarErro(ex.Message); return CustomResponse(); }
    }

    /// <summary>Registra que a diretoria abriu o WhatsApp com esta mensagem (o envio em si é feito por ela, no aplicativo).</summary>
    [HttpPost("aviso/whatsapp")]
    public async Task<ActionResult> RegistrarWhatsapp(Guid inscricaoId, [FromBody] AvisoRequest corpo, CancellationToken ct)
    {
        try
        {
            var (ficha, erro) = await Carregar(inscricaoId, ct, alterando: false);
            if (ficha is null) return erro!;
            if (!ficha.Pessoa.TelefoneWhatsapp) { AdicionarErro("O telefone desta pessoa não está marcado como WhatsApp."); return CustomResponse(); }
            auditoria.Registrar("AvisoPorWhatsapp", "Inscricao", ficha.Id, $"Aviso ({corpo.Tipo}) aberto no WhatsApp para {ficha.Pessoa.Nome}");
            await fichas.UnitOfWork.Commit();
            return CustomResponse();
        }
        catch (DomainException ex) { AdicionarErro(ex.Message); return CustomResponse(); }
    }

    /// <summary>Envia (ou reenvia) o aviso por e-mail, mesmo em ficha feita pela diretoria.</summary>
    [HttpPost("aviso/email")]
    public async Task<ActionResult> EnviarPorEmail(Guid inscricaoId, [FromBody] AvisoRequest corpo, CancellationToken ct)
    {
        try
        {
            var (ficha, erro) = await Carregar(inscricaoId, ct, alterando: false);
            if (ficha is null) return erro!;
            AvisoMontado aviso;
            try { aviso = await mensagens.MontarAsync(ficha, corpo.Tipo, ct); }
            catch (LinkDePagamentoNaoGeradoException ex) { AdicionarErro($"{ex.Message} O e-mail não foi enviado."); return CustomResponse(); }
            if (!await avisos.EnviarMontadoAsync(ficha, aviso, ct)) { AdicionarErro("Não foi possível enviar o e-mail agora. Tente de novo em instantes."); return CustomResponse(); }
            auditoria.Registrar("AvisoPorEmail", "Inscricao", ficha.Id, $"Aviso ({corpo.Tipo}) enviado por e-mail para {ficha.Pessoa.Nome}");
            await fichas.UnitOfWork.Commit();
            return CustomResponse();
        }
        catch (DomainException ex) { AdicionarErro(ex.Message); return CustomResponse(); }
    }
}
