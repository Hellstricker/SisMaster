using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Options;
using SisMaster.WebApps.WebApi.Domain;
using SisMaster.WebApps.WebApi.Domain.Pagamentos;

namespace SisMaster.WebApps.WebApi.Application.Pagamentos;

/// <summary>Configuração da Stone (API Pagar.me v5, link de pagamento) de uma associação. A chave vem da conta dela (guardada criptografada no banco), nunca do Git.</summary>
public sealed class OpcoesDaStone
{
    public const string Secao = "Pagamentos:Stone";

    /// <summary>Chave secreta: "sk_test_…" no simulador (sandbox) e "sk_…" em produção.</summary>
    public string? ChaveSecreta { get; set; }

    /// <summary>Produção: https://api.pagar.me/core/v5 — Simulador: https://sdx-api.pagar.me/core/v5</summary>
    public string BaseUrl { get; set; } = BaseUrlDoSimulador;

    public const string BaseUrlDoSimulador = "https://sdx-api.pagar.me/core/v5";
    public const string BaseUrlDeProducao = "https://api.pagar.me/core/v5";

    /// <summary>Texto na fatura do cartão (até 13 caracteres). Vazio = o padrão da conta na Stone.</summary>
    public string? DescritorNaFatura { get; set; }

    /// <summary>Quanto tempo (em segundos) o Pix gerado pelo link vale depois de gerado. Padrão: 24 horas.</summary>
    public int PixExpiraEmSegundos { get; set; } = 86_400;

    /// <summary>A documentação não fixa o teto de validade do link: começa no mesmo da Rede e se ajusta depois da homologação.</summary>
    public int ValidadeMaximaEmDias { get; set; } = 15;

    public int ParcelasMaximas { get; set; } = 12;
}

/// <summary>
/// Adaptador da Stone: link de pagamento da API Pagar.me v5 (<c>POST /paymentlinks</c>). O link é de uso único (<c>max_paid_sessions = 1</c>),
/// aceita cartão (parcelado sem juros para o comprador, o valor total é o mesmo em todas as opções) e Pix, e expira no fim do dia pedido.
/// A documentação do link não traz webhook nem estorno: o sistema consulta o link (status e quantidade de pagamentos).
/// Status do link no provedor: building, active, cancelled, expired.
/// </summary>
public sealed class ProvedorStone(IHttpClientFactory fabrica, IOptions<OpcoesDaStone> opcoes, ILogger<ProvedorStone> log) : IProvedorDePagamento
{
    public const string ClienteHttp = "stone";

    private readonly OpcoesDaStone _o = opcoes.Value;

    /// <summary>A associação dona da conta: vai em cada requisição para o registro das chamadas (aba "Chamadas de pagamento" dos logs).</summary>
    public Guid? AssociacaoId { get; init; }

    public string Nome => "Stone";
    public bool Producao => string.Equals(_o.BaseUrl?.TrimEnd('/'), OpcoesDaStone.BaseUrlDeProducao, StringComparison.OrdinalIgnoreCase);
    public int ValidadeMaximaEmDias => _o.ValidadeMaximaEmDias;
    public int ParcelasMaximas => _o.ParcelasMaximas;
    public bool Configurado => !string.IsNullOrWhiteSpace(_o.ChaveSecreta);

    /// <summary>Lista no máximo um link: a Stone responde 401 a uma chave que não vale e aceita a que vale, sem criar nada.</summary>
    public async Task TestarConexaoAsync(CancellationToken ct)
    {
        if (!Configurado) throw new ProvedorDePagamentoException("Preencha a chave secreta da Stone");
        using var _ = await EnviarAsync(HttpMethod.Get, "/paymentlinks?page=1&size=1", null, ct);
    }

