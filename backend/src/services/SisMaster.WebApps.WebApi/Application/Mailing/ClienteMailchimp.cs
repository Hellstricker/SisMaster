using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using SisMaster.WebApps.WebApi.Domain.Mailing;

namespace SisMaster.WebApps.WebApi.Application.Mailing;

/// <summary>Conta do Mailchimp de uma associação: a chave de API (já aberta) e o servidor dela (o sufixo da chave, por exemplo "us14").</summary>
public sealed record ContaMailchimp(string Chave, string Servidor)
{
    private static readonly Regex Padrao = new(@"^[0-9a-f]{32}-(?<servidor>[a-z]{2,3}[0-9]{1,2})$", RegexOptions.Compiled | RegexOptions.CultureInvariant | RegexOptions.IgnoreCase);

    /// <summary>Lê a chave no formato do Mailchimp (32 hexadecimais, hífen e o servidor). Nulo se não tiver esse formato.</summary>
    public static ContaMailchimp? DaChave(string? chave)
    {
        var m = Padrao.Match(chave?.Trim() ?? string.Empty);
        return m.Success ? new ContaMailchimp(chave!.Trim(), m.Groups["servidor"].Value.ToLowerInvariant()) : null;
    }
}

public sealed record PublicoMailchimp(string Id, string Nome, int Inscritos);

public sealed record ResultadoDaInscricao(int Novos, int JaExistiam, int Descadastrados, int Recusados, IReadOnlyList<string> ExemplosDeRecusa);

/// <summary>Um destinatário do relatório da campanha, já com a situação em português (ver <see cref="ClienteMailchimp.ClassificarDestinatario"/>).</summary>
/// <param name="DevolvidoEm">Última devolução registrada (UTC), só para quem voltou.</param>
/// <param name="Tentativas">Quantas devoluções o Mailchimp registrou nesta campanha.</param>
/// <param name="NoPublico">Situação atual do endereço no público ("cleaned" = o Mailchimp parou de enviar; "unsubscribed"...). Só para quem voltou; nulo se não deu para ler.</param>
public sealed record DestinatarioDaCampanha(string Email, string Nome, string Situacao, int Aberturas, DateTime? DevolvidoEm = null, int Tentativas = 0, string? NoPublico = null,
    int Cliques = 0, DateTime? PrimeiroClique = null, DateTime? UltimoClique = null, IReadOnlyList<string>? Links = null, bool CliqueSuspeito = false);

/// <summary>Atividade de um endereço na campanha (relatório de atividade do Mailchimp): devoluções e cliques.</summary>
public sealed record AtividadeDoEndereco(int Devolucoes, DateTime? UltimaDevolucao, int Cliques, DateTime? PrimeiroClique, DateTime? UltimoClique, IReadOnlyList<string> Links, bool CliqueSuspeito);

/// <param name="Aberturas">Pessoas que abriram (únicas). Nulo enquanto o relatório do Mailchimp ainda não existe.</param>
/// <param name="Cliques">Pessoas que clicaram (únicas). Nulo enquanto o relatório do Mailchimp ainda não existe.</param>
public sealed record TotaisDaCampanha(string Situacao, int Enviados, double? TaxaDeAbertura, double? TaxaDeCliques, int Descadastros, int? Aberturas = null, int? Cliques = null);

public sealed class ErroDoMailchimp(string mensagem, HttpStatusCode? status = null) : Exception(mensagem)
{
    /// <summary>Código HTTP da resposta do Mailchimp, quando o erro veio dela (404 = o recurso não existe).</summary>
    public HttpStatusCode? Status { get; } = status;
}

/// <summary>
/// Cliente da API de marketing do Mailchimp (v3.0): públicos, contatos em lote, campanhas, teste, disparo e relatório.
/// Autentica com a chave da associação (Basic, qualquer usuário). Os erros do Mailchimp viram <see cref="ErroDoMailchimp"/> com texto em português.
/// </summary>
public sealed class ClienteMailchimp(IHttpClientFactory fabrica, ILogger<ClienteMailchimp> log)
{
    public const string ClienteHttp = "mailchimp";
    public const int TamanhoDoLote = 500;

