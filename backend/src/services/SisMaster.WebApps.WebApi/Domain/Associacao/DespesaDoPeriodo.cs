using SisMaster.Core.DomainObjects;

namespace SisMaster.WebApps.WebApi.Domain.Associacao;

public enum CategoriaDeDespesa { Quadra, Arbitragem, Material, Outros }

/// <summary>Uma despesa da associação num período (prestação de contas, sem contabilidade). Pode ser ligada a um campeonato (temporada) do período.</summary>
public class DespesaDoPeriodo : Entity
{
    public Guid PeriodoId { get; private set; }
    public Guid? TemporadaId { get; private set; }
    public DateOnly Data { get; private set; }
    public string Descricao { get; private set; } = string.Empty;
    public CategoriaDeDespesa Categoria { get; private set; }
    public decimal Valor { get; private set; }

    /// <summary>Referência do comprovante (número da nota, recibo...), texto livre. O arquivo não é guardado aqui.</summary>
    public string? Referencia { get; private set; }

    protected DespesaDoPeriodo() { }

    public DespesaDoPeriodo(Guid periodoId, Guid? temporadaId, DateOnly data, string descricao, CategoriaDeDespesa categoria, decimal valor, string? referencia)
    {
        PeriodoId = periodoId;
        Definir(temporadaId, data, descricao, categoria, valor, referencia);
    }

    public void Definir(Guid? temporadaId, DateOnly data, string descricao, CategoriaDeDespesa categoria, decimal valor, string? referencia)
    {
        Validacoes.ValidarSeVazio(descricao, "Informe a descrição da despesa");
        Validacoes.ValidarSeVerdadeiro(descricao.Trim().Length > 150, "A descrição deve ter até 150 caracteres");
        Validacoes.ValidarSeVerdadeiro(!Enum.IsDefined(categoria), "Categoria inválida");
        Validacoes.ValidarSeVerdadeiro(valor <= 0m || valor > 10_000_000m, "O valor da despesa deve ser maior que zero");
        var r = string.IsNullOrWhiteSpace(referencia) ? null : referencia.Trim();
        if (r is not null) Validacoes.ValidarSeVerdadeiro(r.Length > 100, "A referência deve ter até 100 caracteres");
        TemporadaId = temporadaId;
        Data = data;
        Descricao = descricao.Trim();
        Categoria = categoria;
        Valor = Math.Round(valor, 2, MidpointRounding.AwayFromZero);
        Referencia = r;
    }
}
