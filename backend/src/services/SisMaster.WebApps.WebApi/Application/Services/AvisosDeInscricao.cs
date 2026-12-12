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

    /// <summary>A mensagem de aprovação é a mesma do reenvio (valor da taxa, Pix e links): montada dentro do envio, para uma falha ao montá-la não desfazer nem derrubar a aprovação.</summary>
    public Task AprovadaAsync(Inscricao ficha, InscricaoCategoria pedido, bool taxaJaPaga, bool avisar, CancellationToken ct) =>
        EnviarMontado(ficha, avisar, TipoDeAviso.Aprovacao, ct);

    public Task RecusadaAsync(Inscricao ficha, InscricaoCategoria pedido, bool avisar, CancellationToken ct) =>
        Enviar(ficha, avisar, $"Inscrição recusada — {Referencia(ficha)}",
            $"O seu pedido em {pedido.TemporadaCategoria.Nome} foi recusado.\n\nMotivo: {pedido.MotivoRecusa}\n\nSe quiser, faça uma nova inscrição escolhendo outra categoria. Nenhum valor foi cobrado.",
            ct);

    public Task AssociacaoAprovadaAsync(Inscricao ficha, bool avisar, CancellationToken ct) =>
        EnviarMontado(ficha, avisar, TipoDeAviso.Aprovacao, ct);

    private async Task EnviarMontado(Inscricao ficha, bool avisar, TipoDeAviso tipo, CancellationToken ct)
    {
        if (!ficha.VeioDoSite && !avisar) return;
        try
        {
            var aviso = await pagamento.MontarAsync(ficha, tipo, ct);
            await email.EnviarAsync(ficha.Pessoa.Email, aviso.Assunto, $"Olá, {ficha.Pessoa.Nome.Split(' ')[0]}!\n\n{aviso.Texto}{Rodape}", ct);
        }
        catch (Exception ex)
        {
            log.LogError(ex, "Falha ao enviar o aviso {Tipo} (ficha {Ficha})", tipo, ficha.Id);
        }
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
        : (ficha.Categorias.Select(c => c.TemporadaCategoria.Temporada).FirstOrDefault() ?? ficha.Temporada) is { } t ? $"inscrição de {t.Rotulo}" : "sua inscrição";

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
