using SisMaster.WebApps.WebApi.Domain;
using System.Globalization;
using Microsoft.EntityFrameworkCore;
using SisMaster.Core.DomainObjects;
using SisMaster.WebApps.WebApi.Data;
using SisMaster.WebApps.WebApi.Domain.Associacao;
using SisMaster.WebApps.WebApi.Domain.Auditoria;
using SisMaster.WebApps.WebApi.Domain.Participantes;
using SisMaster.WebApps.WebApi.Email;

namespace SisMaster.WebApps.WebApi.Application.Services;

public sealed record MeusDadosRequest(string? Telefone, bool? TelefoneWhatsapp, string? Apelido, DadosComplementaresDaPessoa? Complementares);

/// <summary>
/// A pessoa altera os próprios dados. Contato, endereço, apelido, emergência e saúde mudam na hora (com auditoria). Nome, nascimento e sexo
/// viram pedido de correção que a diretoria aprova ou recusa (a pessoa é avisada por e-mail). CPF nunca muda por aqui.
/// </summary>
public class CorrecaoDeDadosDaPessoaServico(CampeonatoDbContext contexto, IAuditoria auditoria, IEnviadorDeEmail email, ILogger<CorrecaoDeDadosDaPessoaServico> log, IConfiguration config)
{
    private static readonly CultureInfo Pt = new("pt-BR");

    private async Task<Pessoa> PessoaDaContaAsync(string contaId, CancellationToken ct) =>
        await contexto.Pessoas.FirstOrDefaultAsync(p => p.ContaId == contaId, ct) ?? throw new DomainException("Esta conta ainda não está ligada a um cadastro");

    // ---- e-mail da conta (a troca é confirmada no serviço de identidade; o cadastro acompanha)

    /// <summary>O e-mail do token é o da conta já confirmado: se o cadastro ainda tem o antigo, passa a ter o novo.</summary>
    public async Task SincronizarEmailAsync(string contaId, string contaEmail, CancellationToken ct)
    {
        var p = await contexto.Pessoas.FirstOrDefaultAsync(x => x.ContaId == contaId, ct);
        if (p is null || string.IsNullOrWhiteSpace(contaEmail) || string.Equals(p.Email, contaEmail, StringComparison.OrdinalIgnoreCase)) return;
        p.AtualizarContato(contaEmail, p.Telefone);
        auditoria.Registrar("EmailDoCadastroAcompanhouAConta", "Pessoa", p.Id, "O e-mail do cadastro passou a ser o da conta, depois da troca confirmada pela pessoa");
        await contexto.Commit();
    }

    // ---- nível 1: dados de baixo risco

    public async Task AtualizarMeusDadosAsync(string contaId, MeusDadosRequest d, CancellationToken ct)
    {
        var p = await PessoaDaContaAsync(contaId, ct);
        var mudou = new List<string>();

        var tel = string.IsNullOrWhiteSpace(d.Telefone) ? null : d.Telefone.Trim();
        if (tel is not null && tel.Count(char.IsDigit) is < 10 or > 13) throw new DomainException("Informe o telefone com DDD e número.");
        var telefoneAntes = p.Telefone;
        var whatsappAntes = p.TelefoneWhatsapp;
        p.AtualizarContato(p.Email, tel, d.TelefoneWhatsapp);
        if (telefoneAntes != p.Telefone) mudou.Add("telefone");
        if (whatsappAntes != p.TelefoneWhatsapp) mudou.Add("telefone é WhatsApp");

        if (d.Apelido is not null)
        {
            var antes = p.Apelido;
            p.DefinirApelido(d.Apelido);
            if (antes != p.Apelido) mudou.Add("apelido");
        }
        if (d.Complementares is not null) mudou.AddRange(p.DefinirComplementares(d.Complementares, ModoDosComplementares.Substituir));

        if (mudou.Count == 0) return;
        auditoria.Registrar("DadosAlteradosPelaPessoa", "Pessoa", p.Id, $"A própria pessoa alterou: {string.Join(", ", mudou)}");
        await contexto.Commit();
    }

