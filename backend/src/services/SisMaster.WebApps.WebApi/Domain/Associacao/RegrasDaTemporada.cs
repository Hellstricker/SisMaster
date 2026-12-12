using SisMaster.Core.DomainObjects;

namespace SisMaster.WebApps.WebApi.Domain.Associacao;

/// <summary>
/// Regras que a temporada fixa para o torneio: a data em que se mede a idade, as regras de jogo (quarto, prorrogação, elenco, coringa) e a
/// bonificação do rodízio. Fica na mesma tabela da temporada (mesmas colunas de antes); só o código as enxerga como um grupo. Só a
/// <see cref="Temporada"/> altera: o grupo não tem regra de estado (temporada encerrada etc.), que é dela.
/// </summary>
public class RegrasDaTemporada
{
    /// <summary>
    /// Data em que se mede a idade das pessoas nesta temporada (padrão dos campeonatos master: 31/12 do ano da competição).
    /// Não depende do período nem das datas da competição: um atraso no calendário não muda a idade de ninguém.
    /// </summary>
    public DateOnly DataDeReferenciaDaIdade { get; private set; }

    /// <summary>Duração de cada um dos 4 períodos, em minutos (padrão FIBA: 10).</summary>
    public int DuracaoDoQuartoMinutos { get; private set; } = 10;

    /// <summary>Duração da prorrogação, em minutos (padrão FIBA: 5).</summary>
    public int DuracaoDaProrrogacaoMinutos { get; private set; } = 5;

    /// <summary>Tamanho do elenco de uma equipe inscrita (padrão 5 a 15).</summary>
    public int MinimoAtletasPorEquipe { get; private set; } = 5;
    public int MaximoAtletasPorEquipe { get; private set; } = 15;

    /// <summary>A temporada usa jogador coringa (cesta de campo vale +1). Desligado por padrão: a coluna do coringa só aparece na súmula quando está ligado.</summary>
    public bool UsaCoringa { get; private set; }

    /// <summary>Pontos extras por atleta que cumpriu o rodízio obrigatório. Zero desliga a bonificação.</summary>
    public decimal ValorBonificacaoPorAtleta { get; private set; }

    internal RegrasDaTemporada() { }

    internal RegrasDaTemporada(DateOnly dataDeReferenciaDaIdade) => DefinirDataDeReferenciaDaIdade(dataDeReferenciaDaIdade);

    internal void DefinirDataDeReferenciaDaIdade(DateOnly data)
    {
        Validacoes.ValidarMinimoMaximo(data.Year, 2000, 2100, "Data de referência da idade inválida");
        DataDeReferenciaDaIdade = data;
    }

    internal void DefinirRegrasDeJogo(int duracaoDoQuartoMinutos, int duracaoDaProrrogacaoMinutos, int minimoAtletasPorEquipe, int maximoAtletasPorEquipe, bool? usaCoringa)
    {
        Validacoes.ValidarMinimoMaximo(duracaoDoQuartoMinutos, 1, 20, "A duração do quarto deve ficar entre 1 e 20 minutos");
        Validacoes.ValidarMinimoMaximo(duracaoDaProrrogacaoMinutos, 1, 20, "A duração da prorrogação deve ficar entre 1 e 20 minutos");
        Validacoes.ValidarMinimoMaximo(minimoAtletasPorEquipe, 1, 30, "O mínimo de atletas por equipe deve ficar entre 1 e 30");
        if (maximoAtletasPorEquipe < minimoAtletasPorEquipe || maximoAtletasPorEquipe > 30)
            throw new DomainException("O máximo de atletas por equipe deve ser de pelo menos o mínimo e no máximo 30");
        MinimoAtletasPorEquipe = minimoAtletasPorEquipe;
        MaximoAtletasPorEquipe = maximoAtletasPorEquipe;
        DuracaoDoQuartoMinutos = duracaoDoQuartoMinutos;
        DuracaoDaProrrogacaoMinutos = duracaoDaProrrogacaoMinutos;
        if (usaCoringa is not null) UsaCoringa = usaCoringa.Value;   // nulo = mantém (quem não conhece a regra não a desliga sem querer)
    }

    internal void ConfigurarBonificacaoPorAtleta(decimal valor)
    {
        if (valor < 0)
            throw new DomainException("Valor da bonificação não pode ser negativo");
        ValorBonificacaoPorAtleta = valor;
    }
}
