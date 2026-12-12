using SisMaster.WebApps.WebApi.Domain;
using SisMaster.Core.DomainObjects;
using SisMaster.WebApps.WebApi.Domain.Sumula.Enums;

namespace SisMaster.WebApps.WebApi.Domain.Sumula;

/// <summary>
/// A súmula de um jogo: a relação dos jogadores (dois <see cref="Time"/>), os eventos, o placar e as faltas, o período e o
/// status — mais o estado de operação da mesa (cronômetro, shot clock e posse). Ligada 1:1 ao Jogo do campeonato.
/// Ciclo: EmPreparacao (a relação ainda pode mudar) → EmAndamento → Intervalo → Encerrada.
/// </summary>
public class Sumula : Entity, IAggregateRoot
{
    public Guid JogoId { get; private set; }
    public Guid TimeCasaId { get; private set; }
    public Guid TimeVisitanteId { get; private set; }
    public StatusSumula Status { get; private set; }
    public Periodo PeriodoAtual { get; private set; }
    public int PlacarCasa { get; private set; }
    public int PlacarVisitante { get; private set; }
    public int FaltasCasa { get; private set; }
    public int FaltasVisitante { get; private set; }

    // Cronômetro: armazenados para reconstrução do estado
    public bool CronometroAtivo { get; private set; }
    public double CronometroSegundosRestantes { get; private set; }
    public DateTime? CronometroIniciadoEm { get; private set; }
    public double CronometroSegundosAoIniciar { get; private set; }

    // Shot clock
    public bool ShotClockAtivo { get; private set; }
    public double ShotClockSegundosRestantes { get; private set; }
    public DateTime? ShotClockIniciadoEm { get; private set; }
    public double ShotClockSegundosAoIniciar { get; private set; }

    // Duração dos períodos, copiada da temporada ao criar a súmula (mudar a regra depois não altera súmulas existentes)
    public int DuracaoDoQuartoSegundos { get; private set; } = 600;
    public int DuracaoDaProrrogacaoSegundos { get; private set; } = 300;

    // Posse
    public bool PosseCasa { get; private set; }

    private readonly List<EventoSumula> _eventos = [];
    public IReadOnlyCollection<EventoSumula> Eventos => _eventos.AsReadOnly();

    private readonly List<Substituicao> _substituicoes = [];
    public IReadOnlyCollection<Substituicao> Substituicoes => _substituicoes.AsReadOnly();

    private readonly List<Time> _times = [];
    public IReadOnlyCollection<Time> Times => _times.AsReadOnly();

    protected Sumula() { }

    /// <summary>Cria a súmula de um jogo, com os dois times ainda sem relação (estado EmPreparacao).</summary>
    public Sumula(Guid jogoId, Guid equipeCasaId, string nomeCasa, string? corCasa, Guid equipeVisitanteId, string nomeVisitante, string? corVisitante,
        int duracaoDoQuartoMinutos = 10, int duracaoDaProrrogacaoMinutos = 5)
    {
        if (equipeCasaId == equipeVisitanteId)
            throw new DomainException("Casa e visitante não podem ser a mesma equipe");

        Validacoes.ValidarMinimoMaximo(duracaoDoQuartoMinutos, 1, 20, "Duração do quarto inválida");
        Validacoes.ValidarMinimoMaximo(duracaoDaProrrogacaoMinutos, 1, 20, "Duração da prorrogação inválida");
        DuracaoDoQuartoSegundos = duracaoDoQuartoMinutos * 60;
        DuracaoDaProrrogacaoSegundos = duracaoDaProrrogacaoMinutos * 60;

        JogoId = jogoId;
        var casa = new Time(Id, LadoTime.Casa, equipeCasaId, nomeCasa, corCasa);
        var visitante = new Time(Id, LadoTime.Visitante, equipeVisitanteId, nomeVisitante, corVisitante);
        _times.Add(casa);
        _times.Add(visitante);
        TimeCasaId = casa.Id;
        TimeVisitanteId = visitante.Id;

        Status = StatusSumula.EmPreparacao;
        PeriodoAtual = Periodo.Primeiro;
        CronometroSegundosRestantes = DuracaoDoQuartoSegundos;
        ShotClockSegundosRestantes = 24;
        PosseCasa = true;
    }

    public Time TimeDoLado(LadoTime lado) => _times.First(t => t.Lado == lado);