    // ---- nível 2: pedido de correção

    public async Task<PedidoDeCorrecaoDeDados> CriarPedidoAsync(string contaId, CampoCorrigivel campo, string? valorNovo, string? motivo, CancellationToken ct)
    {
        var p = await PessoaDaContaAsync(contaId, ct);
        var novo = (valorNovo ?? string.Empty).Trim();
        string atual;
        switch (campo)
        {
            case CampoCorrigivel.Nome:
                Validacoes.ValidarTamanho(novo, 3, 150, "Nome deve ter entre 3 e 150 caracteres");
                Validacoes.ValidarSemMarcacao(novo, "O nome não pode conter os caracteres < e > nem endereços de internet");
                atual = p.Nome;
                break;
            case CampoCorrigivel.Nascimento:
                if (!DateOnly.TryParseExact(novo, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var data)
                    || data > Relogio.Hoje || data.Year < 1900)
                    throw new DomainException("Data de nascimento inválida");
                novo = data.ToString("yyyy-MM-dd");
                atual = p.Nascimento.ToString("yyyy-MM-dd");
                break;
            case CampoCorrigivel.Sexo:
                if (!Enum.TryParse<Sexo>(novo, out var sexo) || !Enum.IsDefined(sexo)) throw new DomainException("Sexo inválido");
                novo = sexo.ToString();
                atual = p.Sexo.ToString();
                break;
            default:
                throw new DomainException("Escolha o que corrigir");
        }
        if (await contexto.PedidosDeCorrecaoDeDados.AnyAsync(x => x.PessoaId == p.Id && x.Campo == campo && x.Situacao == SituacaoDoPedidoDeCorrecao.EmAnalise, ct))
            throw new DomainException("Você já tem um pedido em análise para este dado. Aguarde a resposta da diretoria.");

        var pedido = new PedidoDeCorrecaoDeDados(p.Id, campo, atual, novo, motivo, Relogio.UtcAgora);
        contexto.PedidosDeCorrecaoDeDados.Add(pedido);
        auditoria.Registrar("PedidoDeCorrecaoCriado", "Pessoa", p.Id, $"A própria pessoa pediu a correção de {Rotulo(campo)}");
        await contexto.Commit();
        return pedido;
    }

    public async Task<object> ListarMeusPedidosAsync(string contaId, CancellationToken ct)
    {
        var p = await contexto.Pessoas.AsNoTracking().FirstOrDefaultAsync(x => x.ContaId == contaId, ct);
        if (p is null) return Array.Empty<object>();
        var lista = await contexto.PedidosDeCorrecaoDeDados.AsNoTracking().Where(x => x.PessoaId == p.Id).OrderByDescending(x => x.CriadoEm).ToListAsync(ct);
        return lista.Select(x => new
        {
            x.Id, Campo = x.Campo.ToString(), x.ValorAtual, x.ValorNovo, x.Motivo, CriadoEm = RelogioLocal.DeUtc(x.CriadoEm),
            Situacao = x.Situacao.ToString(), x.MotivoDaDecisao
        }).ToList();
    }

    // ---- fila da diretoria

    private IQueryable<PedidoDeCorrecaoDeDados> PedidosDaAssociacao(Guid associacaoId) =>
        contexto.PedidosDeCorrecaoDeDados.Where(x =>
            contexto.Inscricoes.Any(i => i.PessoaId == x.PessoaId && i.Temporada!.Campeonato.AssociacaoId == associacaoId)
            || !contexto.Inscricoes.Any(i => i.PessoaId == x.PessoaId));

