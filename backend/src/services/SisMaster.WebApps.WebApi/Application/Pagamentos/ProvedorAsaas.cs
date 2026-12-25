using System.Globalization;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Options;
using SisMaster.WebApps.WebApi.Domain;
using SisMaster.WebApps.WebApi.Domain.Pagamentos;

namespace SisMaster.WebApps.WebApi.Application.Pagamentos;

/// <summary>Configuração da Asaas de uma associação. A chave vem da conta dela (guardada criptografada no banco), nunca do Git.</summary>
public sealed class OpcoesDaAsaas
{
    public const string Secao = "Pagamentos:Asaas";

    /// <summary>Chave de API: "$aact_hmlg_…" no sandbox e "$aact_prod_…" em produção. É enviada no header <c>access_token</c>.</summary>
    public string? ChaveDeApi { get; set; }

    public const string BaseUrlDoSandbox = "https://api-sandbox.asaas.com/v3";
    public const string BaseUrlDeProducao = "https://api.asaas.com/v3";

    public string BaseUrl { get; set; } = BaseUrlDoSandbox;

    /// <summary>Identifica o SisMaster nas chamadas (a Asaas exige o User-Agent em contas criadas depois de 13/06/2024).</summary>
    public string UserAgent { get; set; } = "SisMaster";

    /// <summary>Maior prazo, em dias, entre hoje e o vencimento da cobrança.</summary>
    public int ValidadeMaximaEmDias { get; set; } = 30;
}

/// <summary>
/// Adaptador da Asaas por <b>link de pagamento</b> (<c>POST /paymentLinks</c>), só cartão de crédito: o Pix é pago direto à associação, fora da Asaas.
/// A pessoa abre o link, escolhe as parcelas (a página abre com o máximo marcado) e paga; a Asaas cria um pagamento por parcela. O "id externo"
/// guardado é o do link; a ligação com a cobrança do sistema é o <c>externalReference</c> (o id da cobrança), que todos os pagamentos herdam.
/// Por isso a consulta e o estorno olham os pagamentos do link pela referência: paga quando os pagamentos confirmados somam o valor cobrado.
/// Não há cliente nem CPF do nosso lado. Contas, chaves e dados do sandbox e da produção são independentes.
/// </summary>
public sealed class ProvedorAsaas(IHttpClientFactory fabrica, IOptions<OpcoesDaAsaas> opcoes, ILogger<ProvedorAsaas> log) : IProvedorDePagamento
{
    public const string ClienteHttp = "asaas";

    private const int PorPagina = 100;
    private const int MaximoDePaginas = 10;   // 1.000 pagamentos por cobrança: muito mais que as 12 parcelas possíveis

    private readonly OpcoesDaAsaas _o = opcoes.Value;

    /// <summary>A associação dona da conta: vai em cada requisição para o registro das chamadas (aba "Chamadas de pagamento" dos logs).</summary>
    public Guid? AssociacaoId { get; init; }

    public string Nome => "Asaas";
    public bool Producao => string.Equals(_o.BaseUrl?.TrimEnd('/'), OpcoesDaAsaas.BaseUrlDeProducao, StringComparison.OrdinalIgnoreCase);
    public int ValidadeMaximaEmDias => _o.ValidadeMaximaEmDias;
    public int ParcelasMaximas => 12;
    public bool Configurado => !string.IsNullOrWhiteSpace(_o.ChaveDeApi);
    public bool PermiteEstorno => true;
    public FormasDePagamento FormasAceitas => FormasDePagamento.Cartao;

    /// <summary>O aviso por webhook é o caminho principal; a consulta periódica é só a rede de segurança (a cota da Asaas é de 25 mil requisições a cada 12 horas).</summary>
    public TimeSpan IntervaloDeConsulta => TimeSpan.FromMinutes(15);

    /// <summary>Lista no máximo um link: a Asaas responde 401 a uma chave que não vale e 403 a uma sem permissão para links, e não cria nada.</summary>
    public async Task TestarConexaoAsync(CancellationToken ct)
    {
        if (!Configurado) throw new ProvedorDePagamentoException("Preencha a chave de API da Asaas");
        using var _ = await EnviarAsync(HttpMethod.Get, "/paymentLinks?limit=1", null, ct);
    }

    public async Task<LinkCriado> CriarLinkAsync(PedidoDeLink pedido, CancellationToken ct)
    {
        using var resposta = await EnviarAsync(HttpMethod.Post, "/paymentLinks", MontarCorpo(pedido), ct);
        using var doc = JsonDocument.Parse(await resposta.Content.ReadAsStringAsync(ct));
        var id = Texto(doc.RootElement, "id");
        var url = Texto(doc.RootElement, "url");
        if (string.IsNullOrWhiteSpace(id) || string.IsNullOrWhiteSpace(url))
            throw new ProvedorDePagamentoException("A Asaas não devolveu o link de pagamento");
        return new LinkCriado(id, url);
    }

