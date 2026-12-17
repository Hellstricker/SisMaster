using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Options;
using SisMaster.WebApps.WebApi.Domain.Pagamentos;

namespace SisMaster.WebApps.WebApi.Application.Pagamentos;

/// <summary>Configuração da Rede (Itaú) de uma associação. As credenciais vêm da conta dela (guardadas criptografadas no banco), nunca do Git.</summary>
public sealed class OpcoesDaRede
{
    public const string Secao = "Pagamentos:Rede";

    public string? ClientId { get; set; }
    public string? ClientSecret { get; set; }
    /// <summary>PV (número de filiação) do estabelecimento, enviado no cabeçalho Company-number.</summary>
    public string? CompanyNumber { get; set; }
    /// <summary>Simulador: https://payments-apisandbox.useredecloud.com.br/payment-link — Produção: https://payments-api.useredecloud.com.br/payment-link</summary>
    public string BaseUrl { get; set; } = "https://payments-apisandbox.useredecloud.com.br/payment-link";
    /// <summary>Simulador: https://rl7-sandbox-api.useredecloud.com.br/oauth2/token — Produção: https://api.userede.com.br/redelabs/oauth2/token</summary>
    public string TokenUrl { get; set; } = "https://rl7-sandbox-api.useredecloud.com.br/oauth2/token";
    /// <summary>Quem aparece como criador do link na Rede (a API pede um e-mail). Não enviamos o e-mail de quem usa o sistema.</summary>
    public string CriadoPor { get; set; } = "sismaster@associacao.local";

    public const string BaseUrlDeProducao = "https://payments-api.useredecloud.com.br/payment-link";
    public const string TokenUrlDeProducao = "https://api.userede.com.br/redelabs/oauth2/token";
}

/// <summary>
/// Adaptador da Rede (API de Link de Pagamento). A Rede ainda não avisa o pagamento (sem webhook): o sistema consulta o link.
/// Status da Rede: CREATED, PAID, CANCELED, REJECTED e REVERSED.
/// </summary>
public sealed class ProvedorRede(IHttpClientFactory fabrica, IOptions<OpcoesDaRede> opcoes, ILogger<ProvedorRede> log) : IProvedorDePagamento
{
    public const string ClienteHttp = "rede";

    // O token vale 24 minutos; fica em memória (compartilhado) e é renovado um pouco antes de vencer. Um por conta (cada associação tem a sua).
    private static readonly SemaphoreSlim Trava = new(1, 1);
    private static readonly System.Collections.Concurrent.ConcurrentDictionary<string, (string Token, DateTime VenceEmUtc)> Tokens = new();

    private readonly OpcoesDaRede _o = opcoes.Value;

    public string Nome => "Rede";
    public bool Producao => string.Equals(_o.BaseUrl?.TrimEnd('/'), OpcoesDaRede.BaseUrlDeProducao, StringComparison.OrdinalIgnoreCase);
    public int ValidadeMaximaEmDias => 15;
    public int ParcelasMaximas => 12;
    public bool Configurado => !string.IsNullOrWhiteSpace(_o.ClientId) && !string.IsNullOrWhiteSpace(_o.ClientSecret) && !string.IsNullOrWhiteSpace(_o.CompanyNumber);

    /// <summary>Quem pede o token com credenciais erradas recebe a recusa da Rede; é o teste mais barato de que a conta funciona.</summary>
    public async Task TestarConexaoAsync(CancellationToken ct)
    {
        if (!Configurado) throw new ProvedorDePagamentoException("Preencha o Client ID, o Client secret e o PV da Rede");
        await ObterTokenAsync(true, ct);
    }

