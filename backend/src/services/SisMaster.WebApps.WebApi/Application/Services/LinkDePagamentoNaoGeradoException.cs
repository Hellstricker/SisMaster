using SisMaster.Core.DomainObjects;

namespace SisMaster.WebApps.WebApi.Application.Services;

/// <summary>
/// O pagamento online está ligado na associação mas o link da taxa não pôde ser gerado (conta do provedor sem configuração, credencial recusada,
/// produto sem permissão, provedor fora do ar...). Quem depende do link (aprovação, lembrete, aviso por e-mail ou WhatsApp) para o que está
/// fazendo e mostra o motivo, em vez de mandar a mensagem sem o link. Regras de negócio que dispensam o link (taxa já paga, nada a cobrar,
/// data limite vencida) não usam esta exceção.
/// </summary>
public sealed class LinkDePagamentoNaoGeradoException(string motivo, Exception? interna = null)
    : DomainException($"Não foi possível gerar o link de pagamento online. {Frase(motivo)}", interna!)
{
    public string Motivo { get; } = motivo;

    /// <summary>Primeira letra maiúscula e ponto final, para a frase ficar certa depois de "online. ".</summary>
    private static string Frase(string t)
    {
        var s = t.Trim();
        if (s.Length == 0) return s;
        s = char.ToUpperInvariant(s[0]) + s[1..];
        return ".!?".Contains(s[^1]) ? s : s + ".";
    }
}