    /// <summary>Confere a chave e devolve o nome da conta.</summary>
    public async Task<string> NomeDaContaAsync(ContaMailchimp conta, CancellationToken ct)
    {
        using var doc = await ChamarAsync(conta, HttpMethod.Get, "/?fields=account_name", null, ct);
        return Texto(doc.RootElement, "account_name") ?? "Mailchimp";
    }

    public async Task<IReadOnlyList<PublicoMailchimp>> ListarPublicosAsync(ContaMailchimp conta, CancellationToken ct)
    {
        using var doc = await ChamarAsync(conta, HttpMethod.Get, "/lists?count=50&fields=lists.id,lists.name,lists.stats.member_count", null, ct);
        var lista = new List<PublicoMailchimp>();
        if (doc.RootElement.TryGetProperty("lists", out var itens) && itens.ValueKind == JsonValueKind.Array)
            foreach (var p in itens.EnumerateArray())
                lista.Add(new PublicoMailchimp(Texto(p, "id") ?? string.Empty, Texto(p, "name") ?? string.Empty, Inteiro(p, "stats", "member_count")));
        return lista;
    }

    public async Task<PublicoMailchimp> ObterPublicoAsync(ContaMailchimp conta, string idDoPublico, CancellationToken ct)
    {
        using var doc = await ChamarAsync(conta, HttpMethod.Get, $"/lists/{Uri.EscapeDataString(idDoPublico)}?fields=id,name,stats.member_count", null, ct);
        return new PublicoMailchimp(Texto(doc.RootElement, "id") ?? idDoPublico, Texto(doc.RootElement, "name") ?? string.Empty, Inteiro(doc.RootElement, "stats", "member_count"));
    }

    /// <summary>
    /// Inscreve os contatos em lotes de 500. Quem já está no público fica como está; quem se descadastrou, deu bounce ou foi barrado pelo
    /// Mailchimp (estado de conformidade) <b>não é reinscrito</b>: o Mailchimp recusa e a recusa é contada à parte.
    /// </summary>
    public async Task<ResultadoDaInscricao> InscreverAsync(ContaMailchimp conta, string idDoPublico, IReadOnlyList<ContatoDeMailing> contatos, CancellationToken ct)
    {
        int novos = 0, existentes = 0, descadastrados = 0, recusados = 0;
        var exemplos = new List<string>();
        foreach (var lote in contatos.Chunk(TamanhoDoLote))
        {
            var corpo = JsonSerializer.Serialize(new
            {
                members = lote.Select(c => new Dictionary<string, object?>
                {
                    ["email_address"] = c.Email,
                    ["status"] = "subscribed",
                    ["merge_fields"] = c.Nome is null ? new Dictionary<string, string>() : new Dictionary<string, string> { ["FNAME"] = c.Nome },
                }),
                update_existing = false,
            });
            using var doc = await ChamarAsync(conta, HttpMethod.Post, $"/lists/{Uri.EscapeDataString(idDoPublico)}", corpo, ct);
            novos += Inteiro(doc.RootElement, "total_created");
            if (doc.RootElement.TryGetProperty("errors", out var erros) && erros.ValueKind == JsonValueKind.Array)
                foreach (var e in erros.EnumerateArray())
                {
                    var tipo = ClassificarRecusa(Texto(e, "error_code"), Texto(e, "error"));
                    if (tipo == TipoDeRecusa.JaExiste) existentes++;
                    else if (tipo == TipoDeRecusa.Descadastrado) descadastrados++;
                    else
                    {
                        recusados++;
                        if (exemplos.Count < 5) exemplos.Add(Texto(e, "error") ?? "recusado pelo Mailchimp");
                    }
                }
        }
        return new ResultadoDaInscricao(novos, existentes, descadastrados, recusados, exemplos);
    }

    /// <summary>E-mails do público numa situação ("unsubscribed" = descadastrados, "cleaned" = barrados pelo Mailchimp), lendo todas as páginas.</summary>
    public async Task<IReadOnlyList<string>> ListarEmailsPorSituacaoAsync(ContaMailchimp conta, string idDoPublico, string situacao, CancellationToken ct)
    {
        const int PorPagina = 1000, MaximoDePaginas = 20;
        var emails = new List<string>();
        for (var pagina = 0; pagina < MaximoDePaginas; pagina++)
        {
            var caminho = $"/lists/{Uri.EscapeDataString(idDoPublico)}/members?status={Uri.EscapeDataString(situacao)}&count={PorPagina}&offset={pagina * PorPagina}&fields=members.email_address,total_items";
            using var doc = await ChamarAsync(conta, HttpMethod.Get, caminho, null, ct);
            var raiz = doc.RootElement;
            if (raiz.TryGetProperty("members", out var membros) && membros.ValueKind == JsonValueKind.Array)
                foreach (var m in membros.EnumerateArray())
                    if (Texto(m, "email_address") is { Length: > 0 } e) emails.Add(e.ToLowerInvariant());
            if (emails.Count >= Inteiro(raiz, "total_items") || membros.GetArrayLength() < PorPagina) break;
        }
        return emails;
    }

