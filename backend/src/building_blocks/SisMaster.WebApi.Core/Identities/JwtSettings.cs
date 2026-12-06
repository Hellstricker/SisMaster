namespace SisMaster.WebApi.Core.Identities
{
    public class JwtSettings
    {
        public string? Segredo { get; set; }
        public string? Emissor { get; set; }
        public string? Audiencia { get; set; }

        /// <summary>Validade do token de Administrador e de Administrador de associação (renovada pelo uso).</summary>
        public int MinutosParaExpirar { get; set; } = 30;

        /// <summary>Validade do token de Árbitro: cobre um jogo inteiro sem cair no meio.</summary>
        public int HorasParaExpirarArbitro { get; set; } = 8;

        /// <summary>Teto da sessão: depois disso o token não é mais renovado e a pessoa precisa entrar de novo (um token roubado não se renova para sempre).</summary>
        public int HorasMaximasDeSessao { get; set; } = 12;
    }
}
