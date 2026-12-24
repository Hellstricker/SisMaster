using Microsoft.EntityFrameworkCore;
using SisMaster.Core.DomainObjects;
using SisMaster.WebApps.WebApi.Application.Mailing;
using SisMaster.WebApps.WebApi.Application.Services;
using SisMaster.WebApps.WebApi.Data;
using SisMaster.WebApps.WebApi.Domain;
using SisMaster.WebApps.WebApi.Domain.Auditoria;
using SisMaster.WebApps.WebApi.Domain.Pagamentos;

namespace SisMaster.WebApps.WebApi.Application.Pagamentos;

/// <param name="Producao">Falso = simulador do provedor. Verdadeiro = produção (dinheiro de verdade). Cada ambiente tem as próprias chaves.</param>
/// <remarks>Campo vazio de segredo = manter o que já está guardado naquele ambiente. O que não é do provedor escolhido é ignorado.</remarks>
public sealed record DadosDaConta(bool Producao, string? ClientId, string? ClientSecret, string? Pv, string? ChaveSecreta, string? DescritorNaFatura, string? ChaveDeApi = null);

public sealed record ResultadoDoTeste(bool Ok, string? Erro, bool Producao);

public sealed record ResultadoDaTroca(int LinksCancelados, int LinksQueNaoCancelaram);

/// <summary>O que a diretoria cola no painel da Asaas para os avisos chegarem: o endereço e o token (segredo).</summary>
public sealed record DadosDoWebhook(string Url, string Token);