    public const string AbriuOEmail = "AbriuOEmail", NaoAbriu = "NaoAbriu", EnderecoInexistente = "EnderecoInexistente", NaoEntregue = "NaoEntregue", Recusado = "Recusado", Cancelou = "Cancelou";

    /// <summary>Traduz o status do relatório do Mailchimp (sent, hardbounce, softbounce, rejected...) na situação mostrada na tela. Quem cancelou a inscrição aparece como tal, mesmo tendo recebido.</summary>
    public static string ClassificarDestinatario(string? status, int aberturas, bool cancelou)
    {
        if (cancelou) return Cancelou;
        return (status ?? "").ToLowerInvariant() switch
        {
            "sent" => aberturas > 0 ? AbriuOEmail : NaoAbriu,
            // o relatório de envio do Mailchimp usa sent/hard/soft; os nomes longos ficam por compatibilidade
            "hard" or "hardbounce" => EnderecoInexistente,
            "soft" or "softbounce" => NaoEntregue,
            _ => Recusado,
        };
    }

    /// <summary>Todos os endereços a que a campanha foi enviada, com a situação de cada um (relatório "sent-to" + lista de cancelamentos da campanha).</summary>
    public async Task<IReadOnlyList<DestinatarioDaCampanha>> ListarDestinatariosAsync(ContaMailchimp conta, string idDaCampanha, CancellationToken ct, string? idDoPublico = null)
    {
        const int PorPagina = 1000, MaximoDePaginas = 20;
        var id = Uri.EscapeDataString(idDaCampanha);

        var cancelaram = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        for (var pagina = 0; pagina < MaximoDePaginas; pagina++)
        {
            using var doc = await ChamarAsync(conta, HttpMethod.Get, $"/reports/{id}/unsubscribed?count={PorPagina}&offset={pagina * PorPagina}&fields=unsubscribes.email_address,total_items", null, ct);
            var n = 0;
            if (doc.RootElement.TryGetProperty("unsubscribes", out var lista) && lista.ValueKind == JsonValueKind.Array)
                foreach (var u in lista.EnumerateArray()) { n++; if (Texto(u, "email_address") is { Length: > 0 } e) cancelaram.Add(e.Trim()); }
            if (n < PorPagina) break;
        }

        var saida = new List<DestinatarioDaCampanha>();
        for (var pagina = 0; pagina < MaximoDePaginas; pagina++)
        {
            using var doc = await ChamarAsync(conta, HttpMethod.Get, $"/reports/{id}/sent-to?count={PorPagina}&offset={pagina * PorPagina}&fields=sent_to.email_address,sent_to.status,sent_to.open_count,sent_to.merge_fields,total_items", null, ct);
            var n = 0;
            if (doc.RootElement.TryGetProperty("sent_to", out var lista) && lista.ValueKind == JsonValueKind.Array)
                foreach (var d in lista.EnumerateArray())
                {
                    n++;
                    var email = Texto(d, "email_address")?.Trim();
                    if (string.IsNullOrEmpty(email)) continue;
                    var nome = d.TryGetProperty("merge_fields", out var mf) && mf.ValueKind == JsonValueKind.Object ? Texto(mf, "FNAME") ?? "" : "";
                    var aberturas = Inteiro(d, "open_count");
                    saida.Add(new DestinatarioDaCampanha(email.ToLowerInvariant(), nome.Trim(), ClassificarDestinatario(Texto(d, "status"), aberturas, cancelaram.Contains(email)), aberturas));
                }
            if (n < PorPagina) break;
        }

        // atividade da campanha (devoluções e cliques) e, para quem voltou, se o Mailchimp já parou de tentar (limpo no público).
        // São extras: se o Mailchimp falhar aqui, a lista continua valendo só com a situação.
        IReadOnlyDictionary<string, AtividadeDoEndereco> atividade = new Dictionary<string, AtividadeDoEndereco>();
        try { atividade = await ListarAtividadeAsync(conta, idDaCampanha, ct); } catch (ErroDoMailchimp) { }
        HashSet<string>? limpos = null, sairam = null;
        if (idDoPublico is not null && saida.Any(d => d.Situacao is EnderecoInexistente or NaoEntregue))
        {
            try { limpos = (await ListarEmailsPorSituacaoAsync(conta, idDoPublico, "cleaned", ct)).ToHashSet(); } catch (ErroDoMailchimp) { }
            try { sairam = (await ListarEmailsPorSituacaoAsync(conta, idDoPublico, "unsubscribed", ct)).ToHashSet(); } catch (ErroDoMailchimp) { }
        }
        for (var i = 0; i < saida.Count; i++)
        {
            var d = saida[i];
            atividade.TryGetValue(d.Email, out var a);
            var voltou = d.Situacao is EnderecoInexistente or NaoEntregue;
            string? noPublico = null;
            if (voltou && (limpos is not null || sairam is not null))
                noPublico = limpos?.Contains(d.Email) == true ? "cleaned" : sairam?.Contains(d.Email) == true ? "unsubscribed" : "subscribed";
            saida[i] = d with
            {
                DevolvidoEm = voltou ? a?.UltimaDevolucao : null, Tentativas = voltou ? a?.Devolucoes ?? 0 : 0, NoPublico = noPublico,
                Cliques = a?.Cliques ?? 0, PrimeiroClique = a?.PrimeiroClique, UltimoClique = a?.UltimoClique,
                Links = a?.Links ?? [], CliqueSuspeito = a?.CliqueSuspeito ?? false,
            };
        }
        return saida;
    }

