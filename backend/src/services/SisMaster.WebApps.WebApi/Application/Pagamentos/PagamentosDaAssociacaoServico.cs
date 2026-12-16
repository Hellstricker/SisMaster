using Microsoft.EntityFrameworkCore;
using SisMaster.Core.DomainObjects;
using SisMaster.WebApps.WebApi.Application.Mailing;
using SisMaster.WebApps.WebApi.Application.Services;
using SisMaster.WebApps.WebApi.Data;
using SisMaster.WebApps.WebApi.Domain;
using SisMaster.WebApps.WebApi.Domain.Auditoria;
using SisMaster.WebApps.WebApi.Domain.Pagamentos;

namespace SisMaster.WebApps.WebApi.Application.Pagamentos;

/// <param name="Producao">Falso = simulador do provedor. Verdadeiro = produção (dinheiro de verdade).</param>
/// <remarks>Campo vazio de segredo = manter o que já está guardado. O que não é do provedor escolhido é ignorado.</remarks>
public sealed record DadosDaConta(bool Producao, string? ClientId, string? ClientSecret, string? Pv, string? ChaveSecreta, string? DescritorNaFatura);

public sealed record ResultadoDoTeste(bool Ok, string? Erro, bool Producao);

public sealed record ResultadoDaTroca(int LinksCancelados, int LinksQueNaoCancelaram);

