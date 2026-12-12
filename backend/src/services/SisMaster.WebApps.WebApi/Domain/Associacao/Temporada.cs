using SisMaster.WebApps.WebApi.Domain;
using SisMaster.Core.DomainObjects;

namespace SisMaster.WebApps.WebApi.Domain.Associacao;

public class Temporada : Entity
{
    public Guid CampeonatoId { get; private set; }
    public StatusTemporada Status { get; private set; }
    public DateTime DataInicioInscricoes { get; private set; }
    public DateTime DataFimInscricoes { get; private set; }

    /// <summary>Datas de realização do campeonato. Opcionais: a temporada funciona sem elas.</summary>
    public DateTime? DataInicioCompeticao { get; private set; }
    public DateTime? DataFimCompeticao { get; private set; }

    /// <summary>Liga/desliga a aceitação de inscrições, independente do Status (exceto temporada encerrada).</summary>
    public bool InscricoesHabilitadas { get; private set; }

    /// <summary>Pontos extras por atleta que cumpriu o rodízio obrigatório. Zero desliga a bonificação.</summary>
    public decimal ValorBonificacaoPorAtleta { get; private set; }

    /// <summary>Taxa fixa paga uma vez por ficha ao ter a inscrição aceita. Nulo = a definir.</summary>
    public decimal? TaxaInscricao { get; private set; }

    /// <summary>Só associados (padrão) ou aberto a qualquer pessoa. Em temporada aberta, participar não cria vínculo de associado.</summary>
    public TipoDePublico Publico { get; private set; } = TipoDePublico.Associados;

    public bool Aberta => Publico == TipoDePublico.Aberto;

    /// <summary>Duração de cada um dos 4 períodos, em minutos (padrão FIBA: 10).</summary>
    public int DuracaoDoQuartoMinutos { get; private set; } = 10;

    /// <summary>Duração da prorrogação, em minutos (padrão FIBA: 5).</summary>
    public int DuracaoDaProrrogacaoMinutos { get; private set; } = 5;

    /// <summary>Tamanho do elenco de uma equipe inscrita (padrão 5 a 15).</summary>
    public int MinimoAtletasPorEquipe { get; private set; } = 5;
    public int MaximoAtletasPorEquipe { get; private set; } = 15;

    /// <summary>A temporada usa jogador coringa (cesta de campo vale +1). Desligado por padrão: a coluna do coringa só aparece na súmula quando está ligado.</summary>
    public bool UsaCoringa { get; private set; }

    /// <summary>O período da associação a que esta temporada pertence (o campeonato X no período Y). Pode haver mais de uma temporada do mesmo campeonato no mesmo período. Não muda depois de criada.</summary>
    public Guid PeriodoId { get; private set; }

    /// <summary>Carregado sempre junto com a temporada (inclusão automática no mapeamento).</summary>
    public PeriodoDaAssociacao Periodo { get; private set; } = null!;

    /// <summary>Nome opcional da edição, para distinguir mais de uma temporada do mesmo campeonato no mesmo período (ex.: "3º Torneio de Verão").</summary>
    public string? Edicao { get; private set; }

    public const int TamanhoMaximoDaEdicao = 80;

    /// <summary>
    /// Data em que se mede a idade das pessoas nesta temporada (padrão dos campeonatos master: 31/12 do ano da competição).
    /// Não depende do período nem das datas da competição: um atraso no calendário não muda a idade de ninguém.
    /// </summary>
    public DateOnly DataDeReferenciaDaIdade { get; private set; }

    /// <summary>Ano de exibição: o ano em que o período começa. Só o período tem o ano; a temporada não guarda outro.</summary>
    public int Ano => PeriodoCarregado().Inicio.Year;

    /// <summary>Como a temporada é chamada junto do campeonato: o nome do período e, se houver, a edição.</summary>
    public string Rotulo => Edicao is null ? PeriodoCarregado().Nome : $"{PeriodoCarregado().Nome} — {Edicao}";

    private PeriodoDaAssociacao PeriodoCarregado() =>
        Periodo ?? throw new InvalidOperationException("O período da temporada não foi carregado");

    /// <summary>Idade completa na data de referência da temporada.</summary>
    public int IdadeNaReferencia(DateOnly nascimento) => CalculoDeIdade.Em(nascimento, DataDeReferenciaDaIdade);

    public void DefinirDataDeReferenciaDaIdade(DateOnly data)
    {
        Validacoes.ValidarMinimoMaximo(data.Year, 2000, 2100, "Data de referência da idade inválida");
        DataDeReferenciaDaIdade = data;
    }