    /// <summary>
    /// Atividade por endereço na campanha (relatório de atividade do Mailchimp): devoluções, cliques (com os links) e a primeira abertura.
    /// Os cliques automáticos que o próprio Mailchimp identifica são filtrados (<c>filter_bots</c>). Chave em minúsculas.
    /// </summary>
    public async Task<IReadOnlyDictionary<string, AtividadeDoEndereco>> ListarAtividadeAsync(ContaMailchimp conta, string idDaCampanha, CancellationToken ct)
    {
        const int PorPagina = 1000, MaximoDePaginas = 20;
        var id = Uri.EscapeDataString(idDaCampanha);
        var mapa = new Dictionary<string, AtividadeDoEndereco>();
        for (var pagina = 0; pagina < MaximoDePaginas; pagina++)
        {
            using var doc = await ChamarAsync(conta, HttpMethod.Get, $"/reports/{id}/email-activity?count={PorPagina}&offset={pagina * PorPagina}&filter_bots=true&fields=emails.email_address,emails.activity.action,emails.activity.timestamp,emails.activity.url,total_items", null, ct);
            var n = 0;
            if (doc.RootElement.TryGetProperty("emails", out var lista) && lista.ValueKind == JsonValueKind.Array)
                foreach (var e in lista.EnumerateArray())
                {
                    n++;
                    var email = Texto(e, "email_address")?.Trim().ToLowerInvariant();
                    if (string.IsNullOrEmpty(email) || !e.TryGetProperty("activity", out var atividades) || atividades.ValueKind != JsonValueKind.Array) continue;
                    var devolucoes = 0; DateTime? ultimaDevolucao = null, primeiraAbertura = null;
                    var cliques = new List<(DateTime Quando, string? Link)>();
                    foreach (var a in atividades.EnumerateArray())
                    {
                        var acao = Texto(a, "action")?.ToLowerInvariant();
                        DateTime? quando = DateTimeOffset.TryParse(Texto(a, "timestamp"), System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.AssumeUniversal, out var q) ? q.UtcDateTime : null;
                        if (acao == "bounce") { devolucoes++; if (quando is not null && (ultimaDevolucao is null || quando > ultimaDevolucao)) ultimaDevolucao = quando; }
                        else if (acao == "open") { if (quando is not null && (primeiraAbertura is null || quando < primeiraAbertura)) primeiraAbertura = quando; }
                        else if (acao == "click" && quando is not null) cliques.Add((quando.Value, Texto(a, "url")));
                    }
                    if (devolucoes == 0 && cliques.Count == 0) continue;
                    mapa[email] = ResumirAtividade(devolucoes, ultimaDevolucao, primeiraAbertura, cliques);
                }
            if (n < PorPagina) break;
        }
        return mapa;
    }

