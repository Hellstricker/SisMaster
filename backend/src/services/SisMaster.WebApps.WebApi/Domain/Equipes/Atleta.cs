using SisMaster.Core.DomainObjects;
using SisMaster.WebApps.WebApi.Domain.Participantes;

namespace SisMaster.WebApps.WebApi.Domain.Equipes;

/// <summary>
/// Vínculo entre um pedido de inscrição efetivado e uma equipe — é ele que faz da pessoa um atleta daquela
/// categoria/temporada. Uma pessoa que joga duas categorias tem dois atletas (um por pedido efetivado).
/// </summary>
public class Atleta : Entity
{
    public Guid EquipeId { get; private set; }
    public Guid InscricaoCategoriaId { get; private set; }
    /// <summary>Preenchido quando o atleta saiu do campeonato: some das listas de relacionar e não conta no elenco, mas o histórico fica.</summary>
    public DateTime? DesligadoEm { get; private set; }
    public string? MotivoDoDesligamento { get; private set; }
    public string? ObservacaoDoDesligamento { get; private set; }
    public bool Ativo => DesligadoEm is null;

    public InscricaoCategoria InscricaoCategoria { get; private set; } = null!;

    protected Atleta() { }

    internal Atleta(Guid equipeId, Guid inscricaoCategoriaId)
    {
        EquipeId = equipeId;
        InscricaoCategoriaId = inscricaoCategoriaId;
    }

    internal void Desligar(string motivo, string? observacao, DateTime agora)
    {
        if (!Ativo) throw new DomainException("O atleta já está desligado");
        Validacoes.ValidarSeVazio(motivo, "Informe o motivo do desligamento");
        Validacoes.ValidarMinimoMaximo(motivo.Trim().Length, 1, 100, "O motivo deve ter até 100 caracteres");
        if (observacao is { Length: > 300 }) throw new DomainException("A observação deve ter até 300 caracteres");
        DesligadoEm = agora;
        MotivoDoDesligamento = motivo.Trim();
        ObservacaoDoDesligamento = string.IsNullOrWhiteSpace(observacao) ? null : observacao.Trim();
    }

    internal void Religar()
    {
        if (Ativo) throw new DomainException("O atleta não está desligado");
        DesligadoEm = null;
        MotivoDoDesligamento = null;
        ObservacaoDoDesligamento = null;
    }

    /// <summary>Muda o vínculo para outra equipe mantendo a identidade: as súmulas já feitas guardam a equipe de cada jogo.</summary>
    internal void MudarDeEquipe(Guid equipeId) => EquipeId = equipeId;
}
