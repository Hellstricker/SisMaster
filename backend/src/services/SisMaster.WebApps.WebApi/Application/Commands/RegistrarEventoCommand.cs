using FluentValidation;
using FluentValidation.Results;
using SisMaster.Core.Messages;
using SisMaster.WebApps.WebApi.Domain.Sumula.Enums;

namespace SisMaster.WebApps.WebApi.Application.Commands;

public class RegistrarEventoCommand : Command
{
    public Guid PartidaId { get; set; }
    public Guid JogadorId { get; set; }
    public TipoEvento Tipo { get; set; }
    public int TempoJogoSegundos { get; set; }

    /// <summary>Gerado pelo aparelho da mesa: reenviar o mesmo lançamento não o duplica.</summary>
    public Guid? EventoId { get; set; }

    /// <summary>Período do toque (1 a 4, 5 = prorrogação); vazio = o período atual.</summary>
    public int? Periodo { get; set; }

    /// <summary>Assistência: a cesta de origem. Rebote: o arremesso errado. Vazio = lançamento solto.</summary>
    public Guid? EventoRelacionadoId { get; set; }

    /// <summary>Técnica ou desqualificante de quem está no banco: verdadeiro = foi no intervalo de jogo (conta ao jogador); falso = durante o jogo (vai ao treinador).</summary>
    public bool NoIntervalo { get; set; }

    public override bool EhValido()
    {
        ValidationResult = new RegistrarEventoCommandValidation().Validate(this);
        return ValidationResult.IsValid;
    }
}

public class RegistrarEventoCommandValidation : AbstractValidator<RegistrarEventoCommand>
{
    public RegistrarEventoCommandValidation()
    {
        RuleFor(c => c.PartidaId).NotEmpty().WithMessage("PartidaId é obrigatório");
        RuleFor(c => c.JogadorId).NotEmpty().WithMessage("JogadorId é obrigatório");
        RuleFor(c => c.Tipo).IsInEnum().WithMessage("Tipo de evento inválido");
        RuleFor(c => c.Periodo).InclusiveBetween(1, 5).When(c => c.Periodo.HasValue).WithMessage("Período inválido");
        RuleFor(c => c.TempoJogoSegundos).GreaterThanOrEqualTo(0).WithMessage("Tempo de jogo inválido");
    }
}
