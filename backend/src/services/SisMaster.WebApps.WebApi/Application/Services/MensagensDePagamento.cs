using SisMaster.Core.DomainObjects;
using SisMaster.WebApps.WebApi.Domain.Associacao;
using SisMaster.WebApps.WebApi.Domain.Participantes;

namespace SisMaster.WebApps.WebApi.Application.Services;

public enum TipoDeAviso
{
    Aprovacao,
    LembreteDeTaxa,
    Cobranca,
    TaxaConfirmada,
    Recusa,
    /// <summary>O e-mail "inscrição recebida" (protocolo, campeonato e categorias), para reenviar quando o primeiro não chegou.</summary>
    InscricaoRecebida
}

/// <summary>Uma mensagem pronta: o assunto serve ao e-mail; o texto é o mesmo no e-mail e no WhatsApp (sem saudação nem rodapé).</summary>
public sealed record AvisoMontado(TipoDeAviso Tipo, string Assunto, string Texto);

/// <summary>
/// Monta as mensagens de pagamento num lugar só (e-mail e WhatsApp usam o mesmo texto): valor, chave Pix da associação, link de pagamento
/// da ficha e o pedido para enviar o comprovante à diretoria. A baixa do pagamento continua manual.
/// </summary>
public class MensagensDePagamento(ITemporadaRepository temporadas, IAssociacaoRepository associacoes, CobrancasOnlineServico cobrancas, DevidoDaFichaServico devidoDaFicha, IConfiguration config)
{
    private string Site => (config["App:UrlPublica"] ?? "http://localhost:3000").TrimEnd('/');

    /// <summary>"R$ 500,00 (anuidade R$ 300,00 + taxa do torneio R$ 200,00)": o total, e de onde ele vem quando há anuidade.</summary>
    private static string? DescreverDevido(DevidoDaFicha d)
    {
        if (d.Total <= 0m) return null;
        return d.Anuidade > 0m && d.Torneio > 0m ? $"{Dinheiro(d.Total)} (anuidade {Dinheiro(d.Anuidade)} + taxa do torneio {Dinheiro(d.Torneio)})"
            : d.Anuidade > 0m ? $"{Dinheiro(d.Total)} (anuidade do período)"
            : Dinheiro(d.Total);
    }

    private static string Dinheiro(decimal v) => v.ToString("C2", new System.Globalization.CultureInfo("pt-BR"));

    private static string RotuloDaChave(TipoDeChavePix t) => t switch
    {
        TipoDeChavePix.Cnpj => "CNPJ",
        TipoDeChavePix.Cpf => "CPF",
        TipoDeChavePix.Email => "e-mail",
        TipoDeChavePix.Telefone => "telefone",
        _ => "chave aleatória"
    };

    private async Task<(Temporada temporada, Associacao? associacao)> CarregarAsync(Inscricao ficha, CancellationToken ct)
    {
        var temporada = await temporadas.ObterPorIdAsync(ficha.TemporadaId, ct) ?? throw new DomainException("Temporada não encontrada");
        var associacao = await associacoes.ObterPorIdAsync(temporada.Campeonato.AssociacaoId, ct);
        return (temporada, associacao);
    }

    /// <summary>Chave Pix, link e o pedido do comprovante. Vazio se a associação não tem Pix e a ficha não tem link (a mensagem fica sem essa parte).</summary>
    public async Task<string> BlocoDePagamentoAsync(Inscricao ficha, CancellationToken ct)
    {
        var (_, a) = await CarregarAsync(ficha, ct);
        return Bloco(ficha, a, await LinkOnlineDaTaxaAsync(ficha, ct));
    }

    /// <summary>Gera (ou reaproveita) o link online da taxa sem montar mensagem. Lança <see cref="LinkDePagamentoNaoGeradoException"/> se o pagamento online está ligado e o link não saiu.</summary>
    public async Task GarantirLinkAsync(Inscricao ficha, CancellationToken ct) => await LinkOnlineDaTaxaAsync(ficha, ct);

    /// <summary>Link de pagamento online da taxa (gerado agora se preciso). Só para fichas que ainda devem a taxa; nulo se não houver ou não se aplicar. Falha do provedor com o pagamento online ligado lança <see cref="LinkDePagamentoNaoGeradoException"/>.</summary>
    private async Task<LinkOnline?> LinkOnlineDaTaxaAsync(Inscricao ficha, CancellationToken ct)
    {
        if (ficha.TaxaPaga) return null;
        var c = await cobrancas.GarantirLinkDaTaxaAsync(ficha.Id, ct);
        return c?.Url is null ? null : new LinkOnline(c.Url, c.Valor, c.ExpiraEm, c.Formas, c.Parcelas);
    }

