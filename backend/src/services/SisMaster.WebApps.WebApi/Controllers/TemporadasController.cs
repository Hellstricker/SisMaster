using Microsoft.AspNetCore.Authorization;
using SisMaster.WebApi.Core.Autorizacao;
using SisMaster.WebApps.WebApi.Seguranca;
using Microsoft.AspNetCore.Mvc;
using SisMaster.Core.Communications;
using SisMaster.WebApps.WebApi.Application.Commands;
using SisMaster.WebApps.WebApi.Application.Queries;
using SisMaster.WebApps.WebApi.Domain.Associacao;
using SisMaster.WebApi.Core.Controllers;

namespace SisMaster.WebApps.WebApi.Controllers;

[Route("api/temporadas")]
[Authorize(Policy = Politicas.Gestao)]
[IdEh(Recurso.Temporada)]
public class TemporadasController : MainController
{
    private readonly IMediatorHandler _mediator;
    private readonly ITemporadaRepository _repository;
    private readonly ResumoDaTemporadaQuery _resumo;
    private readonly Domain.Torneio.IInscricaoDeEquipeRepository _equipesInscritas;

    public TemporadasController(IMediatorHandler mediator, ITemporadaRepository repository, ResumoDaTemporadaQuery resumo,
        Domain.Torneio.IInscricaoDeEquipeRepository equipesInscritas)
    {
        _equipesInscritas = equipesInscritas;
        _mediator = mediator;
        _repository = repository;
        _resumo = resumo;
    }

    [HttpGet("{id:guid}")]
    public async Task<ActionResult> ObterPorId(Guid id, CancellationToken ct)
    {
        var t = await _repository.ObterPorIdAsync(id, ct);
        if (t is null) return NotFound();
        return CustomResponse(new
        {
            t.Id,
            t.CampeonatoId,
            CampeonatoNome = t.Campeonato.Nome,
            AssociacaoId = t.Campeonato.AssociacaoId,
            t.Ano,
            t.PeriodoId,
            PeriodoNome = t.Periodo?.Nome,
            t.Rotulo,
            t.Edicao,
            DataDeReferenciaDaIdade = t.Regras.DataDeReferenciaDaIdade.ToString("yyyy-MM-dd"),
            PeriodoAnuidade = t.Periodo?.Anuidade,
            t.Status,
            DataInicioInscricoes = t.DataInicioInscricoes.ToString("yyyy-MM-dd"),
            DataFimInscricoes = t.DataFimInscricoes.ToString("yyyy-MM-dd"),
            DataInicioCompeticao = t.DataInicioCompeticao?.ToString("yyyy-MM-dd"),
            DataFimCompeticao = t.DataFimCompeticao?.ToString("yyyy-MM-dd"),
            t.InscricoesHabilitadas,
            t.Regras.ValorBonificacaoPorAtleta,
            t.TaxaInscricao,
            DataLimiteDaTaxa = t.DataLimiteDaTaxa?.ToString("yyyy-MM-dd"),
            PlanoPrimeiraParcela = t.PlanoPrimeiraParcela?.ToString("yyyy-MM"),
            t.PlanoNumeroParcelas,
            t.PlanoDiaVencimento,
            t.ParcelasNoCartaoTorneio,
            t.ParcelasNoCartaoCustosFinais,
            PadraoParcelasNoCartaoAssociacao = t.Campeonato.Associacao.PagamentoOnlineParcelasAssociacao,
            PadraoParcelasNoCartaoTorneio = t.Campeonato.Associacao.PagamentoOnlineParcelasTorneio,
            PadraoParcelasNoCartaoCustosFinais = t.Campeonato.Associacao.PagamentoOnlineParcelasCustosFinais,
            t.AvisoDeAtrasoNosJogos,
            t.AvisoDeAtrasoDias,
            t.IndicacaoPercentual,
            t.IndicacaoLimitePercentual,
            t.Regras.DuracaoDoQuartoMinutos,
            t.Regras.DuracaoDaProrrogacaoMinutos,
            t.Regras.MinimoAtletasPorEquipe,
            t.Regras.MaximoAtletasPorEquipe,
            t.Regras.UsaCoringa,
            Publico = t.Publico.ToString(),
            Descontos = t.Descontos
                .Select(d => new
                {
                    d.Id,
                    TemporadaCategoriaIds = d.TemporadaCategoriaIds,
                    Categorias = d.TemporadaCategoriaIds.Select(i => t.Categorias.FirstOrDefault(c => c.Id == i)?.Nome ?? "(removida)").OrderBy(n => n).ToList(),
                    d.Tipo,
                    d.Valor
                })
                .OrderBy(d => d.Categorias.Count).ThenBy(d => string.Join('+', d.Categorias)),
            Categorias = t.Categorias.OrderBy(tc => tc.Nome).Select(tc => new
            {
                tc.Id,
                tc.CategoriaId,
                tc.Nome,
                tc.IdadeMinima,
                tc.Sexo,
                tc.AceitaAbaixoIdadeMinima,
                ExigenciasDeIdade = tc.Exigencias.Select(e => new { e.IdadeMinima, e.Quantidade }),
                tc.MinimoPeriodosEmQuadra,
                tc.MinimoPeriodosForaQuadra,
                tc.Valor
            })
        });
    }

