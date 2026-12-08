using SisMaster.WebApps.WebApi.Domain.Participantes;
using SisMaster.WebApps.WebApi.Email;

namespace SisMaster.WebApps.WebApi.Application.Services;

/// <summary>
/// E-mails sobre a situação de uma inscrição (aprovada, recusada, taxa confirmada). Quem se inscreveu pelo site é sempre avisado; nas
/// fichas feitas pela diretoria só se a diretoria marcar "avisar por e-mail" (o e-mail do cadastro pode estar desatualizado). Falha de
/// envio nunca desfaz a decisão da diretoria: fica no log.
/// </summary>
public class AvisosDeInscricao(IEnviadorDeEmail email, ILogger<AvisosDeInscricao> log, MensagensDePagamento pagamento)
{
    private const string Rodape = "\n\nVocê pode acompanhar tudo em Minhas inscrições, no site da associação.";

    public async Task AprovadaAsync(Inscricao ficha, InscricaoCategoria pedido, bool taxaJaPaga, bool avisar, CancellationToken ct) =>
        await Enviar(ficha, avisar, $"Inscrição aprovada — {Referencia(ficha)}",
            taxaJaPaga
                ? $"O seu pedido em {pedido.TemporadaCategoria.Nome} foi aprovado e já está efetivado: a taxa da sua ficha já estava paga."
                : $"O seu pedido em {pedido.TemporadaCategoria.Nome} foi aprovado. Falta pagar a taxa de inscrição para efetivá-lo: " + await InstrucoesDePagamentoAsync(ficha, ct),
            ct);

    public Task RecusadaAsync(Inscricao ficha, InscricaoCategoria pedido, bool avisar, CancellationToken ct) =>
        Enviar(ficha, avisar, $"Inscrição recusada — {Referencia(ficha)}",
            $"O seu pedido em {pedido.TemporadaCategoria.Nome} foi recusado.\n\nMotivo: {pedido.MotivoRecusa}\n\nSe quiser, faça uma nova inscrição escolhendo outra categoria. Nenhum valor foi cobrado.",
            ct);

    public async Task AssociacaoAprovadaAsync(Inscricao ficha, bool avisar, CancellationToken ct) =>
        await Enviar(ficha, avisar, $"Associação aprovada — {Referencia(ficha)}",
            ficha.TaxaPaga
                ? "O seu pedido de associação foi aprovado e já está efetivado: a taxa já estava paga."
                : "O seu pedido de associação foi aprovado. Falta pagar a taxa de inscrição para efetivá-lo: " + await InstrucoesDePagamentoAsync(ficha, ct),
            ct);

    /// <summary>Com Pix ou link cadastrados, a mensagem traz os dados de pagamento; sem nenhum dos dois, mantém o texto de antes (a associação envia as instruções).</summary>
    private async Task<string> InstrucoesDePagamentoAsync(Inscricao ficha, CancellationToken ct)
    {
        var bloco = await pagamento.BlocoDePagamentoAsync(ficha, ct);
        return bloco.Length > 0
            ? $"\n\n{bloco}\n\nQuando a diretoria confirmar o recebimento, a inscrição fica efetivada."
            : "a associação envia as instruções de pagamento e confirma o pagamento por aqui.";
    }

    /// <summary>Envio sob demanda de uma mensagem montada (reenvio do aviso de pagamento): sempre vai, sem depender de "avisar".</summary>
    public async Task<bool> EnviarMontadoAsync(Inscricao ficha, AvisoMontado aviso, CancellationToken ct)
    {
        try
        {
            await email.EnviarAsync(ficha.Pessoa.Email, aviso.Assunto, $"Olá, {ficha.Pessoa.Nome.Split(' ')[0]}!\n\n{aviso.Texto}{Rodape}", ct);
            return true;
        }
        catch (Exception ex)
        {
            log.LogError(ex, "Falha ao reenviar o aviso \"{Assunto}\" (ficha {Ficha})", aviso.Assunto, ficha.Id);
            return false;
        }
    }

    public Task AssociacaoRecusadaAsync(Inscricao ficha, bool avisar, CancellationToken ct) =>
        Enviar(ficha, avisar, $"Associação recusada — {Referencia(ficha)}",
            $"O seu pedido de associação foi recusado.\n\nMotivo: {ficha.MotivoRecusaAssociacao}\n\nNenhum valor foi cobrado.",
            ct);

    public Task TaxaConfirmadaAsync(Inscricao ficha, bool avisar, CancellationToken ct)
    {
        var efetivadas = ficha.Categorias.Where(c => c.Status == StatusInscricaoCategoria.Efetivada).Select(c => c.TemporadaCategoria.Nome).ToList();
        return Enviar(ficha, avisar, $"Pagamento confirmado — {Referencia(ficha)}",
            efetivadas.Count > 0
                ? $"Recebemos o pagamento da taxa de inscrição. Estão efetivados: {string.Join(", ", efetivadas)}."
                : ficha.AssociacaoEfetivada
                    ? "Recebemos o pagamento da taxa de inscrição. A sua associação nesta temporada está efetivada."
                    : "Recebemos o pagamento da taxa de inscrição.",
            ct);
    }

    /// <summary>"#2027-0142" nas fichas do site; o ano e o campeonato nas feitas pela diretoria (que não têm protocolo).</summary>
    public static string Referencia(Inscricao ficha) =>
        ficha.Protocolo is not null ? $"#{ficha.Protocolo}"
        : (ficha.Categorias.Select(c => c.TemporadaCategoria.Temporada).FirstOrDefault() ?? ficha.Temporada) is { } t ? $"inscrição de {t.Ano}" : "sua inscrição";

    private async Task Enviar(Inscricao ficha, bool avisar, string assunto, string texto, CancellationToken ct)
    {
        if (!ficha.VeioDoSite && !avisar) return;
        try
        {
            await email.EnviarAsync(ficha.Pessoa.Email, assunto, $"Olá, {ficha.Pessoa.Nome.Split(' ')[0]}!\n\n{texto}{Rodape}", ct);
        }
        catch (Exception ex)
        {
            log.LogError(ex, "Falha ao enviar o aviso \"{Assunto}\" (ficha {Ficha})", assunto, ficha.Id);
        }
    }
}
