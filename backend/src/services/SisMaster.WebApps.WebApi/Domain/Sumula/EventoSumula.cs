using SisMaster.WebApps.WebApi.Domain;
using SisMaster.Core.DomainObjects;
using SisMaster.WebApps.WebApi.Domain.Sumula.Enums;

namespace SisMaster.WebApps.WebApi.Domain.Sumula;

public class EventoSumula : Entity
{
    public Guid SumulaId { get; private set; }
    public Guid JogadorId { get; private set; }
    public TipoEvento Tipo { get; private set; }
    public Periodo Periodo { get; private set; }
    public int TempoJogoSegundos { get; private set; }
    public DateTime RegistradoEm { get; private set; }

    /// <summary>Ponto extra do jogador coringa numa cesta de campo (0 ou 1). Entra no placar e nas estatísticas; sai junto se o evento for desfeito. Não é a bonificação por atleta da temporada.</summary>
    public int BonusDoCoringa { get; private set; }

    public Sumula Sumula { get; private set; } = null!;

    protected EventoSumula() { }

    public EventoSumula(Guid sumulaId, Guid jogadorId, TipoEvento tipo, Periodo periodo, int tempoJogoSegundos, Guid? id = null, bool bonusDoCoringa = false)
    {
        Validacoes.ValidarSeMenorQue(tempoJogoSegundos, 0, "Tempo de jogo não pode ser negativo");

        if (id.HasValue && id.Value != Guid.Empty) Id = id.Value;
        SumulaId = sumulaId;
        JogadorId = jogadorId;
        Tipo = tipo;
        Periodo = periodo;
        TempoJogoSegundos = tempoJogoSegundos;
        BonusDoCoringa = bonusDoCoringa && tipo is TipoEvento.Ponto2 or TipoEvento.Ponto3 ? 1 : 0;
        RegistradoEm = Relogio.UtcAgora;
    }

    public bool GeraEntrada =>
        Tipo is TipoEvento.Ponto2 or TipoEvento.Ponto3 or TipoEvento.LanceLivre;

    public int PontosGerados => PontosDaCesta + BonusDoCoringa;

    /// <summary>Os pontos da cesta em si, sem o bônus do coringa.</summary>
    public int PontosDaCesta => Tipo switch
    {
        TipoEvento.Ponto2 => 2,
        TipoEvento.Ponto3 => 3,
        TipoEvento.LanceLivre => 1,
        _ => 0
    };
}
