using Microsoft.AspNetCore.Authorization;
using SisMaster.WebApi.Core.Autorizacao;
using SisMaster.WebApps.WebApi.Seguranca;
using Microsoft.AspNetCore.Mvc;
using SisMaster.Core.Communications;
using SisMaster.WebApps.WebApi.Application.Commands;
using SisMaster.WebApps.WebApi.Domain.Associacao;
using SisMaster.WebApps.WebApi.Domain.Equipes;
using SisMaster.WebApps.WebApi.Domain.Participantes;
using SisMaster.WebApi.Core.Controllers;

namespace SisMaster.WebApps.WebApi.Controllers;

[Route("api")]
[Authorize(Policy = Politicas.Gestao)]
public class EquipesController : MainController
{
    private readonly IMediatorHandler _mediator;
    private readonly IEquipeRepository _repository;
    private readonly ITemporadaRepository _temporadaRepository;
    private readonly Application.Services.PeriodosServico _periodos;

    public EquipesController(IMediatorHandler mediator, IEquipeRepository repository, ITemporadaRepository temporadaRepository, Application.Services.PeriodosServico periodos)
    {
        _periodos = periodos;
        _mediator = mediator;
        _repository = repository;
        _temporadaRepository = temporadaRepository;
    }

    /// <summary>Atleta/candidato a atleta exibido na tela. Id vazio = ainda sem equipe (só existe o pedido efetivado).</summary>
    private sealed record AtletaItem(Guid Id, Guid InscricaoCategoriaId, string Nome, bool Associado, decimal? SaldoEmAberto,
        int Jogos, IReadOnlyList<ParticipacaoDoAtleta> EquipesAnteriores, bool Ativo = true, DateTime? DesligadoEm = null,
        string? MotivoDoDesligamento = null, string? ObservacaoDoDesligamento = null);

    private static AtletaItem ProjetarAtleta(Guid id, InscricaoCategoria ic,
        ISet<Guid> associados, IReadOnlyList<ParticipacaoDoAtleta>? participacoes = null, Guid? equipeAtualId = null, Atleta? vinculo = null) => new(
        id,
        ic.Id,
        ic.Inscricao.Pessoa.Nome,
        associados.Contains(ic.Inscricao.PessoaId),
        // Aviso (não bloqueante): cobrança final gerada e ainda com saldo em aberto na ficha.
        ic.Inscricao.CobrancaGerada && (ic.Inscricao.Saldo ?? 0) > 0 ? ic.Inscricao.Saldo : null,
        // Jogos já iniciados em que foi relacionado (quem já jogou só pode ser transferido, não removido) e equipes pelas quais jogou antes.
        participacoes?.Sum(p => p.Jogos) ?? 0,
        participacoes?.Where(p => p.EquipeId != equipeAtualId).ToList() ?? [],
        vinculo?.Ativo ?? true, vinculo?.DesligadoEm, vinculo?.MotivoDoDesligamento, vinculo?.ObservacaoDoDesligamento);

    /// <summary>Tudo que a tela precisa: por categoria, as equipes com elenco e os efetivados ainda sem equipe.</summary>
    [HttpGet("temporadas/{temporadaId:guid}/equipes")]
    public async Task<ActionResult> ListarDaTemporada(Guid temporadaId, CancellationToken ct)
    {
        var temporada = await _temporadaRepository.ObterPorIdAsync(temporadaId, ct);
        if (temporada is null) return NotFound();

        var equipes = await _repository.ListarPorTemporadaAsync(temporadaId, ct);
        var semEquipe = await _repository.ListarEfetivadosSemEquipeAsync(temporadaId, ct);
        var participacoes = await _repository.ObterParticipacoesDaTemporadaAsync(temporadaId, ct);
        // associado = vínculo no período da temporada (vem das fichas efetivadas; não é um rótulo gravado na pessoa)
        var associados = await _periodos.PessoasAssociadasDoPeriodoAsync(temporada.PeriodoId, ct);

        var permiteFormar = temporada.Status is StatusTemporada.InscricoesEncerradas or StatusTemporada.EmAndamento;
        return CustomResponse(new
        {
            temporada.Id,
            temporada.Ano,
            temporada.Status,
            PermiteFormarEquipes = permiteFormar,
            Categorias = temporada.Categorias.OrderBy(c => c.Nome).Select(c => new
            {
                TemporadaCategoriaId = c.Id,
                c.Nome,
                Equipes = equipes.Where(e => e.TemporadaCategoriaId == c.Id).Select(e => new
                {
                    e.Id,
                    e.Nome,
                    e.Cor,
                    Atletas = e.Atletas.Select(a => ProjetarAtleta(a.Id, a.InscricaoCategoria, associados, participacoes.GetValueOrDefault(a.Id), e.Id, a)).OrderBy(a => !a.Ativo).ThenBy(a => a.Nome)
                }),
                SemEquipe = semEquipe.Where(ic => ic.TemporadaCategoriaId == c.Id).Select(ic => ProjetarAtleta(Guid.Empty, ic, associados))
            })
        });
    }