    /// <summary>Sem a referência não há como achar os pagamentos: só diz se o link foi excluído. O sistema usa a sobrecarga com a referência.</summary>
    public async Task<SituacaoDoLink> ConsultarAsync(string idExterno, CancellationToken ct) =>
        new(await LinkExcluidoAsync(idExterno, ct) ? StatusDaCobranca.Cancelada : StatusDaCobranca.Criada, null, null);

    public async Task<SituacaoDoLink> ConsultarAsync(string idExterno, ReferenciaDaCobranca cobranca, CancellationToken ct)
    {
        var pagamentos = await ListarPagamentosAsync(cobranca.Referencia, ct);
        var resumo = JsonSerializer.Serialize(pagamentos.Select(p => new { p.Id, p.Status, p.Valor }));
        var (status, paga) = Resumir(pagamentos, cobranca.Valor);
        if (status != StatusDaCobranca.Criada || pagamentos.Count > 0) return new SituacaoDoLink(status, paga, resumo);

        // Nenhum pagamento ainda: o link pode ter sido excluído (cancelado) na Asaas ou pelo sistema.
        return new SituacaoDoLink(await LinkExcluidoAsync(idExterno, ct) ? StatusDaCobranca.Cancelada : StatusDaCobranca.Criada, null, resumo);
    }

    /// <summary>Exclui o link (<c>DELETE /paymentLinks/{id}</c>): ele deixa de aceitar pagamento. Os pagamentos já feitos não mudam.</summary>
    public async Task CancelarAsync(string idExterno, CancellationToken ct)
    {
        using var _ = await EnviarAsync(HttpMethod.Delete, $"/paymentLinks/{Uri.EscapeDataString(idExterno)}", null, ct);
    }

    /// <summary>
    /// Estorno integral. Cartão parcelado (2x ou mais) só se estorna pelo parcelamento inteiro (<c>POST /installments/{id}/refund</c>): a Asaas recusa o estorno de
    /// uma parcela isolada ("Não é possível estornar individualmente esta cobrança"). Pagamento à vista usa <c>POST /payments/{id}/refund</c>. A Asaas não devolve
    /// as taxas; o estorno do cartão pode levar dias para aparecer na fatura. Se um dos estornos falhar, os já feitos ficam feitos e o erro diz quantos foram.
    /// </summary>
    public async Task EstornarAsync(string idExterno, ReferenciaDaCobranca cobranca, string? motivo, CancellationToken ct)
    {
        var pagos = (await ListarPagamentosAsync(cobranca.Referencia, ct)).Where(p => p.Pago).ToList();
        if (pagos.Count == 0) throw new ProvedorDePagamentoException("A Asaas não tem pagamento confirmado deste link para estornar");

        var corpo = string.IsNullOrWhiteSpace(motivo) ? "{}" : JsonSerializer.Serialize(new { description = Limitar(motivo.Trim(), 200) });
        var rotas = RotasDeEstorno(pagos);
        var feitos = 0;
        foreach (var rota in rotas)
        {
            // O estorno de parcelamento aceita só o valor (opcional, vazio = integral): sem descrição.
            try { using var _ = await EnviarAsync(HttpMethod.Post, rota, rota.StartsWith("/installments/", StringComparison.Ordinal) ? "{}" : corpo, ct); }
            catch (ProvedorDePagamentoException ex) when (feitos > 0)
            {
                throw new ProvedorDePagamentoException($"A Asaas fez {feitos} de {rotas.Count} estornos e recusou o seguinte: {ex.Message}. Estorne o restante no painel da Asaas", ex, ex.Status);
            }
            feitos++;
        }
    }

    /// <summary>Os endereços de estorno: um por parcelamento (cartão em 2x ou mais) e um por pagamento à vista.</summary>
    public static IReadOnlyList<string> RotasDeEstorno(IEnumerable<PagamentoDoLink> pagos) =>
        pagos.Where(p => !string.IsNullOrWhiteSpace(p.Parcelamento)).Select(p => $"/installments/{Uri.EscapeDataString(p.Parcelamento!)}/refund").Distinct()
            .Concat(pagos.Where(p => string.IsNullOrWhiteSpace(p.Parcelamento)).Select(p => $"/payments/{Uri.EscapeDataString(p.Id)}/refund"))
            .ToList();

