using SisMaster.Core.DomainObjects;

namespace SisMaster.WebApps.WebApi.Domain.Associacao;

/// <summary>
/// Um cargo da diretoria de um mandato. A pessoa é opcional: pode ser uma pessoa do cadastro (que não precisa ser associada no período)
/// ou só um nome digitado. Cargo sem nome fica guardado, mas não aparece no site.
/// </summary>
public class CargoDoMandato : Entity
{
    public Guid MandatoId { get; private set; }
    public string Cargo { get; private set; } = string.Empty;
    public Guid? PessoaId { get; private set; }
    public string? Nome { get; private set; }
    public DateOnly Inicio { get; private set; }
    public DateOnly Fim { get; private set; }
    public int Ordem { get; private set; }

    protected CargoDoMandato() { }

    public CargoDoMandato(Guid mandatoId, string cargo, Guid? pessoaId, string? nome, DateOnly inicio, DateOnly fim, int ordem)
    {
        MandatoId = mandatoId;
        Validacoes.ValidarSeVazio(cargo, "Informe o cargo");
        Validacoes.ValidarSeVerdadeiro(cargo.Trim().Length > 60, "O cargo deve ter até 60 caracteres");
        var n = string.IsNullOrWhiteSpace(nome) ? null : nome.Trim();
        if (n is not null) Validacoes.ValidarSeVerdadeiro(n.Length > 150, "O nome deve ter até 150 caracteres");
        Validacoes.ValidarSeVerdadeiro(fim < inicio, "O fim do cargo não pode ser antes do início");
        Cargo = cargo.Trim();
        PessoaId = pessoaId;
        Nome = n;
        Inicio = inicio;
        Fim = fim;
        Ordem = ordem;
    }
}
