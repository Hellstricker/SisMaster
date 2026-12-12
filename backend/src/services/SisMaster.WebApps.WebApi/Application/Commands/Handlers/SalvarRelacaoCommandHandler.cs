using FluentValidation.Results;
using SisMaster.Core.Communications;
using SisMaster.Core.DomainObjects;
using SisMaster.WebApps.WebApi.Domain.Associacao;
using SisMaster.WebApps.WebApi.Domain.Equipes;
using SisMaster.WebApps.WebApi.Domain.Jogos;
using SisMaster.WebApps.WebApi.Domain.Sumula;

namespace SisMaster.WebApps.WebApi.Application.Commands.Handlers;

public class SalvarRelacaoCommandHandler : IRequestHandler<SalvarRelacaoCommand, ValidationResult>
{
    private readonly ISumulaRepository _sumulaRepository;
    private readonly IEquipeRepository _equipeRepository;
    private readonly IJogoRepository _jogoRepository;
    private readonly ITemporadaRepository _temporadaRepository;

    public SalvarRelacaoCommandHandler(ISumulaRepository sumulaRepository, IEquipeRepository equipeRepository,
        IJogoRepository jogoRepository, ITemporadaRepository temporadaRepository)
    {
        _sumulaRepository = sumulaRepository;
        _equipeRepository = equipeRepository;
        _jogoRepository = jogoRepository;
        _temporadaRepository = temporadaRepository;
    }

    public async Task<ValidationResult> Handle(SalvarRelacaoCommand request, CancellationToken cancellationToken)
    {
        if (!request.EhValido()) return request.ValidationResult;

        try
        {
            var sumula = await _sumulaRepository.ObterPorJogoAsync(request.JogoId, cancellationToken);
            if (sumula is null)
            {
                request.ValidationResult.Errors.Add(new ValidationFailure(string.Empty, "Este jogo ainda não tem súmula: comece a prepará-la antes"));
                return request.ValidationResult;
            }

            // Coringa só existe na temporada que o usa (a coluna nem aparece na súmula das demais).
            if (request.Jogadores.Any(j => j.Coringa))
            {
                var jogo = await _jogoRepository.ObterPorIdAsync(request.JogoId, cancellationToken);
                var temporada = jogo is null ? null : await _temporadaRepository.ObterPorIdAsync(jogo.TemporadaId, cancellationToken);
                if (temporada is null || !temporada.Regras.UsaCoringa)
                    throw new DomainException("Esta temporada não usa jogador coringa");
            }

            // Só atletas do elenco da equipe; o nome vira um retrato na súmula.
            var time = sumula.TimeDoLado(request.Lado);
            var elenco = (await _equipeRepository.ObterElencoAsync(time.EquipeId, cancellationToken)).ToDictionary(a => a.AtletaId);

            var relacionados = new List<RelacionadoNovo>();
            foreach (var j in request.Jogadores)
            {
                if (!elenco.TryGetValue(j.AtletaId, out var atleta))
                    throw new DomainException($"O atleta informado não pertence ao elenco de {time.Nome}");
                relacionados.Add(new RelacionadoNovo(atleta.AtletaId, atleta.Nome, j.Numero?.Trim() ?? string.Empty, j.Titular, j.Coringa));
            }

            var (removidos, adicionados) = sumula.SalvarRelacao(request.Lado, request.Tecnico, request.AuxiliarTecnico, relacionados, request.CapitaoAtletaId);
            _sumulaRepository.RemoverJogadores(removidos);
            _sumulaRepository.AdicionarJogadores(adicionados);
            await _sumulaRepository.UnitOfWork.Commit();

            return request.ValidationResult;
        }
        catch (DomainException ex)
        {
            request.ValidationResult.Errors.Add(new ValidationFailure(string.Empty, ex.Message));
            return request.ValidationResult;
        }
    }
}