    /// <summary>Um pagamento (uma parcela do cartão) do link, como a Asaas devolve. <c>Parcelamento</c> é o id do parcelamento quando é parcela de um cartão em 2x ou mais.</summary>
    public sealed record PagamentoDoLink(string Id, string Status, decimal Valor, DateTime? PagoEmUtc, string? Parcelamento = null)
    {
        /// <summary>Cartão confirmado já é pagamento (o dinheiro entra depois, mas a venda está feita). Contestação (chargeback) fica como paga: a diretoria decide.</summary>
        public bool Pago => Status is "CONFIRMED" or "RECEIVED" or "RECEIVED_IN_CASH" or "DUNNING_RECEIVED"
            or "CHARGEBACK_REQUESTED" or "CHARGEBACK_DISPUTE" or "AWAITING_CHARGEBACK_REVERSAL";

        public bool Estornado => Status == "REFUNDED";
    }

    /// <summary>
    /// A situação da cobrança a partir dos pagamentos do link: paga quando os confirmados somam o valor cobrado; estornada quando falta valor e há parcela
    /// estornada; senão segue "criada" (parcelas ainda pendentes, recusadas pelo cartão, em análise de risco ou vencidas: o sistema expira pela data).
    /// </summary>
    public static (StatusDaCobranca Status, DateTime? PagaEmUtc) Resumir(IReadOnlyList<PagamentoDoLink> pagamentos, decimal valor)
    {
        var pagos = pagamentos.Where(p => p.Pago).ToList();
        if (pagos.Count > 0 && pagos.Sum(p => p.Valor) + 0.005m >= valor)
            return (StatusDaCobranca.Paga, pagos.Select(p => p.PagoEmUtc).Where(d => d is not null).DefaultIfEmpty(null).Max());
        if (pagamentos.Any(p => p.Estornado)) return (StatusDaCobranca.Estornada, null);
        return (StatusDaCobranca.Criada, null);
    }

    /// <summary>Corpo do <c>POST /paymentLinks</c>: só cartão, parcelado até o máximo pedido, uma venda só, sem endereço, sem avisos nem redirecionamento da Asaas.</summary>
    public static string MontarCorpo(PedidoDeLink pedido)
    {
        if (!pedido.Formas.HasFlag(FormasDePagamento.Cartao)) throw new ProvedorDePagamentoException("A Asaas só cobra por cartão de crédito neste sistema (o Pix é pago direto à associação)");
        if (pedido.Parcelas is < 1 or > 12) throw new ProvedorDePagamentoException("A Asaas aceita de 1 a 12 parcelas no cartão");

        var corpo = new Dictionary<string, object?>
        {
            ["name"] = Limitar(pedido.Descricao, 255),
            ["description"] = Limitar(pedido.Descricao, 500),
            ["billingType"] = "CREDIT_CARD",
            ["chargeType"] = pedido.Parcelas > 1 ? "INSTALLMENT" : "DETACHED",
            ["value"] = Math.Round(pedido.Valor, 2, MidpointRounding.AwayFromZero),
            ["endDate"] = pedido.ExpiraEm.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            ["limit"] = 1,
            ["notificationEnabled"] = false,
            ["isAddressRequired"] = false
        };
        if (pedido.Parcelas > 1) corpo["maxInstallmentCount"] = pedido.Parcelas;
        if (!string.IsNullOrWhiteSpace(pedido.ReferenciaExterna)) corpo["externalReference"] = Limitar(pedido.ReferenciaExterna, 100);
        return JsonSerializer.Serialize(corpo);
    }

    // ---------------------------------------------------------------- consultas

    /// <summary>Todos os pagamentos da referência (o filtro por link é ignorado pela Asaas; só o <c>externalReference</c> funciona). Pagina de 100 em 100.</summary>
    private async Task<List<PagamentoDoLink>> ListarPagamentosAsync(string referencia, CancellationToken ct)
    {
        var lista = new List<PagamentoDoLink>();
        for (var pagina = 0; pagina < MaximoDePaginas; pagina++)
        {
            using var resposta = await EnviarAsync(HttpMethod.Get,
                $"/payments?externalReference={Uri.EscapeDataString(referencia)}&limit={PorPagina}&offset={pagina * PorPagina}", null, ct);
            using var doc = JsonDocument.Parse(await resposta.Content.ReadAsStringAsync(ct));
            var raiz = doc.RootElement;
            if (raiz.TryGetProperty("data", out var data) && data.ValueKind == JsonValueKind.Array)
                foreach (var p in data.EnumerateArray())
                {
                    if (p.TryGetProperty("deleted", out var d) && d.ValueKind == JsonValueKind.True) continue;
                    var id = Texto(p, "id");
                    if (string.IsNullOrWhiteSpace(id)) continue;
                    var valor = p.TryGetProperty("value", out var v) && v.ValueKind == JsonValueKind.Number ? v.GetDecimal() : 0m;
                    lista.Add(new PagamentoDoLink(id, (Texto(p, "status") ?? "").Trim().ToUpperInvariant(), valor, DataDoPagamento(p), Texto(p, "installment")));
                }
            if (!(raiz.TryGetProperty("hasMore", out var mais) && mais.ValueKind == JsonValueKind.True)) break;
        }
        return lista;
    }

