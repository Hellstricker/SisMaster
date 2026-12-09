using SisMaster.Core.DomainObjects;

namespace SisMaster.WebApps.WebApi.Domain.Participantes;

/// <summary>
/// Arquivo de comprovante de um pagamento (JPG, PNG ou PDF). Fica guardado no banco, junto com o resto, e só a diretoria o vê.
/// O SHA-256 serve para avisar quando o mesmo arquivo já foi usado em outro pagamento. Um estorno não apaga o comprovante.
/// </summary>
public class ComprovanteDePagamento : Entity
{
    public const int TamanhoMaximo = 5 * 1024 * 1024;

    public Guid InscricaoId { get; private set; }
    public byte[] Dados { get; private set; } = [];
    public string Tipo { get; private set; } = string.Empty;
    public string NomeOriginal { get; private set; } = string.Empty;
    public string Hash { get; private set; } = string.Empty;
    public int Tamanho { get; private set; }
    public DateTime EnviadoEm { get; private set; }
    public string? EnviadoPor { get; private set; }
    /// <summary>Enviado pela própria pessoa, pelo site: fica "a conferir" até a diretoria registrar o pagamento. Nunca dá baixa sozinho.</summary>
    public bool EnviadoPelaPessoa { get; private set; }
    public decimal? ValorInformado { get; private set; }

    protected ComprovanteDePagamento() { }

    public ComprovanteDePagamento(Guid inscricaoId, byte[] dados, string nomeOriginal, string? enviadoPor, DateTime agora, bool enviadoPelaPessoa = false, decimal? valorInformado = null)
    {
        Validacoes.ValidarSeVerdadeiro(dados.Length == 0, "Escolha um arquivo");
        Validacoes.ValidarSeVerdadeiro(dados.Length > TamanhoMaximo, "O comprovante deve ter até 5 MB");
        var tipo = TipoDoArquivo(dados);
        Validacoes.ValidarSeVerdadeiro(tipo is null, "O comprovante deve ser JPG, PNG ou PDF");
        InscricaoId = inscricaoId;
        Dados = dados;
        Tipo = tipo!;
        Tamanho = dados.Length;
        Hash = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(dados));
        NomeOriginal = LimparNome(nomeOriginal);
        EnviadoEm = agora;
        EnviadoPor = enviadoPor;
        EnviadoPelaPessoa = enviadoPelaPessoa;
        ValorInformado = valorInformado;
    }

    /// <summary>Confere pelos primeiros bytes (não pelo nome nem pelo tipo informado).</summary>
    public static string? TipoDoArquivo(byte[] d)
    {
        if (d.Length >= 3 && d[0] == 0xFF && d[1] == 0xD8 && d[2] == 0xFF) return "image/jpeg";
        if (d.Length >= 8 && d[0] == 0x89 && d[1] == 0x50 && d[2] == 0x4E && d[3] == 0x47 && d[4] == 0x0D && d[5] == 0x0A && d[6] == 0x1A && d[7] == 0x0A) return "image/png";
        if (d.Length >= 5 && d[0] == '%' && d[1] == 'P' && d[2] == 'D' && d[3] == 'F' && d[4] == '-') return "application/pdf";
        return null;
    }

    private static string LimparNome(string nome)
    {
        var bruto = (nome ?? string.Empty).Trim();
        var n = bruto[(bruto.LastIndexOfAny(['/', '\\']) + 1)..];   // sem caminho, em qualquer sistema
        n = new string(n.Where(c => !char.IsControl(c)).ToArray());
        if (n.Length == 0) n = "comprovante";
        return n.Length > 150 ? n[^150..] : n;
    }
}
