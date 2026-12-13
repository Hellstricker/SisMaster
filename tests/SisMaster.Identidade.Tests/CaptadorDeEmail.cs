using FluentAssertions;
using SisMaster.Identidade.Api.Email;

namespace SisMaster.Identidade.Tests;

public sealed class CaptadorDeEmail : IEnviadorDeEmail
{
    public List<(string Para, string Assunto, string Corpo)> Enviados { get; } = [];
    public bool Falhar { get; set; }

    public Task EnviarAsync(string para, string assunto, string corpoTexto, CancellationToken ct = default)
    {
        if (Falhar) throw new InvalidOperationException("falha simulada");
        lock (Enviados) Enviados.Add((para, assunto, corpoTexto));
        return Task.CompletedTask;
    }

    /// <summary>Lê o link de redefinição do último e-mail enviado a <paramref name="email"/>: devolve o id da conta e o token já decodificados. O e-mail não vai mais na URL.</summary>
    public (string Usuario, string Token) LinkEnviadoPara(string email)
    {
        string corpo;
        lock (Enviados) corpo = Enviados.Last(e => e.Para == email).Corpo;
        var linha = corpo.Split('\n').Single(l => l.Contains("/redefinir-senha?")).Trim();
        var consulta = System.Web.HttpUtility.ParseQueryString(new Uri(linha).Query);
        consulta["email"].Should().BeNull("o e-mail não vai mais na URL do link");
        return (consulta["u"]!, consulta["token"]!);
    }

    /// <summary>Lê o link de confirmação de e-mail do último e-mail enviado a <paramref name="email"/>: e-mail, token e o caminho de retorno (se houver).</summary>
    public (string Usuario, string Token, string? Voltar) ConfirmacaoEnviadaPara(string email)
    {
        string corpo;
        lock (Enviados) corpo = Enviados.Last(e => e.Para == email && e.Assunto.StartsWith("Confirme")).Corpo;
        var linha = corpo.Split('\n').Single(l => l.Contains("/confirmar-email?")).Trim();
        var consulta = System.Web.HttpUtility.ParseQueryString(new Uri(linha).Query);
        consulta["email"].Should().BeNull("o e-mail não vai mais na URL do link");
        return (consulta["u"]!, consulta["token"]!, consulta["voltar"]);
    }

    public int Quantos(string email, string assuntoComeca) { lock (Enviados) return Enviados.Count(e => e.Para == email && e.Assunto.StartsWith(assuntoComeca)); }

    /// <summary>Lê o convite de primeiro acesso (conta criada ou redefinida pela gestão): a conta e o código do link. A senha nunca vai no e-mail.</summary>
    public (string Usuario, string Token) ConviteDeAcessoEnviadoPara(string email)
    {
        string corpo;
        lock (Enviados) corpo = Enviados.Last(e => e.Para == email).Corpo;
        corpo.ToLowerInvariant().Should().NotContain("senha temporária");
        var linha = corpo.Split('\n').Single(l => l.Contains("/admin/redefinir-senha?")).Trim();
        linha.Should().Contain("primeiro=1");
        var consulta = System.Web.HttpUtility.ParseQueryString(new Uri(linha).Query);
        return (consulta["u"]!, consulta["token"]!);
    }
}