/// <summary>
/// A tela "Pagamentos" da associação: guarda a conta dela em cada provedor e em cada ambiente (simulador e produção, com chaves separadas,
/// criptografadas), testa a conexão e escolhe qual provedor e ambiente geram os novos links. Trocar o que está em uso nunca apaga as contas,
/// porque os links abertos continuam sendo consultados com as chaves do provedor e do ambiente em que nasceram; a diretoria decide se esses
/// links vencem sozinhos ou são cancelados na troca.
/// </summary>
public sealed class PagamentosDaAssociacaoServico(CampeonatoDbContext db, ProvedoresDePagamento provedores, ProtetorDeSegredos protetor,
    CobrancasOnlineServico cobrancas, IAuditoria auditoria, IConfiguration config)
{
    private static readonly Dictionary<string, string> Rotulos = new()
    {
        [ProvedoresDePagamento.Rede] = "Rede (Itaú)", [ProvedoresDePagamento.Stone] = "Stone (Pagar.me)", [ProvedoresDePagamento.Asaas] = "Asaas"
    };

    /// <summary>"••••" e os 4 últimos caracteres: o bastante para a diretoria reconhecer a chave, sem mostrar o segredo.</summary>
    public static string? Dica(string? segredo) =>
        string.IsNullOrWhiteSpace(segredo) ? null : segredo.Length > 8 ? "••••" + segredo[^4..] : "••••";

    private static string NomeDoAmbiente(bool producao) => producao ? "produção" : "simulador";

    // ------------------------------------------------------------------ situação

    public async Task<object> SituacaoAsync(Guid associacaoId, CancellationToken ct)
    {
        var assoc = await db.Associacoes.AsNoTracking().Where(a => a.Id == associacaoId)
            .Select(a => new { a.PagamentoOnlineProvedor, a.PagamentoOnlineProducao }).FirstOrDefaultAsync(ct);
        var emUso = await provedores.AtivoAsync(associacaoId, ct);
        var contas = await db.ContasDePagamento.AsNoTracking().Where(c => c.AssociacaoId == associacaoId).ToListAsync(ct);
        var hoje = RelogioLocal.Hoje;
        var abertos = await db.CobrancasOnline.AsNoTracking()
            .Where(c => c.AssociacaoId == associacaoId && c.Status == StatusDaCobranca.Criada && c.ExpiraEm >= hoje)
            .GroupBy(c => new { c.Provedor, c.Producao }).Select(g => new { g.Key.Provedor, g.Key.Producao, Quantos = g.Count(), Ultimo = g.Max(c => c.ExpiraEm) }).ToListAsync(ct);

        var lista = ProvedoresDePagamento.Disponiveis.Select(nome => new
        {
            Provedor = nome,
            Rotulo = Rotulos[nome],
            Ambientes = new[] { false, true }.Select(producao =>
            {
                var conta = contas.FirstOrDefault(c => c.Provedor == nome && c.Producao == producao);
                var aberto = abertos.FirstOrDefault(a => a.Provedor == nome && a.Producao == producao);
                string? clientId = null, secret = null, pv = null, chave = null, descritor = null, chaveDeApi = null;
                var ilegivel = false;
                if (conta is not null)
                {
                    try
                    {
                        var json = protetor.Revelar(conta.CredenciaisProtegidas, ProvedoresDePagamento.Contexto(associacaoId, nome));
                        if (nome == ProvedoresDePagamento.Rede) { var c = ProvedoresDePagamento.LerDaRede(json); clientId = Dica(c?.ClientId); secret = Dica(c?.ClientSecret); pv = c?.Pv; }
                        else if (nome == ProvedoresDePagamento.Stone) { var c = ProvedoresDePagamento.LerDaStone(json); chave = Dica(c?.ChaveSecreta); descritor = c?.DescritorNaFatura; }
                        else { var c = ProvedoresDePagamento.LerDaAsaas(json); chaveDeApi = Dica(c?.ChaveDeApi); }
                    }
                    catch (DomainException) { ilegivel = true; }   // a chave de proteção do servidor mudou: as credenciais precisam ser digitadas de novo
                }
                return new
                {
                    Producao = producao,
                    Salvo = conta is not null,
                    Ilegivel = ilegivel,
                    TesteEm = conta?.UltimoTesteEm,
                    TesteOk = conta?.UltimoTesteOk,
                    TesteErro = conta?.UltimoTesteErro,
                    ClientId = clientId, ClientSecret = secret, Pv = pv, ChaveSecreta = chave, DescritorNaFatura = descritor, ChaveDeApi = chaveDeApi,
                    LinksAbertos = aberto?.Quantos ?? 0,
                    UltimoVencimento = aberto?.Ultimo.ToString("yyyy-MM-dd")
                };
            }).ToList()
        }).ToList();

        return new
        {
            ProtecaoDisponivel = protetor.Disponivel,
            AmbienteDeTestes = provedores.FalsoDoAmbiente,
            ProvedorEscolhido = assoc?.PagamentoOnlineProvedor,
            ProducaoEscolhida = assoc?.PagamentoOnlineProducao ?? false,
            ProvedorEmUso = emUso?.Nome,
            ProducaoEmUso = emUso?.Producao ?? false,
            Provedores = lista
        };
    }

    // ------------------------------------------------------------------ credenciais

    public async Task SalvarContaAsync(Guid associacaoId, string provedor, DadosDaConta d, CancellationToken ct)
    {
        var nome = ProvedoresDePagamento.NomeCanonico(provedor) ?? throw new DomainException("Provedor de pagamento desconhecido");
        var contexto = ProvedoresDePagamento.Contexto(associacaoId, nome);
        var atual = await db.ContasDePagamento.FirstOrDefaultAsync(c => c.AssociacaoId == associacaoId && c.Provedor == nome && c.Producao == d.Producao, ct);

        string json;
        if (nome == ProvedoresDePagamento.Rede)
        {
            var antes = atual is null ? null : ProvedoresDePagamento.LerDaRede(protetor.Revelar(atual.CredenciaisProtegidas, contexto));
            var c = new CredenciaisDaRede(
                Escolher(d.ClientId, antes?.ClientId, "Informe o Client ID da Rede"),
                Escolher(d.ClientSecret, antes?.ClientSecret, "Informe o Client secret da Rede"),
                Escolher(d.Pv, antes?.Pv, "Informe o PV (número de filiação) da Rede"));
            json = ProvedoresDePagamento.Serializar(c);
        }
        else if (nome == ProvedoresDePagamento.Asaas)
        {
            var antes = atual is null ? null : ProvedoresDePagamento.LerDaAsaas(protetor.Revelar(atual.CredenciaisProtegidas, contexto));
            var chave = Escolher(d.ChaveDeApi, antes?.ChaveDeApi, "Informe a chave de API da Asaas");
            if (!chave.StartsWith("$aact_", StringComparison.Ordinal)) throw new DomainException("A chave de API da Asaas começa com “$aact_”. Confira se copiou a chave inteira");
            var ehDeSandbox = chave.StartsWith("$aact_hmlg_", StringComparison.Ordinal);
            if (d.Producao && ehDeSandbox) throw new DomainException("Esta é uma chave do sandbox ($aact_hmlg_…). Informe a chave de produção, ou salve-a no bloco Simulador");
            if (!d.Producao && !ehDeSandbox) throw new DomainException("Esta é uma chave de produção. Salve-a no bloco Produção, ou informe a chave do sandbox ($aact_hmlg_…)");
            // O token do webhook nasce com a conta e só muda se a diretoria pedir outro: trocar a chave de API não quebra os avisos já configurados na Asaas.
            json = ProvedoresDePagamento.Serializar(new CredenciaisDaAsaas(chave, antes?.TokenDoWebhook ?? WebhookDaAsaasServico.GerarToken()));
        }
        else
        {
            var antes = atual is null ? null : ProvedoresDePagamento.LerDaStone(protetor.Revelar(atual.CredenciaisProtegidas, contexto));
            var chave = Escolher(d.ChaveSecreta, antes?.ChaveSecreta, "Informe a chave secreta da Stone");
            var ehDeTeste = chave.StartsWith("sk_test_", StringComparison.Ordinal);
            if (!chave.StartsWith("sk_", StringComparison.Ordinal)) throw new DomainException("A chave secreta da Stone começa com “sk_”. Confira se não copiou a chave pública (pk_)");
            if (d.Producao && ehDeTeste) throw new DomainException("Esta é uma chave de teste (sk_test_…). Informe a chave de produção, ou salve-a no bloco Simulador");
            if (!d.Producao && !ehDeTeste) throw new DomainException("Esta é uma chave de produção. Salve-a no bloco Produção, ou informe a chave de teste (sk_test_…)");
            var descritor = string.IsNullOrWhiteSpace(d.DescritorNaFatura) ? null : d.DescritorNaFatura.Trim();
            if (descritor is { Length: > 13 }) throw new DomainException("O texto na fatura do cartão tem no máximo 13 caracteres");
            json = ProvedoresDePagamento.Serializar(new CredenciaisDaStone(chave, descritor));
        }

        var protegido = protetor.Proteger(json, contexto);
        var agora = Relogio.UtcAgora;
        if (atual is null) db.ContasDePagamento.Add(atual = new ContaDePagamento(associacaoId, nome, protegido, d.Producao, agora));
        else atual.Definir(protegido, d.Producao, agora);

        auditoria.Registrar("PagamentoConfigurado", "ContaDePagamento", atual.Id, $"Conta da {nome} salva ({NomeDoAmbiente(d.Producao)})");
        await db.Commit();
    }

    private static string Escolher(string? novo, string? guardado, string erro)
    {
        var v = string.IsNullOrWhiteSpace(novo) ? guardado : novo.Trim();
        return string.IsNullOrWhiteSpace(v) ? throw new DomainException(erro) : v;
    }

    /// <summary>
    /// O endereço e o token que a diretoria cola em Integrações &gt; Webhooks no painel da Asaas (cobranças, evento de pagamento e estorno). O token é segredo:
    /// só sai por aqui, sob demanda, e cada consulta fica na auditoria.
    /// </summary>
    public async Task<DadosDoWebhook> DadosDoWebhookAsync(Guid associacaoId, bool producao, CancellationToken ct)
    {
        var conta = await db.ContasDePagamento.AsNoTracking().FirstOrDefaultAsync(c => c.AssociacaoId == associacaoId && c.Provedor == ProvedoresDePagamento.Asaas && c.Producao == producao, ct)
            ?? throw new DomainException($"Salve a chave de API da Asaas ({NomeDoAmbiente(producao)}) antes de configurar os avisos");
        var token = ProvedoresDePagamento.LerDaAsaas(protetor.Revelar(conta.CredenciaisProtegidas, ProvedoresDePagamento.Contexto(associacaoId, ProvedoresDePagamento.Asaas)))?.TokenDoWebhook;
        if (string.IsNullOrWhiteSpace(token)) throw new DomainException("Salve a chave de API da Asaas de novo para gerar o token dos avisos");

        auditoria.Registrar("PagamentoWebhookConsultado", "ContaDePagamento", conta.Id, $"Endereço e token do webhook da Asaas ({NomeDoAmbiente(producao)}) consultados");
        await db.Commit();
        var site = (config["App:UrlPublica"] ?? "http://localhost:3000").TrimEnd('/');
        return new DadosDoWebhook($"{site}/api/webhooks/asaas/{associacaoId}", token);
    }

    public async Task<ResultadoDoTeste> TestarAsync(Guid associacaoId, string provedor, bool producao, CancellationToken ct)
    {
        var nome = ProvedoresDePagamento.NomeCanonico(provedor) ?? throw new DomainException("Provedor de pagamento desconhecido");
        var conta = await db.ContasDePagamento.FirstOrDefaultAsync(c => c.AssociacaoId == associacaoId && c.Provedor == nome && c.Producao == producao, ct)
            ?? throw new DomainException($"Salve as credenciais da {nome} ({NomeDoAmbiente(producao)}) antes de testar");

        bool ok; string? erro = null;
        try
        {
            var p = provedores.Montar(nome, protetor.Revelar(conta.CredenciaisProtegidas, ProvedoresDePagamento.Contexto(associacaoId, nome)), conta.Producao, associacaoId);
            await p.TestarConexaoAsync(ct);
            ok = true;
        }
        catch (Exception ex) when (ex is ProvedorDePagamentoException or DomainException) { ok = false; erro = ex.Message; }

        conta.RegistrarTeste(ok, erro, Relogio.UtcAgora);
        await db.Commit();
        return new ResultadoDoTeste(ok, erro, conta.Producao);
    }

    // ------------------------------------------------------------------ provedor e ambiente em uso

    /// <param name="provedor">Nulo ou vazio = nenhum: ninguém mais gera link até a associação escolher outro.</param>
    /// <param name="producao">O ambiente do provedor: falso = simulador, verdadeiro = produção (links que cobram de verdade).</param>
    /// <param name="cancelarLinksAbertos">Cancela, no provedor e ambiente antigos, os links que ainda esperam pagamento. Falso: eles vencem sozinhos e seguem sendo acompanhados.</param>
    public async Task<ResultadoDaTroca> DefinirEmUsoAsync(Guid associacaoId, string? provedor, bool producao, bool cancelarLinksAbertos, string? usuario, CancellationToken ct)
    {
        var a = await db.Associacoes.FirstOrDefaultAsync(x => x.Id == associacaoId, ct) ?? throw new DomainException("Associação não encontrada");
        string? novo = null;
        if (!string.IsNullOrWhiteSpace(provedor))
        {
            if (provedores.FalsoDoAmbiente && string.Equals(provedor.Trim(), ProvedoresDePagamento.Falso, StringComparison.OrdinalIgnoreCase))
            {
                novo = ProvedoresDePagamento.Falso;   // links de mentira: só em dev e teste, e a tela não oferece
                producao = false;
            }
            else
            {
                novo = ProvedoresDePagamento.NomeCanonico(provedor) ?? throw new DomainException("Provedor de pagamento desconhecido");
                if (!await db.ContasDePagamento.AnyAsync(c => c.AssociacaoId == associacaoId && c.Provedor == novo && c.Producao == producao, ct))
                    throw new DomainException($"Salve as credenciais da {novo} ({NomeDoAmbiente(producao)}) antes de usá-la");
            }
        }
        else producao = false;

        var anterior = a.PagamentoOnlineProvedor;
        var producaoAnterior = a.PagamentoOnlineProducao;
        if (anterior == novo && producaoAnterior == producao) return new ResultadoDaTroca(0, 0);

        var (cancelados, falhas) = cancelarLinksAbertos && anterior is not null
            ? await CancelarAbertosAsync(associacaoId, anterior, producaoAnterior, usuario ?? "troca de provedor", ct)
            : (0, 0);

        a.DefinirProvedorDePagamento(novo, producao);
        auditoria.Registrar("PagamentoProvedorTrocado", "Associacao", a.Id,
            $"Pagamento online: {Descrever(anterior, producaoAnterior)} → {Descrever(novo, producao)}" + (cancelarLinksAbertos ? $" ({cancelados} link(s) cancelado(s)" + (falhas > 0 ? $", {falhas} não cancelaram)" : ")") : ""));
        await db.Commit();
        return new ResultadoDaTroca(cancelados, falhas);
    }

    /// <summary>Cancela os links abertos de um provedor e ambiente (por exemplo, os do ambiente que a associação deixou de usar).</summary>
    public async Task<ResultadoDaTroca> CancelarLinksAbertosAsync(Guid associacaoId, string provedor, bool producao, string? usuario, CancellationToken ct)
    {
        var nome = ProvedoresDePagamento.NomeCanonico(provedor) ?? throw new DomainException("Provedor de pagamento desconhecido");
        var (cancelados, falhas) = await CancelarAbertosAsync(associacaoId, nome, producao, usuario ?? "diretoria", ct);
        auditoria.Registrar("PagamentoLinksCancelados", "Associacao", associacaoId,
            $"Links abertos da {nome} ({NomeDoAmbiente(producao)}): {cancelados} cancelado(s)" + (falhas > 0 ? $", {falhas} não cancelaram" : ""));
        await db.Commit();
        return new ResultadoDaTroca(cancelados, falhas);
    }

    private async Task<(int Cancelados, int Falhas)> CancelarAbertosAsync(Guid associacaoId, string provedor, bool producao, string usuario, CancellationToken ct)
    {
        var hoje = RelogioLocal.Hoje;
        var ids = await db.CobrancasOnline.AsNoTracking()
            .Where(c => c.AssociacaoId == associacaoId && c.Provedor == provedor && c.Producao == producao && c.Status == StatusDaCobranca.Criada && c.ExpiraEm >= hoje)
            .Select(c => c.Id).ToListAsync(ct);
        int cancelados = 0, falhas = 0;
        foreach (var id in ids)
        {
            try { await cobrancas.CancelarAsync(id, usuario, ct); cancelados++; }
            catch (DomainException) { falhas++; }
        }
        return (cancelados, falhas);
    }

    private static string Descrever(string? provedor, bool producao) => provedor is null ? "nenhum" : $"{provedor} ({NomeDoAmbiente(producao)})";
}
