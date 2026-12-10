using FluentValidation.Results;
using SisMaster.Core.Communications;
using SisMaster.Core.DomainObjects;
using SisMaster.WebApps.WebApi.Application.Services;
using SisMaster.WebApps.WebApi.Domain.Associacao;
using SisMaster.WebApps.WebApi.Domain.Participantes;

namespace SisMaster.WebApps.WebApi.Application.Commands.Handlers;

public class RegistrarPagamentoTaxaCommandHandler : IRequestHandler<RegistrarPagamentoTaxaCommand, ValidationResult>
{
    private readonly IInscricaoRepository _inscricaoRepository;
    private readonly ITemporadaRepository _temporadaRepository;
    private readonly AvisosDeInscricao _avisos;
    private readonly InscricaoDeEquipeServico _equipes;
    private readonly ComprovantesServico _comprovantes;
    private readonly DevidoDaFichaServico _devido;

    public RegistrarPagamentoTaxaCommandHandler(IInscricaoRepository inscricaoRepository, ITemporadaRepository temporadaRepository, AvisosDeInscricao avisos,
        InscricaoDeEquipeServico equipes, ComprovantesServico comprovantes, DevidoDaFichaServico devido)
    {
        _devido = devido;
        _inscricaoRepository = inscricaoRepository;
        _temporadaRepository = temporadaRepository;
        _avisos = avisos;
        _equipes = equipes;
        _comprovantes = comprovantes;
    }

    public async Task<ValidationResult> Handle(RegistrarPagamentoTaxaCommand request, CancellationToken cancellationToken)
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

            var temporada = await _temporadaRepository.ObterPorIdAsync(ficha.TemporadaId, cancellationToken);
            if (temporada is null)
            {
                request.ValidationResult.Errors.Add(new ValidationFailure(string.Empty, "Temporada não encontrada"));
                return request.ValidationResult;
            }

            // O valor é a taxa do torneio mais a anuidade do período, que só entra se a pessoa ainda não é associada nele.
            var devido = await _devido.CalcularAsync(ficha, temporada, cancellationToken);
            var pagamento = ficha.RegistrarPagamentoTaxa(devido.Total, devido.Anuidade, request.DataPagamento);
            if (request.ItemDaCobrancaId is { } itemId) pagamento.VincularItemDaCobranca(itemId);
            if (request.ValorRecebido is { } recebido && recebido > pagamento.Valor) pagamento.RegistrarExcedente(recebido - pagamento.Valor);
            _inscricaoRepository.AdicionarPagamento(pagamento);
            await _comprovantes.AnexarAsync(pagamento, request.ComprovanteId, request.MotivoDeReuso, cancellationToken, request.ComprovanteDaEquipe);

            // Regra: quem paga a inscrição passa a ser Associado automaticamente
            // (só em temporada de associados: em torneio aberto, participar não cria vínculo)
            if (!temporada.Aberta) ficha.Pessoa.TornarAssociado();
            await _devido.EfetivarOutrasFichasSemDevidoAsync(ficha, cancellationToken);

            // Atleta que veio por convite de equipe aprovada entra no elenco ao ser efetivado (na mesma gravação).
            await _equipes.ColocarNaEquipeAsync(ficha, cancellationToken);

            await _inscricaoRepository.UnitOfWork.Commit();
            await _avisos.TaxaConfirmadaAsync(ficha, request.AvisarPorEmail, cancellationToken);

            return request.ValidationResult;
        }
        catch (DomainException ex)
        {
            request.ValidationResult.Errors.Add(new ValidationFailure(string.Empty, ex.Message));
            return request.ValidationResult;
        }
    }
}
