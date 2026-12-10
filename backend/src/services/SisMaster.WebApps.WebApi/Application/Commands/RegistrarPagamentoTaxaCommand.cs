using FluentValidation;
using FluentValidation.Results;
using SisMaster.Core.Messages;

namespace SisMaster.WebApps.WebApi.Application.Commands;

public class RegistrarPagamentoTaxaCommand : Command
{
    public Guid InscricaoId { get; set; }
    public DateOnly DataPagamento { get; set; }

    /// <summary>Comprovante já enviado (POST .../comprovantes) para ligar a este pagamento. Opcional.</summary>
    public Guid? ComprovanteId { get; set; }

    /// <summary>Obrigatório quando o arquivo do comprovante já foi usado em outro pagamento.</summary>
    public string? MotivoDeReuso { get; set; }

    /// <summary>Só o pagamento de equipe liga o mesmo comprovante a vários atletas (o endpoint da equipe confere que ele é da equipe).</summary>
    public bool ComprovanteDaEquipe { get; set; }

    /// <summary>Avisar a pessoa por e-mail mesmo que a ficha seja da diretoria (quem se inscreveu pelo site é sempre avisado).</summary>
    public bool AvisarPorEmail { get; set; }

    /// <summary>Baixa automática de um link de pagamento: o item da cobrança que originou este lançamento (liga o lançamento ao link).</summary>
    public Guid? ItemDaCobrancaId { get; set; }

    /// <summary>Baixa de link: quanto o provedor recebeu pelo item. O que passar do devido no momento da baixa vira "pago a mais".</summary>
    public decimal? ValorRecebido { get; set; }

    public override bool EhValido()
    {
        ValidationResult = new RegistrarPagamentoTaxaCommandValidation().Validate(this);
        return ValidationResult.IsValid;
    }
}

public class RegistrarPagamentoTaxaCommandValidation : AbstractValidator<RegistrarPagamentoTaxaCommand>
{
    public RegistrarPagamentoTaxaCommandValidation()
    {
        RuleFor(c => c.InscricaoId).NotEmpty().WithMessage("Id da inscrição inválido");
        RuleFor(c => c.DataPagamento).NotEqual(default(DateOnly)).WithMessage("Data do pagamento inválida");
    }
}