    public Jogador? ObterJogador(Guid jogadorId) => _times.SelectMany(t => t.Jogadores).FirstOrDefault(j => j.Id == jogadorId);

    // ---------- relação dos jogadores (só enquanto EmPreparacao) ----------

    /// <summary>
    /// Substitui a relação de um dos times (comissão, capitão e jogadores). Pode ser salva incompleta; só o início da súmula exige tudo.
    /// Devolve os jogadores que saíram e os que entraram, para o repositório aplicar explicitamente.
    /// </summary>
    public (List<Jogador> Removidos, List<Jogador> Adicionados) SalvarRelacao(
        LadoTime lado, string? tecnico, string? auxiliarTecnico, IReadOnlyList<RelacionadoNovo> relacionados, Guid? capitaoAtletaId)
    {
        if (Status != StatusSumula.EmPreparacao)
            throw new DomainException("A relação dos jogadores só pode mudar antes de a súmula ser iniciada");
        return TimeDoLado(lado).SubstituirRelacao(tecnico, auxiliarTecnico, relacionados, capitaoAtletaId);
    }

    /// <summary>Pendências para iniciar, por lado (vazio = pronto).</summary>
    public IReadOnlyDictionary<LadoTime, IReadOnlyList<string>> Pendencias() =>
        _times.ToDictionary(t => t.Lado, t => t.Pendencias());

    /// <summary>Inicia a súmula: exige as duas relações completas; a partir daqui a relação trava.</summary>
    public void Iniciar()
    {
        if (Status != StatusSumula.EmPreparacao)
            throw new DomainException("A súmula já foi iniciada");

        var faltas = _times.Where(t => t.Pendencias().Count > 0)
            .Select(t => $"{t.Nome}: {string.Join(", ", t.Pendencias())}").ToList();
        if (faltas.Count > 0)
            throw new DomainException($"Complete a relação antes de iniciar — {string.Join("; ", faltas)}");

        Status = StatusSumula.EmAndamento;
    }

    // ---------- operação da mesa ----------

    public void IniciarCronometro()
    {
        if (Status == StatusSumula.EmPreparacao)
            throw new DomainException("Inicie a súmula (com a relação dos jogadores) antes de começar o cronômetro");
        if (Status == StatusSumula.Encerrada)
            throw new DomainException("Súmula já encerrada");

        Status = StatusSumula.EmAndamento;
        CronometroAtivo = true;
        CronometroIniciadoEm = Relogio.UtcAgora;
        CronometroSegundosAoIniciar = CronometroSegundosRestantes;

        // Se o período acaba antes que o shot clock pudesse estourar, ele não liga: só o cronômetro de jogo importa daqui pra frente.
        if (!ShotClockAtivo && CronometroSegundosRestantes >= ShotClockSegundosRestantes)
        {
            ShotClockAtivo = true;
            ShotClockIniciadoEm = Relogio.UtcAgora;
            ShotClockSegundosAoIniciar = ShotClockSegundosRestantes;
        }
    }

    public void PausarCronometro()
    {
        if (!CronometroAtivo) return;

        CronometroSegundosRestantes = CalcularSegundosRestantesCronometro();
        CronometroAtivo = false;
        CronometroIniciadoEm = null;

        ShotClockSegundosRestantes = CalcularSegundosRestantesShotClock();
        ShotClockAtivo = false;
        ShotClockIniciadoEm = null;
    }

    /// <summary>
    /// Reinicia o shot clock para o início de uma posse. Se o tempo restante do período for menor que <paramref name="segundos"/>,
    /// o período acaba antes que o shot clock pudesse estourar: ele não liga (fica "—" nas telas) e só o cronômetro de jogo vale.
    /// </summary>
    public void ResetarShotClock(int segundos = 24)
    {
        Validacoes.ValidarMinimoMaximo(segundos, 1, 24, "Shot clock deve estar entre 1 e 24 segundos");

        ShotClockSegundosRestantes = segundos;
        if (CronometroAtivo && CalcularSegundosRestantesCronometro() >= segundos)
        {
            ShotClockAtivo = true;
            ShotClockIniciadoEm = Relogio.UtcAgora;
            ShotClockSegundosAoIniciar = segundos;
        }
        else
        {
            ShotClockAtivo = false;
            ShotClockIniciadoEm = null;
        }
    }

