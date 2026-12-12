using SisMaster.Core.DomainObjects;

namespace SisMaster.WebApps.WebApi.Domain.Associacao;

/// <summary>
/// A gestão eleita da associação, de duração livre (o estatuto pode mudar). A diretoria pertence ao mandato; ele não fecha contas
/// (a prestação de contas é no fim do período). Mandatos da mesma associação não se sobrepõem, e os períodos de um mandato são seguidos
/// (sem lacuna nem sobreposição) e ficam dentro das datas dele.
/// </summary>
public class Mandato : Entity
{
    public Guid AssociacaoId { get; private set; }
    public string Nome { get; private set; }
    public DateOnly Inicio { get; private set; }
    public DateOnly Fim { get; private set; }

    protected Mandato() { Nome = string.Empty; }

    public Mandato(Guid associacaoId, string nome, DateOnly inicio, DateOnly fim)
    {
        AssociacaoId = associacaoId;
        Definir(nome, inicio, fim);
    }

    public void Definir(string nome, DateOnly inicio, DateOnly fim)
    {
        Validacoes.ValidarSeVazio(nome, "O nome do mandato não pode ser vazio");
        Validacoes.ValidarTamanho(nome.Trim(), 1, 50, "O nome do mandato deve ter até 50 caracteres");
        if (fim < inicio) throw new DomainException("O fim do mandato não pode ser anterior ao início");
        Nome = nome.Trim();
        Inicio = inicio;
        Fim = fim;
    }

    public bool SobrepoeCom(DateOnly inicio, DateOnly fim) => inicio <= Fim && fim >= Inicio;

    /// <summary>Confere os períodos do mandato: dentro das datas dele, sem sobreposição e sem lacuna entre um e o seguinte.</summary>
    public void ValidarPeriodos(IEnumerable<(string Nome, DateOnly Inicio, DateOnly Fim)> periodos)
    {
        var ordenados = periodos.OrderBy(p => p.Inicio).ToList();
        foreach (var p in ordenados)
            if (p.Inicio < Inicio || p.Fim > Fim)
                throw new DomainException($"O período {p.Nome} ({p.Inicio:dd/MM/yyyy} a {p.Fim:dd/MM/yyyy}) fica fora do mandato {Nome} ({Inicio:dd/MM/yyyy} a {Fim:dd/MM/yyyy})");
        for (var i = 1; i < ordenados.Count; i++)
        {
            var anterior = ordenados[i - 1];
            var atual = ordenados[i];
            if (atual.Inicio <= anterior.Fim)
                throw new DomainException($"Os períodos {anterior.Nome} e {atual.Nome} se sobrepõem");
            if (atual.Inicio != anterior.Fim.AddDays(1))
                throw new DomainException($"Entre os períodos {anterior.Nome} e {atual.Nome} do mandato {Nome} há uma lacuna: o período seguinte deve começar no dia seguinte ao fim do anterior");
        }
    }
}