    public void DefinirEdicao(string? edicao)
    {
        var e = string.IsNullOrWhiteSpace(edicao) ? null : edicao.Trim();
        if (e is not null && e.Length > TamanhoMaximoDaEdicao)
            throw new DomainException($"O nome da edição deve ter até {TamanhoMaximoDaEdicao} caracteres");
        Edicao = e;
    }

    public Campeonato Campeonato { get; private set; } = null!;

    private List<TemporadaCategoria> _categorias = [];
    public IReadOnlyCollection<TemporadaCategoria> Categorias => _categorias.AsReadOnly();

    private readonly List<DescontoPorCombinacao> _descontos = [];
    public IReadOnlyCollection<DescontoPorCombinacao> Descontos => _descontos.AsReadOnly();

    /// <summary>
    /// Quando o cadastro de fases foi encerrado: a tabela de jogos do campeonato é montada a partir das fases.
    /// Encerrado: não se cria, exclui nem reordena fase, nem muda tipo/parâmetros (só o nome).
    /// </summary>
    public DateTime? CadastroFasesEncerradoEm { get; private set; }

    /// <summary>Quando a tabela de jogos foi gerada (Tela 8/9). A partir daí o encerramento é definitivo.</summary>
    public DateTime? TabelaJogosGeradaEm { get; private set; }

    public bool CadastroFasesEncerrado => CadastroFasesEncerradoEm is not null;
    public bool TabelaJogosGerada => TabelaJogosGeradaEm is not null;

    protected Temporada() { }

    public Temporada(Guid campeonatoId, Guid periodoId, DateOnly dataDeReferenciaDaIdade, DateTime dataInicioInscricoes, DateTime dataFimInscricoes,
        DateTime? dataInicioCompeticao = null, DateTime? dataFimCompeticao = null)
    {
        if (periodoId == Guid.Empty) throw new DomainException("Período inválido");
        DefinirDataDeReferenciaDaIdade(dataDeReferenciaDaIdade);
        if (dataFimInscricoes <= dataInicioInscricoes)
            throw new DomainException("Data fim das inscrições deve ser posterior à data início");
        ValidarDatasDaCompeticao(dataInicioCompeticao, dataFimCompeticao);

        CampeonatoId = campeonatoId;
        PeriodoId = periodoId;
        DataInicioInscricoes = dataInicioInscricoes;
        DataFimInscricoes = dataFimInscricoes;
        DataInicioCompeticao = dataInicioCompeticao;
        DataFimCompeticao = dataFimCompeticao;
        Status = StatusTemporada.InscricoesAbertas;
        InscricoesHabilitadas = true;
    }

    public void EncerrarInscricoes()
    {
        if (Status != StatusTemporada.InscricoesAbertas)
            throw new DomainException("Inscrições já estão encerradas");
        Status = StatusTemporada.InscricoesEncerradas;
        InscricoesHabilitadas = false;
    }

    /// <summary>Volta de "Inscrições encerradas" para "Inscrições abertas" (ex.: faltou gente). Com a tabela de jogos gerada, não. Cobranças já geradas não impedem: ao encerrar de novo, "Gerar cobranças" recalcula todas.</summary>
    public void ReabrirInscricoes()
    {
        if (Status != StatusTemporada.InscricoesEncerradas)
            throw new DomainException("Só dá para reabrir as inscrições de uma temporada com as inscrições encerradas");
        if (TabelaJogosGerada)
            throw new DomainException("Não é possível reabrir as inscrições: a tabela de jogos já foi gerada");
        Status = StatusTemporada.InscricoesAbertas;
        InscricoesHabilitadas = true;
    }

    public void Iniciar()
    {
        if (Status != StatusTemporada.InscricoesEncerradas)
            throw new DomainException("Temporada só pode ser iniciada após encerrar as inscrições");
        if (!TabelaJogosGerada)
            throw new DomainException("Gere a tabela de jogos antes de iniciar a temporada");
        Status = StatusTemporada.EmAndamento;
    }

