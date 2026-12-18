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
/// Ficha só de associação (sem categoria): aprovar, recusar, desfazer, reabrir e passar a participar do campeonato.
/// A taxa usa o mesmo registro de pagamento das demais fichas. Quem pode é a gestão (o escopo por associação vem do filtro, pelo id da ficha).
/// </summary>
[Route("api")]
[Authorize(Policy = Politicas.Gestao)]
public class AssociacaoDaFichaController : MainController
{
    private readonly IInscricaoRepository _fichas;
    private readonly ITemporadaRepository _temporadas;
    private readonly Domain.Auditoria.IAuditoria _auditoria;
    private readonly AvisosDeInscricao _avisos;
    private readonly DevidoDaFichaServico _devido;

    public AssociacaoDaFichaController(IInscricaoRepository fichas, ITemporadaRepository temporadas,
        Domain.Auditoria.IAuditoria auditoria, AvisosDeInscricao avisos, DevidoDaFichaServico devido)
    {
        _devido = devido;
        _fichas = fichas;
        _temporadas = temporadas;
        _auditoria = auditoria;
        _avisos = avisos;
    }

    public sealed record AprovarRequest(bool AvisarPorEmail = false, string? LinkDePagamento = null);
    public sealed record RecusarRequest(string? Motivo, bool AvisarPorEmail = false);
    public sealed record DesfazerRequest(string? Motivo);

    public sealed record IncluirRequest(Guid TemporadaCategoriaId, int? AlturaCm, int? PesoKg, string? Posicao, bool PossuiPlanoSaude, string? NomePlanoSaude);

    private async Task<(Inscricao? ficha, ActionResult? erro)> Carregar(Guid inscricaoId, CancellationToken ct)
    {
        var ficha = await _fichas.ObterPorIdAsync(inscricaoId, ct);
        if (ficha is null) return (null, NotFound());
        var temporada = await _temporadas.ObterPorIdAsync(ficha.TemporadaId, ct);
        if (temporada is null) return (null, NotFound());
        temporada.ValidarPermiteAlterarInscricoes();
        return (ficha, null);
    }

    [HttpPost("inscricoes/{inscricaoId:guid}/associacao/aprovar")]
    public async Task<ActionResult> Aprovar(Guid inscricaoId, [FromBody] AprovarRequest? corpo, CancellationToken ct)
    {
        try
        {
            var (ficha, erro) = await Carregar(inscricaoId, ct);
            if (ficha is null) return erro!;
            if (corpo?.LinkDePagamento is not null) ficha.DefinirLinkDePagamento(corpo.LinkDePagamento);
            ficha.AprovarAssociacao((await _devido.CalcularAsync(ficha, ct)).NadaADever);
            _auditoria.Registrar("AssociacaoAprovada", "Inscricao", ficha.Id, $"Associação de {ficha.Pessoa.Nome} aprovada");
            // Pagamento online ligado e e-mail a enviar: o link da taxa sai antes de gravar; se não sair, a aprovação é abortada.
            await _avisos.ExigirLinkAntesDeAprovarAsync(ficha, corpo?.AvisarPorEmail ?? false, ct);
            await _fichas.UnitOfWork.Commit();
            await _avisos.AssociacaoAprovadaAsync(ficha, corpo?.AvisarPorEmail ?? false, ct);
            return CustomResponse();
        }
        catch (DomainException ex) { AdicionarErro(ex.Message); return CustomResponse(); }
    }

    [HttpPost("inscricoes/{inscricaoId:guid}/associacao/recusar")]
    public async Task<ActionResult> Recusar(Guid inscricaoId, [FromBody] RecusarRequest corpo, CancellationToken ct)
    {
        try
        {
            var (ficha, erro) = await Carregar(inscricaoId, ct);
            if (ficha is null) return erro!;
            ficha.RecusarAssociacao(corpo.Motivo ?? string.Empty);
            _auditoria.Registrar("AssociacaoRecusada", "Inscricao", ficha.Id, $"Associação de {ficha.Pessoa.Nome} recusada. Motivo: {ficha.MotivoRecusaAssociacao}");
            await _fichas.UnitOfWork.Commit();
            await _avisos.AssociacaoRecusadaAsync(ficha, corpo.AvisarPorEmail, ct);
            return CustomResponse();
        }
        catch (DomainException ex) { AdicionarErro(ex.Message); return CustomResponse(); }
    }