    /// <summary>
    /// Resume os cliques. Suspeito de clique automático (programa do provedor que abre todos os links para verificar a mensagem): o primeiro clique veio
    /// até 5 segundos depois da primeira abertura, ou dois ou mais links diferentes foram clicados dentro de 3 segundos.
    /// </summary>
    public static AtividadeDoEndereco ResumirAtividade(int devolucoes, DateTime? ultimaDevolucao, DateTime? primeiraAbertura, IReadOnlyList<(DateTime Quando, string? Link)> cliques)
    {
        if (cliques.Count == 0) return new AtividadeDoEndereco(devolucoes, ultimaDevolucao, 0, null, null, [], false);
        var ordenados = cliques.OrderBy(c => c.Quando).ToList();
        var primeiro = ordenados[0].Quando;
        var links = ordenados.Select(c => c.Link).Where(l => !string.IsNullOrWhiteSpace(l)).Select(l => l!.Trim()).Distinct().ToList();
        var logoAposAbrir = primeiraAbertura is not null && primeiro >= primeiraAbertura && (primeiro - primeiraAbertura.Value).TotalSeconds <= 5;
        var varridura = ordenados.Where(c => (c.Quando - primeiro).TotalSeconds <= 3).Select(c => c.Link).Distinct().Count() >= 2;
        return new AtividadeDoEndereco(devolucoes, ultimaDevolucao, ordenados.Count, primeiro, ordenados[^1].Quando, links, logoAposAbrir || varridura);
    }

    /// <summary>Situação do contato no público ("subscribed", "unsubscribed", "cleaned"...). Nulo quando o Mailchimp não o conhece.</summary>
    public async Task<string?> SituacaoDoContatoAsync(ContaMailchimp conta, string idDoPublico, string email, CancellationToken ct)
    {
        var hash = Convert.ToHexString(System.Security.Cryptography.MD5.HashData(Encoding.UTF8.GetBytes(email.Trim().ToLowerInvariant()))).ToLowerInvariant();
        try
        {
            using var doc = await ChamarAsync(conta, HttpMethod.Get, $"/lists/{Uri.EscapeDataString(idDoPublico)}/members/{hash}?fields=status", null, ct);
            return Texto(doc.RootElement, "status");
        }
        catch (ErroDoMailchimp ex) when (ex.Status == HttpStatusCode.NotFound) { return null; }
    }

    public enum TipoDeRecusa { JaExiste, Descadastrado, Outra }

    /// <summary>Separa as recusas do lote pelo código e pelo texto que o Mailchimp devolve (em inglês).</summary>
    public static TipoDeRecusa ClassificarRecusa(string? codigo, string? mensagem)
    {
        var m = (mensagem ?? string.Empty).ToLowerInvariant();
        if (m.Contains("compliance state") || m.Contains("unsubscribed") || m.Contains("cleaned") || m.Contains("forgotten")) return TipoDeRecusa.Descadastrado;
        if (string.Equals(codigo, "ERROR_CONTACT_EXISTS", StringComparison.OrdinalIgnoreCase) || m.Contains("already a list member")) return TipoDeRecusa.JaExiste;
        return TipoDeRecusa.Outra;
    }

    public async Task<string> CriarCampanhaAsync(ContaMailchimp conta, string idDoPublico, string assunto, string titulo, string nomeDoRemetente, string emailDeResposta, CancellationToken ct)
    {
        var corpo = JsonSerializer.Serialize(new
        {
            type = "regular",
            recipients = new { list_id = idDoPublico },
            settings = new { subject_line = assunto, title = titulo, from_name = nomeDoRemetente, reply_to = emailDeResposta },
        });
        using var doc = await ChamarAsync(conta, HttpMethod.Post, "/campaigns", corpo, ct);
        return Texto(doc.RootElement, "id") ?? throw new ErroDoMailchimp("O Mailchimp não devolveu o identificador da campanha");
    }

