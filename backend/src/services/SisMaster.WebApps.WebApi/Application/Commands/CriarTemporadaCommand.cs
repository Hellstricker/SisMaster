using FluentValidation;
using FluentValidation.Results;
using SisMaster.Core.Messages;

namespace SisMaster.WebApps.WebApi.Application.Commands;

public class CriarTemporadaCommand : Command
{
    public Guid CampeonatoId { get; set; }
    public int Ano { get; set; }

    /// <summary>Período da associação a que a temporada pertence. Nulo = o que contém o ano (ou o do ano, criado na hora).</summary>
    public Guid? PeriodoId { get; set; }

    /// <summary>Data em que se mede a idade. Nula = 31/12 do ano do início da competição (ou, sem ela, do ano do período).</summary>
    public DateOnly? DataDeReferenciaDaIdade { get; set; }

    /// <summary>Nome opcional da edição (várias temporadas do mesmo campeonato no mesmo período).</summary>
    public string? Edicao { get; set; }
    public DateTime DataInicioInscricoes { get; set; }
    public DateTime DataFimInscricoes { get; set; }
    public DateTime? DataInicioCompeticao { get; set; }
    public DateTime? DataFimCompeticao { get; set; }

    public override bool EhValido()
    {
        ValidationResult = new CriarTemporadaCommandValidation().Validate(this);
        return ValidationResult.IsValid;
    }
}

public class CriarTemporadaCommandValidation : AbstractValidator<CriarTemporadaCommand>
{
    public CriarTemporadaCommandValidation()
    {
        RuleFor(c => c.CampeonatoId).NotEmpty().WithMessage("Id do campeonato inválido");
        RuleFor(c => c.Ano).InclusiveBetween(2000, 2100).When(c => c.PeriodoId is null).WithMessage("Ano inválido");
        RuleFor(c => c.Edicao).MaximumLength(Domain.Associacao.Temporada.TamanhoMaximoDaEdicao).WithMessage("O nome da edição deve ter até 80 caracteres");
        RuleFor(c => c.DataInicioInscricoes).NotEmpty().WithMessage("Data início das inscrições é obrigatória");
        RuleFor(c => c.DataFimInscricoes)
            .NotEmpty().WithMessage("Data fim das inscrições é obrigatória")
            .GreaterThan(c => c.DataInicioInscricoes).WithMessage("Data fim deve ser posterior à data início");
        RuleFor(c => c.DataFimCompeticao)
            .GreaterThanOrEqualTo(c => c.DataInicioCompeticao!.Value)
            .When(c => c.DataInicioCompeticao.HasValue && c.DataFimCompeticao.HasValue)
            .WithMessage("A data de fim da competição não pode ser anterior à de início");
    }
}
