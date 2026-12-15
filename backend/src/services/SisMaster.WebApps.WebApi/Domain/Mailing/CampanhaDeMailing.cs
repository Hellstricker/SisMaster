using SisMaster.Core.Data;
using SisMaster.Core.DomainObjects;

namespace SisMaster.WebApps.WebApi.Domain.Mailing;

public enum DestinoDoConvite { Campeonatos = 1, Entrar = 2, Outro = 3 }

public enum SituacaoDaCampanha { Rascunho = 1, Enviando = 2, Enviada = 3 }

/// <summary>
/// Campanha de e-mail de uma associação, criada no Mailchimp pela API. Fica em rascunho até o teste ser enviado e a diretoria disparar;
/// disparada, não muda mais. Os totais (abertos, cliques, saídas) não são guardados: vêm do Mailchimp a cada consulta.
/// </summary>
public class CampanhaDeMailing : Entity, IAggregateRoot
{
    public const int TamanhoMaximoDoAssunto = 150;
    public const int TamanhoMaximoDaMensagem = 5000;
    public const int TamanhoMaximoDoBotao = 40;
    public const int TamanhoMaximoDoEndereco = 500;

    public Guid AssociacaoId { get; private set; }
    public string Assunto { get; private set; } = string.Empty;
    public string Mensagem { get; private set; } = string.Empty;
    public string TextoDoBotao { get; private set; } = string.Empty;
    public DestinoDoConvite Destino { get; private set; }
    public string? EnderecoDoDestino { get; private set; }

    /// <summary>Id da campanha no Mailchimp.</summary>
    public string IdNoMailchimp { get; private set; } = string.Empty;

    public SituacaoDaCampanha Situacao { get; private set; } = SituacaoDaCampanha.Rascunho;
    public DateTime CriadaEm { get; private set; }
    public DateTime AtualizadaEm { get; private set; }
    public DateTime? TesteEnviadoEm { get; private set; }
    public DateTime? DisparadaEm { get; private set; }
    public string? DisparadaPor { get; private set; }

    /// <summary>Quantas pessoas o público tinha no instante do disparo.</summary>
    public int? DestinatariosNoDisparo { get; private set; }

    protected CampanhaDeMailing() { }

    public CampanhaDeMailing(Guid associacaoId, string? assunto, string? mensagem, string? textoDoBotao, DestinoDoConvite destino, string? endereco, DateTime agora)
    {
        AssociacaoId = associacaoId;
        CriadaEm = agora;
        DefinirConteudo(assunto, mensagem, textoDoBotao, destino, endereco, agora);
    }

    /// <summary>Muda o conteúdo (só em rascunho). Quem muda o texto precisa testar de novo antes de disparar.</summary>
    public void DefinirConteudo(string? assunto, string? mensagem, string? textoDoBotao, DestinoDoConvite destino, string? endereco, DateTime agora)
    {
        Validacoes.ValidarSeVerdadeiro(Situacao != SituacaoDaCampanha.Rascunho, "Uma campanha já disparada não pode ser alterada");
        assunto = assunto?.Trim() ?? string.Empty;
        mensagem = mensagem?.Replace("\r\n", "\n").Trim() ?? string.Empty;
        textoDoBotao = textoDoBotao?.Trim() ?? string.Empty;
        endereco = string.IsNullOrWhiteSpace(endereco) ? null : endereco.Trim();

        Validacoes.ValidarSeVazio(assunto, "Informe o assunto");
        Validacoes.ValidarSeVerdadeiro(assunto.Length > TamanhoMaximoDoAssunto, $"O assunto deve ter até {TamanhoMaximoDoAssunto} caracteres");
        Validacoes.ValidarSeVazio(mensagem, "Escreva a mensagem");
        Validacoes.ValidarSeVerdadeiro(mensagem.Length > TamanhoMaximoDaMensagem, $"A mensagem deve ter até {TamanhoMaximoDaMensagem} caracteres");
        Validacoes.ValidarSeVazio(textoDoBotao, "Informe o texto do botão");
        Validacoes.ValidarSeVerdadeiro(textoDoBotao.Length > TamanhoMaximoDoBotao, $"O texto do botão deve ter até {TamanhoMaximoDoBotao} caracteres");
        Validacoes.ValidarSeFalso(Enum.IsDefined(destino), "Escolha para onde o botão leva");
        if (destino == DestinoDoConvite.Outro)
        {
            Validacoes.ValidarSeFalso(endereco is not null && endereco.Length <= TamanhoMaximoDoEndereco
                && Uri.TryCreate(endereco, UriKind.Absolute, out var uri) && (uri.Scheme == Uri.UriSchemeHttps || uri.Scheme == Uri.UriSchemeHttp),
                "Informe um endereço completo, começando por https://");
        }
        else endereco = null;

        Assunto = assunto;
        Mensagem = mensagem;
        TextoDoBotao = textoDoBotao;
        Destino = destino;
        EnderecoDoDestino = endereco;
        TesteEnviadoEm = null;
        AtualizadaEm = agora;
    }

    public void VincularAoMailchimp(string idNoMailchimp) => IdNoMailchimp = idNoMailchimp;

    public void MarcarTesteEnviado(DateTime agora)
    {
        TesteEnviadoEm = agora;
        AtualizadaEm = agora;
    }

    public void MarcarDisparada(DateTime agora, string? por, int destinatarios)
    {
        Validacoes.ValidarSeVerdadeiro(Situacao != SituacaoDaCampanha.Rascunho, "Esta campanha já foi disparada");
        Validacoes.ValidarSeVerdadeiro(TesteEnviadoEm is null, "Envie um teste antes de disparar");
        Situacao = SituacaoDaCampanha.Enviando;
        DisparadaEm = agora;
        DisparadaPor = string.IsNullOrWhiteSpace(por) ? null : por.Trim();
        DestinatariosNoDisparo = destinatarios;
        AtualizadaEm = agora;
    }

    public void MarcarEnviada(DateTime agora)
    {
        if (Situacao == SituacaoDaCampanha.Enviando) { Situacao = SituacaoDaCampanha.Enviada; AtualizadaEm = agora; }
    }
}