    public async Task AtualizarCampanhaAsync(ContaMailchimp conta, string idDaCampanha, string assunto, string titulo, string nomeDoRemetente, string emailDeResposta, CancellationToken ct)
    {
        var corpo = JsonSerializer.Serialize(new { settings = new { subject_line = assunto, title = titulo, from_name = nomeDoRemetente, reply_to = emailDeResposta } });
        using var _ = await ChamarAsync(conta, new HttpMethod("PATCH"), $"/campaigns/{Uri.EscapeDataString(idDaCampanha)}", corpo, ct);
    }

    public async Task DefinirConteudoAsync(ContaMailchimp conta, string idDaCampanha, string html, CancellationToken ct)
    {
        using var _ = await ChamarAsync(conta, HttpMethod.Put, $"/campaigns/{Uri.EscapeDataString(idDaCampanha)}/content", JsonSerializer.Serialize(new { html }), ct);
    }

    public async Task EnviarTesteAsync(ContaMailchimp conta, string idDaCampanha, string email, CancellationToken ct)
    {
        var corpo = JsonSerializer.Serialize(new { test_emails = new[] { email }, send_type = "html" });
        using var _ = await ChamarAsync(conta, HttpMethod.Post, $"/campaigns/{Uri.EscapeDataString(idDaCampanha)}/actions/test", corpo, ct);
    }

    public async Task DispararAsync(ContaMailchimp conta, string idDaCampanha, CancellationToken ct)
    {
        using var _ = await ChamarAsync(conta, HttpMethod.Post, $"/campaigns/{Uri.EscapeDataString(idDaCampanha)}/actions/send", null, ct);
    }

    /// <summary>Situação e totais da campanha, lidos do Mailchimp. Nulo quando o Mailchimp não responde (a tela mostra "—").</summary>
    public async Task<TotaisDaCampanha?> ObterTotaisAsync(ContaMailchimp conta, string idDaCampanha, CancellationToken ct)
    {
        try
        {
            var id = Uri.EscapeDataString(idDaCampanha);
            using var campanha = await ChamarAsync(conta, HttpMethod.Get, $"/campaigns/{id}?fields=status,emails_sent,report_summary.open_rate,report_summary.click_rate", null, ct);
            var raiz = campanha.RootElement;
            var situacao = Texto(raiz, "status") ?? "save";
            var descadastros = 0;
            int? aberturas = null, cliques = null;
            if (situacao is "sent" or "sending")
            {
                try
                {
                    using var relatorio = await ChamarAsync(conta, HttpMethod.Get, $"/reports/{id}?fields=unsubscribed,opens.unique_opens,clicks.unique_subscriber_clicks", null, ct);
                    descadastros = Inteiro(relatorio.RootElement, "unsubscribed");
                    aberturas = InteiroOuNulo(relatorio.RootElement, "opens", "unique_opens");
                    cliques = InteiroOuNulo(relatorio.RootElement, "clicks", "unique_subscriber_clicks");
                }
                catch (ErroDoMailchimp) { /* o relatório aparece depois do envio; sem ele, fica zero */ }
            }
            return new TotaisDaCampanha(situacao, Inteiro(raiz, "emails_sent"), Decimal(raiz, "report_summary", "open_rate"), Decimal(raiz, "report_summary", "click_rate"), descadastros, aberturas, cliques);
        }
        catch (ErroDoMailchimp ex)
        {
            log.LogWarning("Mailchimp: não foi possível ler os totais da campanha {Campanha}: {Erro}", idDaCampanha, ex.Message);
            return null;
        }
    }

    // ---- infraestrutura ----