    private sealed record LinkOnline(string Url, decimal Valor, DateOnly ExpiraEm, Domain.Pagamentos.FormasDePagamento Formas, int Parcelas);

    /// <summary>
    /// "Como pagar": cada forma disponível (link online, Pix da associação, link manual) num bloco curto, numeradas quando há mais de uma.
    /// A chave Pix e o favorecido ficam nas linhas "Chave Pix (tipo): chave", "Favorecido: nome" e "Banco: nome".
    /// </summary>
    private static string Bloco(Inscricao ficha, Associacao? a, LinkOnline? online = null)
    {
        var opcoes = new List<string>();
        if (online is not null)
        {
            // O texto diz só o que o link oferece: a Asaas, por exemplo, só cobra cartão.
            var forma = online.Formas.HasFlag(Domain.Pagamentos.FormasDePagamento.Cartao) && online.Formas.HasFlag(Domain.Pagamentos.FormasDePagamento.Pix) ? "com cartão ou Pix"
                : online.Formas.HasFlag(Domain.Pagamentos.FormasDePagamento.Pix) ? "com Pix" : "com cartão de crédito";
            var parcelas = online.Formas.HasFlag(Domain.Pagamentos.FormasDePagamento.Cartao) && online.Parcelas > 1 ? $" · cartão em até {online.Parcelas}x" : "";
            opcoes.Add($"Online, {forma}:\n{online.Url}\nValor: {Dinheiro(online.Valor)} · válido até {online.ExpiraEm:dd/MM/yyyy}{parcelas}");
        }
        if (a?.ChavePix is not null && a.TipoChavePix is { } tipo)
        {
            var pix = $"Pix direto para a associação:\nChave Pix ({RotuloDaChave(tipo)}): {a.ChavePix}";
            if (a.FavorecidoPix is not null) pix += $"\nFavorecido: {a.FavorecidoPix}";
            if (a.BancoPix is not null) pix += $"\nBanco: {a.BancoPix}";
            opcoes.Add(pix);
        }
        if (ficha.LinkDePagamento is not null)
        {
            opcoes.Add($"Link de pagamento da associação:\n{ficha.LinkDePagamento}");
        }
        if (opcoes.Count == 0) return string.Empty;

        var corpo = opcoes.Count == 1 ? opcoes[0] : string.Join("\n\n", opcoes.Select((o, i) => $"{i + 1}) {o}"));
        // O comprovante vai sempre para a diretoria, qualquer que seja a forma de pagamento e mesmo quando o sistema confirma sozinho.
        const string fecho = "Depois de pagar, envie o comprovante para a diretoria da associação, que confirma o pagamento.";
        return $"Como pagar:\n\n{corpo}\n\n{fecho}";
    }

