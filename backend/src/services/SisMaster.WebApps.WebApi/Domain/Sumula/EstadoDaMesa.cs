using SisMaster.Core.DomainObjects;

namespace SisMaster.WebApps.WebApi.Domain.Sumula;

/// <summary>
/// O que a mesa de controle opera ao vivo: cronômetro de jogo, shot clock e posse de bola. É o estado de um relógio, não o registro oficial do jogo
/// (placar, faltas, eventos e trocas, que são da <see cref="Sumula"/>): por isso fica separado, para que a súmula possa ser exportada ou
/// importada sem ele. Hoje mora na mesma tabela da súmula (mesmas colunas de antes); virar tabela própria é um passo da mesa offline.
/// A <see cref="Sumula"/> decide quando cada operação é permitida (súmula em preparação, encerrada, período); este tipo só sabe correr o relógio.
/// </summary>
public class EstadoDaMesa
{
    // Cronômetro: armazenados para reconstruir o estado em qualquer instante
    public bool CronometroAtivo { get; private set; }
    public double CronometroSegundosRestantes { get; private set; }
    public DateTime? CronometroIniciadoEm { get; private set; }
    public double CronometroSegundosAoIniciar { get; private set; }

    // Shot clock
    public bool ShotClockAtivo { get; private set; }
    public double ShotClockSegundosRestantes { get; private set; }
    public DateTime? ShotClockIniciadoEm { get; private set; }
    public double ShotClockSegundosAoIniciar { get; private set; }

    // Posse
    public bool PosseCasa { get; private set; }

    internal EstadoDaMesa() { }

    /// <summary>Estado de uma súmula nova: relógio parado com o período cheio, shot clock em 24 e a casa com a bola.</summary>
    internal EstadoDaMesa(int duracaoDoPeriodoSegundos)
    {
        CronometroSegundosRestantes = duracaoDoPeriodoSegundos;
        ShotClockSegundosRestantes = 24;
        PosseCasa = true;
    }

    internal void IniciarCronometro()
    {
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

    internal void PausarCronometro()
    {
        if (!CronometroAtivo) return;

        CronometroSegundosRestantes = SegundosRestantesDoCronometro();
        CronometroAtivo = false;
        CronometroIniciadoEm = null;

        ShotClockSegundosRestantes = SegundosRestantesDoShotClock();
        ShotClockAtivo = false;
        ShotClockIniciadoEm = null;
    }

    /// <summary>
    /// Reinicia o shot clock para o início de uma posse. Se o tempo restante do período for menor que <paramref name="segundos"/>,
    /// o período acaba antes que o shot clock pudesse estourar: ele não liga (fica "—" nas telas) e só o cronômetro de jogo vale.
    /// </summary>
    internal void ResetarShotClock(int segundos)
    {
        Validacoes.ValidarMinimoMaximo(segundos, 1, 24, "Shot clock deve estar entre 1 e 24 segundos");

        ShotClockSegundosRestantes = segundos;
        if (CronometroAtivo && SegundosRestantesDoCronometro() >= segundos)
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

    /// <summary>Correção manual dos dois relógios (a súmula já conferiu as regras: relógio parado, limites e ações registradas).</summary>
    internal void Ajustar(double segundosJogo, double segundosShotClock)
    {
        CronometroSegundosRestantes = segundosJogo;
        ShotClockSegundosRestantes = segundosShotClock;
    }

    /// <summary>Só troca a posse: o shot clock continua como está (o mesário reinicia pelos botões 24/14 quando a regra mandar).</summary>
    internal void AlternarPosse() => PosseCasa = !PosseCasa;

    /// <summary>Passa para o período seguinte: relógio parado, período cheio e shot clock em 24.</summary>
    internal void PrepararNovoPeriodo(int duracaoDoPeriodoSegundos)
    {
        PausarCronometro();
        CronometroSegundosRestantes = duracaoDoPeriodoSegundos;
        ShotClockSegundosRestantes = 24;
    }

    /// <summary>Jogo que não passou pela mesa (importado): sem relógio correndo e sem tempo restante.</summary>
    internal void Zerar()
    {
        CronometroAtivo = ShotClockAtivo = false;
        CronometroIniciadoEm = ShotClockIniciadoEm = null;
        CronometroSegundosRestantes = 0;
        ShotClockSegundosRestantes = 0;
    }

    /// <summary>Segundos que o cronômetro mostra agora (descontado o que já correu, se estiver rodando).</summary>
    public double SegundosRestantesDoCronometro()
    {
        if (!CronometroAtivo || CronometroIniciadoEm is null) return CronometroSegundosRestantes;
        var decorrido = (Relogio.UtcAgora - CronometroIniciadoEm.Value).TotalSeconds;
        return Math.Max(0, CronometroSegundosAoIniciar - decorrido);
    }

    public double SegundosRestantesDoShotClock()
    {
        if (!ShotClockAtivo || ShotClockIniciadoEm is null) return ShotClockSegundosRestantes;
        var decorrido = (Relogio.UtcAgora - ShotClockIniciadoEm.Value).TotalSeconds;
        return Math.Max(0, ShotClockSegundosAoIniciar - decorrido);
    }
}