    public async Task<LinkCriado> CriarLinkAsync(PedidoDeLink pedido, CancellationToken ct)
    {
        var opcoesDePagamento = new List<string>();
        if (pedido.Formas.HasFlag(FormasDePagamento.Cartao)) opcoesDePagamento.Add("credit");
        if (pedido.Formas.HasFlag(FormasDePagamento.Pix)) opcoesDePagamento.Add("pix");

        var corpo = JsonSerializer.Serialize(new
        {
            amount = pedido.Valor,
            expirationDate = pedido.ExpiraEm.ToString("MM/dd/yyyy", CultureInfo.InvariantCulture),
            installments = pedido.Parcelas,
            createdBy = _o.CriadoPor,
            paymentOptions = opcoesDePagamento,
            description = Limitar(pedido.Descricao, 50),
            comments = Limitar(pedido.Observacao ?? pedido.Descricao, 200)
        });

        using var resposta = await EnviarAsync(HttpMethod.Post, "/v1/create", corpo, ct);
        using var doc = JsonDocument.Parse(await resposta.Content.ReadAsStringAsync(ct));
        var id = Texto(doc.RootElement, "paymentLinkId");
        var url = Texto(doc.RootElement, "url");
        if (string.IsNullOrWhiteSpace(id) || string.IsNullOrWhiteSpace(url))
            throw new ProvedorDePagamentoException("A Rede não devolveu o link de pagamento");
        return new LinkCriado(id, url);
    }

    public async Task<SituacaoDoLink> ConsultarAsync(string idExterno, CancellationToken ct)
    {
        using var resposta = await EnviarAsync(HttpMethod.Get, $"/v1/details/{Uri.EscapeDataString(idExterno)}", null, ct);
        var json = await resposta.Content.ReadAsStringAsync(ct);
        using var doc = JsonDocument.Parse(json);
        var raiz = doc.RootElement;
        var ordem = Propriedade(raiz, "Order");
        var status = ordem is { } o ? Texto(o, "status") : null;
        return new SituacaoDoLink(Traduzir(status), null, json);
    }

    public async Task CancelarAsync(string idExterno, CancellationToken ct)
    {
        using var _ = await EnviarAsync(new HttpMethod("PATCH"), $"/v1/cancel/{Uri.EscapeDataString(idExterno)}", null, ct);
    }

    public static StatusDaCobranca Traduzir(string? statusDaRede) => statusDaRede?.Trim().ToUpperInvariant() switch
    {
        "PAID" => StatusDaCobranca.Paga,
        "CANCELED" or "CANCELLED" => StatusDaCobranca.Cancelada,
        "REJECTED" => StatusDaCobranca.Rejeitada,
        "REVERSED" => StatusDaCobranca.Estornada,
        "EXPIRED" => StatusDaCobranca.Expirada,
        _ => StatusDaCobranca.Criada   // CREATED e qualquer status que ainda não conhecemos: segue aguardando
    };

    // ---------------------------------------------------------------- HTTP

