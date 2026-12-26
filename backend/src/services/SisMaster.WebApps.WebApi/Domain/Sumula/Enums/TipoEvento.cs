namespace SisMaster.WebApps.WebApi.Domain.Sumula.Enums;

public enum TipoEvento
{
    Ponto2 = 1,
    Ponto3 = 2,
    LanceLivre = 3,
    Erro2 = 4,
    Erro3 = 5,
    ErroLance = 6,
    ReboteOfensivo = 7,
    ReboteDefensivo = 8,
    Assistencia = 9,
    Roubada = 10,
    Toco = 11,
    FaltaPessoal = 12,
    FaltaTecnica = 13,
    FaltaAntiDesportiva = 14,
    Turnover = 15,
    /// <summary>Falta desqualificante: o jogador sai do jogo na hora (vale nas duas edições da regra FIBA).</summary>
    FaltaDesqualificante = 16
}
