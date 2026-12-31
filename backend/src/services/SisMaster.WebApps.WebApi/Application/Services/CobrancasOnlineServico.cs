using SisMaster.WebApps.WebApi.Domain;
using Microsoft.EntityFrameworkCore;
using SisMaster.Core.Communications;
using SisMaster.Core.DomainObjects;
using SisMaster.WebApps.WebApi.Application.Commands;
using SisMaster.WebApps.WebApi.Application.Pagamentos;
using SisMaster.WebApps.WebApi.Data;
using SisMaster.WebApps.WebApi.Domain.Associacao;
using SisMaster.WebApps.WebApi.Domain.Auditoria;
using SisMaster.WebApps.WebApi.Domain.Pagamentos;
using SisMaster.WebApps.WebApi.Domain.Participantes;

namespace SisMaster.WebApps.WebApi.Application.Services;

/// <param name="Valor">Taxa: deixe nulo (vale a taxa da temporada). Saldo: o valor a cobrar, até o saldo em aberto.</param>
public sealed record ItemPedido(Guid InscricaoId, TipoPagamento Tipo, decimal? Valor);

/// <param name="ValidadeEmDias">Nulo = a validade padrão da associação.</param>
/// <param name="Descricao">Nulo = montada pelo sistema (taxa ou saldo da temporada).</param>
/// <param name="Parcelas">De 1 até o máximo do que está sendo cobrado. <b>0 = o máximo permitido</b> (o link automático da aprovação e dos avisos: a pessoa escolhe de 1x até esse teto na página do provedor); sem cartão, vale 1.</param>
/// <param name="PorDiretoria">Falso quando a própria pessoa gera o link (a associação pode permitir só a diretoria).</param>
public sealed record PedidoDeCobranca(IReadOnlyList<ItemPedido> Itens, int Parcelas, FormasDePagamento Formas, int? ValidadeEmDias,
    bool AvisarPorEmail, string? Descricao, string? CriadaPor, bool PorDiretoria);

