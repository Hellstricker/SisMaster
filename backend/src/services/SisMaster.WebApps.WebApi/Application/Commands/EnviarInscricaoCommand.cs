using FluentValidation;
using FluentValidation.Results;
using SisMaster.Core.Messages;
using SisMaster.WebApps.WebApi.Domain.Associacao;
using SisMaster.WebApps.WebApi.Domain.Participantes;

namespace SisMaster.WebApps.WebApi.Application.Commands;

public class EnviarInscricaoCommand : Command
{
    public Guid TemporadaId { get; set; }

    /// <summary>Definido pelo servidor (nunca pelo cliente): a diretoria inscreve mesmo com as inscrições encerradas.</summary>
    [System.Text.Json.Serialization.JsonIgnore]
    public bool PelaDiretoria { get; set; }

    // Pessoa (reconhecida pelo CPF; se já existir, os dados cadastrados são mantidos)
    public string Nome { get; set; } = string.Empty;
    public string Cpf { get; set; } = string.Empty;
    public DateOnly Nascimento { get; set; }
    public Sexo Sexo { get; set; }
    public string Email { get; set; } = string.Empty;
    public string? Telefone { get; set; }

    /// <summary>O telefone é WhatsApp (pessoa nova; em pessoa já cadastrada os dados existentes são mantidos).</summary>
    public bool TelefoneWhatsapp { get; set; }

    /// <summary>Apelido (opcional); só a gestão preenche e vê por enquanto.</summary>
    public string? Apelido { get; set; }

    /// <summary>RG, Instagram, endereço, tipo sanguíneo e contato de emergência (opcionais). Em pessoa já cadastrada, só entra o que ela ainda não tem.</summary>
    public DadosComplementaresDaPessoa? Complementares { get; set; }

    // Ficha
    public int? UltimoAnoBasquete { get; set; }
    public int? AlturaCm { get; set; }
    public int? PesoKg { get; set; }
    public string? Posicao { get; set; }
    public bool PossuiPlanoSaude { get; set; }
    public string? NomePlanoSaude { get; set; }
    public bool ConsentimentoLgpd { get; set; }

    /// <summary>Nome de quem indicou (opcional; só vale em temporada com desconto por indicação).</summary>
    public string? IndicadoPorTexto { get; set; }

    /// <summary>Só associação: sem categoria; a pessoa vira associada na temporada ao pagar a taxa.</summary>
    public bool SoAssociacao { get; set; }

    public List<Guid> TemporadaCategoriaIds { get; set; } = [];

    public override bool EhValido()
    {
        ValidationResult = new EnviarInscricaoCommandValidation().Validate(this);
        return ValidationResult.IsValid;
    }
}

public class EnviarInscricaoCommandValidation : AbstractValidator<EnviarInscricaoCommand>
{
    public EnviarInscricaoCommandValidation()
    {
        RuleFor(c => c.TemporadaId).NotEmpty().WithMessage("Id da temporada inválido");
        RuleFor(c => c.Nome).NotEmpty().Length(3, 150).WithMessage("Nome deve ter entre 3 e 150 caracteres");
        RuleFor(c => c.Cpf).NotEmpty().WithMessage("CPF é obrigatório");
        RuleFor(c => c.Email).NotEmpty().MaximumLength(150).WithMessage("E-mail inválido");
        RuleFor(c => c.ConsentimentoLgpd).Equal(true).WithMessage("O consentimento LGPD é obrigatório");
        RuleFor(c => c.TemporadaCategoriaIds).NotEmpty().When(c => !c.SoAssociacao).WithMessage("Escolha ao menos uma categoria");
        RuleFor(c => c.TemporadaCategoriaIds).Empty().When(c => c.SoAssociacao).WithMessage("Uma inscrição só de associação não tem categoria");
    }
}
