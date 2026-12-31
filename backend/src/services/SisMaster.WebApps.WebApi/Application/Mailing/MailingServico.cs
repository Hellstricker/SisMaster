using Microsoft.EntityFrameworkCore;
using SisMaster.Core.DomainObjects;
using SisMaster.WebApps.WebApi.Application.Services;
using SisMaster.WebApps.WebApi.Data;
using SisMaster.WebApps.WebApi.Domain.Auditoria;
using SisMaster.WebApps.WebApi.Domain.Mailing;

namespace SisMaster.WebApps.WebApi.Application.Mailing;

public sealed record DadosDaConfiguracao(string? ChaveApi, string? IdDoPublico, string? NomeDoRemetente, string? EmailDoRemetente);
public sealed record DadosDaCampanha(string? Assunto, string? Mensagem, string? TextoDoBotao, DestinoDoConvite Destino, string? EnderecoDoDestino);

/// <summary>
/// O mailing de uma associação: guarda a ligação dela com o Mailchimp (chave criptografada), envia a lista de contatos e cria, testa e dispara
/// campanhas pela API. Tudo é por associação: a conta, o público, o remetente e o histórico. Erros de regra saem como <see cref="DomainException"/>
/// e erros do Mailchimp como <see cref="ErroDoMailchimp"/> (ambos com texto para a pessoa).
/// </summary>
public sealed class MailingServico(
    CampeonatoDbContext db, ProtetorDeSegredos protetor, ClienteMailchimp mailchimp, IAuditoria auditoria, IConfiguration config)
{
    private static string Contexto(Guid associacaoId) => $"mailing:{associacaoId}";

    /// <summary>
    /// Limites do plano do Mailchimp da associação. O padrão é o plano grátis (250 contatos, 500 e-mails por mês, 250 por dia); quem contratar
    /// um plano maior ajusta <c>Mailing:LimiteDeContatos</c>, <c>Mailing:LimiteDeEnviosNoMes</c> e <c>Mailing:LimiteDeEnviosNoDia</c> (0 = sem limite).
    /// </summary>
    private int Limite(string chave, int padrao) => int.TryParse(config["Mailing:" + chave], out var v) && v >= 0 ? v : padrao;

    /// <summary>Quantos e-mails de campanha o SisMaster já disparou neste mês e hoje (só o que saiu por aqui: envios feitos direto no Mailchimp não aparecem).</summary>
    private async Task<(int NoMes, int Hoje)> EnviosAsync(Guid associacaoId, CancellationToken ct)
    {
        var agora = RelogioLocal.Agora;
        var inicioDoMes = new DateTime(agora.Year, agora.Month, 1);
        var disparos = await db.CampanhasDeMailing.AsNoTracking()
            .Where(c => c.AssociacaoId == associacaoId && c.DisparadaEm != null && c.DisparadaEm >= inicioDoMes)
            .Select(c => new { c.DisparadaEm, Quantos = c.DestinatariosNoDisparo ?? 0 }).ToListAsync(ct);
        return (disparos.Sum(d => d.Quantos), disparos.Where(d => d.DisparadaEm >= agora.Date).Sum(d => d.Quantos));
    }

    private Task<ConfiguracaoDeMailing?> ConfiguracaoAsync(Guid associacaoId, CancellationToken ct) =>
        db.ConfiguracoesDeMailing.FirstOrDefaultAsync(c => c.AssociacaoId == associacaoId, ct);

    private ContaMailchimp Conta(ConfiguracaoDeMailing c) => new(protetor.Revelar(c.ChaveProtegida, Contexto(c.AssociacaoId)), c.Servidor);

    private async Task<(ConfiguracaoDeMailing Config, ContaMailchimp Conta, string IdDoPublico)> PronteAsync(Guid associacaoId, CancellationToken ct)
    {
        var c = await ConfiguracaoAsync(associacaoId, ct) ?? throw new DomainException("Conecte primeiro a conta do Mailchimp desta associação");
        if (c.IdDoPublico is null) throw new DomainException("Escolha o público do Mailchimp que recebe os contatos");
        return (c, Conta(c), c.IdDoPublico);
    }

    // ---- ligação com o Mailchimp ----

    public async Task<object> SituacaoAsync(Guid associacaoId, CancellationToken ct)
    {
        var c = await ConfiguracaoAsync(associacaoId, ct);
        var basico = new Dictionary<string, object?>
        {
            ["protecaoDisponivel"] = protetor.Disponivel,
            ["configurado"] = c is not null,
            ["nomeDoRemetente"] = c?.NomeDoRemetente,
            ["emailDoRemetente"] = c?.EmailDoRemetente,
            ["servidor"] = c?.Servidor,
            ["idDoPublico"] = c?.IdDoPublico,
            ["conectado"] = false,
            ["nomeDaConta"] = null,
            ["nomeDoPublico"] = null,
            ["inscritos"] = null,
            ["erro"] = null,
            ["saidas"] = await db.SaidasDoMailing.CountAsync(s => s.AssociacaoId == associacaoId, ct),
            ["saidasAtualizadasEm"] = c?.SaidasAtualizadasEm,
            ["limiteDeContatos"] = Limite("LimiteDeContatos", 250),
            ["limiteDeEnviosNoMes"] = Limite("LimiteDeEnviosNoMes", 500),
            ["limiteDeEnviosNoDia"] = Limite("LimiteDeEnviosNoDia", 250),
            ["enviosNoMes"] = 0,
            ["enviosHoje"] = 0,
        };
        var (noMes, hoje) = await EnviosAsync(associacaoId, ct);
        basico["enviosNoMes"] = noMes;
        basico["enviosHoje"] = hoje;
        if (c is null) return basico;
        try
        {
            var conta = Conta(c);
            basico["nomeDaConta"] = await mailchimp.NomeDaContaAsync(conta, ct);
            if (c.IdDoPublico is not null)
            {
                var p = await mailchimp.ObterPublicoAsync(conta, c.IdDoPublico, ct);
                basico["nomeDoPublico"] = p.Nome;
                basico["inscritos"] = p.Inscritos;
            }
            basico["conectado"] = true;
        }
        catch (Exception ex) when (ex is ErroDoMailchimp or DomainException) { basico["erro"] = ex.Message; }
        return basico;
    }

    public async Task<IReadOnlyList<PublicoMailchimp>> ListarPublicosAsync(Guid associacaoId, CancellationToken ct)
    {
        var c = await ConfiguracaoAsync(associacaoId, ct) ?? throw new DomainException("Conecte primeiro a conta do Mailchimp desta associação");
        return await mailchimp.ListarPublicosAsync(Conta(c), ct);
    }

    /// <summary>Guarda a conta. A chave só é pedida na primeira vez (ou para trocar); sem ela, mantém a que já está guardada.</summary>
    public async Task<bool> SalvarConfiguracaoAsync(Guid associacaoId, DadosDaConfiguracao d, CancellationToken ct)
    {
        var atual = await ConfiguracaoAsync(associacaoId, ct);
        var agora = RelogioLocal.Agora;
        ContaMailchimp conta;
        string protegida;
        var chaveNova = !string.IsNullOrWhiteSpace(d.ChaveApi);
        if (chaveNova)
        {
            conta = ContaMailchimp.DaChave(d.ChaveApi) ?? throw new DomainException("A chave de API não tem o formato do Mailchimp (letras e números, um hífen e o servidor, como “…-us14”)");
            protegida = protetor.Proteger(conta.Chave, Contexto(associacaoId));
            await mailchimp.NomeDaContaAsync(conta, ct); // confere a chave antes de guardar
        }
        else
        {
            if (atual is null) throw new DomainException("Informe a chave de API do Mailchimp");
            conta = Conta(atual);
            protegida = atual.ChaveProtegida;
        }

        var idDoPublico = string.IsNullOrWhiteSpace(d.IdDoPublico) && !chaveNova ? atual?.IdDoPublico : d.IdDoPublico;
        var precisaEscolher = false;
        if (string.IsNullOrWhiteSpace(idDoPublico))
        {
            var publicos = await mailchimp.ListarPublicosAsync(conta, ct);
            if (publicos.Count == 1) idDoPublico = publicos[0].Id;
            else if (publicos.Count == 0) throw new DomainException("Esta conta do Mailchimp ainda não tem nenhum público. Crie um no Mailchimp (Público › Criar público) e conecte de novo");
            else precisaEscolher = true;
        }
        else
        {
            _ = await mailchimp.ObterPublicoAsync(conta, idDoPublico!, ct); // o público existe nesta conta
        }

        if (atual is null)
        {
            atual = new ConfiguracaoDeMailing(associacaoId, protegida, conta.Servidor, idDoPublico, d.NomeDoRemetente, d.EmailDoRemetente, agora);
            db.ConfiguracoesDeMailing.Add(atual);
        }
        else atual.Definir(protegida, conta.Servidor, idDoPublico, d.NomeDoRemetente, d.EmailDoRemetente, agora);

        auditoria.Registrar("MailingConfigurado", "ConfiguracaoDeMailing", atual.Id, chaveNova ? "Conta do Mailchimp conectada (chave nova)" : "Configuração do mailing atualizada");
        await db.Commit();
        return precisaEscolher;
    }

    // ---- contatos ----

    /// <summary>Lê o CSV e separa quem já saiu (lista de saídas): esses não vão ao Mailchimp.</summary>
    private async Task<(AnaliseDeContatos Analise, List<ContatoDeMailing> Enviar, int JaSairam)> PrepararAsync(Guid associacaoId, byte[] arquivo, CancellationToken ct)
    {
        var analise = LeitorDeContatos.Ler(arquivo);
        var saidas = (await db.SaidasDoMailing.AsNoTracking().Where(s => s.AssociacaoId == associacaoId).Select(s => s.Email).ToListAsync(ct)).ToHashSet();
        var enviar = analise.Validos.Where(c => !saidas.Contains(c.Email)).ToList();
        return (analise, enviar, analise.Validos.Count - enviar.Count);
    }

    public async Task<object> AnalisarContatosAsync(Guid associacaoId, byte[] arquivo, CancellationToken ct)
    {
        var (a, enviar, jaSairam) = await PrepararAsync(associacaoId, arquivo, ct);
        return new
        {
            LinhasNoArquivo = a.TotalDeLinhas, Validos = enviar.Count, a.Duplicados, JaSairam = jaSairam,
            Invalidos = a.Invalidos.Count, ExemplosDeInvalidos = a.Invalidos.Take(50),
        };
    }

    public async Task<ResultadoEnvioDeContatos> EnviarContatosAsync(Guid associacaoId, byte[] arquivo, bool baseLegal, CancellationToken ct)
    {
        if (!baseLegal) throw new DomainException("Confirme que a lista tem base legal para receber convites");
        var (_, conta, publicoId) = await PronteAsync(associacaoId, ct);
        var (analise, enviar, jaSairam) = await PrepararAsync(associacaoId, arquivo, ct);
        if (analise.Validos.Count == 0) throw new DomainException("A lista não tem nenhum e-mail válido");
        if (enviar.Count == 0) throw new DomainException("Todos os e-mails desta lista já saíram do mailing e não podem ser reinscritos");

        var r = await mailchimp.InscreverAsync(conta, publicoId, enviar, ct);
        auditoria.Registrar("MailingContatosEnviados", "ConfiguracaoDeMailing", null,
            $"Declarada a base legal da lista. Enviados {enviar.Count} contatos ({jaSairam} ignorados por já terem saído): {r.Novos} novos, {r.JaExistiam} já existiam, {r.Descadastrados} sem reinscrição (descadastrados), {r.Recusados} recusados");
        await db.Commit();
        return new ResultadoEnvioDeContatos(analise.TotalDeLinhas, enviar.Count, analise.Duplicados, analise.Invalidos.Count, jaSairam, r);
    }

    /// <summary>
    /// Lê no Mailchimp quem se descadastrou ou foi barrado e guarda na lista de saídas da associação; quem voltou a se inscrever sozinho
    /// sai da lista. Dispara pelo botão "Atualizar situação dos e-mails".
    /// </summary>
    public async Task<ResultadoDaAtualizacao> AtualizarSaidasAsync(Guid associacaoId, CancellationToken ct)
    {
        const int MaximoDeConferencias = 200;
        var (cfg, conta, publicoId) = await PronteAsync(associacaoId, ct);
        var descadastrados = await mailchimp.ListarEmailsPorSituacaoAsync(conta, publicoId, "unsubscribed", ct);
        var barrados = await mailchimp.ListarEmailsPorSituacaoAsync(conta, publicoId, "cleaned", ct);

        var registradas = await db.SaidasDoMailing.Where(s => s.AssociacaoId == associacaoId).ToListAsync(ct);
        var plano = ReconciliacaoDeSaidas.Calcular(registradas.Select(s => s.Email).ToList(), descadastrados, barrados);
        var agora = RelogioLocal.Agora;
        foreach (var (email, motivo) in plano.Novas) db.SaidasDoMailing.Add(new SaidaDoMailing(associacaoId, email, motivo, agora));

        var voltaram = 0;
        var porConferir = plano.Conferir.Take(MaximoDeConferencias).ToList();
        foreach (var email in porConferir)
        {
            if (await mailchimp.SituacaoDoContatoAsync(conta, publicoId, email, ct) != "subscribed") continue;
            db.SaidasDoMailing.Remove(registradas.First(s => s.Email == email));
            voltaram++;
        }

        cfg.MarcarSaidasAtualizadas(agora);
        var novasDescadastros = plano.Novas.Count(n => n.Motivo == MotivoDaSaida.Descadastrou);
        var novasBarradas = plano.Novas.Count - novasDescadastros;
        auditoria.Registrar("MailingSaidasAtualizadas", "ConfiguracaoDeMailing", cfg.Id,
            $"Situação dos e-mails atualizada: {novasDescadastros} descadastros novos, {novasBarradas} e-mails barrados, {voltaram} voltaram a se inscrever");
        await db.Commit();
        return new ResultadoDaAtualizacao(novasDescadastros, novasBarradas, voltaram, registradas.Count + plano.Novas.Count - voltaram, plano.Conferir.Count - porConferir.Count);
    }

    // ---- campanhas ----

    private string UrlPublica => config["App:UrlPublica"] ?? "http://localhost:3000";

    private async Task<string> NomeDaAssociacaoAsync(Guid associacaoId, CancellationToken ct) =>
        await db.Associacoes.AsNoTracking().Where(a => a.Id == associacaoId).Select(a => a.Nome).FirstOrDefaultAsync(ct) ?? "Associação";

    private async Task<string> HtmlAsync(CampanhaDeMailing c, CancellationToken ct) =>
        EmailDeConvite.Montar(c.Assunto, c.Mensagem, c.TextoDoBotao,
            EmailDeConvite.EnderecoDoBotao(c.Destino, c.EnderecoDoDestino, UrlPublica, c.Id), await NomeDaAssociacaoAsync(c.AssociacaoId, ct));

    /// <summary>Prévia fiel: o mesmo HTML que vai ao Mailchimp, tolerante a campos ainda vazios; só o endereço da associação e o descadastro (que o Mailchimp preenche) viram texto legível.</summary>
    public async Task<string> PreviaAsync(Guid associacaoId, DadosDaCampanha d, CancellationToken ct)
    {
        var destino = d.Destino is DestinoDoConvite.Campeonatos or DestinoDoConvite.Entrar or DestinoDoConvite.Outro ? d.Destino : DestinoDoConvite.Campeonatos;
        var outro = Uri.TryCreate(d.EnderecoDoDestino?.Trim(), UriKind.Absolute, out var u) && (u.Scheme == "http" || u.Scheme == "https") ? u.ToString() : null;
        var html = EmailDeConvite.Montar(
            string.IsNullOrWhiteSpace(d.Assunto) ? "Assunto do e-mail" : d.Assunto.Trim(),
            string.IsNullOrWhiteSpace(d.Mensagem) ? "Sua mensagem aparece aqui." : d.Mensagem,
            string.IsNullOrWhiteSpace(d.TextoDoBotao) ? "Botão" : d.TextoDoBotao.Trim(),
            EmailDeConvite.EnderecoDoBotao(destino, outro, UrlPublica, Guid.Empty),
            await NomeDaAssociacaoAsync(associacaoId, ct));
        return EmailDeConvite.ParaPrevia(html);
    }

    private static string Titulo(CampanhaDeMailing c) => $"{c.Assunto} ({c.CriadaEm:dd/MM/yyyy HH:mm})";

    public async Task<Guid> SalvarCampanhaAsync(Guid associacaoId, Guid? campanhaId, DadosDaCampanha d, CancellationToken ct)
    {
        var (cfg, conta, publicoId) = await PronteAsync(associacaoId, ct);
        var agora = RelogioLocal.Agora;
        CampanhaDeMailing c;
        if (campanhaId is null)
        {
            c = new CampanhaDeMailing(associacaoId, d.Assunto, d.Mensagem, d.TextoDoBotao, d.Destino, d.EnderecoDoDestino, agora);
            var id = await mailchimp.CriarCampanhaAsync(conta, publicoId, c.Assunto, Titulo(c), cfg.NomeDoRemetente, cfg.EmailDoRemetente, ct);
            c.VincularAoMailchimp(id);
            db.CampanhasDeMailing.Add(c);
        }
        else
        {
            c = await db.CampanhasDeMailing.FirstOrDefaultAsync(x => x.Id == campanhaId && x.AssociacaoId == associacaoId, ct)
                ?? throw new DomainException("Campanha não encontrada");
            c.DefinirConteudo(d.Assunto, d.Mensagem, d.TextoDoBotao, d.Destino, d.EnderecoDoDestino, agora);
            await mailchimp.AtualizarCampanhaAsync(conta, c.IdNoMailchimp, c.Assunto, Titulo(c), cfg.NomeDoRemetente, cfg.EmailDoRemetente, ct);
        }
        await mailchimp.DefinirConteudoAsync(conta, c.IdNoMailchimp, await HtmlAsync(c, ct), ct);
        auditoria.Registrar(campanhaId is null ? "MailingCampanhaCriada" : "MailingCampanhaAtualizada", "CampanhaDeMailing", c.Id, $"Campanha: {c.Assunto}");
        await db.Commit();
        return c.Id;
    }

    public async Task EnviarTesteAsync(Guid associacaoId, Guid campanhaId, string? email, CancellationToken ct)
    {
        email = email?.Trim().ToLowerInvariant();
        if (!ContatoDeMailing.EmailValido(email)) throw new DomainException("Informe um e-mail válido para o teste");
        var (_, conta, _) = await PronteAsync(associacaoId, ct);
        var c = await db.CampanhasDeMailing.FirstOrDefaultAsync(x => x.Id == campanhaId && x.AssociacaoId == associacaoId, ct)
            ?? throw new DomainException("Campanha não encontrada");
        if (c.Situacao != SituacaoDaCampanha.Rascunho) throw new DomainException("Esta campanha já foi disparada");
        await mailchimp.EnviarTesteAsync(conta, c.IdNoMailchimp, email!, ct);
        c.MarcarTesteEnviado(RelogioLocal.Agora);
        await db.Commit();
    }

    public async Task DispararAsync(Guid associacaoId, Guid campanhaId, string? confirmacao, string? por, CancellationToken ct)
    {
        if (!string.Equals(confirmacao?.Trim(), "ENVIAR", StringComparison.Ordinal)) throw new DomainException("Digite ENVIAR para confirmar o disparo");
        var (_, conta, publicoId) = await PronteAsync(associacaoId, ct);
        var c = await db.CampanhasDeMailing.FirstOrDefaultAsync(x => x.Id == campanhaId && x.AssociacaoId == associacaoId, ct)
            ?? throw new DomainException("Campanha não encontrada");
        if (c.Situacao != SituacaoDaCampanha.Rascunho) throw new DomainException("Esta campanha já foi disparada");
        if (c.TesteEnviadoEm is null) throw new DomainException("Envie um teste antes de disparar");

        var publico = await mailchimp.ObterPublicoAsync(conta, publicoId, ct);
        if (publico.Inscritos <= 0) throw new DomainException("O público do Mailchimp não tem ninguém inscrito. Envie a lista de contatos primeiro");

        await mailchimp.DispararAsync(conta, c.IdNoMailchimp, ct);
        c.MarcarDisparada(RelogioLocal.Agora, por, publico.Inscritos);
        auditoria.Registrar("MailingCampanhaDisparada", "CampanhaDeMailing", c.Id, $"Campanha disparada para {publico.Inscritos} inscritos: {c.Assunto}");
        await db.Commit();
    }

    public async Task<IReadOnlyList<object>> ListarCampanhasAsync(Guid associacaoId, CancellationToken ct)
    {
        var campanhas = await db.CampanhasDeMailing.AsNoTracking().Where(c => c.AssociacaoId == associacaoId)
            .OrderByDescending(c => c.CriadaEm).Take(30).ToListAsync(ct);
        if (campanhas.Count == 0) return [];

        // Os totais vêm do Mailchimp (só das campanhas já disparadas); se ele não responder, a campanha aparece sem totais.
        var cfg = await ConfiguracaoAsync(associacaoId, ct);
        ContaMailchimp? conta = null;
        try { if (cfg is not null) conta = Conta(cfg); } catch (DomainException) { /* chave ilegível: sem totais */ }
        var totais = await Task.WhenAll(campanhas.Select(async c =>
            conta is not null && c.Situacao != SituacaoDaCampanha.Rascunho ? await mailchimp.ObterTotaisAsync(conta, c.IdNoMailchimp, ct) : null));

        var lista = new List<object>();
        var alterou = false;
        for (var i = 0; i < campanhas.Count; i++)
        {
            var c = campanhas[i];
            var t = totais[i];
            if (c.Situacao == SituacaoDaCampanha.Enviando && t?.Situacao == "sent")
            {
                var rastreada = await db.CampanhasDeMailing.FirstAsync(x => x.Id == c.Id, ct);
                rastreada.MarcarEnviada(RelogioLocal.Agora);
                alterou = true;
            }
            var situacao = c.Situacao == SituacaoDaCampanha.Enviando && t?.Situacao == "sent" ? SituacaoDaCampanha.Enviada : c.Situacao;
            lista.Add(new
            {
                c.Id, c.Assunto, Situacao = situacao.ToString(), c.CriadaEm, c.TesteEnviadoEm, c.DisparadaEm, c.DisparadaPor,
                Destinatarios = c.DestinatariosNoDisparo,
                Enviados = t?.Enviados, TaxaDeAbertura = t?.TaxaDeAbertura, TaxaDeCliques = t?.TaxaDeCliques, Descadastros = t?.Descadastros, Aberturas = t?.Aberturas, Cliques = t?.Cliques,
                TotaisIndisponiveis = c.Situacao != SituacaoDaCampanha.Rascunho && t is null,
            });
        }
        if (alterou) await db.Commit();
        return lista;
    }

    /// <summary>Lista de todos a quem a campanha foi enviada, com a situação de cada um, lida do Mailchimp na hora.</summary>
    public async Task<object> DestinatariosAsync(Guid associacaoId, Guid campanhaId, Guid? periodoId, CancellationToken ct)
    {
        var (_, conta, publicoId) = await PronteAsync(associacaoId, ct);
        var c = await db.CampanhasDeMailing.AsNoTracking().FirstOrDefaultAsync(x => x.Id == campanhaId && x.AssociacaoId == associacaoId, ct)
            ?? throw new DomainException("Campanha não encontrada");
        if (c.Situacao == SituacaoDaCampanha.Rascunho) throw new DomainException("Esta campanha ainda não foi disparada");
        var lista = await mailchimp.ListarDestinatariosAsync(conta, c.IdNoMailchimp, ct, publicoId);

        // cruzamento de quem clicou com o quadro de associados do período escolhido (padrão: o período em vigor, ou o mais recente)
        var periodos = await db.PeriodosDaAssociacao.AsNoTracking().Where(p => p.AssociacaoId == associacaoId).OrderByDescending(p => p.Inicio).ToListAsync(ct);
        var hoje = RelogioLocal.Hoje;
        var escolhido = periodos.FirstOrDefault(p => p.Id == periodoId)
            ?? periodos.FirstOrDefault(p => p.Inicio <= hoje && hoje <= p.Fim) ?? periodos.FirstOrDefault();
        var depois = await CruzarCliquesAsync(escolhido?.Id, lista, ct);

        return new
        {
            c.Id, c.Assunto, Situacao = c.Situacao.ToString(), c.DisparadaEm, c.DisparadaPor,
            LidoEm = RelogioLocal.Agora,
            PeriodoId = escolhido?.Id,
            Periodos = periodos.Select(p => new { p.Id, p.Nome, EmVigor = p.Inicio <= hoje && hoje <= p.Fim }).ToList(),
            Destinatarios = lista.Select(d => new
            {
                d.Email, d.Nome, d.Situacao, d.Aberturas, d.DevolvidoEm, d.Tentativas, d.NoPublico,
                d.Cliques, d.PrimeiroClique, d.UltimoClique, Links = d.Links ?? [], d.CliqueSuspeito,
                DepoisDoClique = depois.GetValueOrDefault(d.Email),
            }).ToList(),
        };
    }

    /// <summary>Para cada contato que clicou: o que fez depois do primeiro clique, no período. Sem período, ninguém é cruzado.</summary>
    private async Task<Dictionary<string, DepoisDoClique>> CruzarCliquesAsync(Guid? periodoId, IReadOnlyList<DestinatarioDaCampanha> lista, CancellationToken ct)
    {
        var resultado = new Dictionary<string, DepoisDoClique>();
        var clicaram = lista.Where(d => d.Cliques > 0 && d.PrimeiroClique is not null).ToList();
        if (periodoId is null || clicaram.Count == 0) return resultado;

        var emails = clicaram.Select(d => d.Email).Distinct().ToList();
        var pessoas = new List<(Guid Id, string Email)>();
        foreach (var lote in emails.Chunk(500))
            pessoas.AddRange((await db.Pessoas.AsNoTracking().Where(p => lote.Contains(p.Email.ToLower())).Select(p => new { p.Id, p.Email }).ToListAsync(ct))
                .Select(p => (p.Id, p.Email.ToLowerInvariant())));
        var idsDasPessoas = pessoas.Select(p => p.Id).ToList();

        var vinculos = new Dictionary<Guid, DateOnly>();
        var fichas = new Dictionary<Guid, List<FichaParaCruzar>>();
        foreach (var lote in idsDasPessoas.Chunk(500))
        {
            foreach (var v in await db.AssociadosEfetivados.AsNoTracking().Where(v => v.PeriodoId == periodoId && lote.Contains(v.PessoaId)).ToListAsync(ct))
                vinculos[v.PessoaId] = v.Desde ?? DateOnly.FromDateTime(v.CriadaEm);
            var inscricoes = await db.Inscricoes.AsNoTracking().Include(i => i.Categorias).Include(i => i.Adesao)
                .Where(i => lote.Contains(i.PessoaId) && db.Temporadas.Any(t => t.Id == i.TemporadaId && t.PeriodoId == periodoId))
                .ToListAsync(ct);
            foreach (var i in inscricoes)
            {
                if (!fichas.TryGetValue(i.PessoaId, out var l)) fichas[i.PessoaId] = l = [];
                l.Add(new FichaParaCruzar(i.DataEnvio, i.Adesao?.Status, i.Categorias.Select(x => x.Status).ToList()));
            }
        }

        var idPorEmail = pessoas.GroupBy(p => p.Email).ToDictionary(g => g.Key, g => g.First().Id);
        foreach (var d in clicaram)
        {
            Guid? pessoaId = idPorEmail.TryGetValue(d.Email, out var id) ? id : null;
            DateOnly? desde = pessoaId is { } p1 && vinculos.TryGetValue(p1, out var dv) ? dv : null;
            var minhas = pessoaId is { } p2 && fichas.TryGetValue(p2, out var f) ? f : [];
            resultado[d.Email] = CruzamentoDeCliques.Classificar(d.PrimeiroClique!.Value, desde, minhas);
        }
        return resultado;
    }

    public async Task<object?> ObterCampanhaAsync(Guid associacaoId, Guid campanhaId, CancellationToken ct)
    {
        var c = await db.CampanhasDeMailing.AsNoTracking().FirstOrDefaultAsync(x => x.Id == campanhaId && x.AssociacaoId == associacaoId, ct);
        if (c is null) return null;
        return new { c.Id, c.Assunto, c.Mensagem, c.TextoDoBotao, Destino = c.Destino.ToString(), c.EnderecoDoDestino, Situacao = c.Situacao.ToString(), c.TesteEnviadoEm };
    }
}

public sealed record ResultadoEnvioDeContatos(int LinhasNoArquivo, int Enviados, int Duplicados, int Invalidos, int JaSairam, ResultadoDaInscricao Mailchimp);

/// <summary>Resultado do botão "Atualizar situação dos e-mails". <c>SemConferir</c>: voltas a conferir que passaram do limite por clique (clique de novo).</summary>
public sealed record ResultadoDaAtualizacao(int Descadastros, int Barrados, int VoltaramASeInscrever, int TotalDeSaidas, int SemConferir);
