using SisMaster.Core.DomainObjects;

namespace SisMaster.WebApps.WebApi.Domain.Associacao;

/// <summary>
/// Categoria participante de uma temporada. Nome, idade mínima, sexo e mínimos de rodízio são
/// copiados de <see cref="Categoria"/> na criação e ficam congelados — mudar o padrão da
/// associação não reescreve temporadas passadas. Inscrição, equipe e fase referenciam este
/// vínculo, nunca a Categoria direto.
/// </summary>
public class TemporadaCategoria : Entity
{
    public Guid TemporadaId { get; private set; }
    public Guid CategoriaId { get; private set; }

    public string Nome { get; private set; } = string.Empty;
    public int IdadeMinima { get; private set; }
    public Sexo? Sexo { get; private set; }

    /// <summary>Quando verdadeiro, idade abaixo do mínimo não exige justificativa de exceção.</summary>
    public bool AceitaAbaixoIdadeMinima { get; private set; }
    public int MinimoPeriodosEmQuadra { get; private set; }
    public int MinimoPeriodosForaQuadra { get; private set; }

    /// <summary>Valor cobrado por inscrição. Nulo = "a definir".</summary>
    public decimal? Valor { get; private set; }

    /// <summary>Composição de idade exigida de cada equipe (opcional): ex. "60x1;50x2". Nulo = sem exigência.</summary>
    public string? ComposicaoPorIdade { get; private set; }

    public IReadOnlyList<ExigenciaDeIdade> Exigencias => ExigenciaDeIdade.Ler(ComposicaoPorIdade);

    public Temporada Temporada { get; private set; } = null!;
    public Categoria Categoria { get; private set; } = null!;

    protected TemporadaCategoria() { }

    public TemporadaCategoria(Guid temporadaId, Categoria categoria)
    {
        TemporadaId = temporadaId;
        CategoriaId = categoria.Id;
        Nome = categoria.Nome;
        IdadeMinima = categoria.IdadeMinima;
        Sexo = categoria.Sexo;
        AceitaAbaixoIdadeMinima = categoria.AceitaAbaixoIdadeMinima;
        MinimoPeriodosEmQuadra = categoria.MinimoPeriodosEmQuadra;
        MinimoPeriodosForaQuadra = categoria.MinimoPeriodosForaQuadra;
    }

    /// <summary>
    /// Motivos pelos quais a pessoa foge do esperado para a categoria (idade abaixo do mínimo ou
    /// sexo diferente do exigido). Idade = idade completa na data de referência da temporada. Vazio = dentro do esperado.
    /// </summary>
    public IReadOnlyList<string> DescreverExcecoes(DateOnly nascimento, Sexo sexoPessoa, DateOnly dataDeReferenciaDaIdade)
    {
        var motivos = new List<string>();
        var idade = CalculoDeIdade.Em(nascimento, dataDeReferenciaDaIdade);
        if (!AceitaAbaixoIdadeMinima && idade < IdadeMinima)
            motivos.Add($"{Nome}: {idade} anos (mínimo {IdadeMinima})");
        if (Sexo is not null && sexoPessoa != Sexo)
            motivos.Add($"{Nome}: sexo diferente do exigido pela categoria");
        return motivos;
    }

    /// <summary>
    /// Ajusta a elegibilidade só desta temporada (categoria mista = sexo nulo; algumas edições aceitam
    /// atletas abaixo da idade mínima). Vale para as próximas aprovações; não altera a Categoria da associação.
    /// </summary>
    public void ConfigurarElegibilidade(int idadeMinima, Sexo? sexo, bool aceitaAbaixoIdadeMinima)
    {
        Validacoes.ValidarMinimoMaximo(idadeMinima, 0, 120, "Idade mínima inválida");
        IdadeMinima = idadeMinima;
        Sexo = sexo;
        AceitaAbaixoIdadeMinima = aceitaAbaixoIdadeMinima;
    }

    /// <summary>Define a composição de idade das equipes desta categoria. Lista vazia = sem exigência.</summary>
    public void DefinirComposicaoPorIdade(IEnumerable<ExigenciaDeIdade> exigencias)
    {
        var lista = exigencias.ToList();
        foreach (var e in lista)
        {
            Validacoes.ValidarMinimoMaximo(e.IdadeMinima, 1, 120, "Idade da exigência inválida");
            Validacoes.ValidarMinimoMaximo(e.Quantidade, 1, 30, "A quantidade de atletas da exigência deve ficar entre 1 e 30");
        }
        if (lista.Select(e => e.IdadeMinima).Distinct().Count() != lista.Count)
            throw new DomainException("Há duas exigências com a mesma idade");
        ComposicaoPorIdade = lista.Count == 0 ? null : ExigenciaDeIdade.Serializar(lista.OrderByDescending(e => e.IdadeMinima));
    }

    /// <summary>
    /// O que falta no elenco para cumprir a composição de idade (vazio = cumpre ou não há exigência). Cada atleta conta para uma
    /// exigência só: das maiores idades para as menores, usa-se os atletas mais velhos ainda não aproveitados.
    /// </summary>
    public IReadOnlyList<string> FaltasDeComposicao(IEnumerable<int> idadesDoElenco)
    {
        var faltas = new List<string>();
        var livres = idadesDoElenco.OrderByDescending(i => i).ToList();
        foreach (var e in Exigencias.OrderByDescending(x => x.IdadeMinima))
        {
            var usados = livres.Where(i => i >= e.IdadeMinima).Take(e.Quantidade).ToList();
            foreach (var u in usados) livres.Remove(u);
            var falta = e.Quantidade - usados.Count;
            if (falta > 0)
                faltas.Add($"{Nome}: faltam {falta} atleta{(falta == 1 ? "" : "s")} com {e.IdadeMinima}+ (a equipe exige {e.Quantidade})");
        }
        return faltas;
    }

    public void DefinirValor(decimal? valor)
    {
        if (valor is < 0)
            throw new DomainException("Valor da inscrição não pode ser negativo");
        Valor = valor;
    }
}