    /// <param name="jogosEmAberto">Jogos agendados ou em andamento: a temporada só encerra com todos os jogos decididos.</param>
    public void Encerrar(int jogosEmAberto)
    {
        if (Status != StatusTemporada.EmAndamento)
            throw new DomainException("Temporada só pode ser encerrada se estiver em andamento");
        if (jogosEmAberto > 0)
            throw new DomainException(jogosEmAberto == 1
                ? "Há 1 jogo ainda não encerrado. Encerre, registre o W.O. ou dispense o jogo antes de encerrar a temporada"
                : $"Há {jogosEmAberto} jogos ainda não encerrados. Encerre, registre o W.O. ou dispense os jogos antes de encerrar a temporada");
        Status = StatusTemporada.Encerrada;
        InscricoesHabilitadas = false;
    }

    public void ValidarPermiteFormarEquipes()
    {
        if (Status == StatusTemporada.InscricoesAbertas)
            throw new DomainException("As equipes só podem ser formadas depois de encerradas as inscrições da temporada");
        if (Status == StatusTemporada.Encerrada)
            throw new DomainException("Temporada encerrada não aceita alteração de equipes");
    }

    /// <summary>Fases só podem ser planejadas depois de encerradas as inscrições e antes de a temporada encerrar.</summary>
    public void ValidarPermiteCadastrarFases()
    {
        if (Status == StatusTemporada.InscricoesAbertas)
            throw new DomainException("As fases só podem ser cadastradas depois de encerradas as inscrições da temporada");
        if (Status == StatusTemporada.Encerrada)
            throw new DomainException("Temporada encerrada não aceita alteração de fases");
    }

    public void ValidarCadastroFasesAberto()
    {
        ValidarPermiteCadastrarFases();
        if (CadastroFasesEncerrado)
            throw new DomainException("O cadastro de fases está encerrado");
    }

    public void EncerrarCadastroFases(bool existeFase)
    {
        ValidarCadastroFasesAberto();
        if (!existeFase)
            throw new DomainException("Cadastre ao menos uma fase antes de encerrar o cadastro");
        CadastroFasesEncerradoEm = Relogio.UtcAgora;
    }

    public void ValidarPodeGerarTabelaJogos()
    {
        ValidarPermiteCadastrarFases();
        if (!CadastroFasesEncerrado)
            throw new DomainException("Encerre o cadastro de fases antes de montar a tabela de jogos");
        if (TabelaJogosGerada)
            throw new DomainException("A tabela de jogos já foi gerada");
    }

    public void MarcarTabelaJogosGerada()
    {
        ValidarPodeGerarTabelaJogos();
        TabelaJogosGeradaEm = Relogio.UtcAgora;
    }

    public void ReabrirCadastroFases()
    {
        ValidarPermiteCadastrarFases();
        if (!CadastroFasesEncerrado)
            throw new DomainException("O cadastro de fases não está encerrado");
        if (TabelaJogosGerada)
            throw new DomainException("Não é possível reabrir: a tabela de jogos já foi gerada");
        CadastroFasesEncerradoEm = null;
    }

    /// <summary>Muda a janela de inscrições e as datas (opcionais) de realização do campeonato.</summary>
    public void AlterarDatas(DateTime inicioInscricoes, DateTime fimInscricoes, DateTime? inicioCompeticao, DateTime? fimCompeticao)
    {
        if (Status == StatusTemporada.Encerrada)
            throw new DomainException("Temporada encerrada não aceita alteração de datas");
        if (fimInscricoes <= inicioInscricoes)
            throw new DomainException("Data fim das inscrições deve ser posterior à data início");
        ValidarDatasDaCompeticao(inicioCompeticao, fimCompeticao);
        DataInicioInscricoes = inicioInscricoes;
        DataFimInscricoes = fimInscricoes;
        DataInicioCompeticao = inicioCompeticao;
        DataFimCompeticao = fimCompeticao;
    }

    private static void ValidarDatasDaCompeticao(DateTime? inicio, DateTime? fim)
    {
        if (inicio is not null && fim is not null && fim < inicio)
            throw new DomainException("A data de fim da competição não pode ser anterior à de início");
    }

    /// <summary>Estornar pagamento, desfazer aprovação, reabrir pedido e corrigir ficha não valem em temporada encerrada.</summary>
    public void ValidarPermiteAlterarInscricoes()
    {
        if (Status == StatusTemporada.Encerrada)
            throw new DomainException("Temporada encerrada não aceita alteração de inscrições");
    }

    public void ValidarAceitaInscricoes()
    {
        if (!InscricoesHabilitadas)
            throw new DomainException("As inscrições desta temporada não estão habilitadas");
    }