    /// <summary>Números para a tela de detalhe: fichas, pedidos pendentes, uso de cada categoria, jogos em aberto e cobranças.</summary>
    [HttpGet("{id:guid}/resumo")]
    public async Task<ActionResult> Resumo(Guid id, CancellationToken ct)
    {
        if (await _repository.ObterPorIdAsync(id, ct) is null) return NotFound();
        return CustomResponse(await _resumo.ExecutarAsync(id, ct));
    }

    [HttpPatch("{id:guid}/datas")]
    public async Task<ActionResult> AlterarDatas(Guid id, [FromBody] AlterarDatasTemporadaCommand command, CancellationToken ct)
    {
        command.TemporadaId = id;
        var result = await _mediator.EnviarComando(command);
        return CustomResponse(result);
    }

    public sealed record PublicoRequest(string? Publico);

    /// <summary>Define se a temporada é só de associados ou aberta a qualquer pessoa (em aberta, participar não cria vínculo de associado).</summary>
    [HttpPatch("{id:guid}/publico")]
    public async Task<ActionResult> DefinirPublico(Guid id, [FromBody] PublicoRequest corpo, CancellationToken ct)
    {
        var t = await _repository.ObterPorIdAsync(id, ct);
        if (t is null) return NotFound();
        if (!Enum.TryParse<Domain.Associacao.TipoDePublico>(corpo.Publico, true, out var publico) || !Enum.IsDefined(publico))
        {
            AdicionarErro("Público inválido: use Associados ou Aberto.");
            return CustomResponse();
        }
        if (publico == Domain.Associacao.TipoDePublico.Associados && await _equipesInscritas.ContarProtocolosAsync(id, ct) > 0)
        {
            AdicionarErro("Já há equipe inscrita nesta temporada: ela não pode voltar a ser só de associados.");
            return CustomResponse();
        }
        try
        {
            t.DefinirPublico(publico);
            await _repository.UnitOfWork.Commit();
            return NoContent();
        }
        catch (SisMaster.Core.DomainObjects.DomainException ex)
        {
            AdicionarErro(ex.Message);
            return CustomResponse();
        }
    }

    [HttpPatch("{id:guid}/taxa-inscricao")]
    public async Task<ActionResult> DefinirTaxa(Guid id, [FromBody] DefinirTaxaInscricaoCommand command, CancellationToken ct)
    {
        command.TemporadaId = id;
        var result = await _mediator.EnviarComando(command);
        return CustomResponse(result);
    }

    /// <param name="PrimeiraParcela">Mês da primeira parcela, no formato aaaa-mm.</param>
    public sealed record PlanoDePagamentoRequest(string? PrimeiraParcela, int? NumeroParcelas, int? DiaVencimento);

