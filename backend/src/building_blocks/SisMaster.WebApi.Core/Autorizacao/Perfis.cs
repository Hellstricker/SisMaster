using SisMaster.Core.Enums;

namespace SisMaster.WebApi.Core.Autorizacao;

/// <summary>Nomes dos papéis (iguais aos do enum <see cref="PerfilUsuario"/>) para usar em atributos.</summary>
public static class Perfis
{
    public const string Administrador = nameof(PerfilUsuario.Administrador);
    public const string AdministradorDeAssociacao = nameof(PerfilUsuario.AdministradorDeAssociacao);
    public const string Arbitro = nameof(PerfilUsuario.Arbitro);
    public const string Participante = nameof(PerfilUsuario.Participante);
    public const string Transmissao = nameof(PerfilUsuario.Transmissao);

    /// <summary>Os perfis da equipe (quem opera o sistema). O Participante, conta do público, não está aqui.</summary>
    public static readonly string[] Equipe = [Administrador, AdministradorDeAssociacao, Arbitro];

    /// <summary>Todos os perfis de quem opera o sistema, do mais forte ao mais restrito (a ordem decide qual aparece como "o perfil" de uma conta com vários).</summary>
    public static readonly string[] DaEquipeEmOrdem = [Administrador, AdministradorDeAssociacao, Arbitro, Transmissao];

    /// <summary>
    /// Com quais perfis uma conta pode entrar numa área. Uma conta pode ter vários perfis, mas cada sessão leva um só: o da área em que
    /// ela entrou (ou o que escolheu, se a área oferecer mais de um).
    /// <list type="bullet">
    /// <item>Site: só Participante.</item>
    /// <item>Gestão: Administrador e Administrador de associação.</item>
    /// <item>Árbitros: o Administrador (global) entra direto, como Administrador; os demais escolhem entre Administrador de associação, Árbitro e Transmissão.</item>
    /// </list>
    /// </summary>
    public static IReadOnlyList<string> DaArea(string? area, IEnumerable<string> dosPerfisDaConta)
    {
        var tem = dosPerfisDaConta.ToHashSet();
        string[] candidatos = area switch
        {
            Areas.Site => [Participante],
            Areas.Gestao => [Administrador, AdministradorDeAssociacao],
            Areas.Arbitros => tem.Contains(Administrador) ? [Administrador] : [AdministradorDeAssociacao, Arbitro, Transmissao],
            _ => [],
        };
        return candidatos.Where(tem.Contains).ToList();
    }
}

/// <summary>As três portas de entrada do sistema. O token traz a área em que a sessão começou.</summary>
public static class Areas
{
    public const string Site = "site";
    public const string Gestao = "gestao";
    public const string Arbitros = "arbitros";

    public static bool Valida(string? area) => area is Site or Gestao or Arbitros;
}

/// <summary>Políticas de autorização. Tudo exige usuário autenticado; estas restringem por perfil.</summary>
public static class Politicas
{
    /// <summary>Gestão do campeonato: Administrador e Administrador de associação.</summary>
    public const string Gestao = "Gestao";

    /// <summary>Área do árbitro (súmula e mesa): os três perfis.</summary>
    public const string Arbitragem = "Arbitragem";

    /// <summary>Lista de jogos para a transmissão: os três perfis da equipe e o perfil Transmissão (que não acessa mais nada).</summary>
    public const string Transmissao = "Transmissao";

    /// <summary>Só o Administrador (global).</summary>
    public const string SomenteAdministrador = "SomenteAdministrador";

    /// <summary>Conta do público (Participante): suas próprias inscrições. Rotas da equipe nunca usam esta política.</summary>
    public const string Participante = "Participante";

    /// <summary>Rotas de apoio a formulários usadas pela gestão e pela conta do público (por exemplo, a busca de CEP). Não dão acesso a dado nenhum.</summary>
    public const string GestaoOuParticipante = "GestaoOuParticipante";
}

/// <summary>Tipos de claim que o token carrega além dos padrões.</summary>
public static class TiposDeClaim
{
    public const string Papel = "role";

    /// <summary>Só no token: a porta em que a sessão começou (site, gestao ou arbitros). Define entre quais perfis a pessoa pode trocar sem digitar a senha de novo.</summary>
    public const string Area = "area";

    /// <summary>Id de uma associação a que o usuário está vinculado (uma claim por associação). O Administrador não precisa ter.</summary>
    public const string Associacao = "assoc";

    public const string Nome = "nome";

    /// <summary>Presente (valor "1") enquanto o usuário usa uma senha temporária e precisa trocá-la.</summary>
    public const string TrocarSenha = "trocar-senha";

    /// <summary>Presente (valor "1") numa conta desativada: não consegue entrar, mas nada é apagado.</summary>
    public const string Desativado = "desativado";

    /// <summary>Versão dos Termos de uso e da Política de privacidade aceita no cadastro, e quando (Unix, segundos).</summary>
    public const string TermosVersao = "termos-versao";
    public const string TermosEm = "termos-em";

    /// <summary>Quando a conta do público foi criada e quando foi pedido o último e-mail de confirmação (Unix, segundos).</summary>
    public const string CriadaEm = "criada-em";
    public const string ConfirmacaoEm = "confirmacao-em";

    /// <summary>Quando (segundos Unix) a pessoa pediu a última recuperação de senha; limita a um pedido a cada poucos minutos.</summary>
    public const string RecuperacaoEm = "recuperacao-em";

    /// <summary>E-mail novo que a pessoa pediu para trocar e ainda não confirmou: o link do e-mail leva só o código, e o endereço vem daqui.</summary>
    public const string TrocaDeEmailPendente = "troca-email-pendente";

    /// <summary>Só no token: quando (segundos Unix) a sessão começou, na senha digitada. Renovar o token não muda esse valor, e a renovação para no teto de horas da sessão.</summary>
    public const string SessaoIniciadaEm = "sessao-ini";
    /// <summary>Carimbo de segurança da conta no momento do login. Trocar senha ou e-mail muda o carimbo da conta e a renovação deste token deixa de valer.</summary>
    public const string Carimbo = "carimbo";

    /// <summary>Último acesso da conta (segundos Unix): gravado no login e nas renovações do token (no máximo a cada poucos minutos).</summary>
    public const string UltimoAcesso = "ultimo-acesso";
}
