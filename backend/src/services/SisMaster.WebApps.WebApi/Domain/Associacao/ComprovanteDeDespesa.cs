using SisMaster.Core.DomainObjects;
using SisMaster.WebApps.WebApi.Domain.Participantes;

namespace SisMaster.WebApps.WebApi.Domain.Associacao;

/// <summary>Arquivo de comprovante de uma despesa do período (JPG, PNG ou PDF, até 5 MB), guardado no banco. Só a gestão o vê. Uma despesa pode ter vários.</summary>
public class ComprovanteDeDespesa : Entity
{
    public const int MaximoPorDespesa = 5;

    public Guid DespesaId { get; private set; }
    public byte[] Dados { get; private set; } = [];
    public string Tipo { get; private set; } = string.Empty;
    public string NomeOriginal { get; private set; } = string.Empty;
    public int Tamanho { get; private set; }
    public DateTime EnviadoEm { get; private set; }
    public string? EnviadoPor { get; private set; }

    protected ComprovanteDeDespesa() { }

    public ComprovanteDeDespesa(Guid despesaId, byte[] dados, string nomeOriginal, string? enviadoPor, DateTime agora)
    {
        Validacoes.ValidarSeVerdadeiro(dados.Length == 0, "Escolha um arquivo");
        Validacoes.ValidarSeVerdadeiro(dados.Length > ComprovanteDePagamento.TamanhoMaximo, "O comprovante deve ter até 5 MB");
        var tipo = ComprovanteDePagamento.TipoDoArquivo(dados);
        Validacoes.ValidarSeVerdadeiro(tipo is null, "O comprovante deve ser JPG, PNG ou PDF");
        DespesaId = despesaId;
        Dados = dados;
        Tipo = tipo!;
        Tamanho = dados.Length;
        var bruto = (nomeOriginal ?? string.Empty).Trim();
        var n = new string(bruto[(bruto.LastIndexOfAny(['/', '\\']) + 1)..].Where(c => !char.IsControl(c)).ToArray());
        if (n.Length == 0) n = "comprovante";
        NomeOriginal = n.Length > 150 ? n[^150..] : n;
        EnviadoEm = agora;
        EnviadoPor = enviadoPor;
    }
}