/// <summary>
/// Cria, consulta e cancela cobranças por link de pagamento e dá baixa quando o provedor confirma. Fala só com o contrato
/// <see cref="IProvedorDePagamento"/>: nada aqui conhece a Rede nem a Stone. O provedor e a conta são sempre os da associação dona da cobrança.
/// </summary>
public class CobrancasOnlineServico(CampeonatoDbContext contexto, ProvedoresDePagamento provedores, IMediatorHandler mediator,
    IAuditoria auditoria, IPessoaRepository pessoas, ILogger<CobrancasOnlineServico> log, DevidoDaFichaServico devidoDaFicha, AvisosDeAssociacao avisosDeAssociacao)
{
    // Uma consulta por vez no processo: o verificador e um clique da diretoria não podem dar baixa duas vezes no mesmo link.
    private static readonly SemaphoreSlim Trava = new(1, 1);

    private static readonly TimeSpan IntervaloDaConsulta = TimeSpan.FromMinutes(1);
    private static readonly TimeSpan IntervaloDaConferenciaDeEstorno = TimeSpan.FromHours(6);
    private static readonly TimeSpan JanelaDeEstorno = TimeSpan.FromDays(30);

    // ------------------------------------------------------------------ criar

    /// <summary>
    /// Cria o link no provedor e guarda a cobrança. Taxa de ficha que já tem link ativo reaproveita esse link (não cria outro).
    /// A validade é a mais curta entre a escolhida, o máximo do provedor e (se houver taxa) a data limite da temporada.
    /// </summary>
    public async Task<CobrancaOnline> CriarAsync(PedidoDeCobranca pedido, CancellationToken ct)
    {
        if (pedido.Itens.Count == 0) throw new DomainException("Escolha o que cobrar");
        var hoje = RelogioLocal.Hoje;

        var ids = pedido.Itens.Select(i => i.InscricaoId).Distinct().ToList();
        var fichas = await contexto.Inscricoes
            .Include(i => i.Pagamentos).Include(i => i.Categorias)
            .Include(i => i.Temporada!).ThenInclude(t => t.Campeonato).ThenInclude(c => c.Associacao)
            .Where(i => ids.Contains(i.Id)).ToListAsync(ct);
        if (fichas.Count != ids.Count) throw new DomainException("Inscrição não encontrada");

        var associacao = fichas.Select(f => f.Temporada!.Campeonato.Associacao).DistinctBy(a => a.Id).Single_();
        if (!associacao.PagamentoOnlineHabilitado) throw new DomainException("O pagamento online não está habilitado nesta associação");
        var provedor = await provedores.AtivoAsync(associacao.Id, ct) ?? throw new DomainException("Esta associação ainda não configurou o provedor de pagamento (menu Pagamentos da associação)");
        if (!pedido.PorDiretoria && !associacao.PagamentoOnlinePessoaPodeGerar) throw new DomainException("Nesta associação, o link de pagamento é gerado pela diretoria");

        // ---- formas e parcelas
        var formas = pedido.Formas;
        if (formas.HasFlag(FormasDePagamento.Cartao) && !associacao.PagamentoOnlineAceitaCartao) throw new DomainException("Esta associação não aceita cartão no link");
        if (formas.HasFlag(FormasDePagamento.Pix) && !associacao.PagamentoOnlineAceitaPix) throw new DomainException("Esta associação não aceita Pix no link");
        // O provedor pode cobrar menos formas que a associação aceita (a Asaas só cobra cartão): a cobrança guarda só o que o link realmente oferece.
        formas &= provedor.FormasAceitas;
        if (formas == 0) throw new DomainException($"A {provedor.Nome} só cobra por cartão de crédito (o Pix é pago direto à associação). Ative o cartão em Pagamento online da associação");

        // ---- itens
        var itens = new List<(Guid InscricaoId, TipoPagamento Tipo, decimal Valor)>();
        var limitesDeParcelas = new List<int>();   // um por item: o máximo do tipo (taxa de associação, taxa de torneio ou custos finais)
        foreach (var item in pedido.Itens)
        {
            var ficha = fichas.Single(f => f.Id == item.InscricaoId);
            var temporada = ficha.Temporada!;
            if (item.Tipo == TipoPagamento.Taxa)
            {
                // Só vale reaproveitar o link do provedor e do ambiente em uso: o link de outro (por exemplo, o do simulador de antes da troca) não pode ir para a pessoa.
                var ativa = await CobrancaAtivaDaTaxaAsync(ficha.Id, hoje, provedor.Nome, provedor.Producao, ct);
                if (ativa is not null && pedido.Itens.Count == 1 && ativa.Itens.Count == 1) return ativa;   // reaproveita o link da taxa que já está ativo
                if (ativa is not null) throw new DomainException("Esta ficha já tem um link de taxa ativo. Cancele-o antes de gerar outro");
                var devido = await devidoDaFicha.CalcularAsync(ficha, temporada, ct);
                ValidarTaxaPendente(ficha, devido);
                if (devido.Anuidade > 0m && await LinkAtivoDaAnuidadeEmOutraFichaAsync(ficha, temporada, hoje, provedor.Nome, provedor.Producao, ct) is { } doutraFicha)
                {
                    // A anuidade é uma só por período: o link que já está ativo para ela, em outra inscrição da mesma pessoa, serve a esta também.
                    if (devido.Torneio <= 0m && pedido.Itens.Count == 1) return doutraFicha;
                    throw new DomainException("Esta pessoa já tem um link ativo com a anuidade do período, em outra inscrição. Pague-o primeiro: depois dele, a taxa desta inscrição passa a ser só a do torneio");
                }
                // Quem só quer se associar não tem data limite: o link vale até o máximo do provedor.
                if (LimiteDaTaxa(ficha) is { } limite && limite < hoje)
                    throw new DomainException("A data limite para pagar a taxa já passou. A diretoria pode registrar o pagamento à mão");
                itens.Add((ficha.Id, TipoPagamento.Taxa, devido.Total));
                limitesDeParcelas.Add(ParcelasNoCartao.DaTaxa(associacao, temporada, devido));
            }
            else
            {
                if (!ficha.CobrancaGerada) throw new DomainException("A cobrança final desta ficha ainda não foi gerada");
                var saldo = ficha.Saldo ?? 0m;
                var valor = item.Valor ?? throw new DomainException("Informe o valor a cobrar");
                if (valor <= 0m) throw new DomainException("O valor a cobrar deve ser maior que zero");
                var emAberto = await ValorEmLinksAtivosDoSaldoAsync(ficha.Id, hoje, ct);
                if (valor + emAberto > saldo + 0.001m)
                    throw new DomainException(emAberto > 0m
                        ? $"Esta ficha já tem links ativos que cobrem {Moeda(emAberto)} do saldo. Cancele-os ou cobre um valor menor"
                        : $"O valor passa do saldo em aberto ({Moeda(saldo)})");
                itens.Add((ficha.Id, TipoPagamento.Saldo, valor));
                limitesDeParcelas.Add(ParcelasNoCartao.DosCustosFinais(associacao, temporada));
            }
        }

        // ---- parcelas: o menor máximo entre os itens do pedido e o do provedor
        var maxParcelas = Math.Min(limitesDeParcelas.Min(), provedor.ParcelasMaximas);
        var parcelas = pedido.Parcelas == 0 ? (formas.HasFlag(FormasDePagamento.Cartao) ? maxParcelas : 1) : pedido.Parcelas;
        if (parcelas < 1 || parcelas > maxParcelas) throw new DomainException($"As parcelas do cartão devem ficar entre 1 e {maxParcelas} para o que está sendo cobrado");

        // ---- validade: a mais curta entre a escolhida, o máximo do provedor e a data limite da taxa
        var dias = pedido.ValidadeEmDias ?? associacao.PagamentoOnlineValidadePadraoEmDias;
        if (dias < 1 || dias > provedor.ValidadeMaximaEmDias) throw new DomainException($"A validade do link deve ficar entre 1 e {provedor.ValidadeMaximaEmDias} dias");
        var expiraEm = ValidadeDoLink(hoje, dias, provedor.ValidadeMaximaEmDias,
            pedido.Itens.Any(i => i.Tipo == TipoPagamento.Taxa) ? fichas.Select(LimiteDaTaxa).Min() : null);

        var cobranca = new CobrancaOnline(associacao.Id, provedor.Nome, provedor.Producao, itens, parcelas, formas, pedido.Descricao ?? DescricaoPadrao(pedido, fichas),
            expiraEm, pedido.CriadaPor, pedido.AvisarPorEmail, Relogio.UtcAgora);

        LinkCriado link;
        try
        {
            link = await provedor.CriarLinkAsync(new PedidoDeLink(cobranca.Valor, expiraEm, cobranca.Parcelas, formas, cobranca.Descricao, null, pedido.CriadaPor ?? "sistema", cobranca.Id.ToString()), ct);   // a referência permite achar a cobrança do sistema a partir do provedor
        }
        catch (ProvedorDePagamentoException ex)
        {
            log.LogWarning(ex, "Provedor {Provedor} não criou o link (fichas {Fichas}): {Motivo}", provedor.Nome, string.Join(", ", ids), ex.Message);
            throw new LinkDePagamentoNaoGeradoException(ex.Message, ex);
        }

        cobranca.DefinirLink(link.IdExterno, link.Url);
        contexto.CobrancasOnline.Add(cobranca);
        foreach (var f in fichas)
            auditoria.Registrar("LinkDePagamentoCriado", "Inscricao", f.Id,
                $"Link de {Moeda(cobranca.Valor)} ({provedor.Nome}) válido até {expiraEm:dd/MM/yyyy}: {cobranca.Descricao}");
        await contexto.SaveChangesAsync(ct);
        return cobranca;
    }

    /// <summary>
    /// Usado na aprovação, no lembrete e no aviso da taxa: devolve o link ativo da taxa da ficha ou gera um novo.
    /// Devolve nulo, e a mensagem segue sem link, só quando o link não se aplica: pagamento online desligado, ficha com link manual, taxa já paga,
    /// nada a cobrar, data limite vencida. Com o pagamento online ligado e a geração falhando (conta sem configuração, credencial recusada,
    /// provedor fora do ar), lança <see cref="LinkDePagamentoNaoGeradoException"/> com o motivo: quem chamou deve parar e não enviar a mensagem.
    /// </summary>
    public async Task<CobrancaOnline?> GarantirLinkDaTaxaAsync(Guid inscricaoId, CancellationToken ct)
    {
        var ficha = await contexto.Inscricoes.AsNoTracking().Where(i => i.Id == inscricaoId)
            .Select(i => new { i.LinkDePagamento, AssociacaoId = i.Temporada!.Campeonato.AssociacaoId, Habilitado = i.Temporada!.Campeonato.Associacao.PagamentoOnlineHabilitado,
                Cartao = i.Temporada!.Campeonato.Associacao.PagamentoOnlineAceitaCartao, Pix = i.Temporada!.Campeonato.Associacao.PagamentoOnlineAceitaPix })
            .FirstOrDefaultAsync(ct);
        if (ficha is null || !ficha.Habilitado || ficha.LinkDePagamento is not null) return null;

        try
        {
            if (!ficha.Cartao && !ficha.Pix)
                throw new LinkDePagamentoNaoGeradoException("o pagamento online está ligado, mas nenhuma forma de pagamento (cartão ou Pix) está aceita. Ajuste em Pagamento da associação.");
            if (await provedores.AtivoAsync(ficha.AssociacaoId, ct) is null)
                throw new LinkDePagamentoNaoGeradoException("o pagamento online está ligado, mas a conta do provedor não está pronta (sem credenciais salvas para o ambiente em uso, ou a chave de proteção do servidor mudou). Confira em Pagamento da associação e salve as credenciais de novo.");

            return await CriarAsync(new PedidoDeCobranca([new ItemPedido(inscricaoId, TipoPagamento.Taxa, null)], 0,
                LinksDePagamentoAjudaFormas(ficha.Cartao, ficha.Pix), null, AvisarPorEmail: false, Descricao: null, CriadaPor: "sistema", PorDiretoria: true), ct);
        }
        catch (LinkDePagamentoNaoGeradoException ex)
        {
            log.LogWarning("Link da taxa não gerado para a ficha {Ficha}: {Motivo}", inscricaoId, ex.Motivo);
            throw;
        }
        catch (DomainException ex) { log.LogInformation("Sem link da taxa para a ficha {Ficha} (não se aplica): {Motivo}", inscricaoId, ex.Message); return null; }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            log.LogError(ex, "Falha inesperada ao gerar o link da taxa da ficha {Ficha}", inscricaoId);
            throw new LinkDePagamentoNaoGeradoException("erro inesperado no servidor. Tente de novo; se continuar, avise o suporte.", ex);
        }
    }

    private static FormasDePagamento LinksDePagamentoAjudaFormas(bool cartao, bool pix) =>
        (cartao ? FormasDePagamento.Cartao : 0) | (pix ? FormasDePagamento.Pix : 0);

    /// <summary>A validade é o menor entre: hoje + dias escolhidos, hoje + máximo do provedor e a data limite da taxa (quando há).</summary>
    public static DateOnly ValidadeDoLink(DateOnly hoje, int dias, int maximoDoProvedor, DateOnly? dataLimiteDaTaxa)
    {
        var validade = hoje.AddDays(Math.Min(dias, maximoDoProvedor));
        return dataLimiteDaTaxa is { } limite && limite < validade ? limite : validade;
    }

    /// <summary>A data limite da taxa da temporada vale para quem participa do campeonato; quem só quer se associar não tem data limite.</summary>
    private static DateOnly? LimiteDaTaxa(Inscricao ficha) => ficha.SoAssociacao ? null : ficha.Temporada!.DataLimiteDaTaxa;

    private static void ValidarTaxaPendente(Inscricao ficha, DevidoDaFicha devido)
    {
        if (devido.Total <= 0m) throw new DomainException(devido.JaAssociado
            ? (ficha.SoAssociacao ? "Não há nada a cobrar: a pessoa já é associada neste período" : "Não há nada a cobrar: a pessoa já é associada neste período e o torneio não tem taxa")
            : (ficha.SoAssociacao ? "A anuidade do período ainda não foi definida" : "A taxa de inscrição da temporada ainda não foi definida"));
        if (ficha.TaxaPaga) throw new DomainException("A taxa desta inscrição já foi paga");
        var aprovada = ficha.SoAssociacao
            ? ficha.StatusAssociacao == StatusInscricaoCategoria.AguardandoPagamento
            : ficha.Categorias.Any(c => c.Status == StatusInscricaoCategoria.AguardandoPagamento);
        if (!aprovada) throw new DomainException("A inscrição ainda não foi aprovada: o link da taxa só é gerado depois da aprovação");
    }

    private static string DescricaoPadrao(PedidoDeCobranca pedido, IReadOnlyList<Inscricao> fichas)
    {
        var t = fichas[0].Temporada!;
        var nome = $"{t.Campeonato.Nome} {t.Rotulo}";
        if (pedido.Itens.All(i => i.Tipo == TipoPagamento.Taxa))
            return pedido.Itens.Count == 1 ? $"Taxa de inscrição {nome}" : $"Taxas de inscrição ({pedido.Itens.Count}) {nome}";
        return $"Saldo {nome}";
    }

    private async Task<CobrancaOnline?> LinkAtivoDaAnuidadeEmOutraFichaAsync(Inscricao ficha, Temporada temporada, DateOnly hoje, string nomeDoProvedor, bool producao, CancellationToken ct)
    {
        var periodoId = temporada.PeriodoId;
        return await contexto.CobrancasOnline.Include(c => c.Itens)
            .Where(c => c.Status == StatusDaCobranca.Criada && c.ExpiraEm >= hoje && c.Provedor == nomeDoProvedor && c.Producao == producao
                && c.Itens.Any(i => i.Tipo == TipoPagamento.Taxa && i.InscricaoId != ficha.Id
                    && contexto.Inscricoes.Any(f => f.Id == i.InscricaoId && f.PessoaId == ficha.PessoaId
                        && f.Temporada!.PeriodoId == periodoId && f.Temporada!.Publico != TipoDePublico.Aberto)))
            .OrderByDescending(c => c.CriadaEm).FirstOrDefaultAsync(ct);
    }

    private async Task<CobrancaOnline?> CobrancaAtivaDaTaxaAsync(Guid inscricaoId, DateOnly hoje, string nomeDoProvedor, bool producao, CancellationToken ct) =>
        await contexto.CobrancasOnline.Include(c => c.Itens)
            .Where(c => c.Status == StatusDaCobranca.Criada && c.ExpiraEm >= hoje && c.Provedor == nomeDoProvedor && c.Producao == producao
                        && c.Itens.Any(i => i.InscricaoId == inscricaoId && i.Tipo == TipoPagamento.Taxa))
            .OrderByDescending(c => c.CriadaEm).FirstOrDefaultAsync(ct);

    private async Task<decimal> ValorEmLinksAtivosDoSaldoAsync(Guid inscricaoId, DateOnly hoje, CancellationToken ct) =>
        await contexto.CobrancasOnline
            .Where(c => c.Status == StatusDaCobranca.Criada && c.ExpiraEm >= hoje)
            .SelectMany(c => c.Itens).Where(i => i.InscricaoId == inscricaoId && i.Tipo == TipoPagamento.Saldo)
            .Select(i => (decimal?)i.Valor).SumAsync(ct) ?? 0m;

    /// <summary>A própria pessoa gera o link de uma ficha dela (taxa ou saldo). Ficha de outra conta é tratada como inexistente.</summary>
    public async Task<CobrancaOnline> CriarDaPessoaAsync(string contaId, Guid inscricaoId, TipoPagamento tipo, decimal? valor, int parcelas,
        FormasDePagamento formas, int? validadeEmDias, CancellationToken ct)
    {
        await ConferirFichaDaPessoaAsync(contaId, inscricaoId, ct);
        return await CriarAsync(new PedidoDeCobranca([new ItemPedido(inscricaoId, tipo, valor)], parcelas, formas, validadeEmDias,
            AvisarPorEmail: true, Descricao: null, CriadaPor: "pessoa", PorDiretoria: false), ct);
    }

    public async Task<IReadOnlyList<object>> ListarDaPessoaAsync(string contaId, Guid inscricaoId, CancellationToken ct)
    {
        await ConferirFichaDaPessoaAsync(contaId, inscricaoId, ct);
        return await ListarDaFichaAsync(inscricaoId, ct);
    }

    private async Task ConferirFichaDaPessoaAsync(string contaId, Guid inscricaoId, CancellationToken ct)
    {
        var pessoa = await pessoas.ObterPorContaAsync(contaId, ct) ?? throw new DomainException("Cadastro não encontrado");
        if (!await contexto.Inscricoes.AnyAsync(i => i.Id == inscricaoId && i.PessoaId == pessoa.Id, ct))
            throw new DomainException("Inscrição não encontrada");
    }

    /// <summary>Links de uma ficha (mais recentes primeiro), com o que a tela precisa para mostrar o estado.</summary>
    public async Task<IReadOnlyList<object>> ListarDaFichaAsync(Guid inscricaoId, CancellationToken ct)
    {
        var hoje = RelogioLocal.Hoje;
        var lista = await contexto.CobrancasOnline.AsNoTracking().Include(c => c.Itens)
            .Where(c => c.Itens.Any(i => i.InscricaoId == inscricaoId)).OrderByDescending(c => c.CriadaEm).Take(30).ToListAsync(ct);
        return lista.Select(c => Resumo(c, hoje)).ToList();
    }

    /// <summary>Links que cobrem alguma das fichas dadas (a equipe do torneio aberto: um link pode cobrir a taxa de vários atletas).</summary>
    public async Task<IReadOnlyList<object>> ListarDasFichasAsync(IReadOnlyCollection<Guid> inscricaoIds, CancellationToken ct)
    {
        var hoje = RelogioLocal.Hoje;
        var lista = await contexto.CobrancasOnline.AsNoTracking().Include(c => c.Itens)
            .Where(c => c.Itens.Any(i => inscricaoIds.Contains(i.InscricaoId))).OrderByDescending(c => c.CriadaEm).Take(50).ToListAsync(ct);
        return lista.Select(c => Resumo(c, hoje)).ToList();
    }

    /// <summary>O que a tela precisa para oferecer o link: se está ligado e disponível, os limites e a data limite da taxa.</summary>
    public async Task<object> ConfiguracaoDaFichaAsync(Guid inscricaoId, CancellationToken ct, IReadOnlyCollection<Guid>? fichasDoLink = null)
    {
        var d = await contexto.Inscricoes.AsNoTracking().Where(i => i.Id == inscricaoId).Select(i => new
        {
            a = i.Temporada!.Campeonato.Associacao, t = i.Temporada!, limite = i.Adesao != null && i.Adesao.SemCategoria ? null : i.Temporada!.DataLimiteDaTaxa
        }).FirstOrDefaultAsync(ct);
        if (d is null) return new { Disponivel = false };
        var a = d.a;
        var provedor = await provedores.AtivoAsync(a.Id, ct);
        var tetoDoProvedor = provedor?.ParcelasMaximas ?? Associacao.MaximoDeParcelasNoCartao;
        // O máximo da taxa depende do que a ficha deve (anuidade e/ou torneio); o dos custos finais, só da temporada e da associação.
        // Link que cobre várias fichas (equipe): vale o menor máximo entre elas, porque uma pode dever a anuidade e outra não.
        var maximoDaTaxa = int.MaxValue;
        foreach (var id in fichasDoLink is { Count: > 0 } ? fichasDoLink : [inscricaoId])
        {
            var ficha = await contexto.Inscricoes.AsNoTracking().FirstAsync(i => i.Id == id, ct);
            var devido = await devidoDaFicha.CalcularAsync(ficha, d.t, ct);
            maximoDaTaxa = Math.Min(maximoDaTaxa, ParcelasNoCartao.DaTaxa(a, d.t, devido));
        }
        return new
        {
            Disponivel = provedor is not null && a.PagamentoOnlineHabilitado,
            Provedor = provedor?.Nome,
            MaximoDeParcelasDaTaxa = Math.Min(maximoDaTaxa, tetoDoProvedor),
            MaximoDeParcelasDosCustosFinais = Math.Min(ParcelasNoCartao.DosCustosFinais(a, d.t), tetoDoProvedor),
            ValidadePadraoEmDias = a.PagamentoOnlineValidadePadraoEmDias,
            ValidadeMaximaEmDias = provedor?.ValidadeMaximaEmDias ?? 15,
            a.PagamentoOnlinePessoaPodeGerar, AceitaCartao = a.PagamentoOnlineAceitaCartao && (provedor?.FormasAceitas.HasFlag(FormasDePagamento.Cartao) ?? true),
            AceitaPix = a.PagamentoOnlineAceitaPix && (provedor?.FormasAceitas.HasFlag(FormasDePagamento.Pix) ?? true),
            a.PagamentoOnlineBaixaAutomatica,
            DataLimiteDaTaxa = d.limite?.ToString("yyyy-MM-dd")
        };
    }

    public async Task<bool> PertenceAFichaAsync(Guid cobrancaId, Guid inscricaoId, CancellationToken ct) =>
        await contexto.CobrancasOnline.AnyAsync(c => c.Id == cobrancaId && c.Itens.Any(i => i.InscricaoId == inscricaoId), ct);

    public static object Resumo(CobrancaOnline c, DateOnly hoje) => new
    {
        c.Id, c.Provedor, c.Url, c.Valor, c.Parcelas, Formas = c.Formas.ToString(), c.Descricao,
        ExpiraEm = c.ExpiraEm.ToString("yyyy-MM-dd"),
        Status = c.Status == StatusDaCobranca.Criada && c.ExpiraEm < hoje ? StatusDaCobranca.Expirada.ToString() : c.Status.ToString(),
        Ativa = c.Ativa(hoje),
        CriadaEm = RelogioLocal.DeUtc(c.CriadaEm), PagaEm = RelogioLocal.DeUtc(c.PagaEm),
        c.CriadaPor, c.Atencao, c.OrigemDaBaixa, c.OrigemDoEstorno,
        Itens = c.Itens.Select(i => new { i.InscricaoId, Tipo = i.Tipo.ToString(), i.Valor })
    };

    // ------------------------------------------------------------------ cancelar

    public async Task CancelarAsync(Guid cobrancaId, string? usuario, CancellationToken ct)
    {
        var c = await contexto.CobrancasOnline.Include(x => x.Itens).FirstOrDefaultAsync(x => x.Id == cobrancaId, ct)
            ?? throw new DomainException("Link não encontrado");
        if (c.Status == StatusDaCobranca.Cancelada) return;
        if (c.Status == StatusDaCobranca.Paga) throw new DomainException("Este link já foi pago e não pode ser cancelado");
        if (c.Status == StatusDaCobranca.Criada && c.IdExterno is not null)
        {
            try { await (await provedores.ObterAsync(c.AssociacaoId, c.Provedor, c.Producao, ct)).CancelarAsync(c.IdExterno, ct); }
            // O provedor não conhece o link (o simulador da Rede, por exemplo, não guarda os links que criou): não há o que cancelar lá, e o link não pode continuar aberto aqui.
            catch (ProvedorDePagamentoException ex) when (ex.Status == 404) { log.LogInformation("Link {Id} não existe mais no provedor ({Provedor}); cancelado só no sistema", c.Id, c.Provedor); }
            catch (ProvedorDePagamentoException ex) { throw new DomainException(ex.Message); }
        }
        c.MarcarCancelada();
        foreach (var i in c.Itens.Select(x => x.InscricaoId).Distinct())
            auditoria.Registrar("LinkDePagamentoCancelado", "Inscricao", i, $"Link de {Moeda(c.Valor)} cancelado por {usuario ?? "sistema"}");
        if (c.AssociacaoDoPeriodoId is { } apCancelada)
            auditoria.Registrar("LinkDePagamentoCancelado", "AssociacaoDoPeriodo", apCancelada, $"Link de {Moeda(c.Valor)} cancelado por {usuario ?? "sistema"}");
        await contexto.SaveChangesAsync(ct);
    }

    // ------------------------------------------------------------------ estornar

    /// <summary>
    /// Pede ao provedor o estorno integral de um link já pago (devolve o dinheiro à pessoa). Nos custos finais, a baixa na ficha é desfeita quando o provedor
    /// confirma o estorno (pelo aviso dele ou pela consulta). Na taxa NÃO: estornar a taxa tira o atleta da efetivação, então a diretoria estorna o lançamento
    /// na ficha por decisão própria (Ver / estornar pagamentos).
    /// </summary>
    public async Task EstornarAsync(Guid cobrancaId, string? motivo, string? usuario, CancellationToken ct)
    {
        var c = await contexto.CobrancasOnline.Include(x => x.Itens).FirstOrDefaultAsync(x => x.Id == cobrancaId, ct)
            ?? throw new DomainException("Link não encontrado");
        if (c.Status != StatusDaCobranca.Paga || c.IdExterno is null) throw new DomainException("Só dá para estornar um link que já foi pago");

        IProvedorDePagamento provedor;
        try { provedor = await provedores.ObterAsync(c.AssociacaoId, c.Provedor, c.Producao, ct); }
        catch (ProvedorDePagamentoException ex) { throw new DomainException(ex.Message); }
        if (!provedor.PermiteEstorno) throw new DomainException($"A {c.Provedor} não faz estorno pelo sistema: estorne no painel dela");

        try { await provedor.EstornarAsync(c.IdExterno, new ReferenciaDaCobranca(c.Id.ToString(), c.Valor), motivo, ct); }
        catch (ProvedorDePagamentoException ex) { throw new DomainException(ex.Message); }

        c.RegistrarAtencao($"Estorno pedido à {c.Provedor} por {usuario ?? "diretoria"}. " + (c.AssociacaoDoPeriodoId is not null
            ? "O pagamento da anuidade não sai do pedido sozinho: estorne-o em Associados do período se for o caso"
            : c.Itens.Any(x => x.Tipo == TipoPagamento.Taxa)
            ? "A taxa não sai da ficha sozinha: estorne o lançamento na ficha (Ver / estornar pagamentos) se for o caso"
            : "A baixa na ficha é desfeita quando o provedor confirmar"));
        c.AgendarProximaConsulta(Relogio.UtcAgora.AddMinutes(1));
        foreach (var i in c.Itens.Select(x => x.InscricaoId).Distinct())
            auditoria.Registrar("LinkDePagamentoEstornoPedido", "Inscricao", i, $"Estorno de {Moeda(c.Valor)} pedido à {c.Provedor} por {usuario ?? "diretoria"}" + (string.IsNullOrWhiteSpace(motivo) ? "" : $": {motivo}"));
        if (c.AssociacaoDoPeriodoId is { } apEstorno)
            auditoria.Registrar("LinkDePagamentoEstornoPedido", "AssociacaoDoPeriodo", apEstorno, $"Estorno de {Moeda(c.Valor)} pedido à {c.Provedor} por {usuario ?? "diretoria"}" + (string.IsNullOrWhiteSpace(motivo) ? "" : $": {motivo}"));
        await contexto.SaveChangesAsync(ct);
    }

    // ------------------------------------------------------------------ consultar e dar baixa

    public const string OrigemManual = "consulta manual";
    public const string OrigemAutomatica = "consulta automática";

    /// <summary>
    /// Consulta o provedor e aplica o que mudou. Devolve a cobrança já atualizada. <paramref name="origem"/> diz de onde veio o pedido
    /// (consulta manual, consulta automática ou aviso do provedor com o nome do evento) e fica gravada na baixa e no estorno.
    /// </summary>
    public async Task<CobrancaOnline> AtualizarAsync(Guid cobrancaId, string origem, CancellationToken ct)
    {
        await Trava.WaitAsync(ct);
        try
        {
            var c = await contexto.CobrancasOnline.Include(x => x.Itens).FirstOrDefaultAsync(x => x.Id == cobrancaId, ct)
                ?? throw new DomainException("Link não encontrado");
            await AplicarAsync(c, origem, ct);
            return c;
        }
        finally { Trava.Release(); }
    }

    /// <summary>Usado pelo verificador: consulta cada link que já está na hora. Uma falha em um link não impede os outros.</summary>
    public async Task<int> VerificarPendentesAsync(CancellationToken ct)
    {
        await Trava.WaitAsync(ct);
        try
        {
            var agora = Relogio.UtcAgora;
            var ids = await contexto.CobrancasOnline.AsNoTracking()
                .Where(c => c.ProximaConsultaEm != null && c.ProximaConsultaEm <= agora)
                .OrderBy(c => c.ProximaConsultaEm).Select(c => c.Id).Take(50).ToListAsync(ct);
            foreach (var id in ids)
            {
                contexto.ChangeTracker.Clear();   // cada link começa com o estado atual do banco
                var c = await contexto.CobrancasOnline.Include(x => x.Itens).FirstAsync(x => x.Id == id, ct);
                try { await AplicarAsync(c, OrigemAutomatica, ct); }
                catch (Exception ex) when (ex is not OperationCanceledException)
                {
                    log.LogError(ex, "Erro ao consultar a cobrança {Id}", id);
                    contexto.ChangeTracker.Clear();
                    var de_novo = await contexto.CobrancasOnline.FirstAsync(x => x.Id == id, ct);
                    de_novo.AgendarProximaConsulta(Relogio.UtcAgora.Add(IntervaloDaConsulta * 5));
                    await contexto.SaveChangesAsync(ct);
                }
            }
            return ids.Count;
        }
        finally { Trava.Release(); }
    }

    private async Task AplicarAsync(CobrancaOnline c, string origem, CancellationToken ct)
    {
        var agora = Relogio.UtcAgora;
        if (c.IdExterno is null) { c.AgendarProximaConsulta(null); await contexto.SaveChangesAsync(ct); return; }

        var intervalo = IntervaloDaConsulta;
        SituacaoDoLink situacao;
        try
        {
            var provedor = await provedores.ObterAsync(c.AssociacaoId, c.Provedor, c.Producao, ct);
            intervalo = provedor.IntervaloDeConsulta;
            situacao = await provedor.ConsultarAsync(c.IdExterno, new ReferenciaDaCobranca(c.Id.ToString(), c.Valor), ct);
        }
        catch (ProvedorDePagamentoException ex)
        {
            log.LogWarning("Consulta da cobrança {Id} falhou: {Mensagem}", c.Id, ex.Message);
            c.AgendarProximaConsulta(agora.Add(intervalo * 2));
            await contexto.SaveChangesAsync(ct);
            return;
        }

        c.RegistrarConsulta(agora, situacao.DetalheBruto);

        switch (situacao.Status)
        {
            case StatusDaCobranca.Paga:
                c.MarcarPaga(situacao.PagaEmUtc ?? agora);
                if (!c.BaixaFeita) await DarBaixaAsync(c, origem, ct);
                break;

            case StatusDaCobranca.Estornada:
                if (c.Status != StatusDaCobranca.Estornada)
                {
                    await EstornarBaixaAsync(c, ct);
                    c.MarcarEstornada();
                    c.RegistrarOrigemDoEstorno(origem);
                }
                break;

            case StatusDaCobranca.Rejeitada: c.MarcarRejeitada(); break;
            case StatusDaCobranca.Cancelada: if (c.Status != StatusDaCobranca.Paga) c.MarcarCancelada(); break;
            case StatusDaCobranca.Expirada: c.MarcarExpirada(); break;
        }

        // Link que passou da validade sem ser pago: expira (o provedor pode continuar dizendo "criado").
        if (c.Status == StatusDaCobranca.Criada && c.ExpiraEm < RelogioLocal.Hoje) c.MarcarExpirada();

        c.AgendarProximaConsulta(ProximaConsulta(c, agora, intervalo));
        await contexto.SaveChangesAsync(ct);
    }

    private static DateTime? ProximaConsulta(CobrancaOnline c, DateTime agora, TimeSpan intervalo) => c.Status switch
    {
        StatusDaCobranca.Criada => agora.Add(intervalo),
        // Pago: continua de olho por 30 dias, para pegar um estorno feito depois.
        StatusDaCobranca.Paga when c.PagaEm is { } paga && agora - paga < JanelaDeEstorno => agora.Add(IntervaloDaConferenciaDeEstorno),
        _ => null
    };

    /// <summary>Lança a taxa ou o saldo de cada item que ainda não tem lançamento (idempotente: cada lançamento guarda o item de origem).</summary>
    private async Task DarBaixaAsync(CobrancaOnline c, string origem, CancellationToken ct)
    {
        if (c.AssociacaoDoPeriodoId is { } anuidadeDe) { await DarBaixaDaAnuidadeAsync(c, anuidadeDe, origem, ct); return; }
        var inscricaoIds = c.Itens.Select(i => i.InscricaoId).Distinct().ToList();
        var associacaoAutomatica = await BaixaAutomaticaAsync(inscricaoIds, ct);
        if (!associacaoAutomatica)
        {
            c.RegistrarAtencao("Pago pelo provedor. A baixa automática está desligada: registre o pagamento à mão");
            c.MarcarBaixaFeita(origem);
            await contexto.SaveChangesAsync(ct);
            return;
        }

        var dataLocal = DateOnly.FromDateTime(RelogioLocal.DeUtc(c.PagaEm ?? Relogio.UtcAgora));
        var problemas = new List<string>();
        foreach (var item in c.Itens)
        {
            if (await contexto.PagamentosInscricao.AnyAsync(p => p.ItemDaCobrancaId == item.Id, ct)) continue;

            var resultado = item.Tipo == TipoPagamento.Taxa
                ? await mediator.EnviarComando(new RegistrarPagamentoTaxaCommand { InscricaoId = item.InscricaoId, DataPagamento = dataLocal, AvisarPorEmail = c.AvisarPorEmail, ItemDaCobrancaId = item.Id, ValorRecebido = item.Valor })
                : await mediator.EnviarComando(new RegistrarPagamentoSaldoCommand { InscricaoId = item.InscricaoId, Valor = item.Valor, DataPagamento = dataLocal, ItemDaCobrancaId = item.Id });
            if (!resultado.IsValid)
                problemas.Add(string.Join("; ", resultado.Errors.Select(e => e.ErrorMessage)));
        }

        c.MarcarBaixaFeita(origem);
        var idsDosItens = c.Itens.Select(i => i.Id).ToList();
        var aMais = await contexto.PagamentosInscricao.AsNoTracking().Where(p => p.ItemDaCobrancaId != null && idsDosItens.Contains(p.ItemDaCobrancaId.Value) && p.ExcedenteRecebido > 0m)
            .SumAsync(p => p.ExcedenteRecebido, ct);
        if (aMais > 0m)
            c.RegistrarAtencao($"Pago a mais: {Moeda(aMais)} além do devido na baixa (a anuidade já estava paga por outra inscrição). Devolva ou compense e marque como resolvido na ficha");
        if (problemas.Count > 0)
            c.RegistrarAtencao("Pago pelo provedor, mas a baixa não coube na ficha: " + string.Join(" | ", problemas.Distinct()) + ". Confira e, se for pagamento em duplicidade, estorne no provedor");
        foreach (var i in inscricaoIds)
            auditoria.Registrar("LinkDePagamentoPago", "Inscricao", i, $"Link de {Moeda(c.Valor)} pago ({c.Provedor}, {c.IdExterno})" + (problemas.Count > 0 ? " com pendência de baixa" : "") + $"; confirmado por {origem}");
        await contexto.SaveChangesAsync(ct);
    }

    /// <summary>
    /// Fichas cuja taxa o provedor já devolveu no cartão (link estornado), mas cujo lançamento de taxa ainda está ativo na ficha: a diretoria precisa
    /// decidir se estorna o lançamento (Ver / estornar pagamentos), o que também tira o atleta da efetivação. Some quando o lançamento é estornado.
    /// </summary>
    public async Task<HashSet<Guid>> FichasComEstornoNoCartaoAAcertarAsync(IReadOnlyCollection<Guid> inscricaoIds, CancellationToken ct)
    {
        var itens = await contexto.CobrancasOnline.AsNoTracking()
            .Where(c => c.Status == StatusDaCobranca.Estornada)
            .SelectMany(c => c.Itens).Where(i => i.Tipo == TipoPagamento.Taxa && inscricaoIds.Contains(i.InscricaoId))
            .Select(i => new { i.Id, i.InscricaoId }).ToListAsync(ct);
        if (itens.Count == 0) return [];
        var idsDosItens = itens.Select(i => i.Id).ToList();
        var comLancamento = await contexto.PagamentosInscricao.AsNoTracking()
            .Where(p => p.EstornadoEm == null && p.ItemDaCobrancaId != null && idsDosItens.Contains(p.ItemDaCobrancaId.Value))
            .Select(p => p.ItemDaCobrancaId!.Value).ToListAsync(ct);
        var ativos = comLancamento.ToHashSet();
        return itens.Where(i => ativos.Contains(i.Id)).Select(i => i.InscricaoId).ToHashSet();
    }

    /// <summary>
    /// O provedor estornou um pagamento. O saldo é estornado na ficha; a taxa não, porque estornar a taxa tira o atleta da efetivação
    /// (e da equipe): fica avisado para a diretoria decidir.
    /// </summary>
    private async Task EstornarBaixaAsync(CobrancaOnline c, CancellationToken ct)
    {
        if (!c.BaixaFeita) return;
        if (c.AssociacaoDoPeriodoId is not null)
        {
            c.RegistrarAtencao("Estorno do provedor: o pagamento da anuidade não sai do pedido sozinho; estorne-o em Associados do período se for o caso");
            return;
        }
        var avisos = new List<string>();
        foreach (var item in c.Itens)
        {
            var ficha = await contexto.Inscricoes.Include(i => i.Pagamentos).Include(i => i.Categorias).FirstOrDefaultAsync(i => i.Id == item.InscricaoId, ct);
            var pagamento = ficha?.Pagamentos.FirstOrDefault(p => p.ItemDaCobrancaId == item.Id && p.Ativo);
            if (ficha is null || pagamento is null) continue;
            if (item.Tipo == TipoPagamento.Taxa) { avisos.Add("a taxa foi estornada pelo provedor: estorne-a na ficha se for o caso"); continue; }
            ficha.EstornarPagamento(pagamento.Id, $"Estornado pelo provedor ({c.Provedor}, link {c.IdExterno})", c.Provedor);
            auditoria.Registrar("LinkDePagamentoEstornado", "Inscricao", ficha.Id, $"Pagamento de {Moeda(pagamento.Valor)} estornado pelo provedor ({c.Provedor})");
        }
        if (avisos.Count > 0) c.RegistrarAtencao("Estorno do provedor: " + string.Join("; ", avisos.Distinct()));
    }

    // ------------------------------------------------------------------ anuidade da associação sem campeonato (pedido direto)

    /// <summary>O link ativo (aguardando pagamento e dentro da validade) da anuidade de um pedido direto, ou nulo.</summary>
    public async Task<CobrancaOnline?> LinkAtivoDaAnuidadeAsync(Guid associacaoDoPeriodoId, CancellationToken ct)
    {
        var hoje = RelogioLocal.Hoje;
        return await contexto.CobrancasOnline.AsNoTracking().Where(c => c.AssociacaoDoPeriodoId == associacaoDoPeriodoId && c.Status == StatusDaCobranca.Criada && c.ExpiraEm >= hoje)
            .OrderByDescending(c => c.CriadaEm).FirstOrDefaultAsync(ct);
    }

    /// <summary>
    /// Devolve o link ativo da anuidade do pedido direto ou cria um (cartão; o Pix só se o provedor cobrar). O pedido precisa estar aprovado e aguardando o pagamento.
    /// </summary>
    public async Task<CobrancaOnline> GarantirLinkDaAnuidadeAsync(Guid associacaoDoPeriodoId, bool porDiretoria, string? criadaPor, CancellationToken ct)
    {
        var a = await contexto.AssociacoesDoPeriodo.AsNoTracking().FirstOrDefaultAsync(x => x.Id == associacaoDoPeriodoId, ct) ?? throw new DomainException("Associação não encontrada");
        if (!a.Direta || a.Status != StatusDaAssociacao.AguardandoPagamento) throw new DomainException("O link da anuidade só existe para o pedido aprovado que aguarda o pagamento");
        var periodo = await contexto.PeriodosDaAssociacao.AsNoTracking().FirstAsync(p => p.Id == a.PeriodoId, ct);
        if (periodo.Anuidade is not > 0m) throw new DomainException("A anuidade do período ainda não foi definida");
        var associacao = await contexto.Associacoes.AsNoTracking().FirstAsync(x => x.Id == periodo.AssociacaoId, ct);
        if (!associacao.PagamentoOnlineHabilitado) throw new DomainException("O pagamento online não está habilitado nesta associação");
        if (!porDiretoria && !associacao.PagamentoOnlinePessoaPodeGerar) throw new DomainException("Nesta associação, o link de pagamento é gerado pela diretoria");
        var provedor = await provedores.AtivoAsync(associacao.Id, ct) ?? throw new DomainException("Esta associação ainda não configurou o provedor de pagamento (menu Pagamentos da associação)");

        var hoje = RelogioLocal.Hoje;
        var ativa = await contexto.CobrancasOnline.FirstOrDefaultAsync(c => c.AssociacaoDoPeriodoId == a.Id && c.Status == StatusDaCobranca.Criada && c.ExpiraEm >= hoje
            && c.Provedor == provedor.Nome && c.Producao == provedor.Producao, ct);
        if (ativa is not null) return ativa;

        var formas = (associacao.PagamentoOnlineAceitaCartao ? FormasDePagamento.Cartao : 0) | (associacao.PagamentoOnlineAceitaPix ? FormasDePagamento.Pix : 0);
        formas &= provedor.FormasAceitas;
        if (formas == 0) throw new DomainException($"A {provedor.Nome} só cobra por cartão de crédito. Ative o cartão em Pagamento online da associação");
        var parcelas = formas.HasFlag(FormasDePagamento.Cartao) ? Math.Max(1, Math.Min(ParcelasNoCartao.DaAssociacao(associacao), provedor.ParcelasMaximas)) : 1;
        var expiraEm = ValidadeDoLink(hoje, associacao.PagamentoOnlineValidadePadraoEmDias, provedor.ValidadeMaximaEmDias, null);
        var nome = await contexto.Pessoas.AsNoTracking().Where(p => p.Id == a.PessoaId).Select(p => p.Nome).FirstAsync(ct);

        var cobranca = CobrancaOnline.DaAnuidade(associacao.Id, a.Id, provedor.Nome, provedor.Producao, periodo.Anuidade.Value, parcelas, formas,
            $"Anuidade {periodo.Nome} - {nome}", expiraEm, criadaPor, Relogio.UtcAgora);
        LinkCriado link;
        try
        {
            link = await provedor.CriarLinkAsync(new PedidoDeLink(cobranca.Valor, expiraEm, cobranca.Parcelas, formas, cobranca.Descricao, null, criadaPor ?? "sistema", cobranca.Id.ToString()), ct);
        }
        catch (ProvedorDePagamentoException ex)
        {
            log.LogWarning(ex, "Provedor {Provedor} não criou o link da anuidade (associação {Associacao}): {Motivo}", provedor.Nome, a.Id, ex.Message);
            throw new LinkDePagamentoNaoGeradoException(ex.Message, ex);
        }
        cobranca.DefinirLink(link.IdExterno, link.Url);
        contexto.CobrancasOnline.Add(cobranca);
        auditoria.Registrar("LinkDePagamentoCriado", "AssociacaoDoPeriodo", a.Id, $"Link de {Moeda(cobranca.Valor)} ({provedor.Nome}) válido até {expiraEm:dd/MM/yyyy}: {cobranca.Descricao}");
        await contexto.SaveChangesAsync(ct);
        return cobranca;
    }

    /// <summary>Cancela os links ainda abertos da anuidade (o pagamento foi registrado à mão, o pedido foi recusado ou a aprovação foi desfeita).</summary>
    public async Task CancelarLinksAbertosDaAnuidadeAsync(Guid associacaoDoPeriodoId, string? usuario, CancellationToken ct)
    {
        var ids = await contexto.CobrancasOnline.AsNoTracking().Where(c => c.AssociacaoDoPeriodoId == associacaoDoPeriodoId && c.Status == StatusDaCobranca.Criada)
            .Select(c => c.Id).ToListAsync(ct);
        foreach (var id in ids)
            try { await CancelarAsync(id, usuario, ct); }
            catch (DomainException ex) { log.LogWarning("Link {Id} da anuidade não foi cancelado: {Motivo}", id, ex.Message); }
    }

    /// <summary>O provedor confirmou o pagamento: lança o pagamento da anuidade no pedido (idempotente) e avisa a pessoa.</summary>
    private async Task DarBaixaDaAnuidadeAsync(CobrancaOnline c, Guid associacaoDoPeriodoId, string origem, CancellationToken ct)
    {
        var a = await contexto.AssociacoesDoPeriodo.Include(x => x.Pagamentos).FirstOrDefaultAsync(x => x.Id == associacaoDoPeriodoId, ct);
        var baixaAutomatica = await contexto.Associacoes.Where(x => x.Id == c.AssociacaoId).Select(x => x.PagamentoOnlineBaixaAutomatica).FirstAsync(ct);
        if (a is null) c.RegistrarAtencao("Pago pelo provedor, mas o pedido de associação não existe mais: confira e estorne no provedor");
        else if (!baixaAutomatica) c.RegistrarAtencao("Pago pelo provedor. A baixa automática está desligada: registre o pagamento à mão");
        else if (a.Pagamentos.Any(p => p.CobrancaOnlineId == c.Id)) { /* já lançado */ }
        else if (a.Status != StatusDaAssociacao.AguardandoPagamento)
            c.RegistrarAtencao($"Pago pelo provedor, mas o pedido está {a.Status}: confira e, se for pagamento em duplicidade, estorne no provedor");
        else
        {
            var data = DateOnly.FromDateTime(RelogioLocal.DeUtc(c.PagaEm ?? Relogio.UtcAgora));
            var pagamento = a.RegistrarPagamento(c.Valor, data, c.Id);
            contexto.PagamentosDaAssociacao.Add(pagamento);   // filho novo de agregado rastreado: Add explícito
            auditoria.Registrar("LinkDePagamentoPago", "AssociacaoDoPeriodo", a.Id, $"Link de {Moeda(c.Valor)} pago ({c.Provedor}, {c.IdExterno}); confirmado por {origem}");
        }
        c.MarcarBaixaFeita(origem);
        await contexto.SaveChangesAsync(ct);

        if (a is { Status: StatusDaAssociacao.Efetivada } && baixaAutomatica && a.Pagamentos.Any(p => p.CobrancaOnlineId == c.Id))
        {
            var pessoa = await contexto.Pessoas.AsNoTracking().FirstOrDefaultAsync(p => p.Id == a.PessoaId, ct);
            var periodo = await contexto.PeriodosDaAssociacao.AsNoTracking().Where(p => p.Id == a.PeriodoId).Select(p => p.Nome).FirstAsync(ct);
            if (pessoa is not null) await avisosDeAssociacao.PagamentoConfirmadoAsync(pessoa, periodo, c.Valor, ct);
        }
    }

    private async Task<bool> BaixaAutomaticaAsync(IReadOnlyCollection<Guid> inscricaoIds, CancellationToken ct) =>
        await contexto.Inscricoes.Where(i => inscricaoIds.Contains(i.Id))
            .Select(i => i.Temporada!.Campeonato.Associacao.PagamentoOnlineBaixaAutomatica).AllAsync(x => x, ct);

    private static string Moeda(decimal v) => v.ToString("C2", new System.Globalization.CultureInfo("pt-BR"));
}

internal static class EnumerableExtensoes
{
    /// <summary>Exatamente um elemento: todas as fichas de uma cobrança precisam ser da mesma associação.</summary>
    public static T Single_<T>(this IEnumerable<T> origem)
    {
        var lista = origem.Take(2).ToList();
        if (lista.Count != 1) throw new DomainException("As fichas de uma mesma cobrança precisam ser da mesma associação");
        return lista[0];
    }
}
