using System.Security.Cryptography;
using System.Text;
using SisMaster.Core.DomainObjects;

namespace SisMaster.WebApps.WebApi.Application.Mailing;

/// <summary>
/// Criptografa segredos de terceiros guardados no banco (a chave de API do Mailchimp de cada associação) com AES-256-GCM. A chave mestra
/// vem do ambiente (<c>Seguranca:ChaveDeSegredos</c>, 32 bytes em Base64), fora do banco e do Git: um backup do banco sozinho não revela nada.
/// O contexto (a associação) entra como dado autenticado, então um segredo copiado para outra linha não abre.
/// Formato: "v1:" + Base64(nonce 12 bytes + etiqueta 16 bytes + texto cifrado).
/// </summary>
public sealed class ProtetorDeSegredos
{
    private const string Prefixo = "v1:";
    private const int TamanhoDoNonce = 12;
    private const int TamanhoDaEtiqueta = 16;

    private readonly byte[]? _chave;

    public ProtetorDeSegredos(IConfiguration configuracao) : this(configuracao["Seguranca:ChaveDeSegredos"]) { }

    public ProtetorDeSegredos(string? chaveEmBase64)
    {
        if (string.IsNullOrWhiteSpace(chaveEmBase64)) return;
        try { _chave = Convert.FromBase64String(chaveEmBase64.Trim()); }
        catch (FormatException) { _chave = null; return; }
        if (_chave.Length != 32) _chave = null;
    }

    /// <summary>Verdadeiro quando a chave mestra está configurada e é válida.</summary>
    public bool Disponivel => _chave is not null;

    public string Proteger(string segredo, string contexto)
    {
        var chave = ChaveOuErro();
        var texto = Encoding.UTF8.GetBytes(segredo);
        var nonce = RandomNumberGenerator.GetBytes(TamanhoDoNonce);
        var cifrado = new byte[texto.Length];
        var etiqueta = new byte[TamanhoDaEtiqueta];
        using var aes = new AesGcm(chave, TamanhoDaEtiqueta);
        aes.Encrypt(nonce, texto, cifrado, etiqueta, Encoding.UTF8.GetBytes(contexto));
        return Prefixo + Convert.ToBase64String([.. nonce, .. etiqueta, .. cifrado]);
    }

    public string Revelar(string protegido, string contexto)
    {
        var chave = ChaveOuErro();
        if (!protegido.StartsWith(Prefixo, StringComparison.Ordinal)) throw new DomainException("A chave guardada está em formato desconhecido. Informe a chave de API de novo.");
        byte[] bruto;
        try { bruto = Convert.FromBase64String(protegido[Prefixo.Length..]); }
        catch (FormatException) { throw new DomainException("A chave guardada está corrompida. Informe a chave de API de novo."); }
        if (bruto.Length < TamanhoDoNonce + TamanhoDaEtiqueta) throw new DomainException("A chave guardada está corrompida. Informe a chave de API de novo.");

        var nonce = bruto.AsSpan(0, TamanhoDoNonce);
        var etiqueta = bruto.AsSpan(TamanhoDoNonce, TamanhoDaEtiqueta);
        var cifrado = bruto.AsSpan(TamanhoDoNonce + TamanhoDaEtiqueta);
        var texto = new byte[cifrado.Length];
        try
        {
            using var aes = new AesGcm(chave, TamanhoDaEtiqueta);
            aes.Decrypt(nonce, cifrado, etiqueta, texto, Encoding.UTF8.GetBytes(contexto));
        }
        catch (CryptographicException)
        {
            throw new DomainException("Não foi possível abrir a chave guardada (a chave de proteção do servidor mudou?). Informe a chave de API de novo.");
        }
        return Encoding.UTF8.GetString(texto);
    }

    private byte[] ChaveOuErro() => _chave
        ?? throw new DomainException("O servidor não tem a chave de proteção de segredos (SEGREDOS_CHAVE) configurada. Peça a quem administra o servidor.");
}