    [HttpPost("temporadas/{temporadaId:guid}/equipes")]
    public async Task<ActionResult> Criar(Guid temporadaId, [FromBody] CriarEquipeCommand command)
    {
        command.TemporadaId = temporadaId;
        var result = await _mediator.EnviarComando(command);
        return CustomResponse(result);
    }

    [IdEh(Recurso.Equipe)]
    [HttpPatch("equipes/{id:guid}")]
    public async Task<ActionResult> Editar(Guid id, [FromBody] EditarEquipeCommand command)
    {
        command.EquipeId = id;
        var result = await _mediator.EnviarComando(command);
        return CustomResponse(result);
    }

    [IdEh(Recurso.Equipe)]
    [HttpDelete("equipes/{id:guid}")]
    public async Task<ActionResult> Excluir(Guid id)
    {
        var result = await _mediator.EnviarComando(new ExcluirEquipeCommand { EquipeId = id });
        return CustomResponse(result);
    }

    [IdEh(Recurso.Equipe)]
    [HttpPost("equipes/{id:guid}/atletas")]
    public async Task<ActionResult> AdicionarAtleta(Guid id, [FromBody] AdicionarAtletaCommand command)
    {
        command.EquipeId = id;
        var result = await _mediator.EnviarComando(command);
        return CustomResponse(result);
    }

    /// <summary>Transfere o atleta para outra equipe da categoria ou, com <c>atletaTrocaId</c>, troca por um atleta dela.</summary>
    [IdEh(Recurso.Equipe)]
    [HttpPost("equipes/{id:guid}/atletas/{atletaId:guid}/transferir")]
    public async Task<ActionResult> TransferirAtleta(Guid id, Guid atletaId, [FromBody] TransferirAtletaCommand command)
    {
        command.EquipeId = id;
        command.AtletaId = atletaId;
        var result = await _mediator.EnviarComando(command);
        return CustomResponse(result);
    }

    /// <summary>Desliga o atleta do elenco ativo (saiu do campeonato); o histórico das súmulas fica.</summary>
    [IdEh(Recurso.Equipe)]
    [HttpPost("equipes/{id:guid}/atletas/{atletaId:guid}/desligar")]
    public async Task<ActionResult> DesligarAtleta(Guid id, Guid atletaId, [FromBody] DesligarAtletaCommand command)
    {
        command.EquipeId = id;
        command.AtletaId = atletaId;
        var result = await _mediator.EnviarComando(command);
        return CustomResponse(result);
    }

    [IdEh(Recurso.Equipe)]
    [HttpPost("equipes/{id:guid}/atletas/{atletaId:guid}/religar")]
    public async Task<ActionResult> ReligarAtleta(Guid id, Guid atletaId)
    {
        var result = await _mediator.EnviarComando(new ReligarAtletaCommand { EquipeId = id, AtletaId = atletaId });
        return CustomResponse(result);
    }

    [IdEh(Recurso.Equipe)]
    [HttpDelete("equipes/{id:guid}/atletas/{atletaId:guid}")]
    public async Task<ActionResult> RemoverAtleta(Guid id, Guid atletaId)
    {
        var result = await _mediator.EnviarComando(new RemoverAtletaCommand { EquipeId = id, AtletaId = atletaId });
        return CustomResponse(result);
    }
}