    private async Task<HttpResponseMessage> EnviarAsync(HttpMethod metodo, string caminho, string? corpoJson, CancellationToken ct)
    {
        if (!Configurado) throw new ProvedorDePagamentoException("A conta da Rede desta associação ainda não está configurada");

        for (var tentativa = 0; ; tentativa++)
        {
            var token = await ObterTokenAsync(tentativa > 0, ct);
            using var req = new HttpRequestMessage(metodo, _o.BaseUrl.TrimEnd('/') + caminho);
            req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
            req.Headers.Add("Company-number", _o.CompanyNumber);
            if (corpoJson is not null)
            {
                req.Content = new StringContent(corpoJson, Encoding.UTF8);
                // Sem "; charset=utf-8": o simulador da Rede responde 404 (não casa a requisição) quando o Content-Type traz o charset.
                req.Content.Headers.ContentType = new MediaTypeHeaderValue("application/json");
            }

            HttpResponseMessage resposta;
            try { resposta = await fabrica.CreateClient(ClienteHttp).SendAsync(req, ct); }
            catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException && !ct.IsCancellationRequested)
            {
                log.LogWarning(ex, "Falha de rede ao falar com a Rede ({Metodo} {Caminho})", metodo, caminho);
                await DiagnosticoDeConexao.ExecutarAsync(new Uri(_o.BaseUrl), log);
                throw new ProvedorDePagamentoException(FalhaDeRede.Mensagem("Rede", ex), ex);
            }

            if (resposta.StatusCode == HttpStatusCode.Unauthorized && tentativa == 0) { resposta.Dispose(); continue; }   // token vencido: renova e repete uma vez
            if (resposta.IsSuccessStatusCode) return resposta;

            var texto = await resposta.Content.ReadAsStringAsync(ct);
            var status = (int)resposta.StatusCode;
            resposta.Dispose();
            log.LogWarning("A Rede respondeu {Status} em {Metodo} {Caminho}: {Corpo}", status, metodo, caminho, texto.Length > 500 ? texto[..500] : texto);
            throw new ProvedorDePagamentoException(status switch
            {
                400 or 422 => "A Rede recusou os dados do link: " + (MensagemDe(texto) ?? "confira o valor, a validade e as formas de pagamento"),
                401 or 403 => "A Rede recusou as credenciais desta conta",
                404 => "Link não encontrado na Rede",
                _ => "A Rede não conseguiu atender agora. Tente de novo em instantes."
            });
        }
    }

    private async Task<string> ObterTokenAsync(bool renovar, CancellationToken ct)
    {
        var chaveDoToken = $"{_o.TokenUrl}|{_o.ClientId}|{_o.ClientSecret}";
        if (!renovar && Tokens.TryGetValue(chaveDoToken, out var guardado) && DateTime.UtcNow < guardado.VenceEmUtc) return guardado.Token;
        await Trava.WaitAsync(ct);
        try
        {
            if (!renovar && Tokens.TryGetValue(chaveDoToken, out guardado) && DateTime.UtcNow < guardado.VenceEmUtc) return guardado.Token;

            using var req = new HttpRequestMessage(HttpMethod.Post, _o.TokenUrl);
            var basico = Convert.ToBase64String(Encoding.UTF8.GetBytes($"{_o.ClientId}:{_o.ClientSecret}"));
            req.Headers.Authorization = new AuthenticationHeaderValue("Basic", basico);
            req.Content = new FormUrlEncodedContent([new KeyValuePair<string, string>("grant_type", "client_credentials")]);

            HttpResponseMessage resposta;
            try { resposta = await fabrica.CreateClient(ClienteHttp).SendAsync(req, ct); }
            catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException && !ct.IsCancellationRequested)
            {
                log.LogWarning(ex, "Falha de rede ao obter o token da Rede");
                await DiagnosticoDeConexao.ExecutarAsync(new Uri(_o.TokenUrl), log);
                throw new ProvedorDePagamentoException(FalhaDeRede.Mensagem("Rede", ex), ex);
            }
            using (resposta)
            {
                if (!resposta.IsSuccessStatusCode)
                {
                    log.LogWarning("A Rede recusou o pedido de token ({Status})", (int)resposta.StatusCode);
                    throw new ProvedorDePagamentoException("A Rede recusou as credenciais desta conta");
                }
                using var doc = JsonDocument.Parse(await resposta.Content.ReadAsStringAsync(ct));
                var token = Texto(doc.RootElement, "access_token") ?? throw new ProvedorDePagamentoException("A Rede não devolveu o token de acesso");
                var segundos = doc.RootElement.TryGetProperty("expires_in", out var e) && e.TryGetInt32(out var s) ? s : 1440;
                // expires_in da Rede (1440) está em segundos: 24 minutos. Renova com folga de 1 minuto.
                Tokens[chaveDoToken] = (token, DateTime.UtcNow.AddSeconds(Math.Max(60, segundos - 60)));
                return token;
            }
        }
        finally { Trava.Release(); }
    }

    // ---------------------------------------------------------------- JSON

    private static JsonElement? Propriedade(JsonElement e, string nome)
    {
        if (e.ValueKind != JsonValueKind.Object) return null;
        foreach (var p in e.EnumerateObject())
            if (string.Equals(p.Name, nome, StringComparison.OrdinalIgnoreCase)) return p.Value;
        return null;
    }

    private static string? Texto(JsonElement e, string nome) => Propriedade(e, nome) is { ValueKind: JsonValueKind.String } v ? v.GetString() : null;

    private static string? MensagemDe(string json)
    {
        try
        {
            using var doc = JsonDocument.Parse(json);
            return Texto(doc.RootElement, "message") ?? Texto(doc.RootElement, "error");
        }
        catch (JsonException) { return null; }
    }

    private static string Limitar(string texto, int max) => texto.Length <= max ? texto : texto[..max];
}