    /// <summary>Duração do período atual, em segundos (exposta para as telas da mesa).</summary>
    public int DuracaoDoPeriodoAtualSegundos => DuracaoDoPeriodo;

    /// <summary>
    /// Correção manual do relógio (só com ele parado). O tempo é decrescente: não pode ficar com mais tempo do que a ação mais
    /// recente do período já registrou (menor tempo restante entre os eventos e trocas do período). Adiantar é sempre permitido.
    /// </summary>
    public void AjustarRelogio(double segundosJogo, double segundosShotClock)
    {
        if (Status is StatusSumula.EmPreparacao or StatusSumula.Encerrada)
            throw new DomainException("O relógio só pode ser ajustado com a súmula em andamento");
        if (CronometroAtivo)
            throw new DomainException("Pause o relógio para ajustar");
        if (segundosJogo < 0 || segundosJogo > DuracaoDoPeriodo)
            throw new DomainException($"O tempo de jogo deve ficar entre 0:00 e {DuracaoDoPeriodo / 60}:{DuracaoDoPeriodo % 60:00}");
        if (segundosShotClock < 1 || segundosShotClock > 24)
            throw new DomainException("O shot clock deve estar entre 1 e 24 segundos");

        var tempos = _eventos.Where(e => e.Periodo == PeriodoAtual).Select(e => e.TempoJogoSegundos)
            .Concat(_substituicoes.Where(s => s.Periodo == PeriodoAtual).Select(s => s.TempoJogoSegundos)).ToList();
        if (tempos.Count > 0)
        {
            var limite = tempos.Min();
            if (Math.Ceiling(segundosJogo) > limite)
                throw new DomainException($"Existe uma ação registrada aos {limite / 60}:{limite % 60:00}. O relógio não pode ficar com mais tempo que isso; desfaça a ação para voltar mais");
        }

        CronometroSegundosRestantes = segundosJogo;
        ShotClockSegundosRestantes = segundosShotClock;
    }

    public void AlternarPosse()
    {
        // Só troca a posse: o shot clock continua como está (o mesário reinicia pelos botões 24/14 quando a regra mandar).
        PosseCasa = !PosseCasa;
    }

    public void AvancarPeriodo()
    {
        PausarCronometro();
        PeriodoAtual = PeriodoAtual switch
        {
            Periodo.Primeiro => Periodo.Segundo,
            Periodo.Segundo => Periodo.Terceiro,
            Periodo.Terceiro => Periodo.Quarto,
            Periodo.Quarto => Periodo.Prorrogacao,
            _ => throw new DomainException("Não é possível avançar além da prorrogação")
        };
        CronometroSegundosRestantes = DuracaoDoPeriodo;
        ShotClockSegundosRestantes = 24;
        Status = StatusSumula.Intervalo;
    }

    /// <summary>Segundos que o relógio do período mostra agora (descontado o que já correu, se estiver rodando).</summary>
    public int CronometroSegundosRestantesAgora => (int)Math.Ceiling(CalcularSegundosRestantesCronometro());

    /// <summary>O jogo ainda não chegou ao fim: antes do 4º período ou com tempo no relógio.</summary>
    public bool AntesDoTempo => PeriodoAtual < Periodo.Quarto || CalcularSegundosRestantesCronometro() > 0;

    /// <summary>
    /// Encerra a súmula. No basquete não há empate (jogue a prorrogação) e encerrar antes do fim do tempo só vale com a confirmação
    /// de que o jogo terminou assim mesmo (desistência, lesão, queda de energia). O relógio, se correndo, é pausado.
    /// </summary>
    public void Encerrar(bool confirmarAntesDoTempo = false)
    {
        if (Status == StatusSumula.EmPreparacao)
            throw new DomainException("A súmula ainda não foi iniciada");
        if (Status == StatusSumula.Encerrada)
            throw new DomainException("A súmula já foi encerrada");
        if (PlacarCasa == PlacarVisitante)
            throw new DomainException("Placar empatado: jogue a prorrogação antes de encerrar");
        if (AntesDoTempo && !confirmarAntesDoTempo)
            throw new DomainException("O jogo ainda não chegou ao fim do tempo: confirme que ele terminou assim mesmo para encerrar");
        PausarCronometro();
        Status = StatusSumula.Encerrada;
    }

