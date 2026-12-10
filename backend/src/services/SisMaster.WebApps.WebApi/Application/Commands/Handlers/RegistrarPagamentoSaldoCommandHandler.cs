using FluentValidation.Results;
using SisMaster.Core.Communications;
using SisMaster.Core.DomainObjects;
using SisMaster.WebApps.WebApi.Application.Services;
using SisMaster.WebApps.WebApi.Domain.Associacao;
using SisMaster.WebApps.WebApi.Domain.Participantes;

namespace SisMaster.WebApps.WebApi.Application.Commands.Handlers;

public class RegistrarPagamentoSaldoCommandHandler : IRequestHandler<RegistrarPagamentoSaldoCommand, ValidationResult>
{
    private readonly IInscricaoRepository _inscricaoRepository;
    private readonly ComprovantesServico _comprovantes;

    public RegistrarPagamentoSaldoCommandHandler(IInscricaoRepository inscricaoRepository, ComprovantesServico comprovantes)
    {
        _inscricaoRepository = inscricaoRepository;
        _comprovantes = comprovantes;
    }

    public async Task<ValidationResult> Handle(RegistrarPagamentoSaldoCommand request, CancellationToken cancellationToken)
    {
        if (!request.EhValido()) return request.ValidationResult;

        try
        {
            var ficha = await _inscricaoRepository.ObterPorIdAsync(request.InscricaoId, cancellationToken);
            if (ficha is null)
            {
                request.ValidationResult.Errors.Add(new ValidationFailure(string.Empty, "Inscrição não encontrada"));
                return request.ValidationResult;
            }

            var pagamento = ficha.RegistrarPagamentoSaldo(request.Valor, request.DataPagamento);
            if (request.ItemDaCobrancaId is { } itemId) pagamento.VincularItemDaCobranca(itemId);
            _inscricaoRepository.AdicionarPagamento(pagamento);
            await _comprovantes.AnexarAsync(pagamento, request.ComprovanteId, request.MotivoDeReuso, cancellationToken);
            await _inscricaoRepository.UnitOfWork.Commit();

            return request.ValidationResult;
        }
        catch (DomainException ex)
        {
            request.ValidationResult.Errors.Add(new ValidationFailure(string.Empty, ex.Message));
            return request.ValidationResult;
        }
    }
}