    /// <summary>A diretoria pode inscrever alguém mesmo com as inscrições encerradas ou desabilitadas; só não em temporada encerrada.</summary>
    public void ValidarAceitaInscricaoDaDiretoria()
    {
        if (Status == StatusTemporada.Encerrada)
            throw new DomainException("Temporada encerrada não aceita inscrições");
    }

    /// <param name="cobrancasGeradas">Com cobranças já geradas não se reabre a inscrição (a diretoria ainda pode inscrever por conta própria).</param>
    public void AlterarInscricoesHabilitadas(bool habilitadas, bool cobrancasGeradas = false)
    {
        if (Status == StatusTemporada.Encerrada)
            throw new DomainException("Temporada encerrada não aceita alteração de inscrições");
        if (habilitadas && cobrancasGeradas)
            throw new DomainException("Com as cobranças geradas não é possível reabrir as inscrições. Para incluir alguém, use a inscrição pela diretoria");
        InscricoesHabilitadas = habilitadas;
    }

    public void DefinirPublico(TipoDePublico publico)
    {
        if (Status == StatusTemporada.Encerrada)
            throw new DomainException("Temporada encerrada não aceita alteração do público");
        Publico = publico;
    }

    /// <summary>Regras de jogo da temporada. Quem já tem súmula criada não muda de duração: a súmula guarda a duração com que nasceu.</summary>
    public void DefinirRegrasDeJogo(int duracaoDoQuartoMinutos, int duracaoDaProrrogacaoMinutos, int minimoAtletasPorEquipe = 5, int maximoAtletasPorEquipe = 15, bool? usaCoringa = null)
    {
        if (Status == StatusTemporada.Encerrada)
            throw new DomainException("Temporada encerrada não aceita alteração das regras de jogo");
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

    /// <summary>Mês da primeira parcela da cobrança final (guardado como o dia 1 do mês). Nulo = sem plano: a cobrança final é um valor só.</summary>
    public DateOnly? PlanoPrimeiraParcela { get; private set; }
    public int? PlanoNumeroParcelas { get; private set; }

    /// <summary>Dia fixo do vencimento (1 a 28, para existir em todo mês).</summary>
    public int? PlanoDiaVencimento { get; private set; }

    public bool TemPlanoDePagamento => PlanoPrimeiraParcela is not null && PlanoNumeroParcelas is not null && PlanoDiaVencimento is not null;

    public const int MaximoDeParcelas = 24;

    // ---- Aviso de atraso nos jogos

    /// <summary>Avisa a diretoria, no jogo, que o atleta tem parcela atrasada. Só avisa: nunca impede de jogar.</summary>
    public bool AvisoDeAtrasoNosJogos { get; private set; } = true;

    /// <summary>Dias de atraso (da parcela vencida mais antiga em aberto) para o aviso aparecer.</summary>
    public int AvisoDeAtrasoDias { get; private set; } = 30;

    public void DefinirAvisoDeAtraso(bool avisoNosJogos, int avisoDias)
    {
        if (Status == StatusTemporada.Encerrada)
            throw new DomainException("Temporada encerrada não aceita alteração do aviso de atraso");
        if (avisoDias is < 1 or > 365)
            throw new DomainException("O aviso nos jogos deve valer de 1 a 365 dias de atraso");
        AvisoDeAtrasoNosJogos = avisoNosJogos;
        AvisoDeAtrasoDias = avisoDias;
    }

    /// <summary>Define (ou, com tudo vazio, remove) o plano de parcelas da cobrança final. As parcelas de cada ficha são calculadas a partir dele.</summary>
    public void DefinirPlanoDePagamento(DateOnly? primeiraParcela, int? numeroParcelas, int? diaVencimento)
    {
        if (Status == StatusTemporada.Encerrada)
            throw new DomainException("Temporada encerrada não aceita alteração do plano de pagamento");
        if (primeiraParcela is null && numeroParcelas is null && diaVencimento is null)
        {
            PlanoPrimeiraParcela = null;
            PlanoNumeroParcelas = null;
            PlanoDiaVencimento = null;
            return;
        }
        if (primeiraParcela is null || numeroParcelas is null || diaVencimento is null)
            throw new DomainException("Informe o mês da primeira parcela, o número de parcelas e o dia do vencimento");
        if (numeroParcelas is < 1 or > MaximoDeParcelas)
            throw new DomainException($"O número de parcelas deve ficar entre 1 e {MaximoDeParcelas}");
        if (diaVencimento is < 1 or > 28)
            throw new DomainException("O dia do vencimento deve ficar entre 1 e 28");
        PlanoPrimeiraParcela = new DateOnly(primeiraParcela.Value.Year, primeiraParcela.Value.Month, 1);
        PlanoNumeroParcelas = numeroParcelas;
        PlanoDiaVencimento = diaVencimento;
    }

    /// <summary>Último dia para pagar a taxa de inscrição (opcional). Os links de pagamento da taxa nunca valem além dela; depois dela o sistema não gera link novo.</summary>
    public DateOnly? DataLimiteDaTaxa { get; private set; }

    public void DefinirDataLimiteDaTaxa(DateOnly? data, DateOnly hoje)
    {
        if (Status == StatusTemporada.Encerrada)
            throw new DomainException("Temporada encerrada não aceita alteração da data limite da taxa");
        if (data is not null && data < hoje && data != DataLimiteDaTaxa)
            throw new DomainException("A data limite da taxa não pode ser anterior a hoje");
        DataLimiteDaTaxa = data;
    }

    public void DefinirTaxaInscricao(decimal? taxa)
    {
        if (Status == StatusTemporada.Encerrada)
            throw new DomainException("Temporada encerrada não aceita alteração de taxa");
        if (taxa is < 0)
            throw new DomainException("A taxa de inscrição não pode ser negativa");
        TaxaInscricao = taxa;
    }

    /// <summary>
    /// Desconto por indicação: cada inscrito efetivado que indicou outro ganha <see cref="IndicacaoPercentual"/> por indicação válida,
    /// até <see cref="IndicacaoLimitePercentual"/>. Nulo/zero = desligado (o site nem mostra o campo).
    /// </summary>
    public decimal? IndicacaoPercentual { get; private set; }
    public decimal? IndicacaoLimitePercentual { get; private set; }
    public bool IndicacaoHabilitada => IndicacaoPercentual is > 0;

    /// <summary>Liga (percentual e limite) ou desliga (percentual nulo ou zero) o desconto por indicação.</summary>
    public void ConfigurarIndicacao(decimal? percentual, decimal? limite)
    {
        if (Status == StatusTemporada.Encerrada)
            throw new DomainException("Temporada encerrada não aceita alteração do desconto por indicação");
        if (percentual is null or 0)
        {
            IndicacaoPercentual = null;
            IndicacaoLimitePercentual = null;
            return;
        }
        if (percentual is < 0 or > 100)
            throw new DomainException("O desconto por indicação deve estar entre 0 e 100%");
        if (limite is null or <= 0 or > 100)
            throw new DomainException("O desconto máximo deve estar entre 0 e 100%");
        if (limite < percentual)
            throw new DomainException("O desconto máximo não pode ser menor que o desconto de uma indicação");
        IndicacaoPercentual = percentual;
        IndicacaoLimitePercentual = limite;
    }

    /// <summary>Percentual de desconto de quem tem <paramref name="indicacoesValidas"/> indicações, respeitando o limite.</summary>
    public decimal PercentualPorIndicacoes(int indicacoesValidas) =>
        !IndicacaoHabilitada || indicacoesValidas <= 0
            ? 0m
            : Math.Min(indicacoesValidas * IndicacaoPercentual!.Value, IndicacaoLimitePercentual ?? IndicacaoPercentual.Value);

    /// <summary>Desconto por indicação sobre a base (total das categorias já descontada a combinação). A taxa fixa não entra.</summary>
    public decimal CalcularDescontoPorIndicacao(int indicacoesValidas, decimal baseDoDesconto) =>
        baseDoDesconto <= 0 ? 0m : Math.Round(baseDoDesconto * PercentualPorIndicacoes(indicacoesValidas) / 100m, 2);

    /// <summary>
    /// Define (ou atualiza) o desconto de uma combinação exata de categorias da temporada (ao menos 2).
    /// Devolve a entidade e se ela é nova, para o repositório adicioná-la explicitamente.
    /// </summary>
    public (DescontoPorCombinacao Desconto, bool Novo) DefinirDesconto(IReadOnlyCollection<Guid> temporadaCategoriaIds, TipoDesconto tipo, decimal valor)
    {
        if (Status == StatusTemporada.Encerrada)
            throw new DomainException("Temporada encerrada não aceita alteração de descontos");

        var ids = temporadaCategoriaIds.Distinct().ToList();
        if (ids.Count < 2)
            throw new DomainException("O desconto vale para uma combinação de ao menos 2 categorias");
        if (ids.Any(id => _categorias.All(c => c.Id != id)))
            throw new DomainException("Há categoria que não pertence a esta temporada");

        var existente = _descontos.FirstOrDefault(d => d.Cobre(ids));
        if (existente is not null)
        {
            existente.Atualizar(tipo, valor);
            return (existente, false);
        }

        var novo = new DescontoPorCombinacao(Id, ids, tipo, valor);
        _descontos.Add(novo);
        return (novo, true);
    }

    public DescontoPorCombinacao RemoverDesconto(Guid descontoId)
    {
        if (Status == StatusTemporada.Encerrada)
            throw new DomainException("Temporada encerrada não aceita alteração de descontos");

        var desconto = _descontos.FirstOrDefault(d => d.Id == descontoId)
            ?? throw new DomainException("Desconto não encontrado nesta temporada");
        _descontos.Remove(desconto);
        return desconto;
    }

    /// <summary>
    /// Desconto de quem joga exatamente estas categorias: só vale a combinação idêntica configurada; sem ela, não há desconto.
    /// </summary>
    public decimal CalcularDesconto(IReadOnlyCollection<Guid> temporadaCategoriaIds, decimal total) =>
        _descontos.FirstOrDefault(d => d.Cobre(temporadaCategoriaIds))?.Calcular(total) ?? 0m;

    public void ValidarPodeGerarCobranca()
    {
        if (InscricoesHabilitadas)
            throw new DomainException("Encerre/desabilite as inscrições antes de gerar as cobranças");
        if (Status == StatusTemporada.Encerrada)
            throw new DomainException("Temporada encerrada não aceita geração de cobranças");
    }

    public void ConfigurarBonificacaoPorAtleta(decimal valor)
    {
        if (valor < 0)
            throw new DomainException("Valor da bonificação não pode ser negativo");
        ValorBonificacaoPorAtleta = valor;
    }

    public TemporadaCategoria AdicionarCategoria(Categoria categoria)
    {
        if (Status != StatusTemporada.InscricoesAbertas)
            throw new DomainException("Categorias só podem ser adicionadas com as inscrições abertas");
        if (_categorias.Any(c => c.CategoriaId == categoria.Id))
            throw new DomainException("Categoria já adicionada nesta temporada");

        var tc = new TemporadaCategoria(Id, categoria);
        _categorias.Add(tc);
        return tc;
    }

    /// <summary>Tira a categoria da temporada. Quem chama confere antes que nada depende dela (pedidos, equipes, fases).</summary>
    public TemporadaCategoria RemoverCategoria(Guid categoriaId)
    {
        if (Status == StatusTemporada.Encerrada)
            throw new DomainException("Temporada encerrada não aceita alteração de categorias");

        var tc = _categorias.FirstOrDefault(c => c.CategoriaId == categoriaId)
            ?? throw new DomainException("Categoria não está vinculada a esta temporada");
        _categorias.Remove(tc);
        return tc;
    }

    public void ConfigurarElegibilidadeCategoria(Guid categoriaId, int idadeMinima, Sexo? sexo, bool aceitaAbaixoIdadeMinima)
    {
        if (Status == StatusTemporada.Encerrada)
            throw new DomainException("Temporada encerrada não aceita alteração de regras");

        var tc = _categorias.FirstOrDefault(c => c.CategoriaId == categoriaId)
            ?? throw new DomainException("Categoria não está vinculada a esta temporada");
        tc.ConfigurarElegibilidade(idadeMinima, sexo, aceitaAbaixoIdadeMinima);
    }

    public void DefinirComposicaoPorIdadeDaCategoria(Guid categoriaId, IEnumerable<ExigenciaDeIdade> exigencias)
    {
        if (Status == StatusTemporada.Encerrada)
            throw new DomainException("Temporada encerrada não aceita alteração de regras");
        var tc = _categorias.FirstOrDefault(c => c.CategoriaId == categoriaId)
            ?? throw new DomainException("Categoria não está vinculada a esta temporada");
        tc.DefinirComposicaoPorIdade(exigencias);
    }

    public void DefinirValorCategoria(Guid categoriaId, decimal? valor)
    {
        if (Status == StatusTemporada.Encerrada)
            throw new DomainException("Temporada encerrada não aceita alteração de valores");

        var tc = _categorias.FirstOrDefault(c => c.CategoriaId == categoriaId)
            ?? throw new DomainException("Categoria não está vinculada a esta temporada");
        tc.DefinirValor(valor);
    }
}
