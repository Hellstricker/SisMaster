using FluentValidation;
using FluentValidation.Results;
using SisMaster.Core.Messages;

namespace SisMaster.WebApps.WebApi.Application.Commands;

public class ExigenciaDeIdadeDto
{
    public int IdadeMinima { get; set; }
    public int Quantidade { get; set; }
}

public class DefinirComposicaoPorIdadeCommand : Command
{
    public Guid TemporadaId { get; set; }
    public Guid CategoriaId { get; set; }

    /// <summary>Vazia = a categoria não exige composição de idade.</summary>
    public List<ExigenciaDeIdadeDto> Exigencias { get; set; } = [];

    public override bool EhValido()
    {
        ValidationResult = new DefinirComposicaoPorIdadeCommandValidation().Validate(this);
        return ValidationResult.IsValid;
    }
}

public class DefinirComposicaoPorIdadeCommandValidation : AbstractValidator<DefinirComposicaoPorIdadeCommand>
{
    public DefinirComposicaoPorIdadeCommandValidation()
    {
        RuleFor(c => c.TemporadaId).NotEmpty().WithMessage("Id da temporada inválido");
        RuleFor(c => c.CategoriaId).NotEmpty().WithMessage("Id da categoria inválido");
        RuleFor(c => c.Exigencias).NotNull().WithMessage("Informe as exigências");
        RuleForEach(c => c.Exigencias).ChildRules(e =>
        {
            e.RuleFor(x => x.IdadeMinima).InclusiveBetween(1, 120).WithMessage("Idade da exigência inválida");
            e.RuleFor(x => x.Quantidade).InclusiveBetween(1, 30).WithMessage("A quantidade de atletas da exigência deve ficar entre 1 e 30");
        });
    }
}
