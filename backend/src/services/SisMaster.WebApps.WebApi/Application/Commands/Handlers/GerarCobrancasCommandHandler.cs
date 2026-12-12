using FluentValidation.Results;
using SisMaster.Core.Communications;
using SisMaster.Core.DomainObjects;
using SisMaster.WebApps.WebApi.Application.Services;
using SisMaster.WebApps.WebApi.Domain.Associacao;
using SisMaster.WebApps.WebApi.Domain.Participantes;

namespace SisMaster.WebApps.WebApi.Application.Commands.Handlers;

public class GerarCobrancasCommandHandler : IRequestHandler<GerarCobrancasCommand, ValidationResult>
{
    private readonly ITemporadaRepository _temporadaRepository;
    private readonly IInscricaoRepository _inscricaoRepository;
    private readonly IDescontoIndividualRepository _descontos;

    public GerarCobrancasCommandHandler(ITemporadaRepository temporadaRepository, IInscricaoRepository inscricaoRepository, IDescontoIndividualRepository descontos)
    {
        _descontos = descontos;
        _temporadaRepository = temporadaRepository;
        _inscricaoRepository = inscricaoRepository;
    }

    public async Task<ValidationResult> Handle(GerarCobrancasCommand request, CancellationToken cancellationToken)
    {
        if (!request.EhValido()) return request.ValidationResult;

        try
        {
            var temporada = await _temporadaRepository.ObterPorIdAsync(request.TemporadaId, cancellationToken);
            if (temporada is null)
            {
                request.ValidationResult.Errors.Add(new ValidationFailure(string.Empty, "Temporada não encontrada"));
                return request.ValidationResult;
            }

            temporada.ValidarPodeGerarCobranca();

            var categoriasSemValor = temporada.Categorias.Where(c => c.Valor is null).Select(c => c.Nome).Order().ToList();
            if (categoriasSemValor.Count > 0)
            {
                request.ValidationResult.Errors.Add(new ValidationFailure(string.Empty,
                    $"Defina o valor de todas as categorias antes de gerar as cobranças: {string.Join(", ", categoriasSemValor)}"));
                return request.ValidationResult;
            }

            var fichas = await _inscricaoRepository.ListarPorTemporadaAsync(temporada.Id, cancellationToken);
            var cobrancas = new List<(Inscricao Ficha, CalculoDaCobranca.Resultado Conta)>();
            var individuais = await _descontos.ListarPorFichasAsync(fichas.Select(f => f.Id).ToList(), cancellationToken);

            // Indicações válidas por indicador: quem foi indicado já pagou a taxa e tem pedido efetivado.
            var indicacoesValidas = fichas
                .Where(f => f.IndicadoPorInscricaoId is not null && f.ContaComoIndicacao)
                .GroupBy(f => f.IndicadoPorInscricaoId!.Value)
                .ToDictionary(g => g.Key, g => g.Count());

            foreach (var ficha in fichas)
            {
                if (ficha.CategoriasCobradas.Count == 0) continue;
                if (request.ApenasSemCobranca && ficha.CobrancaGerada) continue;

                cobrancas.Add((ficha, CalculoDaCobranca.Calcular(temporada, ficha, indicacoesValidas.GetValueOrDefault(ficha.Id),
                    individuais.GetValueOrDefault(ficha.Id) ?? [])));
            }

            foreach (var (ficha, c) in cobrancas)
                _inscricaoRepository.AdicionarLancamentos(ficha.GerarCobranca(c.Total, c.PorCombinacao, c.PorIndicacao, c.Individual));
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
