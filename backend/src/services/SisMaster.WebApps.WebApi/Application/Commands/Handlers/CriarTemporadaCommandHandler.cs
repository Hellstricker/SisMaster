using FluentValidation.Results;
using SisMaster.Core.Communications;
using SisMaster.Core.DomainObjects;
using SisMaster.WebApps.WebApi.Domain.Associacao;

namespace SisMaster.WebApps.WebApi.Application.Commands.Handlers;

public class CriarTemporadaCommandHandler : IRequestHandler<CriarTemporadaCommand, ValidationResult>
{
    private readonly ICampeonatoRepository _repository;
    private readonly Application.Services.PeriodosServico _periodos;

    public CriarTemporadaCommandHandler(ICampeonatoRepository repository, Application.Services.PeriodosServico periodos)
    {
        _repository = repository;
        _periodos = periodos;
    }

    public async Task<ValidationResult> Handle(CriarTemporadaCommand request, CancellationToken cancellationToken)
    {
        if (!request.EhValido()) return request.ValidationResult;

        try
        {
            var campeonato = await _repository.ObterPorIdAsync(request.CampeonatoId, cancellationToken);
            if (campeonato is null)
            {
                request.ValidationResult.Errors.Add(new ValidationFailure(string.Empty, "Campeonato não encontrado"));
                return request.ValidationResult;
            }

            // O período é resolvido antes de a temporada nascer: ele grava sozinho quando precisa criar o do ano, e isso não pode pegar a temporada nova ainda solta no rastreamento.
            var periodo = await _periodos.ParaTemporadaAsync(campeonato.AssociacaoId, request.Ano, request.PeriodoId, cancellationToken);
            // Padrão dos campeonatos master: 31/12 do ano da competição; sem data de competição, o ano em que o período começa.
            var referenciaDaIdade = request.DataDeReferenciaDaIdade
                ?? CalculoDeIdade.FimDoAno(request.DataInicioCompeticao?.Year ?? periodo.AnoDoInicio);
            var temporada = campeonato.AdicionarTemporada(periodo.Id, referenciaDaIdade, request.DataInicioInscricoes, request.DataFimInscricoes,
                request.DataInicioCompeticao, request.DataFimCompeticao);
            temporada.DefinirEdicao(request.Edicao);
            _repository.AdicionarTemporada(temporada);
            await _repository.UnitOfWork.Commit();

            return request.ValidationResult;
        }
        catch (DomainException ex)
        {
            request.ValidationResult.Errors.Add(new ValidationFailure(string.Empty, ex.Message));
            return request.ValidationResult;
        }
    }
}
