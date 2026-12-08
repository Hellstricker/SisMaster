using FluentValidation.Results;
using SisMaster.Core.Communications;
using SisMaster.Core.DomainObjects;
using SisMaster.WebApps.WebApi.Domain.Associacao;
using SisMaster.WebApps.WebApi.Domain.Participantes;

namespace SisMaster.WebApps.WebApi.Application.Commands.Handlers;

public class DefinirRegrasDeJogoCommandHandler : IRequestHandler<DefinirRegrasDeJogoCommand, ValidationResult>
{
    private readonly ITemporadaRepository _repository;

    public DefinirRegrasDeJogoCommandHandler(ITemporadaRepository repository)
    {
        _repository = repository;
    }

    public async Task<ValidationResult> Handle(DefinirRegrasDeJogoCommand request, CancellationToken cancellationToken)
    {
        if (!request.EhValido()) return request.ValidationResult;

        try
        {
            var temporada = await _repository.ObterPorIdAsync(request.TemporadaId, cancellationToken);
            if (temporada is null)
            {
                request.ValidationResult.Errors.Add(new ValidationFailure(string.Empty, "Temporada não encontrada"));
                return request.ValidationResult;
            }

            temporada.DefinirRegrasDeJogo(request.DuracaoDoQuartoMinutos, request.DuracaoDaProrrogacaoMinutos,
                request.MinimoAtletasPorEquipe, request.MaximoAtletasPorEquipe, request.UsaCoringa);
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