    public async Task<LinkCriado> CriarLinkAsync(PedidoDeLink pedido, CancellationToken ct)
    {
        var json = MontarCorpo(pedido, _o);
        using var resposta = await EnviarAsync(HttpMethod.Post, "/paymentlinks", json, ct);
        using var doc = JsonDocument.Parse(await resposta.Content.ReadAsStringAsync(ct));
        var id = Texto(doc.RootElement, "id");
        var url = Texto(doc.RootElement, "url");
        if (string.IsNullOrWhiteSpace(id) || string.IsNullOrWhiteSpace(url))
            throw new ProvedorDePagamentoException("A Stone não devolveu o link de pagamento");
        return new LinkCriado(id, url);
    }

    public async Task<SituacaoDoLink> ConsultarAsync(string idExterno, CancellationToken ct)
    {
        using var resposta = await EnviarAsync(HttpMethod.Get, $"/paymentlinks/{Uri.EscapeDataString(idExterno)}", null, ct);
        var json = await resposta.Content.ReadAsStringAsync(ct);
        using var doc = JsonDocument.Parse(json);
        var pagos = doc.RootElement.TryGetProperty("total_paid_sessions", out var p) && p.TryGetInt32(out var n) ? n : 0;
        return new SituacaoDoLink(Traduzir(Texto(doc.RootElement, "status"), pagos), null, json);
    }

    public async Task CancelarAsync(string idExterno, CancellationToken ct)
    {
        using var _ = await EnviarAsync(new HttpMethod("PATCH"), $"/paymentlinks/{Uri.EscapeDataString(idExterno)}/cancel", null, ct);
    }

    /// <summary>Um pagamento concluído vale mais que o status do link (o link de uso único fecha sozinho depois de pago).</summary>
    public static StatusDaCobranca Traduzir(string? statusDoLink, int pagamentosConcluidos)
    {
        if (pagamentosConcluidos > 0) return StatusDaCobranca.Paga;
        return statusDoLink?.Trim().ToLowerInvariant() switch
        {
            "cancelled" or "canceled" => StatusDaCobranca.Cancelada,
            "expired" => StatusDaCobranca.Expirada,
            _ => StatusDaCobranca.Criada   // building, active e qualquer status que ainda não conhecemos: segue aguardando
        };
    }

    /// <summary>Corpo do <c>POST /paymentlinks</c>. Valores em centavos; a validade termina às 23h59 do dia pedido, no fuso da associação.</summary>
    public static string MontarCorpo(PedidoDeLink pedido, OpcoesDaStone o)
    {
        var centavos = (long)Math.Round(pedido.Valor * 100m, MidpointRounding.AwayFromZero);
        var metodos = new List<string>();
        if (pedido.Formas.HasFlag(FormasDePagamento.Cartao)) metodos.Add("credit_card");
        if (pedido.Formas.HasFlag(FormasDePagamento.Pix)) metodos.Add("pix");

        var pagamento = new Dictionary<string, object>
        {
            ["accepted_payment_methods"] = metodos,
        };
        if (!string.IsNullOrWhiteSpace(o.DescritorNaFatura)) pagamento["statement_descriptor"] = Limitar(o.DescritorNaFatura.Trim(), 13);
        if (metodos.Contains("credit_card"))
        {
            // Lista explícita com o mesmo total em todas as opções: o comprador parcela sem juros e o valor nunca muda por conta do cálculo do provedor.
            pagamento["credit_card_settings"] = new
            {
                operation_type = "auth_and_capture",
                installments = Enumerable.Range(1, Math.Max(1, pedido.Parcelas)).Select(n => new { number = n, total = centavos }).ToArray()
            };
        }
        if (metodos.Contains("pix")) pagamento["pix_settings"] = new { expires_in = Math.Max(60, o.PixExpiraEmSegundos) };

        var fimDoDia = pedido.ExpiraEm.ToDateTime(new TimeOnly(23, 59, 59));
        var expiraEmUtc = Relogio.ParaUtc(fimDoDia);

        return JsonSerializer.Serialize(new
        {
            name = Limitar(pedido.Descricao, 64),
            type = "order",
            max_paid_sessions = 1,
            expires_at = expiraEmUtc.ToString("yyyy-MM-dd'T'HH:mm:ss'Z'", CultureInfo.InvariantCulture),
            payment_settings = pagamento,
            cart_settings = new
            {
                items = new[] { new { name = Limitar(pedido.Descricao, 64), amount = centavos, default_quantity = 1, description = Limitar(pedido.Observacao ?? pedido.Descricao, 200) } }
            }
        });
    }

