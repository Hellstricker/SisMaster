using FluentValidation.Results;
using SisMaster.Core.Communications;
using SisMaster.Core.DomainObjects;
using SisMaster.WebApps.WebApi.Domain.Associacao;
using SisMaster.WebApps.WebApi.Domain.Participantes;

namespace SisMaster.WebApps.WebApi.Application.Commands.Handlers;

public class GerarCobrancasCommandHandler : IRequestHandler<GerarCobrancasCommand, ValidationResult>
{
    private readonly ITemporadaRepository _temporadaRepository;
    private readonly IInscricaoRepository _inscricaoRepository;

    public GerarCobrancasCommandHandler(ITemporadaRepository temporadaRepository, IInscricaoRepository inscricaoRepository)
    {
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
            var cobrancas = new List<(Inscricao Ficha, decimal Total, decimal Desconto, decimal DescontoIndicacao)>();
            var semValor = new SortedSet<string>();

            // Indicações válidas por indicador: quem foi indicado já pagou a taxa e tem pedido efetivado.
            var indicacoesValidas = fichas
                .Where(f => f.IndicadoPorInscricaoId is not null && f.ContaComoIndicacao)
                .GroupBy(f => f.IndicadoPorInscricaoId!.Value)
                .ToDictionary(g => g.Key, g => g.Count());

            foreach (var ficha in fichas)
            {
                var cobradas = ficha.CategoriasCobradas;
                if (cobradas.Count == 0) continue;
                if (request.ApenasSemCobranca && ficha.CobrancaGerada) continue;

                decimal total = 0;
                foreach (var ic in cobradas)
                {
                    var tc = temporada.Categorias.First(c => c.Id == ic.TemporadaCategoriaId);
                    if (tc.Valor is null) semValor.Add(tc.Nome);
                    else total += tc.Valor.Value;
                }

                var porCombinacao = temporada.CalcularDesconto(cobradas.Select(c => c.TemporadaCategoriaId).ToList(), total);
                // A indicação incide sobre o total das categorias já descontada a combinação; a taxa fixa está dentro desse valor.
                var porIndicacao = temporada.CalcularDescontoPorIndicacao(
                    indicacoesValidas.GetValueOrDefault(ficha.Id), total - porCombinacao);
                cobrancas.Add((ficha, total, porCombinacao, porIndicacao));
            }

            if (semValor.Count > 0)
            {
                request.ValidationResult.Errors.Add(new ValidationFailure(string.Empty,
                    $"Defina o valor das categorias antes de gerar as cobranças: {string.Join(", ", semValor)}"));
                return request.ValidationResult;
            }

            foreach (var (ficha, total, desconto, descontoIndicacao) in cobrancas)
                ficha.GerarCobranca(total, desconto, descontoIndicacao);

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
