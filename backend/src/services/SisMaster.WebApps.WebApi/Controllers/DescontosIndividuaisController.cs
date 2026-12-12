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
/// Descontos individuais (ex.: ABABAS CAMP): os tipos que a temporada oferece e os descontos dados a cada ficha. Quem pode é a mesma
/// gestão que já mexe nas inscrições (o acesso por associação vem do filtro de escopo, pelos ids da rota).
/// </summary>
[Route("api")]
[Authorize(Policy = Politicas.Gestao)]
public class DescontosIndividuaisController : MainController
{
    private readonly IDescontoIndividualRepository _descontos;
    private readonly IInscricaoRepository _fichas;
    private readonly ITemporadaRepository _temporadas;
    private readonly Domain.Auditoria.IAuditoria _auditoria;

    public DescontosIndividuaisController(IDescontoIndividualRepository descontos, IInscricaoRepository fichas,
        ITemporadaRepository temporadas, Domain.Auditoria.IAuditoria auditoria)
    {
        _descontos = descontos;
        _fichas = fichas;
        _temporadas = temporadas;
        _auditoria = auditoria;
    }

    public sealed record TipoRequest(string? Nome, TipoDesconto? Tipo, decimal? Valor, decimal? Teto);

    /// <param name="TipoDeDescontoId">Tipo cadastrado na temporada. Sem ele, o desconto é de valor livre ("Outro") e precisa de Tipo e Valor.</param>
    public sealed record AplicarRequest(Guid? TipoDeDescontoId, TipoDesconto? Tipo, decimal? Valor, string? Observacao);

    private static object Projetar(TipoDeDescontoIndividual t) => new { t.Id, t.Nome, t.Tipo, t.Valor, t.Teto };

    // ---- Tipos de desconto da temporada

    [HttpGet("temporadas/{temporadaId:guid}/tipos-de-desconto")]
    public async Task<ActionResult> ListarTipos(Guid temporadaId, CancellationToken ct)
    {
        if (await _temporadas.ObterPorIdAsync(temporadaId, ct) is null) return NotFound();
        return CustomResponse((await _descontos.ListarTiposAsync(temporadaId, ct)).Select(Projetar));
    }

    [HttpPost("temporadas/{temporadaId:guid}/tipos-de-desconto")]
    public async Task<ActionResult> CriarTipo(Guid temporadaId, [FromBody] TipoRequest corpo, CancellationToken ct)
    {
        var temporada = await _temporadas.ObterPorIdAsync(temporadaId, ct);
        if (temporada is null) return NotFound();
        try
        {
            temporada.ValidarPermiteAlterarInscricoes();
            var tipo = new TipoDeDescontoIndividual(temporadaId, corpo.Nome ?? string.Empty, corpo.Tipo ?? TipoDesconto.Percentual, corpo.Valor ?? 0m, corpo.Teto);
            _descontos.AdicionarTipo(tipo);
            _auditoria.Registrar("TipoDeDescontoCriado", "Temporada", temporadaId, $"Tipo de desconto individual criado: {Descrever(tipo)}");
            await _descontos.UnitOfWork.Commit();
            return CustomResponse(new { tipo.Id });
        }
        catch (DomainException ex) { AdicionarErro(ex.Message); return CustomResponse(); }
    }

    [HttpPut("temporadas/{temporadaId:guid}/tipos-de-desconto/{tipoId:guid}")]
    public async Task<ActionResult> AtualizarTipo(Guid temporadaId, Guid tipoId, [FromBody] TipoRequest corpo, CancellationToken ct)
    {
        var tipo = await _descontos.ObterTipoAsync(tipoId, ct);
        if (tipo is null || tipo.TemporadaId != temporadaId) return NotFound();
        try
        {
            tipo.Atualizar(corpo.Nome ?? string.Empty, corpo.Tipo ?? TipoDesconto.Percentual, corpo.Valor ?? 0m, corpo.Teto);
            _auditoria.Registrar("TipoDeDescontoAtualizado", "Temporada", temporadaId, $"Tipo de desconto individual atualizado: {Descrever(tipo)}");
            await _descontos.UnitOfWork.Commit();
            return NoContent();
        }
        catch (DomainException ex) { AdicionarErro(ex.Message); return CustomResponse(); }
    }

    [HttpDelete("temporadas/{temporadaId:guid}/tipos-de-desconto/{tipoId:guid}")]
    public async Task<ActionResult> RemoverTipo(Guid temporadaId, Guid tipoId, CancellationToken ct)
    {
        var tipo = await _descontos.ObterTipoAsync(tipoId, ct);
        if (tipo is null || tipo.TemporadaId != temporadaId) return NotFound();
        _descontos.RemoverTipo(tipo);
        _auditoria.Registrar("TipoDeDescontoRemovido", "Temporada", temporadaId, $"Tipo de desconto individual removido: {tipo.Nome} (descontos já dados continuam valendo)");
        await _descontos.UnitOfWork.Commit();
        return NoContent();
    }

    // ---- Descontos dados a uma ficha

