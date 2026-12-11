using System.Text.RegularExpressions;
using SisMaster.Core.DomainObjects;

namespace SisMaster.WebApps.WebApi.Domain.Participantes;

/// <summary>Como combinar os dados complementares recebidos com os que a pessoa já tem.</summary>
public enum ModoDosComplementares
{
    /// <summary>Só entra o que a pessoa ainda não tem (cadastro existente, importação): nunca troca o que já está cadastrado.</summary>
    PreencherVazios,
    /// <summary>O que veio preenchido troca o atual; o que veio vazio não apaga (a própria pessoa, pelo site).</summary>
    SubstituirSeInformado,
    /// <summary>Tudo o que veio vira o dado da pessoa; vazio apaga (correção pela gestão).</summary>
    Substituir
}

/// <summary>
/// Dados da pessoa que não mudam por temporada (documento, rede social, endereço, tipo sanguíneo e contato de emergência). Todos opcionais.
/// Tipo sanguíneo e contato de emergência são dados de saúde: só a gestão lê (nunca no site público).
/// </summary>
public sealed record DadosComplementaresDaPessoa
{
    public string? Rg { get; init; }
    /// <summary>Só o usuário, sem @ nem endereço (o @ é acrescentado na exibição).</summary>
    public string? Instagram { get; init; }
    /// <summary>Só os 8 dígitos.</summary>
    public string? Cep { get; init; }
    public string? Logradouro { get; init; }
    public string? Numero { get; init; }
    public string? Complemento { get; init; }
    public string? Bairro { get; init; }
    public string? Cidade { get; init; }
    public string? Uf { get; init; }
    /// <summary>A+, A-, B+, B-, AB+, AB-, O+, O- ou NaoSei (a pessoa não sabe). Nulo = não informado.</summary>
    public string? TipoSanguineo { get; init; }
    public string? ContatoEmergenciaNome { get; init; }
    /// <summary>Só dígitos, com DDD.</summary>
    public string? ContatoEmergenciaTelefone { get; init; }

    public const string TipoSanguineoNaoSei = "NaoSei";
    public static readonly string[] TiposSanguineos = ["A+", "A-", "B+", "B-", "AB+", "AB-", "O+", "O-", TipoSanguineoNaoSei];

    public bool Vazio =>
        string.IsNullOrWhiteSpace(Rg) && string.IsNullOrWhiteSpace(Instagram) && string.IsNullOrWhiteSpace(Cep) && string.IsNullOrWhiteSpace(Logradouro)
        && string.IsNullOrWhiteSpace(Numero) && string.IsNullOrWhiteSpace(Complemento) && string.IsNullOrWhiteSpace(Bairro) && string.IsNullOrWhiteSpace(Cidade)
        && string.IsNullOrWhiteSpace(Uf) && string.IsNullOrWhiteSpace(TipoSanguineo) && string.IsNullOrWhiteSpace(ContatoEmergenciaNome)
        && string.IsNullOrWhiteSpace(ContatoEmergenciaTelefone);

    private static readonly Regex UsuarioDoInstagram = new("^[A-Za-z0-9._]{1,30}$", RegexOptions.Compiled);

