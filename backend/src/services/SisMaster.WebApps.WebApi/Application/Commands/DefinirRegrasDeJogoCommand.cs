using FluentValidation;
using FluentValidation.Results;
using SisMaster.Core.Messages;

namespace SisMaster.WebApps.WebApi.Application.Commands;

public class DefinirRegrasDeJogoCommand : Command
{
    public Guid TemporadaId { get; set; }
    public int DuracaoDoQuartoMinutos { get; set; }
    public int DuracaoDaProrrogacaoMinutos { get; set; }
    public int MinimoAtletasPorEquipe { get; set; } = 5;
    public int MaximoAtletasPorEquipe { get; set; } = 15;
    /// <summary>Liga ou desliga o jogador coringa na temporada; nulo mantém o que está.</summary>
    public bool? UsaCoringa { get; set; }

    public override bool EhValido()
    {
        ValidationResult = new DefinirRegrasDeJogoCommandValidation().Validate(this);
        return ValidationResult.IsValid;
    }
}

public class DefinirRegrasDeJogoCommandValidation : AbstractValidator<DefinirRegrasDeJogoCommand>
{
    public DefinirRegrasDeJogoCommandValidation()
    {
        RuleFor(c => c.TemporadaId).NotEmpty().WithMessage("Id da temporada inválido");
        RuleFor(c => c.DuracaoDoQuartoMinutos).InclusiveBetween(1, 20).WithMessage("A duração do quarto deve ficar entre 1 e 20 minutos");
        RuleFor(c => c.DuracaoDaProrrogacaoMinutos).InclusiveBetween(1, 20).WithMessage("A duração da prorrogação deve ficar entre 1 e 20 minutos");
        RuleFor(c => c.MinimoAtletasPorEquipe).InclusiveBetween(1, 30).WithMessage("O mínimo de atletas por equipe deve ficar entre 1 e 30");
        RuleFor(c => c.MaximoAtletasPorEquipe).InclusiveBetween(1, 30).GreaterThanOrEqualTo(c => c.MinimoAtletasPorEquipe)
            .WithMessage("O máximo de atletas por equipe deve ser de pelo menos o mínimo, até 30");
    }
}
