using SisMaster.Core.Data;
using SisMaster.Core.DomainObjects;

namespace SisMaster.WebApps.WebApi.Domain.Mailing;

public enum MotivoDaSaida { Descadastrou = 1, EmailBarrado = 2 }

/// <summary>
/// Endereço que não deve mais receber o mailing da associação: a pessoa se descadastrou ou o Mailchimp barrou o e-mail (inválido, erro
/// repetido). É a lista de supressão: o envio de uma lista nova tira esses endereços antes de falar com o Mailchimp.
/// Alimentada pelo botão "Atualizar situação dos e-mails", que lê o Mailchimp.
/// </summary>
public class SaidaDoMailing : Entity, IAggregateRoot
{
    public Guid AssociacaoId { get; private set; }
    public string Email { get; private set; } = string.Empty;
    public MotivoDaSaida Motivo { get; private set; }
    public DateTime RegistradaEm { get; private set; }

    protected SaidaDoMailing() { }

    public SaidaDoMailing(Guid associacaoId, string email, MotivoDaSaida motivo, DateTime agora)
    {
        AssociacaoId = associacaoId;
        Email = email.Trim().ToLowerInvariant();
        Motivo = motivo;
        RegistradaEm = agora;
    }
}

/// <summary>O que fazer com a lista de saídas depois de ler o Mailchimp (sem acesso a banco nem a rede, para testar).</summary>
public static class ReconciliacaoDeSaidas
{
    public sealed record Plano(IReadOnlyList<(string Email, MotivoDaSaida Motivo)> Novas, IReadOnlyList<string> Conferir);

    /// <summary>
    /// <b>Novas</b>: estão descadastrados ou barrados no Mailchimp e ainda não constam. <b>Conferir</b>: constam aqui, mas não aparecem mais como
    /// descadastrados nem barrados; podem ter voltado a se inscrever sozinhos (só então saem da lista), então cada um é conferido no Mailchimp.
    /// </summary>
    public static Plano Calcular(IReadOnlyCollection<string> registrados, IEnumerable<string> descadastrados, IEnumerable<string> barrados)
    {
        var conhecidos = new HashSet<string>(registrados.Select(Normalizar));
        var atuais = new HashSet<string>();
        var novas = new List<(string, MotivoDaSaida)>();
        foreach (var (lista, motivo) in new[] { (descadastrados, MotivoDaSaida.Descadastrou), (barrados, MotivoDaSaida.EmailBarrado) })
            foreach (var e in lista.Select(Normalizar).Where(e => e.Length > 0))
                if (atuais.Add(e) && !conhecidos.Contains(e)) novas.Add((e, motivo));
        return new Plano(novas, conhecidos.Where(e => !atuais.Contains(e)).OrderBy(e => e, StringComparer.Ordinal).ToList());
    }

    private static string Normalizar(string e) => (e ?? string.Empty).Trim().ToLowerInvariant();
}
