using FluentValidation;
using FluentValidation.Results;
using SisMaster.Core.Messages;

namespace SisMaster.WebApps.WebApi.Application.Commands;

public class DesligarAtletaCommand : Command
{
    public Guid EquipeId { get; set; }
    public Guid AtletaId { get; set; }
    public string Motivo { get; set; } = string.Empty;
    public string? Observacao { get; set; }

    public override bool EhValido()
    {
        ValidationResult = new DesligarAtletaCommandValidation().Validate(this);
        return ValidationResult.IsValid;
    }
}

public class DesligarAtletaCommandValidation : AbstractValidator<DesligarAtletaCommand>
{
    public DesligarAtletaCommandValidation()
    {
        RuleFor(c => c.EquipeId).NotEmpty().WithMessage("Id da equipe inválido");
        RuleFor(c => c.AtletaId).NotEmpty().WithMessage("Id do atleta inválido");
        RuleFor(c => c.Motivo).NotEmpty().WithMessage("Informe o motivo do desligamento").MaximumLength(100).WithMessage("O motivo deve ter até 100 caracteres");
        RuleFor(c => c.Observacao).MaximumLength(300).WithMessage("A observação deve ter até 300 caracteres");
    }
}
