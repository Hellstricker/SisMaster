using SisMaster.WebApps.WebApi.Domain.Participantes;
using SisMaster.WebApps.WebApi.Email;

namespace SisMaster.WebApps.WebApi.Application.Services;

/// <summary>
/// E-mails do pedido de associação sem campeonato: aprovado (com o link de pagamento, quando existe), recusado e pagamento confirmado.
/// Falha de envio nunca desfaz a decisão da diretoria nem a baixa do pagamento: fica no log.
/// </summary>
public class AvisosDeAssociacao(IEnviadorDeEmail email, ILogger<AvisosDeAssociacao> log, IConfiguration config)
{
    private string Site => (config["App:UrlPublica"] ?? "http://localhost:3000").TrimEnd('/');
    private static string Dinheiro(decimal v) => v.ToString("C2", new System.Globalization.CultureInfo("pt-BR"));
    private static string Primeiro(Pessoa p) => p.Nome.Split(' ')[0];

    public Task AprovadaAsync(Pessoa pessoa, string periodo, decimal anuidade, string? linkOnline, DateOnly? linkExpiraEm, CancellationToken ct)
    {
        var pagamento = linkOnline is null
            ? "Para pagar, combine com a diretoria da associação. Assim que ela registrar o pagamento, você fica associado(a)."
            : $"Para pagar, use o link abaixo (cartão de crédito), válido até {linkExpiraEm:dd/MM/yyyy}:\n{linkOnline}\n\nO pagamento é confirmado sozinho, em poucos minutos.";
        return Enviar(pessoa, $"Associação aprovada — {periodo}",
            $"O seu pedido de associação no período {periodo} foi aprovado.\n\nAnuidade: {Dinheiro(anuidade)}.\n\n{pagamento}\n\nAcompanhe em: {Site}/associe-se", ct);
    }

    public Task RecusadaAsync(Pessoa pessoa, string periodo, string? motivo, CancellationToken ct) =>
        Enviar(pessoa, $"Associação recusada — {periodo}", TextosDeEmail.AssociacaoRecusada(motivo), ct);

    public Task PagamentoConfirmadoAsync(Pessoa pessoa, string periodo, decimal valor, CancellationToken ct) =>
        Enviar(pessoa, $"Associação confirmada — {periodo}",
            $"Recebemos o pagamento da anuidade ({Dinheiro(valor)}). Você é associado(a) no período {periodo}.\n\nAcompanhe em: {Site}/associe-se", ct);

    private async Task Enviar(Pessoa pessoa, string assunto, string texto, CancellationToken ct)
    {
        try { await email.EnviarAsync(pessoa.Email, assunto, $"Olá, {Primeiro(pessoa)}!\n\n{texto}", ct); }
        catch (Exception ex) when (ex is not OperationCanceledException) { log.LogError(ex, "Falha ao enviar o aviso \"{Assunto}\" (pessoa {Pessoa})", assunto, pessoa.Id); }
    }
}