    [HttpPost("inscricoes/{inscricaoId:guid}/associacao/desfazer-aprovacao")]
    public async Task<ActionResult> DesfazerAprovacao(Guid inscricaoId, [FromBody] DesfazerRequest corpo, CancellationToken ct)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(corpo.Motivo)) throw new DomainException("Informe o motivo para desfazer a aprovação");
            var (ficha, erro) = await Carregar(inscricaoId, ct);
            if (ficha is null) return erro!;
            var estava = ficha.StatusAssociacao;
            ficha.DesfazerAprovacaoAssociacao();
            _auditoria.Registrar("DesfazerAprovacaoDeAssociacao", "Inscricao", ficha.Id,
                $"Associação de {ficha.Pessoa.Nome} voltou de {estava} para Pendente. Motivo: {corpo.Motivo.Trim()}");
            await _fichas.UnitOfWork.Commit();
            return CustomResponse();
        }
        catch (DomainException ex) { AdicionarErro(ex.Message); return CustomResponse(); }
    }

    [HttpPost("inscricoes/{inscricaoId:guid}/associacao/reabrir")]
    public async Task<ActionResult> Reabrir(Guid inscricaoId, CancellationToken ct)
    {
        try
        {
            var (ficha, erro) = await Carregar(inscricaoId, ct);
            if (ficha is null) return erro!;
            var motivoAntes = ficha.MotivoRecusaAssociacao;
            ficha.ReabrirAssociacao();
            _auditoria.Registrar("AssociacaoReaberta", "Inscricao", ficha.Id,
                $"Associação recusada de {ficha.Pessoa.Nome} reaberta. Motivo da recusa anterior: {motivoAntes}");
            await _fichas.UnitOfWork.Commit();
            return CustomResponse();
        }
        catch (DomainException ex) { AdicionarErro(ex.Message); return CustomResponse(); }
    }

    /// <summary>
    /// A pessoa passa a participar do campeonato (ato só da diretoria): a ficha ganha a categoria, como pedido pendente, e os dados de atleta
    /// são preenchidos agora. A taxa já paga é aproveitada quando o pedido for aprovado.
    /// </summary>
    [HttpPost("inscricoes/{inscricaoId:guid}/incluir-em-categoria")]
    public async Task<ActionResult> IncluirEmCategoria(Guid inscricaoId, [FromBody] IncluirRequest corpo, CancellationToken ct)
    {
        try
        {
            var (ficha, erro) = await Carregar(inscricaoId, ct);
            if (ficha is null) return erro!;
            var temporada = (await _temporadas.ObterPorIdAsync(ficha.TemporadaId, ct))!;
            var tc = temporada.Categorias.FirstOrDefault(c => c.Id == corpo.TemporadaCategoriaId)
                ?? throw new DomainException("Categoria não pertence a esta temporada");
            if (await _fichas.ExisteAtivaAsync(ficha.PessoaId, tc.Id, ct))
                throw new DomainException($"{ficha.Pessoa.Nome} já tem um pedido ativo na categoria {tc.Nome}");

            ficha.AtualizarDados(corpo.AlturaCm, corpo.PesoKg, corpo.Posicao, corpo.PossuiPlanoSaude, corpo.NomePlanoSaude);
            var pedido = ficha.IncluirEmCategoria(tc.Id);
            _fichas.AdicionarPedido(pedido); // filho novo de agregado já rastreado: Add explícito (ver nota do projeto sobre Update)
            _auditoria.Registrar("AssociadoIncluidoEmCategoria", "Inscricao", ficha.Id, $"{ficha.Pessoa.Nome} passou a participar do campeonato: pedido em {tc.Nome}");
            await _fichas.UnitOfWork.Commit();
            return CustomResponse();
        }
        catch (DomainException ex) { AdicionarErro(ex.Message); return CustomResponse(); }
    }
}
