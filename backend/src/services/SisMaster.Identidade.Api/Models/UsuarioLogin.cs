using System.ComponentModel.DataAnnotations;

namespace SisMaster.Identidade.Api.Models;

public class UsuarioLogin
{
    [Required(ErrorMessage = "O campo {0} é obrigatório")]
    [EmailAddress(ErrorMessage = "O campo {0} está em formato inválido")]
    public string? Email { get; set; }

    [Required(ErrorMessage = "O campo {0} é obrigatório")]
    public string? Password { get; set; }

    /// <summary>Porta de entrada: "site", "gestao" ou "arbitros". Define com quais perfis a conta pode entrar. Sem ela, só entra quem tem um perfil só (clientes antigos).</summary>
    public string? Area { get; set; }

    /// <summary>Perfil escolhido, quando a área oferece mais de um e a primeira resposta pediu a escolha.</summary>
    public string? Perfil { get; set; }

    /// <summary>No site: a conta é da equipe e a pessoa pediu para somar o perfil de Jogador a ela.</summary>
    public bool AtivarJogador { get; set; }
}

public class TrocaDePerfil
{
    [Required(ErrorMessage = "Escolha o perfil.")]
    public string? Perfil { get; set; }
}
