using SisMaster.Core.Data;
using SisMaster.Core.DomainObjects;

namespace SisMaster.WebApps.WebApi.Domain.Noticias;

/// <summary>
/// Notícia de uma associação: rascunho até ser publicada. O texto é HTML limpo (ver <see cref="TextoDeNoticia"/>); a imagem de capa
/// (JPG, PNG ou WebP, até 2 MB) fica no próprio banco, junto do backup.
/// </summary>
public class Noticia : Entity, IAggregateRoot
{
    public const int TamanhoMaximoDoTitulo = 150;
    public const int TamanhoMaximoDoResumo = 250;
    public const int TamanhoMaximoDoTexto = 20000;
    public const int TamanhoMaximoDaCapa = 2 * 1024 * 1024;

    public Guid AssociacaoId { get; private set; }
    public string Titulo { get; private set; } = string.Empty;
    public string? Resumo { get; private set; }
    public string Conteudo { get; private set; } = string.Empty;
    public byte[]? Capa { get; private set; }
    public string? CapaTipo { get; private set; }
    public DateTime CriadaEm { get; private set; }
    public DateTime AtualizadaEm { get; private set; }
    public DateTime? PublicadaEm { get; private set; }

    public bool Publicada => PublicadaEm is not null;
    public bool TemCapa => CapaTipo is not null;

    protected Noticia() { }

    public Noticia(Guid associacaoId, string? titulo, string? resumo, string? conteudo, DateTime agora)
    {
        AssociacaoId = associacaoId;
        CriadaEm = agora;
        Atualizar(titulo, resumo, conteudo, agora);
    }

    public void Atualizar(string? titulo, string? resumo, string? conteudo, DateTime agora)
    {
        titulo = titulo?.Trim() ?? string.Empty;
        Validacoes.ValidarSeVazio(titulo, "Informe o título da notícia");
        Validacoes.ValidarSeVerdadeiro(titulo.Length > TamanhoMaximoDoTitulo, $"O título deve ter até {TamanhoMaximoDoTitulo} caracteres");
        resumo = string.IsNullOrWhiteSpace(resumo) ? null : resumo.Trim();
        Validacoes.ValidarSeVerdadeiro(resumo is not null && resumo.Length > TamanhoMaximoDoResumo, $"O resumo deve ter até {TamanhoMaximoDoResumo} caracteres");

        var limpo = TextoDeNoticia.Sanear(conteudo);
        Validacoes.ValidarSeVazio(TextoDeNoticia.ApenasTexto(limpo), "Escreva o texto da notícia");
        Validacoes.ValidarSeVerdadeiro(limpo.Length > TamanhoMaximoDoTexto, "O texto da notícia está grande demais");

        Titulo = titulo;
        Resumo = resumo;
        Conteudo = limpo;
        AtualizadaEm = agora;
    }

    public void Publicar(DateTime agora)
    {
        PublicadaEm ??= agora;
        AtualizadaEm = agora;
    }

    public void Despublicar(DateTime agora)
    {
        PublicadaEm = null;
        AtualizadaEm = agora;
    }

    /// <summary>Confere o arquivo pelos primeiros bytes (não pelo nome nem pelo tipo informado) e guarda como capa.</summary>
    public void DefinirCapa(byte[] dados, DateTime agora)
    {
        Validacoes.ValidarSeVerdadeiro(dados.Length == 0, "Escolha uma imagem");
        Validacoes.ValidarSeVerdadeiro(dados.Length > TamanhoMaximoDaCapa, "A imagem deve ter até 2 MB");
        var tipo = TipoDaImagem(dados);
        Validacoes.ValidarSeVerdadeiro(tipo is null, "A imagem deve ser JPG, PNG ou WebP");
        Capa = dados;
        CapaTipo = tipo;
        AtualizadaEm = agora;
    }

    public void RemoverCapa(DateTime agora)
    {
        Capa = null;
        CapaTipo = null;
        AtualizadaEm = agora;
    }

    public static string? TipoDaImagem(byte[] d)
    {
        if (d.Length >= 3 && d[0] == 0xFF && d[1] == 0xD8 && d[2] == 0xFF) return "image/jpeg";
        if (d.Length >= 8 && d[0] == 0x89 && d[1] == 0x50 && d[2] == 0x4E && d[3] == 0x47 && d[4] == 0x0D && d[5] == 0x0A && d[6] == 0x1A && d[7] == 0x0A) return "image/png";
        if (d.Length >= 12 && d[0] == 'R' && d[1] == 'I' && d[2] == 'F' && d[3] == 'F' && d[8] == 'W' && d[9] == 'E' && d[10] == 'B' && d[11] == 'P') return "image/webp";
        return null;
    }
}