    /// <summary>
    /// Reabre uma súmula encerrada pela mesa para corrigir o que foi lançado errado (o jogo volta a Em andamento).
    /// Súmula importada do FIBA LiveStats não se reabre: importa-se de novo.
    /// </summary>
    public void Reabrir()
    {
        if (Status != StatusSumula.Encerrada)
            throw new DomainException("A súmula não está encerrada");
        if (CodigoExterno is not null)
            throw new DomainException("Súmula importada do FIBA LiveStats não pode ser reaberta: importe o jogo de novo");
        Status = StatusSumula.EmAndamento;
    }

    /// <summary>Faltas (pessoal, técnica ou antidesportiva) que tiram o jogador do jogo.</summary>
    public const int FaltasParaSerExcluido = 5;
    /// <summary>Faltas de equipe que as telas mostram no máximo (o número nunca passa de 5; a contagem real continua por baixo).</summary>
    public const int FaltasDeEquipeExibidas = 5;

    private static bool EhFalta(TipoEvento tipo) =>
        tipo is TipoEvento.FaltaPessoal or TipoEvento.FaltaTecnica or TipoEvento.FaltaAntiDesportiva;

    /// <summary>Faltas do jogador no jogo todo (inclui a prorrogação).</summary>
    public int FaltasDoJogador(Guid jogadorId) => _eventos.Count(e => e.JogadorId == jogadorId && EhFalta(e.Tipo));

    /// <summary>A prorrogação continua a contagem de faltas de equipe do 4º período (como na FIBA).</summary>
    private static Periodo PeriodoDeFaltas(Periodo periodo) => periodo == Periodo.Prorrogacao ? Periodo.Quarto : periodo;

    /// <summary>Faltas de equipe do período atual (a contagem zera a cada período). É a contagem real, sem teto.</summary>
    public int FaltasDeEquipeNoPeriodo(LadoTime lado)
    {
        var ids = TimeDoLado(lado).Jogadores.Select(j => j.Id).ToHashSet();
        var periodo = PeriodoDeFaltas(PeriodoAtual);
        return _eventos.Count(e => EhFalta(e.Tipo) && ids.Contains(e.JogadorId) && PeriodoDeFaltas(e.Periodo) == periodo);
    }

    /// <summary>O que as telas mostram: faltas de equipe do período, no máximo 5.</summary>
    public int FaltasDeEquipeParaExibir(LadoTime lado) => Math.Min(FaltasDeEquipeExibidas, FaltasDeEquipeNoPeriodo(lado));

    /// <summary>
    /// Registra um evento do jogador. <paramref name="eventoId"/> permite ao aparelho da mesa reenviar o mesmo lançamento sem duplicá-lo;
    /// <paramref name="periodo"/> é o período do toque (quando o envio atrasou por falta de rede), nunca depois do atual.
    /// </summary>
    public EventoSumula RegistrarEvento(Guid jogadorId, TipoEvento tipo, int tempoSegundos, Guid? eventoId = null, Periodo? periodo = null)
    {
        if (Status == StatusSumula.EmPreparacao)
            throw new DomainException("Inicie a súmula antes de registrar eventos");
        if (Status == StatusSumula.Encerrada)
            throw new DomainException("Não é possível registrar eventos em uma súmula encerrada");

        var jogador = ObterJogador(jogadorId) ?? throw new DomainException("O jogador não está relacionado nesta súmula");

        if (FaltasDoJogador(jogadorId) >= FaltasParaSerExcluido)
            throw new DomainException($"{jogador.Nome} já tem {FaltasParaSerExcluido} faltas e está fora do jogo: não aceita novos lançamentos");

        var periodoDoEvento = periodo ?? PeriodoAtual;
        if (periodoDoEvento < Periodo.Primeiro || periodoDoEvento > PeriodoAtual)
            throw new DomainException("Período do evento inválido");

        var evento = new EventoSumula(Id, jogadorId, tipo, periodoDoEvento, tempoSegundos, eventoId, bonusDoCoringa: jogador.Coringa);
        _eventos.Add(evento);

        AplicarEvento(evento, jogador.TimeId, 1);
        return evento;
    }

    public void DesfazerUltimoEvento()
    {
        if (Status == StatusSumula.Encerrada)
            throw new DomainException("A súmula está encerrada: reabra para corrigir");
        if (!_eventos.Any())
            throw new DomainException("Não há eventos para desfazer");

        var ultimo = _eventos.OrderBy(e => e.RegistradoEm).Last();
        var jogador = ObterJogador(ultimo.JogadorId) ?? throw new DomainException("Jogador do último evento não encontrado");
        _eventos.Remove(ultimo);
        AplicarEvento(ultimo, jogador.TimeId, -1);
    }

