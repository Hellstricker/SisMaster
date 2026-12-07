using FluentValidation;
using FluentValidation.Results;
using SisMaster.Core.Messages;

namespace SisMaster.WebApps.WebApi.Application.Commands;

public class GerarCobrancasCommand : Command
{
    public Guid TemporadaId { get; set; }
    /// <summary>Só calcula as fichas que ainda não têm cobrança; as já cobradas ficam como estão (valor e data).</summary>
    public bool ApenasSemCobranca { get; set; }

    public override bool EhValido()
    {
        ValidationResult = new GerarCobrancasCommandValidation().Validate(this);
        return ValidationResult.IsValid;
    }
}

public class GerarCobrancasCommandValidation : AbstractValidator<GerarCobrancasCommand>
{
    public GerarCobrancasCommandValidation()
    {
        RuleFor(c => c.TemporadaId).NotEmpty().WithMessage("Id da temporada inválido");
    }
}