    /// <summary>Define o plano de parcelas da cobrança final desta temporada; tudo vazio remove o plano.</summary>
    [HttpPatch("{id:guid}/plano-de-pagamento")]
    public async Task<ActionResult> DefinirPlanoDePagamento(Guid id, [FromBody] PlanoDePagamentoRequest corpo, CancellationToken ct)
    {
        var t = await _repository.ObterPorIdAsync(id, ct);
        if (t is null) return NotFound();
        DateOnly? primeira = null;
        if (!string.IsNullOrWhiteSpace(corpo.PrimeiraParcela))
        {
            if (!DateOnly.TryParseExact(corpo.PrimeiraParcela.Trim() + "-01", "yyyy-MM-dd", out var d))
            {
                AdicionarErro("Informe o mês da primeira parcela no formato aaaa-mm");
                return CustomResponse();
            }
            primeira = d;
        }
        try
        {
            t.DefinirPlanoDePagamento(primeira, corpo.NumeroParcelas, corpo.DiaVencimento);
            await _repository.UnitOfWork.Commit();
            return NoContent();
        }
        catch (SisMaster.Core.DomainObjects.DomainException ex)
        {
            AdicionarErro(ex.Message);
            return CustomResponse();
        }
    }

    public sealed record ParcelasNoCartaoRequest(int? Torneio, int? CustosFinais);

    /// <summary>Ajusta, só nesta temporada, o máximo de parcelas no cartão da taxa de torneio e dos custos finais. Vazio usa o padrão da associação. Vale para links novos.</summary>
    [HttpPatch("{id:guid}/parcelas-no-cartao")]
    public async Task<ActionResult> DefinirParcelasNoCartao(Guid id, [FromBody] ParcelasNoCartaoRequest corpo, CancellationToken ct)
    {
        var t = await _repository.ObterPorIdAsync(id, ct);
        if (t is null) return NotFound();
        try
        {
            t.DefinirParcelasNoCartao(corpo.Torneio, corpo.CustosFinais);
            await _repository.UnitOfWork.Commit();
            return NoContent();
        }
        catch (SisMaster.Core.DomainObjects.DomainException ex)
        {
            AdicionarErro(ex.Message);
            return CustomResponse();
        }
    }

    public sealed record DataLimiteDaTaxaRequest(DateOnly? Data);

    /// <summary>Último dia para pagar a taxa de inscrição (vazio remove). Só limita os links de pagamento novos.</summary>
    [HttpPatch("{id:guid}/data-limite-da-taxa")]
    public async Task<ActionResult> DefinirDataLimiteDaTaxa(Guid id, [FromBody] DataLimiteDaTaxaRequest corpo, CancellationToken ct)
    {
        var t = await _repository.ObterPorIdAsync(id, ct);
        if (t is null) return NotFound();
        try
        {
            t.DefinirDataLimiteDaTaxa(corpo.Data, SisMaster.WebApps.WebApi.Application.Services.RelogioLocal.Hoje);
            await _repository.UnitOfWork.Commit();
            return NoContent();
        }
        catch (SisMaster.Core.DomainObjects.DomainException ex)
        {
            AdicionarErro(ex.Message);
            return CustomResponse();
        }
    }

    public sealed record RegrasDeAtrasoRequest(bool AvisoDeAtrasoNosJogos, int AvisoDeAtrasoDias);

    /// <summary>Aviso de parcela atrasada nos jogos (só a diretoria vê; só avisa, nunca bloqueia).</summary>
    [HttpPatch("{id:guid}/regras-de-atraso")]
    public async Task<ActionResult> DefinirRegrasDeAtraso(Guid id, [FromBody] RegrasDeAtrasoRequest corpo, CancellationToken ct)
    {
        var t = await _repository.ObterPorIdAsync(id, ct);
        if (t is null) return NotFound();
        try
        {
            t.DefinirAvisoDeAtraso(corpo.AvisoDeAtrasoNosJogos, corpo.AvisoDeAtrasoDias);
            await _repository.UnitOfWork.Commit();
            return NoContent();
        }
        catch (SisMaster.Core.DomainObjects.DomainException ex)
        {
            AdicionarErro(ex.Message);
            return CustomResponse();
        }
    }

    public sealed record IndicacaoRequest(decimal? Percentual, decimal? Limite);

