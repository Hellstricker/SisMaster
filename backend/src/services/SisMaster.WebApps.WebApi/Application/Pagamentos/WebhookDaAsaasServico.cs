using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using SisMaster.Core.DomainObjects;
using SisMaster.WebApps.WebApi.Application.Mailing;
using SisMaster.WebApps.WebApi.Application.Services;
using SisMaster.WebApps.WebApi.Data;

namespace SisMaster.WebApps.WebApi.Application.Pagamentos;

/// <summary>
/// Recebe os avisos (webhook) que a Asaas envia quando um pagamento do link muda (uma parcela do cartão confirmada, recusada, estornada...). O aviso só
/// serve de gatilho: o sistema não confia no conteúdo dele, e sim pergunta à Asaas os pagamentos do link (o mesmo caminho do verificador, que já é
/// idempotente e dá a baixa). A cobrança é achada pelo <c>externalReference</c> do pagamento (o id dela) ou, na falta, pelo link. Por isso um aviso repetido, atrasado ou
/// forjado com o token certo não consegue marcar nada como pago. A autenticação é o token da conta, conferido contra o guardado (criptografado).
/// </summary>
public sealed class WebhookDaAsaasServico(CampeonatoDbContext db, ProtetorDeSegredos protetor, CobrancasOnlineServico cobrancas, ILogger<WebhookDaAsaasServico> log)
{
    public enum Resultado { Aceito, NaoAutorizado }

    /// <summary>Gera o token que a diretoria cola no painel da Asaas: 48 caracteres aleatórios (a Asaas pede de 32 a 255).</summary>
    public static string GerarToken() => Convert.ToHexString(RandomNumberGenerator.GetBytes(24)).ToLowerInvariant();

    /// <summary>Confere o token em tempo constante (sem revelar, pelo tempo de resposta, quantos caracteres batem).</summary>
    public static bool TokenConfere(string? recebido, string? esperado)
    {
        if (string.IsNullOrEmpty(recebido) || string.IsNullOrEmpty(esperado)) return false;
        var a = Encoding.UTF8.GetBytes(recebido);
        var b = Encoding.UTF8.GetBytes(esperado);
        return a.Length == b.Length && CryptographicOperations.FixedTimeEquals(a, b);
    }

    /// <summary>
    /// Autentica pelo token (cada ambiente da associação tem o seu) e, se for aviso de cobrança, atualiza a cobrança correspondente. Quem passou na
    /// autenticação sempre recebe "aceito": um erro nosso não pode fazer a Asaas parar a fila de avisos (a consulta periódica cobre o que falhar).
    /// </summary>
    public async Task<Resultado> ReceberAsync(Guid associacaoId, string? token, string corpo, CancellationToken ct)
    {
        var contas = await db.ContasDePagamento.AsNoTracking()
            .Where(c => c.AssociacaoId == associacaoId && c.Provedor == ProvedoresDePagamento.Asaas).ToListAsync(ct);

        bool? producao = null;
        foreach (var conta in contas)
        {
            string? esperado;
            try { esperado = ProvedoresDePagamento.LerDaAsaas(protetor.Revelar(conta.CredenciaisProtegidas, ProvedoresDePagamento.Contexto(associacaoId, ProvedoresDePagamento.Asaas)))?.TokenDoWebhook; }
            catch (DomainException) { continue; }   // a chave de proteção do servidor mudou: esta conta não autentica até as credenciais serem salvas de novo
            if (TokenConfere(token, esperado)) producao = conta.Producao;
        }
        if (producao is null) return Resultado.NaoAutorizado;

        try
        {
            if (!TentarLerAviso(corpo, out var evento, out var referencia, out var link) || !evento.StartsWith("PAYMENT_", StringComparison.Ordinal)) return Resultado.Aceito;

            var id = Guid.TryParse(referencia, out var g) ? g : Guid.Empty;
            var cobranca = await db.CobrancasOnline.AsNoTracking().Where(c => c.AssociacaoId == associacaoId && c.Provedor == ProvedoresDePagamento.Asaas
                && c.Producao == producao && ((id != Guid.Empty && c.Id == id) || (link != "" && c.IdExterno == link))).Select(c => new { c.Id }).FirstOrDefaultAsync(ct);
            if (cobranca is null) { log.LogInformation("Aviso {Evento} da Asaas (referência {Referencia}, link {Link}) de uma cobrança que este sistema não conhece (criada fora dele)", evento, referencia, link); return Resultado.Aceito; }

            await cobrancas.AtualizarAsync(cobranca.Id, $"aviso da Asaas ({evento})", ct);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            log.LogError(ex, "Falha ao tratar o aviso da Asaas da associação {Associacao}", associacaoId);
        }
        return Resultado.Aceito;
    }

    /// <summary>Lê o nome do evento, o <c>externalReference</c> e o <c>paymentLink</c> do pagamento de um aviso. Campos novos que a Asaas acrescente são ignorados.</summary>
    public static bool TentarLerAviso(string corpo, out string evento, out string referencia, out string link)
    {
        evento = referencia = link = string.Empty;
        try
        {
            using var doc = JsonDocument.Parse(corpo);
            var raiz = doc.RootElement;
            if (raiz.ValueKind != JsonValueKind.Object) return false;
            evento = raiz.TryGetProperty("event", out var e) && e.ValueKind == JsonValueKind.String ? e.GetString() ?? "" : "";
            if (raiz.TryGetProperty("payment", out var p) && p.ValueKind == JsonValueKind.Object)
            {
                referencia = p.TryGetProperty("externalReference", out var r) && r.ValueKind == JsonValueKind.String ? r.GetString() ?? "" : "";
                link = p.TryGetProperty("paymentLink", out var l) && l.ValueKind == JsonValueKind.String ? l.GetString() ?? "" : "";
            }
            return evento.Length > 0 && (referencia.Length > 0 || link.Length > 0);
        }
        catch (JsonException) { return false; }
    }
}
