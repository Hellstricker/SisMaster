using System.Text;
using SisMaster.WebApps.WebApi.Domain.Mailing;

namespace SisMaster.WebApps.WebApi.Application.Mailing;

public sealed record LinhaInvalida(int Linha, string Valor, string Motivo);

public sealed record AnaliseDeContatos(int TotalDeLinhas, IReadOnlyList<ContatoDeMailing> Validos, int Duplicados, IReadOnlyList<LinhaInvalida> Invalidos);

/// <summary>
/// Lê a lista de contatos de um CSV (Excel em português: separador ponto e vírgula e acentos em Windows-1252; ou UTF-8 com vírgula).
/// Procura a coluna de e-mail (e a de nome) pelo cabeçalho; sem cabeçalho, a primeira coluna é o e-mail e a segunda o nome.
/// </summary>
public static class LeitorDeContatos
{
    public const int MaximoDeLinhas = 5000;
    public const int MaximoDeBytes = 2 * 1024 * 1024;

    private static readonly string[] NomesDeEmail = ["email", "e-mail", "e_mail", "mail", "correio", "email address", "endereco de email", "endereço de e-mail", "endereco de e-mail"];
    private static readonly string[] NomesDeNome = ["nome", "name", "primeiro nome", "nome completo", "first name"];

    public static AnaliseDeContatos Ler(byte[] conteudo)
    {
        if (conteudo.Length > MaximoDeBytes) throw new SisMaster.Core.DomainObjects.DomainException("O arquivo deve ter até 2 MB");
        var linhas = SepararLinhas(Decodificar(conteudo));
        linhas = linhas.Where(l => !string.IsNullOrWhiteSpace(l.Texto)).ToList();
        if (linhas.Count == 0) throw new SisMaster.Core.DomainObjects.DomainException("O arquivo está vazio");

        var separador = EscolherSeparador(linhas[0].Texto);
        var primeira = DividirCampos(linhas[0].Texto, separador);
        var colEmail = Indice(primeira, NomesDeEmail);
        var colNome = Indice(primeira, NomesDeNome);
        var temCabecalho = colEmail >= 0;
        if (!temCabecalho)
        {
            // Sem cabeçalho: vale se algum campo da primeira linha parece e-mail; senão o arquivo não é uma lista de e-mails.
            colEmail = primeira.FindIndex(c => c.Contains('@'));
            if (colEmail < 0) throw new SisMaster.Core.DomainObjects.DomainException("Não encontrei a coluna de e-mail. A primeira linha deve ter o cabeçalho “e-mail” (e, se quiser, “nome”).");
            colNome = colEmail == 0 && primeira.Count > 1 ? 1 : -1;
        }

        var dados = temCabecalho ? linhas.Skip(1).ToList() : linhas;
        if (dados.Count > MaximoDeLinhas) throw new SisMaster.Core.DomainObjects.DomainException($"A lista tem {dados.Count} linhas; o máximo por envio é {MaximoDeLinhas}. Divida o arquivo.");

        var vistos = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var validos = new List<ContatoDeMailing>();
        var invalidos = new List<LinhaInvalida>();
        var duplicados = 0;
        foreach (var (numero, texto) in dados)
        {
            var campos = DividirCampos(texto, separador);
            var email = colEmail < campos.Count ? campos[colEmail].Trim() : string.Empty;
            if (string.IsNullOrWhiteSpace(email)) { invalidos.Add(new LinhaInvalida(numero, "(vazio)", "sem e-mail")); continue; }
            if (!ContatoDeMailing.EmailValido(email)) { invalidos.Add(new LinhaInvalida(numero, Cortar(email), Motivo(email))); continue; }
            email = email.ToLowerInvariant();
            if (!vistos.Add(email)) { duplicados++; continue; }
            var nome = colNome >= 0 && colNome < campos.Count ? campos[colNome].Trim() : null;
            if (string.IsNullOrWhiteSpace(nome)) nome = null;
            else if (nome.Length > 100) nome = nome[..100];
            validos.Add(new ContatoDeMailing(email, nome));
        }
        return new AnaliseDeContatos(dados.Count, validos, duplicados, invalidos);
    }

    private static string Motivo(string valor) =>
        !valor.Contains('@') ? "sem @" : valor.Count(c => c == '@') > 1 ? "@ repetido" : valor.Contains(' ') ? "tem espaço" : "endereço incompleto";

    private static string Cortar(string v) => v.Length > 60 ? v[..60] + "…" : v;

    private static string Decodificar(byte[] bytes)
    {
        var inicio = bytes.Length >= 3 && bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF ? 3 : 0;
        try { return new UTF8Encoding(false, true).GetString(bytes, inicio, bytes.Length - inicio); }
        catch (DecoderFallbackException) { return Encoding.Latin1.GetString(bytes, inicio, bytes.Length - inicio); }
    }

    /// <summary>Separa em linhas respeitando campos entre aspas que contêm quebra de linha.</summary>
    private static List<(int Linha, string Texto)> SepararLinhas(string texto)
    {
        var resultado = new List<(int, string)>();
        var atual = new StringBuilder();
        var entreAspas = false;
        var numero = 1;
        var inicioDaLinha = 1;
        for (var i = 0; i < texto.Length; i++)
        {
            var c = texto[i];
            if (c == '"') entreAspas = !entreAspas;
            if (!entreAspas && (c == '\n' || c == '\r'))
            {
                if (c == '\r' && i + 1 < texto.Length && texto[i + 1] == '\n') i++;
                resultado.Add((inicioDaLinha, atual.ToString()));
                atual.Clear();
                numero++;
                inicioDaLinha = numero;
                continue;
            }
            if (c == '\n') numero++;
            atual.Append(c);
        }
        if (atual.Length > 0) resultado.Add((inicioDaLinha, atual.ToString()));
        return resultado;
    }

    private static char EscolherSeparador(string cabecalho)
    {
        char melhor = ',';
        var maior = -1;
        foreach (var s in new[] { ';', ',', '\t' })
        {
            var n = DividirCampos(cabecalho, s).Count;
            if (n > maior) { maior = n; melhor = s; }
        }
        return melhor;
    }

    private static List<string> DividirCampos(string linha, char separador)
    {
        var campos = new List<string>();
        var atual = new StringBuilder();
        var entreAspas = false;
        for (var i = 0; i < linha.Length; i++)
        {
            var c = linha[i];
            if (entreAspas)
            {
                if (c == '"' && i + 1 < linha.Length && linha[i + 1] == '"') { atual.Append('"'); i++; }
                else if (c == '"') entreAspas = false;
                else atual.Append(c);
            }
            else if (c == '"') entreAspas = true;
            else if (c == separador) { campos.Add(atual.ToString()); atual.Clear(); }
            else atual.Append(c);
        }
        campos.Add(atual.ToString());
        return campos;
    }

    private static int Indice(List<string> cabecalho, string[] nomes) =>
        cabecalho.FindIndex(c => nomes.Contains(c.Trim().Trim('"').ToLowerInvariant()));
}