    // ---------- quadra e substituições ----------

    /// <summary>Duração do período atual em segundos (10 min; 5 min na prorrogação).</summary>
    private int DuracaoDoPeriodo => PeriodoAtual == Periodo.Prorrogacao ? DuracaoDaProrrogacaoSegundos : DuracaoDoQuartoSegundos;

    /// <summary>O relógio do período atual ainda não correu: trocas feitas agora valem como início do período.</summary>
    public bool RelogioNoInicio => !CronometroAtivo && CronometroSegundosRestantes >= DuracaoDoPeriodo;

    /// <summary>
    /// Quantos dos 4 períodos normais já terminaram. Em andamento ou no intervalo, o período atual (ou o que acabou de
    /// começar) não conta; encerrada a súmula, o período em que ela terminou conta. A prorrogação nunca conta.
    /// </summary>
    public int PeriodosNormaisEncerrados => Math.Min(4, Status == StatusSumula.Encerrada ? (int)PeriodoAtual : (int)PeriodoAtual - 1);

    /// <summary>Jogadores em quadra agora (os titulares, com as substituições aplicadas).</summary>
    public IReadOnlyCollection<Guid> QuadraDo(Time time)
    {
        var quadra = time.Jogadores.Where(j => j.Titular).Select(j => j.Id).ToHashSet();
        foreach (var s in _substituicoes.OrderBy(s => s.Ordem))
        {
            if (s.JogadorSaiId is null || quadra.Remove(s.JogadorSaiId.Value)) quadra.Add(s.JogadorEntraId);
        }
        return quadra;
    }

    /// <summary>Rodízio de cada relacionado do time nos períodos normais já encerrados.</summary>
    public IReadOnlyList<RodizioDoJogador> RodizioDo(Time time) =>
        ServicoRodizio.Calcular(
            time.Jogadores.Select(j => new ParticipanteRodizio(j.Id, j.Titular, j.ChegouNoPeriodo, j.ChegouNoInicio)).ToList(),
            _substituicoes.OrderBy(s => s.Ordem).Select(s => new TrocaDeQuadra(s.JogadorSaiId, s.JogadorEntraId, (int)s.Periodo, s.NoInicio)).ToList(),
            PeriodosNormaisEncerrados);

    /// <summary>
    /// Acrescenta à súmula, depois do início do jogo, um atleta que chegou atrasado (no master isso é permitido).
    /// Ele entra no banco; para ir à quadra, registra-se uma substituição. Devolve o jogador para o repositório adicioná-lo.
    /// </summary>
    public Jogador AcrescentarJogador(LadoTime lado, RelacionadoNovo relacionado)
    {
        if (Status is not (StatusSumula.EmAndamento or StatusSumula.Intervalo))
            throw new DomainException(Status == StatusSumula.EmPreparacao
                ? "Enquanto a súmula está em preparação, a relação é editada normalmente"
                : "A súmula já foi encerrada");
        return TimeDoLado(lado).AcrescentarJogador(relacionado, (int)PeriodoAtual, RelogioNoInicio);
    }

    /// <summary>
    /// Substituição. <paramref name="jogadorSaiId"/> pode ser nulo quando a quadra tem menos de 5 jogadores
    /// (a equipe começou com 4 ou menos): o jogador só entra, completando a quadra.
    /// </summary>
    public Substituicao RegistrarSubstituicao(Guid? jogadorSaiId, Guid jogadorEntraId, int tempoJogoSegundos)
    {
        if (Status is not (StatusSumula.EmAndamento or StatusSumula.Intervalo))
            throw new DomainException("Só é possível substituir com a súmula em andamento ou no intervalo");

        var entra = ObterJogador(jogadorEntraId) ?? throw new DomainException("O jogador que entra não está relacionado nesta súmula");
        var time = _times.First(t => t.Id == entra.TimeId);
        var quadra = QuadraDo(time);

        if (jogadorSaiId is null)
        {
            if (quadra.Count >= RegrasDeRelacao.Titulares)
                throw new DomainException("A quadra está completa: informe quem sai");
        }
        else
        {
            var sai = ObterJogador(jogadorSaiId.Value) ?? throw new DomainException("O jogador que sai não está relacionado nesta súmula");
            if (sai.TimeId != entra.TimeId)
                throw new DomainException("A substituição deve ser entre jogadores do mesmo time");
            if (!quadra.Contains(sai.Id)) throw new DomainException($"{sai.Nome} não está em quadra");
        }

        if (quadra.Contains(entra.Id)) throw new DomainException($"{entra.Nome} já está em quadra");
        if (FaltasDoJogador(entra.Id) >= FaltasParaSerExcluido)
            throw new DomainException($"{entra.Nome} tem {FaltasParaSerExcluido} faltas e não pode entrar em quadra");

        var substituicao = new Substituicao(Id, _substituicoes.Count + 1, jogadorSaiId, entra.Id, PeriodoAtual, tempoJogoSegundos, RelogioNoInicio);
        _substituicoes.Add(substituicao);
        return substituicao;
    }