    private async Task<JsonDocument> ChamarAsync(ContaMailchimp conta, HttpMethod metodo, string caminho, string? corpoJson, CancellationToken ct)
    {
        using var requisicao = new HttpRequestMessage(metodo, $"https://{conta.Servidor}.api.mailchimp.com/3.0{caminho}");
        requisicao.Headers.Authorization = new AuthenticationHeaderValue("Basic", Convert.ToBase64String(Encoding.UTF8.GetBytes("sismaster:" + conta.Chave)));
        requisicao.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
        if (corpoJson is not null) requisicao.Content = new StringContent(corpoJson, Encoding.UTF8, "application/json");

        HttpResponseMessage resposta;
        try { resposta = await fabrica.CreateClient(ClienteHttp).SendAsync(requisicao, ct); }
        catch (HttpRequestException ex)
        {
            log.LogWarning(ex, "Mailchimp: falha de conexão em {Caminho}", caminho);
            throw new ErroDoMailchimp("Não foi possível falar com o Mailchimp. Tente de novo em instantes.");
        }
        catch (TaskCanceledException) when (!ct.IsCancellationRequested)
        {
            throw new ErroDoMailchimp("O Mailchimp demorou demais para responder. Tente de novo em instantes.");
        }

        using (resposta)
        {
            var texto = await resposta.Content.ReadAsStringAsync(ct);
            if (!resposta.IsSuccessStatusCode)
            {
                log.LogWarning("Mailchimp: {Metodo} {Caminho} respondeu {Status}", metodo, caminho.Split('?')[0], (int)resposta.StatusCode);
                throw new ErroDoMailchimp(MensagemDeErro(resposta.StatusCode, texto), resposta.StatusCode);
            }
            return JsonDocument.Parse(string.IsNullOrWhiteSpace(texto) ? "{}" : texto);
        }
    }

    public static string MensagemDeErro(HttpStatusCode status, string corpo)
    {
        if (status == HttpStatusCode.Unauthorized) return "O Mailchimp recusou a chave de API. Confira a chave ou gere outra em Mailchimp › Extras › Chaves de API.";
        if (status == HttpStatusCode.Forbidden) return "O Mailchimp negou o acesso a esta conta (chave revogada, conta suspensa ou sem permissão).";
        if (status == HttpStatusCode.TooManyRequests) return "O Mailchimp pediu para esperar um pouco. Tente de novo em instantes.";
        string? detalhe = null;
        try
        {
            using var doc = JsonDocument.Parse(corpo);
            detalhe = Texto(doc.RootElement, "detail");
            if (doc.RootElement.TryGetProperty("errors", out var e) && e.ValueKind == JsonValueKind.Array && e.GetArrayLength() > 0)
            {
                var primeiro = e[0];
                var campo = Texto(primeiro, "field");
                var msg = Texto(primeiro, "message");
                if (msg is not null) detalhe = campo is null ? msg : $"{campo}: {msg}";
            }
        }
        catch (JsonException) { /* corpo que não é JSON: segue sem detalhe */ }
        detalhe = detalhe is { Length: > 300 } ? detalhe[..300] + "…" : detalhe;
        if (detalhe is not null && EhErroDeLimite(detalhe))
            return $"O limite do plano do Mailchimp foi atingido (no plano grátis: 250 contatos, 500 e-mails por mês e 250 por dia). Mensagem do Mailchimp: {detalhe}";
        return detalhe is null ? $"O Mailchimp recusou o pedido (código {(int)status})." : $"O Mailchimp recusou o pedido: {detalhe}";
    }

    /// <summary>O Mailchimp não documenta um código para estourar o plano: reconhece pelo texto da mensagem (limite, cota ou excedido).</summary>
    private static bool EhErroDeLimite(string detalhe)
    {
        var t = detalhe.ToLowerInvariant();
        return t.Contains("limit") || t.Contains("quota") || t.Contains("exceed") || t.Contains("upgrade");
    }

    private static string? Texto(JsonElement e, string nome) =>
        e.ValueKind == JsonValueKind.Object && e.TryGetProperty(nome, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;

    private static int Inteiro(JsonElement e, params string[] caminho)
    {
        foreach (var parte in caminho)
        {
            if (e.ValueKind != JsonValueKind.Object || !e.TryGetProperty(parte, out e)) return 0;
        }
        return e.ValueKind == JsonValueKind.Number && e.TryGetInt32(out var n) ? n : 0;
    }

    private static int? InteiroOuNulo(JsonElement e, params string[] caminho)
    {
        foreach (var parte in caminho)
        {
            if (e.ValueKind != JsonValueKind.Object || !e.TryGetProperty(parte, out e)) return null;
        }
        return e.ValueKind == JsonValueKind.Number && e.TryGetInt32(out var n) ? n : null;
    }

    private static double? Decimal(JsonElement e, params string[] caminho)
    {
        foreach (var parte in caminho)
        {
            if (e.ValueKind != JsonValueKind.Object || !e.TryGetProperty(parte, out e)) return null;
        }
        return e.ValueKind == JsonValueKind.Number ? e.GetDouble() : null;
    }
}