    public async Task<object> ListarAsync(Guid associacaoId, SituacaoDoPedidoDeCorrecao? situacao, CancellationToken ct)
    {
        var consulta = PedidosDaAssociacao(associacaoId).AsNoTracking();
        var todos = await consulta.ToListAsync(ct);
        var contagem = new
        {
            EmAnalise = todos.Count(x => x.Situacao == SituacaoDoPedidoDeCorrecao.EmAnalise),
            Aprovados = todos.Count(x => x.Situacao == SituacaoDoPedidoDeCorrecao.Aprovado),
            Recusados = todos.Count(x => x.Situacao == SituacaoDoPedidoDeCorrecao.Recusado)
        };
        var itens = todos.Where(x => situacao is null || x.Situacao == situacao).OrderByDescending(x => x.CriadoEm).ToList();
        var pessoas = await contexto.Pessoas.AsNoTracking().Where(p => itens.Select(i => i.PessoaId).Contains(p.Id)).ToDictionaryAsync(p => p.Id, ct);
        var pedidos = new List<object>();
        foreach (var x in itens)
        {
            var pessoa = pessoas[x.PessoaId];
            var impacto = x.Situacao == SituacaoDoPedidoDeCorrecao.EmAnalise ? await ImpactoAsync(x, pessoa, ct) : (new List<string>(), false);
            pedidos.Add(new
            {
                x.Id, PessoaId = pessoa.Id, Pessoa = pessoa.Nome, CpfMascarado = InscricaoDoParticipanteServico.Mascarar(pessoa.Cpf.Numero),
                Campo = x.Campo.ToString(), x.ValorAtual, x.ValorNovo, x.Motivo, CriadoEm = RelogioLocal.DeUtc(x.CriadoEm), Situacao = x.Situacao.ToString(),
                DecididoEm = RelogioLocal.DeUtc(x.DecididoEm), x.DecididoPor, x.MotivoDaDecisao,
                Impacto = impacto.Item1, ForaDeCategoria = impacto.Item2
            });
        }
        return new { Contagem = contagem, Pedidos = pedidos };
    }

    /// <summary>O que a aprovação muda: categorias em que a pessoa deixaria de caber (nascimento ou sexo) e o efeito no histórico (nome).</summary>
    private async Task<(List<string>, bool)> ImpactoAsync(PedidoDeCorrecaoDeDados x, Pessoa pessoa, CancellationToken ct)
    {
        var linhas = new List<string>();
        var fora = false;
        var fichas = await contexto.Inscricoes.AsNoTracking().Include(i => i.Temporada)
            .Include(i => i.Categorias).ThenInclude(c => c.TemporadaCategoria)
            .Where(i => i.PessoaId == pessoa.Id && i.Temporada!.Status != StatusTemporada.Encerrada).ToListAsync(ct);

        if (x.Campo == CampoCorrigivel.Nome)
        {
            linhas.Add("O nome muda também no histórico de jogos e súmulas.");
            return (linhas, false);
        }

        var novoNasc = x.Campo == CampoCorrigivel.Nascimento ? DateOnly.ParseExact(x.ValorNovo, "yyyy-MM-dd", CultureInfo.InvariantCulture) : pessoa.Nascimento;
        var novoSexo = x.Campo == CampoCorrigivel.Sexo ? Enum.Parse<Sexo>(x.ValorNovo) : pessoa.Sexo;
        foreach (var ficha in fichas)
            foreach (var pedido in ficha.Categorias.Where(c => c.Ativa))
            {
                var tc = pedido.TemporadaCategoria;
                var antes = tc.DescreverExcecoes(pessoa.Nascimento, pessoa.Sexo, ficha.Temporada!.Regras.DataDeReferenciaDaIdade);
                var depois = tc.DescreverExcecoes(novoNasc, novoSexo, ficha.Temporada.Regras.DataDeReferenciaDaIdade).Where(e => !antes.Contains(e)).ToList();
                if (depois.Count > 0)
                {
                    fora = true;
                    linhas.Add($"Em {tc.Nome} ({ficha.Temporada.Rotulo}) deixaria de caber: {string.Join("; ", depois)}.");
                }
            }
        if (!fora) linhas.Add(fichas.Count == 0 ? "Sem inscrição em andamento: nada muda nas categorias." : "Continua cabendo nas categorias em que está inscrita.");
        return (linhas, fora);
    }

