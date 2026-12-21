using System.ComponentModel.DataAnnotations;

namespace SisMaster.Identidade.Api.Models;

public class NovoUsuario
{
    [Required(ErrorMessage = "Informe o nome."), MinLength(3, ErrorMessage = "O nome precisa de pelo menos 3 letras."), MaxLength(120)]
    public string? Nome { get; set; }

    [Required(ErrorMessage = "Informe o e-mail."), EmailAddress(ErrorMessage = "E-mail inválido."), MaxLength(200)]
    public string? Email { get; set; }

    /// <summary>Um perfil só (forma antiga). Quem manda <see cref="Perfis"/> não precisa deste.</summary>
    public string? Perfil { get; set; }

    /// <summary>Os perfis de equipe da conta (uma conta pode ter vários). O de Jogador não se marca aqui: a própria pessoa o soma no site.</summary>
    public List<string> Perfis { get; set; } = [];

    public List<Guid> Associacoes { get; set; } = [];

    /// <summary>Confirma somar os perfis a uma conta que já existe com este e-mail (sem isso, só se pergunta).</summary>
    public bool SomarAContaExistente { get; set; }

    public List<string> PerfisPedidos() => PerfisDoPedido.De(Perfil, Perfis);
}

public class EdicaoDeUsuario
{
    [Required(ErrorMessage = "Informe o nome."), MinLength(3, ErrorMessage = "O nome precisa de pelo menos 3 letras."), MaxLength(120)]
    public string? Nome { get; set; }

    public string? Perfil { get; set; }

    public List<string> Perfis { get; set; } = [];

    public List<Guid> Associacoes { get; set; } = [];

    public List<string> PerfisPedidos() => PerfisDoPedido.De(Perfil, Perfis);
}

internal static class PerfisDoPedido
{
    public static List<string> De(string? perfil, List<string> perfis) =>
        (perfis.Count > 0 ? perfis : string.IsNullOrWhiteSpace(perfil) ? [] : [perfil]).Select(p => p.Trim()).Distinct().ToList();
}

public class UsuarioResumo
{
    public string Id { get; set; } = "";
    public string Nome { get; set; } = "";
    public string Email { get; set; } = "";
    /// <summary>O perfil de equipe mais forte da conta (o que aparece na lista).</summary>
    public string? Perfil { get; set; }
    /// <summary>Todos os perfis de equipe da conta.</summary>
    public List<string> Perfis { get; set; } = [];
    /// <summary>A conta também é de Jogador no site (somou o perfil pelo site).</summary>
    public bool Jogador { get; set; }
    public List<Guid> Associacoes { get; set; } = [];
    /// <summary>"Ativo", "Desativado" ou "Bloqueado" (5 erros de senha seguidos).</summary>
    public string Situacao { get; set; } = "Ativo";
    public bool SenhaTemporaria { get; set; }
    /// <summary>Último login ou renovação de sessão (UTC); nulo se a conta nunca acessou depois desta função existir.</summary>
    public DateTimeOffset? UltimoAcesso { get; set; }
}
