using SisMaster.Core.DomainObjects;

namespace SisMaster.WebApps.WebApi.Domain.Logs;

public enum GravidadeDoErro { Aviso = 1, Erro = 2 }

/// <summary>
/// Uma ocorrência de aviso ou erro do servidor (falha da Rede, link não gerado, e-mail que não saiu...). Gravada pelo provedor de log,
/// já sem dados pessoais nem segredos. Guardada por um tempo limitado e apagada sozinha. Só leitura pela tela de logs.
/// </summary>
public class RegistroDeErro : Entity
{
    public DateTime Em { get; private set; }
    public GravidadeDoErro Gravidade { get; private set; }
    public string Origem { get; private set; } = string.Empty;

    /// <summary>O texto fixo da mensagem de log (sem os valores): é o que agrupa ocorrências iguais.</summary>
    public string Modelo { get; private set; } = string.Empty;

    public string Mensagem { get; private set; } = string.Empty;
    public string? Detalhe { get; private set; }
    public Guid? AssociacaoId { get; private set; }

    protected RegistroDeErro() { }

    public RegistroDeErro(DateTime em, GravidadeDoErro gravidade, string origem, string modelo, string mensagem, string? detalhe, Guid? associacaoId)
    {
        Em = em;
        Gravidade = gravidade;
        Origem = origem;
        Modelo = Cortar(modelo, 300)!;
        Mensagem = Cortar(mensagem, 1000)!;
        Detalhe = Cortar(detalhe, 2000);
        AssociacaoId = associacaoId;
    }

    private static string? Cortar(string? texto, int max) => texto is null ? null : texto.Length > max ? texto[..max] : texto;
}