/// <summary>
/// A tela "Pagamentos" da associação: guarda a conta dela em cada provedor (credenciais criptografadas), testa a conexão e escolhe qual
/// provedor gera os novos links. Trocar o provedor em uso nunca apaga as contas, porque os links abertos no provedor antigo continuam sendo
/// consultados com as credenciais dele; a diretoria decide se esses links vencem sozinhos ou são cancelados na troca.
/// </summary>
public sealed class PagamentosDaAssociacaoServico(CampeonatoDbContext db, ProvedoresDePagamento provedores, ProtetorDeSegredos protetor,
    CobrancasOnlineServico cobrancas, IAuditoria auditoria)
{
    private static readonly Dictionary<string, string> Rotulos = new() { [ProvedoresDePagamento.Rede] = "Rede (Itaú)", [ProvedoresDePagamento.Stone] = "Stone (Pagar.me)" };

    /// <summary>"••••" e os 4 últimos caracteres: o bastante para a diretoria reconhecer a chave, sem mostrar o segredo.</summary>
    public static string? Dica(string? segredo) =>
        string.IsNullOrWhiteSpace(segredo) ? null : segredo.Length > 8 ? "••••" + segredo[^4..] : "••••";

    // ------------------------------------------------------------------ situação

    public async Task<object> SituacaoAsync(Guid associacaoId, CancellationToken ct)
    {
        var escolhido = await db.Associacoes.AsNoTracking().Where(a => a.Id == associacaoId).Select(a => a.PagamentoOnlineProvedor).FirstOrDefaultAsync(ct);
        var emUso = await provedores.AtivoAsync(associacaoId, ct);
        var contas = await db.ContasDePagamento.AsNoTracking().Where(c => c.AssociacaoId == associacaoId).ToListAsync(ct);
        var hoje = RelogioLocal.Hoje;
        var abertos = await db.CobrancasOnline.AsNoTracking()
            .Where(c => c.AssociacaoId == associacaoId && c.Status == StatusDaCobranca.Criada && c.ExpiraEm >= hoje)
            .GroupBy(c => c.Provedor).Select(g => new { Provedor = g.Key, Quantos = g.Count(), Ultimo = g.Max(c => c.ExpiraEm) }).ToListAsync(ct);

        var lista = ProvedoresDePagamento.Disponiveis.Select(nome =>
        {
            var conta = contas.FirstOrDefault(c => c.Provedor == nome);
            var aberto = abertos.FirstOrDefault(a => a.Provedor == nome);
            string? clientId = null, secret = null, pv = null, chave = null, descritor = null;
            var ilegivel = false;
            if (conta is not null)
            {
                try
                {
                    var json = protetor.Revelar(conta.CredenciaisProtegidas, ProvedoresDePagamento.Contexto(associacaoId, nome));
                    if (nome == ProvedoresDePagamento.Rede) { var c = ProvedoresDePagamento.LerDaRede(json); clientId = Dica(c?.ClientId); secret = Dica(c?.ClientSecret); pv = c?.Pv; }
                    else { var c = ProvedoresDePagamento.LerDaStone(json); chave = Dica(c?.ChaveSecreta); descritor = c?.DescritorNaFatura; }
                }
                catch (DomainException) { ilegivel = true; }   // a chave de proteção do servidor mudou: as credenciais precisam ser digitadas de novo
            }
            return new
            {
                Provedor = nome,
                Rotulo = Rotulos[nome],
                Salvo = conta is not null,
                Ilegivel = ilegivel,
                Producao = conta?.Producao ?? false,
                TesteEm = conta?.UltimoTesteEm,
                TesteOk = conta?.UltimoTesteOk,
                TesteErro = conta?.UltimoTesteErro,
                ClientId = clientId, ClientSecret = secret, Pv = pv, ChaveSecreta = chave, DescritorNaFatura = descritor,
                LinksAbertos = aberto?.Quantos ?? 0,
                UltimoVencimento = aberto?.Ultimo.ToString("yyyy-MM-dd")
            };
        }).ToList();

        return new
        {
            ProtecaoDisponivel = protetor.Disponivel,
            AmbienteDeTestes = provedores.FalsoDoAmbiente,
            ProvedorEscolhido = escolhido,
            ProvedorEmUso = emUso?.Nome,
            Provedores = lista
        };
    }

    // ------------------------------------------------------------------ credenciais

    public async Task SalvarContaAsync(Guid associacaoId, string provedor, DadosDaConta d, CancellationToken ct)
    {
        var nome = ProvedoresDePagamento.NomeCanonico(provedor) ?? throw new DomainException("Provedor de pagamento desconhecido");
        var contexto = ProvedoresDePagamento.Contexto(associacaoId, nome);
        var atual = await db.ContasDePagamento.FirstOrDefaultAsync(c => c.AssociacaoId == associacaoId && c.Provedor == nome, ct);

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
        else
        {
            var antes = atual is null ? null : ProvedoresDePagamento.LerDaStone(protetor.Revelar(atual.CredenciaisProtegidas, contexto));
            var chave = Escolher(d.ChaveSecreta, antes?.ChaveSecreta, "Informe a chave secreta da Stone");
            var ehDeTeste = chave.StartsWith("sk_test_", StringComparison.Ordinal);
            if (!chave.StartsWith("sk_", StringComparison.Ordinal)) throw new DomainException("A chave secreta da Stone começa com “sk_”. Confira se não copiou a chave pública (pk_)");
            if (d.Producao && ehDeTeste) throw new DomainException("Esta é uma chave de teste (sk_test_…). Use o ambiente Simulador, ou informe a chave de produção");
            if (!d.Producao && !ehDeTeste) throw new DomainException("Esta é uma chave de produção. Marque o ambiente Produção, ou informe a chave de teste (sk_test_…)");
            var descritor = string.IsNullOrWhiteSpace(d.DescritorNaFatura) ? null : d.DescritorNaFatura.Trim();
            if (descritor is { Length: > 13 }) throw new DomainException("O texto na fatura do cartão tem no máximo 13 caracteres");
            json = ProvedoresDePagamento.Serializar(new CredenciaisDaStone(chave, descritor));
        }

        var protegido = protetor.Proteger(json, contexto);
        var agora = Relogio.UtcAgora;
        if (atual is null) db.ContasDePagamento.Add(atual = new ContaDePagamento(associacaoId, nome, protegido, d.Producao, agora));
        else atual.Definir(protegido, d.Producao, agora);

        auditoria.Registrar("PagamentoConfigurado", "ContaDePagamento", atual.Id, $"Conta da {nome} salva ({(d.Producao ? "produção" : "simulador")})");
        await db.Commit();
    }

    private static string Escolher(string? novo, string? guardado, string erro)
    {
        var v = string.IsNullOrWhiteSpace(novo) ? guardado : novo.Trim();
        return string.IsNullOrWhiteSpace(v) ? throw new DomainException(erro) : v;
    }

    public async Task<ResultadoDoTeste> TestarAsync(Guid associacaoId, string provedor, CancellationToken ct)
    {
        var nome = ProvedoresDePagamento.NomeCanonico(provedor) ?? throw new DomainException("Provedor de pagamento desconhecido");
        var conta = await db.ContasDePagamento.FirstOrDefaultAsync(c => c.AssociacaoId == associacaoId && c.Provedor == nome, ct)
            ?? throw new DomainException($"Salve as credenciais da {nome} antes de testar");

        bool ok; string? erro = null;
        try
        {
            var p = provedores.Montar(nome, protetor.Revelar(conta.CredenciaisProtegidas, ProvedoresDePagamento.Contexto(associacaoId, nome)), conta.Producao);
            await p.TestarConexaoAsync(ct);
            ok = true;
        }
        catch (Exception ex) when (ex is ProvedorDePagamentoException or DomainException) { ok = false; erro = ex.Message; }

        conta.RegistrarTeste(ok, erro, Relogio.UtcAgora);
        await db.Commit();
        return new ResultadoDoTeste(ok, erro, conta.Producao);
    }

    // ------------------------------------------------------------------ provedor em uso

    /// <param name="provedor">Nulo ou vazio = nenhum: ninguém mais gera link até a associação escolher outro.</param>
    /// <param name="cancelarLinksAbertos">Cancela, no provedor antigo, os links que ainda esperam pagamento. Falso: eles vencem sozinhos e seguem sendo acompanhados.</param>
    public async Task<ResultadoDaTroca> DefinirEmUsoAsync(Guid associacaoId, string? provedor, bool cancelarLinksAbertos, string? usuario, CancellationToken ct)
    {
        var a = await db.Associacoes.FirstOrDefaultAsync(x => x.Id == associacaoId, ct) ?? throw new DomainException("Associação não encontrada");
        string? novo = null;
        if (!string.IsNullOrWhiteSpace(provedor))
        {
            if (provedores.FalsoDoAmbiente && string.Equals(provedor.Trim(), ProvedoresDePagamento.Falso, StringComparison.OrdinalIgnoreCase))
                novo = ProvedoresDePagamento.Falso;   // links de mentira: só em dev e teste, e a tela não oferece
            else
            {
                novo = ProvedoresDePagamento.NomeCanonico(provedor) ?? throw new DomainException("Provedor de pagamento desconhecido");
                if (!await db.ContasDePagamento.AnyAsync(c => c.AssociacaoId == associacaoId && c.Provedor == novo, ct))
                    throw new DomainException($"Salve as credenciais da {novo} antes de usá-la");
            }
        }

        var anterior = a.PagamentoOnlineProvedor;
        if (anterior == novo) return new ResultadoDaTroca(0, 0);

        int cancelados = 0, falhas = 0;
        if (cancelarLinksAbertos && anterior is not null)
        {
            var hoje = RelogioLocal.Hoje;
            var ids = await db.CobrancasOnline.AsNoTracking()
                .Where(c => c.AssociacaoId == associacaoId && c.Provedor == anterior && c.Status == StatusDaCobranca.Criada && c.ExpiraEm >= hoje)
                .Select(c => c.Id).ToListAsync(ct);
            foreach (var id in ids)
            {
                try { await cobrancas.CancelarAsync(id, usuario ?? "troca de provedor", ct); cancelados++; }
                catch (DomainException) { falhas++; }
            }
        }

        a.DefinirProvedorDePagamento(novo);
        auditoria.Registrar("PagamentoProvedorTrocado", "Associacao", a.Id,
            $"Provedor de pagamento: {anterior ?? "nenhum"} → {novo ?? "nenhum"}" + (cancelarLinksAbertos ? $" ({cancelados} link(s) cancelado(s)" + (falhas > 0 ? $", {falhas} não cancelaram)" : ")") : ""));
        await db.Commit();
        return new ResultadoDaTroca(cancelados, falhas);
    }
}