    public async Task AprovarAsync(Guid associacaoId, Guid pedidoId, bool confirmarImpacto, string? por, CancellationToken ct)
    {
        var pedido = await PedidosDaAssociacao(associacaoId).FirstOrDefaultAsync(x => x.Id == pedidoId, ct) ?? throw new DomainException("Pedido não encontrado");
        var pessoa = await contexto.Pessoas.FirstAsync(p => p.Id == pedido.PessoaId, ct);
        if (pedido.Situacao != SituacaoDoPedidoDeCorrecao.EmAnalise) throw new DomainException("Este pedido já foi decidido");

        var (_, foraDeCategoria) = await ImpactoAsync(pedido, pessoa, ct);
        if (foraDeCategoria && !confirmarImpacto)
            throw new DomainException("Esta correção tira a pessoa de uma categoria em que ela está inscrita. Confirme o impacto para aprovar.");

        var nome = pessoa.Nome; var nasc = pessoa.Nascimento; var sexo = pessoa.Sexo;
        string detalhe;
        switch (pedido.Campo)
        {
            case CampoCorrigivel.Nome: nome = pedido.ValorNovo; detalhe = $"nome: {pessoa.Nome} → {pedido.ValorNovo}"; break;
            case CampoCorrigivel.Nascimento:
                nasc = DateOnly.ParseExact(pedido.ValorNovo, "yyyy-MM-dd", CultureInfo.InvariantCulture);
                detalhe = $"nascimento: {pessoa.Nascimento:dd/MM/yyyy} → {nasc:dd/MM/yyyy}"; break;
            default: sexo = Enum.Parse<Sexo>(pedido.ValorNovo); detalhe = $"sexo: {pessoa.Sexo} → {sexo}"; break;
        }
        pessoa.CorrigirIdentificacao(nome, pessoa.Cpf.Numero, nasc, sexo);
        pedido.Aprovar(Relogio.UtcAgora, por);
        auditoria.Registrar("CorrecaoDeIdentificacao", "Pessoa", pessoa.Id, $"{detalhe} (pedido da própria pessoa, aprovado pela diretoria)");
        await contexto.Commit();
        await AvisarAsync(pessoa, $"Correção de {Rotulo(pedido.Campo)} aprovada",
            $"O seu pedido de correção de {Rotulo(pedido.Campo)} foi aprovado e o cadastro já está atualizado.");
    }

    public async Task RecusarAsync(Guid associacaoId, Guid pedidoId, string? motivo, string? por, CancellationToken ct)
    {
        var pedido = await PedidosDaAssociacao(associacaoId).FirstOrDefaultAsync(x => x.Id == pedidoId, ct) ?? throw new DomainException("Pedido não encontrado");
        var pessoa = await contexto.Pessoas.FirstAsync(p => p.Id == pedido.PessoaId, ct);
        pedido.Recusar(Relogio.UtcAgora, por, motivo);
        auditoria.Registrar("PedidoDeCorrecaoRecusado", "Pessoa", pessoa.Id, $"Pedido de correção de {Rotulo(pedido.Campo)} recusado: {pedido.MotivoDaDecisao}");
        await contexto.Commit();
        await AvisarAsync(pessoa, $"Correção de {Rotulo(pedido.Campo)} recusada",
            $"O seu pedido de correção de {Rotulo(pedido.Campo)} foi recusado.\n\nMotivo: {pedido.MotivoDaDecisao}\n\nSe precisar, faça um novo pedido explicando melhor ou fale com a diretoria da associação.");
    }

    private async Task AvisarAsync(Pessoa pessoa, string assunto, string texto)
    {
        try { await email.EnviarAsync(pessoa.Email, assunto, $"Olá, {pessoa.Nome.Split(' ')[0]}!\n\n{texto}\n\nVocê acompanha tudo em Minha conta: {(config["App:UrlPublica"] ?? "http://localhost:3000").TrimEnd('/')}/minha-conta", CancellationToken.None); }
        catch (Exception ex) { log.LogError(ex, "Falha ao avisar a pessoa {Pessoa} sobre o pedido de correção", pessoa.Id); }
    }

    private static string Rotulo(CampoCorrigivel c) => c switch { CampoCorrigivel.Nome => "nome", CampoCorrigivel.Nascimento => "data de nascimento", _ => "sexo" };
}
