using SisMaster.WebApps.WebApi.Domain;
using FluentValidation.Results;
using SisMaster.Core.Communications;
using SisMaster.Core.DomainObjects;
using SisMaster.WebApps.WebApi.Domain.Equipes;

namespace SisMaster.WebApps.WebApi.Application.Commands.Handlers;

/// <summary>Tira o atleta do elenco ativo (saiu do campeonato) sem apagar o histórico das súmulas.</summary>
public class DesligarAtletaCommandHandler : IRequestHandler<DesligarAtletaCommand, ValidationResult>
{
    private readonly IEquipeRepository _repository;

    public DesligarAtletaCommandHandler(IEquipeRepository repository) => _repository = repository;

    public async Task<ValidationResult> Handle(DesligarAtletaCommand request, CancellationToken cancellationToken)
    {
        if (!request.EhValido()) return request.ValidationResult;

        try
        {
            var equipe = await _repository.ObterPorIdAsync(request.EquipeId, cancellationToken);
            if (equipe is null)
            {
                request.ValidationResult.Errors.Add(new ValidationFailure(string.Empty, "Equipe não encontrada"));
                return request.ValidationResult;
            }

            equipe.TemporadaCategoria.Temporada.ValidarPermiteFormarEquipes();

            if (await _repository.AtletaEstaEmSumulaEmAbertoAsync(request.AtletaId, cancellationToken))
                throw new DomainException("O atleta está na relação de um jogo que ainda não terminou. Refaça a relação desse jogo (ou encerre-o) antes de desligar");

            equipe.DesligarAtleta(request.AtletaId, request.Motivo, request.Observacao, Relogio.UtcAgora);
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