    public async Task<AvisoMontado> MontarAsync(Inscricao ficha, TipoDeAviso tipo, CancellationToken ct)
    {
        var (temporada, a) = await CarregarAsync(ficha, ct);
        var referencia = AvisosDeInscricao.Referencia(ficha);
        var linkOnline = tipo is TipoDeAviso.Aprovacao or TipoDeAviso.LembreteDeTaxa ? await LinkOnlineDaTaxaAsync(ficha, ct) : null;
        var bloco = Bloco(ficha, a, linkOnline);
        var devido = await devidoDaFicha.CalcularAsync(ficha, temporada, ct);
        var taxa = DescreverDevido(devido);
        string Com(string texto) => bloco.Length > 0 ? $"{texto}\n\n{bloco}" : texto;

        switch (tipo)
        {
            case TipoDeAviso.Aprovacao:
            {
                var aprovados = ficha.SoAssociacao
                    ? (ficha.StatusAssociacao is StatusInscricaoCategoria.AguardandoPagamento or StatusInscricaoCategoria.Efetivada ? ["a sua associação"] : [])
                    : ficha.Categorias.Where(c => c.Status is StatusInscricaoCategoria.AguardandoPagamento or StatusInscricaoCategoria.Efetivada)
                        .Select(c => c.TemporadaCategoria.Nome).ToList();
                if (aprovados.Count == 0) throw new DomainException("Esta inscrição ainda não foi aprovada");
                var o = ficha.SoAssociacao ? "Boa notícia: o seu pedido de associação foi aprovado!" : $"Boa notícia: o seu pedido em {string.Join(", ", aprovados)} foi aprovado!";
                if (!ficha.SoAssociacao)
                    o += TextosDeEmail.OutrosPedidos(
                        ficha.Categorias.Where(c => c.Status == StatusInscricaoCategoria.Pendente).Select(c => c.TemporadaCategoria.Nome).ToList(),
                        ficha.Categorias.Where(c => c.Status == StatusInscricaoCategoria.Recusada).Select(c => (c.TemporadaCategoria.Nome, c.MotivoRecusa)).ToList());
                if (ficha.TaxaPaga) return new(tipo, $"Inscrição aprovada — {referencia}", $"{o}\n\nA taxa já estava paga: a inscrição já está efetivada.");
                if (devido.NadaADever) return new(tipo, $"Inscrição aprovada — {referencia}", $"{o}\n\nNão há nada a pagar: a inscrição já está efetivada.");
                return new(tipo, $"Inscrição aprovada — {referencia}",
                    Com($"{o}\n\nPara efetivar a inscrição, falta pagar a taxa de inscrição{(taxa is null ? "" : $" de {taxa}")}."));
            }
            case TipoDeAviso.LembreteDeTaxa:
                if (ficha.TaxaPaga) throw new DomainException("A taxa desta inscrição já foi paga");
                if (!(ficha.SoAssociacao ? ficha.StatusAssociacao == StatusInscricaoCategoria.AguardandoPagamento
                        : ficha.Categorias.Any(c => c.Status == StatusInscricaoCategoria.AguardandoPagamento)))
                    throw new DomainException("Esta inscrição não está aguardando o pagamento da taxa");
                return new(tipo, $"Lembrete de pagamento — {referencia}",
                    Com($"Passando para lembrar: ainda falta pagar a taxa de inscrição{(taxa is null ? "" : $" de {taxa}")} para efetivar a sua inscrição."));
            case TipoDeAviso.Cobranca:
            {
                if (!ficha.CobrancaGerada) throw new DomainException("A cobrança final ainda não foi gerada");
                var saldo = ficha.Saldo ?? 0m;
                if (saldo <= 0) throw new DomainException("Não há saldo em aberto nesta inscrição");
                return new(tipo, $"Cobrança da inscrição — {referencia}",
                    Com($"A cobrança final da sua inscrição foi gerada: valor final {Dinheiro(ficha.ValorFinal ?? 0m)}, já pago {Dinheiro(ficha.TotalPago)}. Saldo a pagar: {Dinheiro(saldo)}."));
            }
            case TipoDeAviso.TaxaConfirmada:
            {
                if (!ficha.TaxaPaga) throw new DomainException("A taxa desta inscrição ainda não foi paga");
                var efetivadas = ficha.Categorias.Where(c => c.Status == StatusInscricaoCategoria.Efetivada).Select(c => c.TemporadaCategoria.Nome).ToList();
                return new(tipo, $"Pagamento confirmado — {referencia}", TextosDeEmail.TaxaConfirmada(efetivadas, ficha.AssociacaoEfetivada, Site));
            }
            case TipoDeAviso.InscricaoRecebida:
            {
                var categorias = ficha.Categorias.Select(c => c.TemporadaCategoria.Nome).ToList();
                var onde = $"{temporada.Campeonato?.Nome} {temporada.Rotulo} {(categorias.Count > 0 ? $"({string.Join(", ", categorias)})" : "(só associação, sem categoria)")}";
                return new(tipo, $"Inscrição recebida — {referencia}", TextosDeEmail.InscricaoRecebida(onde, a?.Nome, ficha.Protocolo));
            }
            default:
            {
                if (ficha.SoAssociacao)
                {
                    if (ficha.StatusAssociacao != StatusInscricaoCategoria.Recusada) throw new DomainException("Esta inscrição não foi recusada");
                    return new(tipo, $"Associação recusada — {referencia}",
                        TextosDeEmail.AssociacaoRecusada(ficha.MotivoRecusaAssociacao));
                }
                var recusadas = ficha.Categorias.Where(c => c.Status == StatusInscricaoCategoria.Recusada).ToList();
                if (recusadas.Count == 0) throw new DomainException("Esta inscrição não tem pedido recusado");
                return new(tipo, $"Inscrição recusada — {referencia}",
                    TextosDeEmail.Recusada(recusadas.Select(c => (c.TemporadaCategoria.Nome, c.MotivoRecusa)).ToList(), Site));
            }
        }
    }

    /// <summary>Telefone da ficha no formato do wa.me (só dígitos, com o 55 do Brasil). Nulo se faltar DDD ou número.</summary>
    public static string? TelefoneParaWhatsapp(string? telefone)
    {
        var d = new string((telefone ?? string.Empty).Where(char.IsDigit).ToArray());
        if (d.StartsWith("55") && d.Length is 12 or 13) return d;
        return d.Length is 10 or 11 ? "55" + d : null;
    }

    /// <summary>Texto do WhatsApp: saudação + mensagem (sem o rodapé do e-mail).</summary>
    public static string TextoDoWhatsapp(Inscricao ficha, AvisoMontado aviso) =>
        $"Olá, {ficha.Pessoa.Nome.Split(' ')[0]}!\n\n{aviso.Texto}";
}