    [HttpPost("inscricoes/{inscricaoId:guid}/descontos")]
    public async Task<ActionResult> Aplicar(Guid inscricaoId, [FromBody] AplicarRequest corpo, CancellationToken ct)
    {
        var ficha = await _fichas.ObterPorIdAsync(inscricaoId, ct);
        if (ficha is null) return NotFound();
        var temporada = await _temporadas.ObterPorIdAsync(ficha.TemporadaId, ct);
        if (temporada is null) return NotFound();
        try
        {
            temporada.ValidarPermiteAlterarInscricoes();

            DescontoIndividual desconto;
            if (corpo.TipoDeDescontoId is { } tipoId)
            {
                var tipo = await _descontos.ObterTipoAsync(tipoId, ct);
                if (tipo is null || tipo.TemporadaId != ficha.TemporadaId) throw new DomainException("Tipo de desconto não encontrado nesta temporada");
                desconto = new DescontoIndividual(ficha.Id, tipo.Id, tipo.Nome, tipo.Tipo, tipo.Valor, tipo.Teto, corpo.Observacao);
            }
            else
            {
                desconto = new DescontoIndividual(ficha.Id, null, "Outro", corpo.Tipo ?? TipoDesconto.Valor, corpo.Valor ?? 0m, null, corpo.Observacao);
            }

            var atuais = (await _descontos.ListarPorFichasAsync([ficha.Id], ct)).GetValueOrDefault(ficha.Id) ?? [];
            await RecalcularSeHouverCobrancaAsync(ficha, temporada, [.. atuais, desconto], ct);

            _descontos.Adicionar(desconto);
            _auditoria.Registrar("DescontoIndividualAplicado", "Inscricao", ficha.Id,
                $"Desconto individual aplicado a {ficha.Pessoa.Nome}: {Descrever(desconto)}{(desconto.Observacao is null ? "" : $" ({desconto.Observacao})")}");
            await _fichas.UnitOfWork.Commit();
            return CustomResponse(new { desconto.Id });
        }
        catch (DomainException ex) { AdicionarErro(ex.Message); return CustomResponse(); }
    }

    [HttpDelete("inscricoes/{inscricaoId:guid}/descontos/{descontoId:guid}")]
    public async Task<ActionResult> Remover(Guid inscricaoId, Guid descontoId, CancellationToken ct)
    {
        var ficha = await _fichas.ObterPorIdAsync(inscricaoId, ct);
        if (ficha is null) return NotFound();
        var desconto = await _descontos.ObterAsync(descontoId, ct);
        if (desconto is null || desconto.InscricaoId != ficha.Id) return NotFound();
        var temporada = await _temporadas.ObterPorIdAsync(ficha.TemporadaId, ct);
        if (temporada is null) return NotFound();
        try
        {
            temporada.ValidarPermiteAlterarInscricoes();
            var atuais = (await _descontos.ListarPorFichasAsync([ficha.Id], ct)).GetValueOrDefault(ficha.Id) ?? [];
            await RecalcularSeHouverCobrancaAsync(ficha, temporada, atuais.Where(d => d.Id != desconto.Id).ToList(), ct);

            _descontos.Remover(desconto);
            _auditoria.Registrar("DescontoIndividualRemovido", "Inscricao", ficha.Id, $"Desconto individual removido de {ficha.Pessoa.Nome}: {Descrever(desconto)}");
            await _fichas.UnitOfWork.Commit();
            return NoContent();
        }
        catch (DomainException ex) { AdicionarErro(ex.Message); return CustomResponse(); }
    }

    /// <summary>
    /// Se a ficha já tem cobrança, refaz só a cobrança dela com a lista de descontos informada. Recusa se a ficha já pagou mais do que o novo
    /// valor final (o saldo ficaria negativo): nesse caso é preciso estornar o excesso antes.
    /// </summary>
    private async Task RecalcularSeHouverCobrancaAsync(Inscricao ficha, Temporada temporada, IReadOnlyCollection<DescontoIndividual> individuais, CancellationToken ct)
    {
        if (!ficha.CobrancaGerada) return;

        var todas = await _fichas.ListarPorTemporadaAsync(temporada.Id, ct);
        var indicacoes = todas.Count(f => f.IndicadoPorInscricaoId == ficha.Id && f.ContaComoIndicacao);
        var c = CalculoDaCobranca.Calcular(temporada, ficha, indicacoes, individuais);
        var novoFinal = c.Total - Math.Min(c.PorCombinacao + c.PorIndicacao + c.Individual, c.Total);
        if (ficha.TotalPago > novoFinal)
            throw new DomainException($"Esta ficha já pagou {ficha.TotalPago:N2}, mais que o novo valor final ({novoFinal:N2}). Estorne o excesso antes de mudar o desconto.");
        _fichas.AdicionarLancamentos(ficha.GerarCobranca(c.Total, c.PorCombinacao, c.PorIndicacao, c.Individual));
    }

    private static string Descrever(TipoDeDescontoIndividual t) =>
        $"{t.Nome} ({(t.Tipo == TipoDesconto.Percentual ? $"{t.Valor}%" : $"R$ {t.Valor:N2}")}{(t.Teto is { } teto ? $", teto R$ {teto:N2}" : "")})";

    private static string Descrever(DescontoIndividual d) =>
        $"{d.Nome} ({(d.Tipo == TipoDesconto.Percentual ? $"{d.Valor}%" : $"R$ {d.Valor:N2}")}{(d.Teto is { } teto ? $", teto R$ {teto:N2}" : "")})";
}