    /// <summary>Liga (percentual e limite) ou desliga (percentual vazio ou zero) o desconto por indicação desta temporada.</summary>
    [HttpPatch("{id:guid}/indicacao")]
    public async Task<ActionResult> ConfigurarIndicacao(Guid id, [FromBody] IndicacaoRequest corpo, CancellationToken ct)
    {
        var t = await _repository.ObterPorIdAsync(id, ct);
        if (t is null) return NotFound();
        try
        {
            t.ConfigurarIndicacao(corpo.Percentual, corpo.Limite);
            await _repository.UnitOfWork.Commit();
            return NoContent();
        }
        catch (SisMaster.Core.DomainObjects.DomainException ex)
        {
            AdicionarErro(ex.Message);
            return CustomResponse();
        }
    }

    [HttpPatch("{id:guid}/regras-de-jogo")]
    public async Task<ActionResult> DefinirRegrasDeJogo(Guid id, [FromBody] DefinirRegrasDeJogoCommand command, CancellationToken ct)
    {
        command.TemporadaId = id;
        var result = await _mediator.EnviarComando(command);
        return CustomResponse(result);
    }

    [HttpPut("{id:guid}/descontos")]
    public async Task<ActionResult> DefinirDesconto(Guid id, [FromBody] DefinirDescontoCommand command, CancellationToken ct)
    {
        command.TemporadaId = id;
        var result = await _mediator.EnviarComando(command);
        return CustomResponse(result);
    }

    [HttpDelete("{id:guid}/descontos/{descontoId:guid}")]
    public async Task<ActionResult> RemoverDesconto(Guid id, Guid descontoId)
    {
        var result = await _mediator.EnviarComando(new RemoverDescontoCommand { TemporadaId = id, DescontoId = descontoId });
        return CustomResponse(result);
    }

    [HttpPost("{id:guid}/gerar-cobrancas")]
    public async Task<ActionResult> GerarCobrancas(Guid id, [FromQuery] bool apenasSemCobranca, CancellationToken ct)
    {
        var result = await _mediator.EnviarComando(new GerarCobrancasCommand { TemporadaId = id, ApenasSemCobranca = apenasSemCobranca });
        return CustomResponse(result);
    }

    [HttpPatch("{id:guid}/categorias/{categoriaId:guid}/elegibilidade")]
    public async Task<ActionResult> ConfigurarElegibilidade(Guid id, Guid categoriaId, [FromBody] ConfigurarElegibilidadeCategoriaCommand command, CancellationToken ct)
    {
        command.TemporadaId = id;
        command.CategoriaId = categoriaId;
        var result = await _mediator.EnviarComando(command);
        return CustomResponse(result);
    }

    [HttpPut("{id:guid}/categorias/{categoriaId:guid}/composicao-por-idade")]
    public async Task<ActionResult> DefinirComposicaoPorIdade(Guid id, Guid categoriaId, [FromBody] DefinirComposicaoPorIdadeCommand command, CancellationToken ct)
    {
        command.TemporadaId = id;
        command.CategoriaId = categoriaId;
        var result = await _mediator.EnviarComando(command);
        return CustomResponse(result);
    }

    [HttpPatch("{id:guid}/categorias/{categoriaId:guid}/valor")]
    public async Task<ActionResult> DefinirValorCategoria(Guid id, Guid categoriaId, [FromBody] DefinirValorCategoriaCommand command, CancellationToken ct)
    {
        command.TemporadaId = id;
        command.CategoriaId = categoriaId;
        var result = await _mediator.EnviarComando(command);
        return CustomResponse(result);
    }

    [HttpDelete("{id:guid}/categorias/{categoriaId:guid}")]
    public async Task<ActionResult> RemoverCategoria(Guid id, Guid categoriaId)
    {
        var result = await _mediator.EnviarComando(new RemoverCategoriaDaTemporadaCommand { TemporadaId = id, CategoriaId = categoriaId });
        return CustomResponse(result);
    }

    [HttpPost("{id:guid}/categorias")]
    public async Task<ActionResult> AdicionarCategoria(Guid id, [FromBody] AdicionarCategoriaCommand command, CancellationToken ct)
    {
        command.TemporadaId = id;
        var result = await _mediator.EnviarComando(command);
        return CustomResponse(result);
    }
}