    // ---------------------------------------------------------------- HTTP

    private async Task<HttpResponseMessage> EnviarAsync(HttpMethod metodo, string caminho, string? corpoJson, CancellationToken ct)
    {
        if (!Configurado) throw new ProvedorDePagamentoException("A conta da Stone desta associação ainda não está configurada");

        using var req = new HttpRequestMessage(metodo, _o.BaseUrl.TrimEnd('/') + caminho);
        // Autenticação HTTP Basic: a chave secreta é o usuário e a senha fica vazia.
        req.Headers.Authorization = new AuthenticationHeaderValue("Basic", Convert.ToBase64String(Encoding.UTF8.GetBytes($"{_o.ChaveSecreta}:")));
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
            log.LogWarning(ex, "Falha de rede ao falar com a Stone ({Metodo} {Caminho})", metodo, caminho);
            await DiagnosticoDeConexao.ExecutarAsync(new Uri(_o.BaseUrl), log);
            throw new ProvedorDePagamentoException(FalhaDeRede.Mensagem("Stone", ex), ex);
        }

        if (resposta.IsSuccessStatusCode) return resposta;

        var texto = await resposta.Content.ReadAsStringAsync(ct);
        var status = (int)resposta.StatusCode;
        resposta.Dispose();
        log.LogWarning("A Stone respondeu {Status} em {Metodo} {Caminho}: {Corpo}", status, metodo, caminho, texto.Length > 500 ? texto[..500] : texto);
        throw new ProvedorDePagamentoException(status switch
        {
            400 or 412 or 422 => "A Stone recusou os dados do link: " + (MensagemDe(texto) ?? "confira o valor, a validade e as formas de pagamento"),
            401 or 403 => "A Stone recusou as credenciais desta conta",
            404 => "Link não encontrado na Stone",
            _ => "A Stone não conseguiu atender agora. Tente de novo em instantes."
        }, null, status);
    }

    // ---------------------------------------------------------------- JSON

    private static string? Texto(JsonElement e, string nome) =>
        e.ValueKind == JsonValueKind.Object && e.TryGetProperty(nome, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;

    /// <summary>O formato do erro não está na documentação do link: lê "message" e, se houver, o primeiro item de "errors".</summary>
    private static string? MensagemDe(string json)
    {
        try
        {
            using var doc = JsonDocument.Parse(json);
            var raiz = doc.RootElement;
            if (Texto(raiz, "message") is { Length: > 0 } m) return m;
            if (raiz.ValueKind == JsonValueKind.Object && raiz.TryGetProperty("errors", out var erros))
            {
                if (erros.ValueKind == JsonValueKind.Array && erros.GetArrayLength() > 0)
                {
                    var primeiro = erros[0];
                    return primeiro.ValueKind == JsonValueKind.String ? primeiro.GetString() : Texto(primeiro, "message");
                }
                if (erros.ValueKind == JsonValueKind.Object)
                    foreach (var campo in erros.EnumerateObject())
                        if (campo.Value.ValueKind == JsonValueKind.Array && campo.Value.GetArrayLength() > 0 && campo.Value[0].ValueKind == JsonValueKind.String)
                            return $"{campo.Name}: {campo.Value[0].GetString()}";
            }
            return null;
        }
        catch (JsonException) { return null; }
    }

    private static string Limitar(string texto, int max) => texto.Length <= max ? texto : texto[..max];
}