    private async Task<bool> LinkExcluidoAsync(string idExterno, CancellationToken ct)
    {
        using var resposta = await EnviarAsync(HttpMethod.Get, $"/paymentLinks/{Uri.EscapeDataString(idExterno)}", null, ct);
        using var doc = JsonDocument.Parse(await resposta.Content.ReadAsStringAsync(ct));
        return doc.RootElement.TryGetProperty("deleted", out var d) && d.ValueKind == JsonValueKind.True;
    }

    // ---------------------------------------------------------------- HTTP

    private async Task<HttpResponseMessage> EnviarAsync(HttpMethod metodo, string caminho, string? corpoJson, CancellationToken ct)
    {
        if (!Configurado) throw new ProvedorDePagamentoException("A conta da Asaas desta associação ainda não está configurada");

        using var req = new HttpRequestMessage(metodo, _o.BaseUrl.TrimEnd('/') + caminho);
        req.Headers.TryAddWithoutValidation("access_token", _o.ChaveDeApi);
        req.Headers.UserAgent.ParseAdd(_o.UserAgent);
        req.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
        req.Options.Set(Logs.RegistradorDeChamadas.Associacao, AssociacaoId);
        if (corpoJson is not null)
        {
            req.Content = new StringContent(corpoJson, Encoding.UTF8);
            req.Content.Headers.ContentType = new MediaTypeHeaderValue("application/json");
        }

        HttpResponseMessage resposta;
        try { resposta = await fabrica.CreateClient(ClienteHttp).SendAsync(req, ct); }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException && !ct.IsCancellationRequested)
        {
            log.LogWarning(ex, "Falha de rede ao falar com a Asaas ({Metodo} {Caminho})", metodo, caminho);
            await DiagnosticoDeConexao.ExecutarAsync(new Uri(_o.BaseUrl), log);
            throw new ProvedorDePagamentoException(FalhaDeRede.Mensagem("Asaas", ex), ex);
        }

        if (resposta.IsSuccessStatusCode) return resposta;

        var texto = await resposta.Content.ReadAsStringAsync(ct);
        var status = (int)resposta.StatusCode;
        resposta.Dispose();
        log.LogWarning("A Asaas respondeu {Status} em {Metodo} {Caminho}: {Corpo}", status, metodo, caminho, texto.Length > 500 ? texto[..500] : texto);
        throw new ProvedorDePagamentoException(status switch
        {
            400 => "A Asaas recusou o pedido: " + (MensagemDe(texto) ?? "confira o valor, a validade e as parcelas"),
            401 => "A Asaas recusou a chave desta conta (confira se é a do ambiente certo e se não expirou)",
            403 => "A Asaas bloqueou o acesso (confira a lista de IPs permitidos da chave)",
            404 => "Link ou pagamento não encontrado na Asaas",
            429 => "A Asaas pediu para esperar um pouco (limite de requisições). Tente de novo em instantes.",
            _ => "A Asaas não conseguiu atender agora. Tente de novo em instantes."
        }, null, status);
    }

    // ---------------------------------------------------------------- JSON

    private static string? Texto(JsonElement e, string nome) =>
        e.ValueKind == JsonValueKind.Object && e.TryGetProperty(nome, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;

    /// <summary>Dia do pagamento (confirmação ou recebimento) como UTC ao meio-dia no fuso da associação, para a data local não mudar na conversão.</summary>
    private static DateTime? DataDoPagamento(JsonElement raiz)
    {
        foreach (var campo in new[] { "clientPaymentDate", "paymentDate", "confirmedDate" })
            if (Texto(raiz, campo) is { Length: >= 10 } s && DateOnly.TryParseExact(s[..10], "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var dia))
                return Relogio.ParaUtc(dia.ToDateTime(new TimeOnly(12, 0)));
        return null;
    }

    /// <summary>Erros da Asaas vêm como <c>{"errors":[{"code":"…","description":"…"}]}</c>.</summary>
    private static string? MensagemDe(string json)
    {
        try
        {
            using var doc = JsonDocument.Parse(json);
            if (doc.RootElement.ValueKind == JsonValueKind.Object && doc.RootElement.TryGetProperty("errors", out var erros)
                && erros.ValueKind == JsonValueKind.Array && erros.GetArrayLength() > 0)
                return Texto(erros[0], "description");
            return null;
        }
        catch (JsonException) { return null; }
    }

    private static string Limitar(string texto, int max) => texto.Length <= max ? texto : texto[..max];
}