    /// <summary>Desfaz a última substituição registrada (devolve-a para o repositório remover).</summary>
    public Substituicao DesfazerUltimaSubstituicao()
    {
        if (Status == StatusSumula.Encerrada)
            throw new DomainException("A súmula já foi encerrada");
        var ultima = _substituicoes.OrderBy(s => s.Ordem).LastOrDefault()
            ?? throw new DomainException("Não há substituições para desfazer");
        _substituicoes.Remove(ultima);
        return ultima;
    }


    // ---------- importação de um jogo já realizado ----------

    /// <summary>Código do jogo na fonte externa (FIBA LiveStats) de onde os dados foram importados; nulo = súmula da mesa.</summary>
    public string? CodigoExterno { get; private set; }
    public DateTime? ImportadaEm { get; private set; }

    /// <summary>
    /// Substitui todos os eventos e trocas pelos de um jogo já realizado e encerra a súmula. Os jogadores relacionados não mudam;
    /// quando <paramref name="titulares"/> é informado (os titulares do feed), ele **sobrescreve** os titulares da súmula. As trocas são
    /// conferidas contra a quadra (os titulares com as trocas aplicadas); nada é alterado se algo não fecha.
    /// </summary>
    public ResultadoImportacao ImportarJogoRealizado(string codigoExterno, IReadOnlyList<EventoImportado> eventos, IReadOnlyList<TrocaImportada> trocas,
        IReadOnlyCollection<Guid>? titulares = null)
    {
        if (string.IsNullOrWhiteSpace(codigoExterno))
            throw new DomainException("Informe o código do jogo na fonte externa");

        // Confere tudo antes de mexer.
        foreach (var e in eventos)
        {
            if (ObterJogador(e.JogadorId) is null) throw new DomainException("Há um lance de jogador que não está relacionado nesta súmula");
            Validacoes.ValidarSeMenorQue(e.TempoJogoSegundos, 0, "Tempo de jogo não pode ser negativo");
        }

        if (titulares is not null)
        {
            foreach (var id in titulares)
                if (ObterJogador(id) is null) throw new DomainException("Há um titular do feed que não está relacionado nesta súmula");
            foreach (var time in _times)
            {
                var qtd = time.Jogadores.Count(j => titulares.Contains(j.Id));
                var esperado = Math.Min(RegrasDeRelacao.Titulares, time.Jogadores.Count);
                if (qtd != esperado) throw new DomainException($"{time.Nome}: o feed indica {qtd} titulares (esperado {esperado})");
            }
        }

        var quadras = _times.ToDictionary(t => t.Id, t => t.Jogadores
            .Where(j => titulares is null ? j.Titular : titulares.Contains(j.Id)).Select(j => j.Id).ToHashSet());
        foreach (var t in trocas)
        {
            var entra = ObterJogador(t.JogadorEntraId) ?? throw new DomainException("O jogador que entra não está relacionado nesta súmula");
            var quadra = quadras[entra.TimeId];
            if (t.JogadorSaiId is null)
            {
                if (quadra.Count >= RegrasDeRelacao.Titulares) throw new DomainException($"A quadra de {entra.Nome} já estava completa");
            }
            else
            {
                var sai = ObterJogador(t.JogadorSaiId.Value) ?? throw new DomainException("O jogador que sai não está relacionado nesta súmula");
                if (sai.TimeId != entra.TimeId) throw new DomainException("A substituição deve ser entre jogadores do mesmo time");
                if (!quadra.Remove(sai.Id)) throw new DomainException($"{sai.Nome} não estava em quadra");
            }
            if (!quadra.Add(entra.Id)) throw new DomainException($"{entra.Nome} já estava em quadra");
        }

        // Os titulares do feed prevalecem; só depois disso a relação é conferida para iniciar.
        if (titulares is not null)
            foreach (var time in _times)
                foreach (var j in time.Jogadores) j.DefinirTitular(titulares.Contains(j.Id));

        if (Status == StatusSumula.EmPreparacao) Iniciar(); // exige a relação completa

        var eventosRemovidos = _eventos.ToList();
        var trocasRemovidas = _substituicoes.ToList();
        _eventos.Clear();
        _substituicoes.Clear();
        PlacarCasa = PlacarVisitante = FaltasCasa = FaltasVisitante = 0;

        var eventosNovos = new List<EventoSumula>();
        foreach (var e in eventos)
        {
            var ev = new EventoSumula(Id, e.JogadorId, e.Tipo, e.Periodo, e.TempoJogoSegundos);
            _eventos.Add(ev);
            eventosNovos.Add(ev);
            AplicarEvento(ev, ObterJogador(e.JogadorId)!.TimeId, 1);
        }

        var trocasNovas = new List<Substituicao>();
        foreach (var t in trocas)
        {
            var duracao = t.Periodo == Periodo.Prorrogacao ? DuracaoDaProrrogacaoSegundos : DuracaoDoQuartoSegundos;
            var s = new Substituicao(Id, trocasNovas.Count + 1, t.JogadorSaiId, t.JogadorEntraId, t.Periodo, t.TempoJogoSegundos, t.TempoJogoSegundos >= duracao);
            _substituicoes.Add(s);
            trocasNovas.Add(s);
        }

        var teveProrrogacao = eventos.Any(e => e.Periodo == Periodo.Prorrogacao) || trocas.Any(t => t.Periodo == Periodo.Prorrogacao);
        PeriodoAtual = teveProrrogacao ? Periodo.Prorrogacao : Periodo.Quarto;
        CronometroAtivo = ShotClockAtivo = false;
        CronometroIniciadoEm = ShotClockIniciadoEm = null;
        CronometroSegundosRestantes = 0;
        ShotClockSegundosRestantes = 0;
        Status = StatusSumula.Encerrada;
        CodigoExterno = codigoExterno.Trim();
        ImportadaEm = Relogio.UtcAgora;

        return new ResultadoImportacao(eventosRemovidos, trocasRemovidas, eventosNovos, trocasNovas);
    }
    private void AplicarEvento(EventoSumula ev, Guid timeId, int fator)
    {
        var ehCasa = timeId == TimeCasaId;

        switch (ev.Tipo)
        {
            case TipoEvento.Ponto2:
            case TipoEvento.Ponto3:
            case TipoEvento.LanceLivre:
                if (ehCasa) PlacarCasa += ev.PontosGerados * fator;
                else PlacarVisitante += ev.PontosGerados * fator;
                break;
            case TipoEvento.FaltaPessoal:
            case TipoEvento.FaltaTecnica:
            case TipoEvento.FaltaAntiDesportiva:
                if (ehCasa) FaltasCasa += fator;
                else FaltasVisitante += fator;
                break;
        }

        PlacarCasa = Math.Max(0, PlacarCasa);
        PlacarVisitante = Math.Max(0, PlacarVisitante);
        FaltasCasa = Math.Max(0, FaltasCasa);
        FaltasVisitante = Math.Max(0, FaltasVisitante);
    }

    private double CalcularSegundosRestantesCronometro()
    {
        if (!CronometroAtivo || CronometroIniciadoEm is null) return CronometroSegundosRestantes;
        var decorrido = (Relogio.UtcAgora - CronometroIniciadoEm.Value).TotalSeconds;
        return Math.Max(0, CronometroSegundosAoIniciar - decorrido);
    }

    private double CalcularSegundosRestantesShotClock()
    {
        if (!ShotClockAtivo || ShotClockIniciadoEm is null) return ShotClockSegundosRestantes;
        var decorrido = (Relogio.UtcAgora - ShotClockIniciadoEm.Value).TotalSeconds;
        return Math.Max(0, ShotClockSegundosAoIniciar - decorrido);
    }
}
