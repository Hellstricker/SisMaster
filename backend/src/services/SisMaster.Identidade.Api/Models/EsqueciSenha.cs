using System.ComponentModel.DataAnnotations;

namespace SisMaster.Identidade.Api.Models;

public class EsqueciSenha
{
    [Required(ErrorMessage = "Informe o e-mail.")]
    [EmailAddress(ErrorMessage = "E-mail inválido.")]
    public string? Email { get; set; }
}

public class RedefinirSenha
{
    /// <summary>Id da conta (é o que os links novos levam: o e-mail não vai mais na URL).</summary>
    public string? Usuario { get; set; }

    /// <summary>Links antigos, já enviados, ainda trazem o e-mail: seguem valendo.</summary>
    public string? Email { get; set; }

    /// <summary>Link do primeiro acesso (conta criada pela gestão): vale 3 dias, não 1 hora.</summary>
    public bool Primeiro { get; set; }

    [Required(ErrorMessage = "Link inválido: falta o código.")]
    public string? Token { get; set; }

    [Required(ErrorMessage = "Informe a nova senha.")]
    public string? NovaSenha { get; set; }
}
