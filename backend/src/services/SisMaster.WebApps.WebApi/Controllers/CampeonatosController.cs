using Microsoft.AspNetCore.Authorization;
using SisMaster.WebApi.Core.Autorizacao;
using SisMaster.WebApps.WebApi.Seguranca;
using Microsoft.AspNetCore.Mvc;
using SisMaster.Core.Communications;
using SisMaster.WebApps.WebApi.Application.Commands;
using SisMaster.WebApps.WebApi.Domain.Associacao;
using SisMaster.WebApi.Core.Controllers;

namespace SisMaster.WebApps.WebApi.Controllers;

[Route("api/campeonatos")]
[Authorize(Policy = Politicas.Gestao)]
[IdEh(Recurso.Campeonato)]
public class CampeonatosController : MainController
{
    private readonly IMediatorHandler _mediator;
    private readonly ICampeonatoRepository _repository;

    public CampeonatosController(IMediatorHandler mediator, ICampeonatoRepository repository)
    {
        _mediator = mediator;
        _repository = repository;
    }

    [HttpGet("{id:guid}")]
    public async Task<ActionResult> ObterPorId(Guid id, CancellationToken ct)
    {
        var c = await _repository.ObterPorIdAsync(id, ct);
        if (c is null) return NotFound();
        return CustomResponse(new
        {
            c.Id,
            c.Nome,
            c.AssociacaoId,
            c.Ativo,
            Temporadas = c.Temporadas
                .OrderByDescending(t => t.Periodo.Inicio)
                .Select(t => new
                {
                    t.Id,
                    t.Ano,
                    t.Rotulo,
                    t.Status,
                    DataInicioInscricoes = t.DataInicioInscricoes.ToString("yyyy-MM-dd"),
                    DataFimInscricoes = t.DataFimInscricoes.ToString("yyyy-MM-dd"),
                    DataInicioCompeticao = t.DataInicioCompeticao?.ToString("yyyy-MM-dd"),
                    DataFimCompeticao = t.DataFimCompeticao?.ToString("yyyy-MM-dd"),
                    t.InscricoesHabilitadas,
                    t.Regras.ValorBonificacaoPorAtleta
                })
        });
    }

    [HttpPatch("{id:guid}")]
    public async Task<ActionResult> Editar(Guid id, [FromBody] EditarCampeonatoCommand command)
    {
        command.CampeonatoId = id;
        var result = await _mediator.EnviarComando(command);
        return CustomResponse(result);
    }

    /// <summary>Mostra ou oculta o campeonato no site público. Oculto, ele some das listas e das páginas do site; a gestão segue vendo e operando tudo.</summary>
    [HttpPatch("{id:guid}/ativo")]
    public async Task<ActionResult> AlterarVisibilidadeNoSite(Guid id, [FromBody] AlterarVisibilidadeRequest body, CancellationToken ct)
    {
        var c = await _repository.ObterPorIdAsync(id, ct);
        if (c is null) return NotFound();
        if (body.Ativo) c.Reativar(); else c.Desativar();
        await _repository.UnitOfWork.Commit();
        return CustomResponse(new { c.Ativo });
    }

    public sealed record AlterarVisibilidadeRequest(bool Ativo);

    [HttpPost("{id:guid}/temporadas")]
    public async Task<ActionResult> CriarTemporada(Guid id, [FromBody] CriarTemporadaCommand command, CancellationToken ct)
    {
        command.CampeonatoId = id;
        var result = await _mediator.EnviarComando(command);
        return CustomResponse(result);
    }

    [HttpPatch("{campeonatoId:guid}/temporadas/{temporadaId:guid}/encerrar-inscricoes")]
    public async Task<ActionResult> EncerrarInscricoes(Guid campeonatoId, Guid temporadaId, CancellationToken ct)
    {
        var command = new EncerrarInscricoesCommand { CampeonatoId = campeonatoId, TemporadaId = temporadaId };
        var result = await _mediator.EnviarComando(command);
        return CustomResponse(result);
    }

    [HttpPatch("{campeonatoId:guid}/temporadas/{temporadaId:guid}/reabrir-inscricoes")]
    public async Task<ActionResult> ReabrirInscricoes(Guid campeonatoId, Guid temporadaId, CancellationToken ct)
    {
        var command = new ReabrirInscricoesCommand { CampeonatoId = campeonatoId, TemporadaId = temporadaId };
        var result = await _mediator.EnviarComando(command);
        return CustomResponse(result);
    }

    [HttpPatch("{campeonatoId:guid}/temporadas/{temporadaId:guid}/inscricoes-habilitadas")]
    public async Task<ActionResult> AlterarInscricoesHabilitadas(Guid campeonatoId, Guid temporadaId, [FromBody] AlterarInscricoesHabilitadasCommand command, CancellationToken ct)
    {
        command.CampeonatoId = campeonatoId;
        command.TemporadaId = temporadaId;
        var result = await _mediator.EnviarComando(command);
        return CustomResponse(result);
    }

    [HttpPatch("{campeonatoId:guid}/temporadas/{temporadaId:guid}/bonificacao")]
    public async Task<ActionResult> ConfigurarBonificacao(Guid campeonatoId, Guid temporadaId, [FromBody] ConfigurarBonificacaoCommand command, CancellationToken ct)
    {
        command.CampeonatoId = campeonatoId;
        command.TemporadaId = temporadaId;
        var result = await _mediator.EnviarComando(command);
        return CustomResponse(result);
    }

    [HttpPatch("{campeonatoId:guid}/temporadas/{temporadaId:guid}/iniciar")]
    public async Task<ActionResult> IniciarTemporada(Guid campeonatoId, Guid temporadaId, CancellationToken ct)
    {
        var command = new IniciarTemporadaCommand { CampeonatoId = campeonatoId, TemporadaId = temporadaId };
        var result = await _mediator.EnviarComando(command);
        return CustomResponse(result);
    }

    [HttpPatch("{campeonatoId:guid}/temporadas/{temporadaId:guid}/encerrar")]
    public async Task<ActionResult> EncerrarTemporada(Guid campeonatoId, Guid temporadaId, CancellationToken ct)
    {
        var command = new EncerrarTemporadaCommand { CampeonatoId = campeonatoId, TemporadaId = temporadaId };
        var result = await _mediator.EnviarComando(command);
        return CustomResponse(result);
    }
}