    /// <summary>Normaliza cada campo (vazio vira nulo) e devolve o que não é válido. Os campos inválidos saem como nulos no resultado.</summary>
    public (DadosComplementaresDaPessoa Dados, List<string> Erros) Avaliar()
    {
        var erros = new List<string>();
        static string? Limpo(string? v, int max, string nome, List<string> e)
        {
            if (string.IsNullOrWhiteSpace(v)) return null;
            var t = v.Trim();
            if (t.Length > max) { e.Add($"{nome}: no máximo {max} caracteres"); return null; }
            if (t.Contains('<') || t.Contains('>')) { e.Add($"{nome}: não pode conter os caracteres < e >"); return null; }
            return t;
        }
        static string? Digitos(string? v) => string.IsNullOrWhiteSpace(v) ? null : new string(v.Where(char.IsDigit).ToArray());

        string? insta = null;
        if (!string.IsNullOrWhiteSpace(Instagram))
        {
            var t = Instagram.Trim();
            foreach (var prefixo in new[] { "https://www.instagram.com/", "https://instagram.com/", "http://www.instagram.com/", "http://instagram.com/", "www.instagram.com/", "instagram.com/" })
                if (t.StartsWith(prefixo, StringComparison.OrdinalIgnoreCase)) { t = t[prefixo.Length..]; break; }
            t = t.Split('?')[0].Trim('/', '@', ' ');
            if (UsuarioDoInstagram.IsMatch(t)) insta = t;
            else erros.Add("Instagram: informe só o usuário, como @usuario");
        }

        string? cep = null;
        if (Digitos(Cep) is { Length: > 0 } c)
        {
            if (c.Length == 8) cep = c; else erros.Add("CEP: deve ter 8 números");
        }

        string? uf = null;
        if (!string.IsNullOrWhiteSpace(Uf))
        {
            var u = Uf.Trim().ToUpperInvariant();
            if (u.Length == 2 && u.All(char.IsLetter)) uf = u; else erros.Add("UF: use 2 letras, como BA");
        }

        string? sangue = null;
        if (!string.IsNullOrWhiteSpace(TipoSanguineo))
        {
            var s = new string(TipoSanguineo.Trim().ToUpperInvariant().Where(ch => !char.IsWhiteSpace(ch)).ToArray())
                .Replace('−', '-').Replace("POSITIVO", "+").Replace("NEGATIVO", "-");
            var semAcento = s.Replace("Ã", "A");
            if (semAcento is "NAOSEI" or "NSEI" or "NAOSABE" or "NAOINFORMADO") sangue = TipoSanguineoNaoSei;
            else if (TiposSanguineos.Contains(s)) sangue = s;
            else erros.Add("Tipo sanguíneo: use A+, A-, B+, B-, AB+, AB-, O+, O- ou \"Não sei\"");
        }

        string? foneEmergencia = null;
        if (Digitos(ContatoEmergenciaTelefone) is { Length: > 0 } f)
        {
            var semPais = f.Length is 12 or 13 && f.StartsWith("55") ? f[2..] : f;
            if (semPais.Length is 10 or 11) foneEmergencia = semPais; else erros.Add("Telefone de emergência: informe o DDD e o número");
        }

        var dados = new DadosComplementaresDaPessoa
        {
            Rg = Limpo(Rg, 20, "RG", erros),
            Instagram = insta,
            Cep = cep,
            Logradouro = Limpo(Logradouro, 150, "Logradouro", erros),
            Numero = Limpo(Numero, 20, "Número", erros),
            Complemento = Limpo(Complemento, 80, "Complemento", erros),
            Bairro = Limpo(Bairro, 80, "Bairro", erros),
            Cidade = Limpo(Cidade, 80, "Cidade", erros),
            Uf = uf,
            TipoSanguineo = sangue,
            ContatoEmergenciaNome = Limpo(ContatoEmergenciaNome, 100, "Contato de emergência", erros),
            ContatoEmergenciaTelefone = foneEmergencia
        };
        return (dados, erros);
    }

    /// <summary>Nomes dos campos que a pessoa ainda não tem e que `novos` traz (o que PreencherVazios gravaria).</summary>
    public static List<string> Preenchiveis(DadosComplementaresDaPessoa atual, DadosComplementaresDaPessoa novos)
    {
        var lista = new List<string>();
        void Se(string campo, string? tem, string? traz) { if (tem is null && !string.IsNullOrWhiteSpace(traz)) lista.Add(campo); }
        Se("RG", atual.Rg, novos.Rg); Se("Instagram", atual.Instagram, novos.Instagram); Se("CEP", atual.Cep, novos.Cep);
        Se("logradouro", atual.Logradouro, novos.Logradouro); Se("número do endereço", atual.Numero, novos.Numero);
        Se("complemento", atual.Complemento, novos.Complemento); Se("bairro", atual.Bairro, novos.Bairro); Se("cidade", atual.Cidade, novos.Cidade);
        Se("UF", atual.Uf, novos.Uf); Se("tipo sanguíneo", atual.TipoSanguineo, novos.TipoSanguineo);
        Se("contato de emergência", atual.ContatoEmergenciaNome, novos.ContatoEmergenciaNome);
        Se("telefone de emergência", atual.ContatoEmergenciaTelefone, novos.ContatoEmergenciaTelefone);
        return lista;
    }

    /// <summary>Normaliza e exige que tudo seja válido (usado nos cadastros e correções pelas telas).</summary>
    public DadosComplementaresDaPessoa Validado()
    {
        var (dados, erros) = Avaliar();
        if (erros.Count > 0) throw new DomainException(string.Join("; ", erros));
        return dados;
    }
}
