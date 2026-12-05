using FluentValidation.Results;
using SisMaster.Core.Communications;
using SisMaster.Core.DomainObjects;
using SisMaster.WebApps.WebApi.Domain.Associacao;

namespace SisMaster.WebApps.WebApi.Application.Commands.Handlers;

public class DefinirComposicaoPorIdadeCommandHandler : IRequestHandler<DefinirComposicaoPorIdadeCommand, ValidationResult>
{
    private readonly ITemporadaRepository _repository;

    public DefinirComposicaoPorIdadeCommandHandler(ITemporadaRepository repository)
    {
        _repository = repository;
    }

    public async Task<ValidationResult> Handle(DefinirComposicaoPorIdadeCommand request, CancellationToken cancellationToken)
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

            temporada.DefinirComposicaoPorIdadeDaCategoria(request.CategoriaId,
                request.Exigencias.Select(e => new ExigenciaDeIdade(e.IdadeMinima, e.Quantidade)));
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
