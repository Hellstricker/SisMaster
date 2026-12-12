using FluentAssertions;
using SisMaster.Core.DomainObjects;
using SisMaster.WebApps.WebApi.Domain.Faturamento;
using Xunit;

namespace SisMaster.WebApps.Tests.Domain;

public class CustoDoSistemaTests
{
    private static readonly DateOnly Inicio = new(2026, 1, 1);
    private static readonly DateOnly Fim = new(2026, 12, 31);

    private static CustoDoSistema Custo(PeriodicidadeDoCusto p, decimal valor, DateOnly inicio, DateOnly? fim = null) =>
        new("Custo", CategoriaDeCusto.Outros, p, valor, null, inicio, fim, null);

    [Fact]
    public void Mensal_vale_pelos_meses_em_que_esta_vigente_no_periodo()
    {
        Custo(PeriodicidadeDoCusto.Mensal, 100m, new DateOnly(2025, 6, 1)).ValorNoPeriodo(Inicio, Fim).Should().Be(1200m);
        Custo(PeriodicidadeDoCusto.Mensal, 100m, new DateOnly(2026, 3, 15)).ValorNoPeriodo(Inicio, Fim).Should().Be(1000m);          // mar..dez
        Custo(PeriodicidadeDoCusto.Mensal, 100m, new DateOnly(2026, 1, 1), new DateOnly(2026, 4, 30)).ValorNoPeriodo(Inicio, Fim).Should().Be(400m);
        Custo(PeriodicidadeDoCusto.Mensal, 100m, new DateOnly(2027, 1, 1)).ValorNoPeriodo(Inicio, Fim).Should().Be(0m);              // ainda não começou
        Custo(PeriodicidadeDoCusto.Mensal, 100m, new DateOnly(2024, 1, 1), new DateOnly(2025, 12, 31)).ValorNoPeriodo(Inicio, Fim).Should().Be(0m); // já acabou
    }

    [Fact]
    public void Anual_e_dividido_por_doze_vezes_os_meses_do_periodo()
    {
        Custo(PeriodicidadeDoCusto.Anual, 60m, new DateOnly(2026, 3, 1)).ValorNoPeriodo(Inicio, Fim).Should().Be(50m);              // 10 meses
        Custo(PeriodicidadeDoCusto.Anual, 120m, new DateOnly(2025, 1, 1)).ValorNoPeriodo(Inicio, Fim).Should().Be(120m);
    }

    [Fact]
    public void Unico_entra_inteiro_so_no_periodo_da_data()
    {
        Custo(PeriodicidadeDoCusto.Unico, 500m, new DateOnly(2026, 6, 15)).ValorNoPeriodo(Inicio, Fim).Should().Be(500m);
        Custo(PeriodicidadeDoCusto.Unico, 500m, new DateOnly(2025, 6, 15)).ValorNoPeriodo(Inicio, Fim).Should().Be(0m);
    }

    [Fact]
    public void Valida_os_dados_do_custo()
    {
        var antes = () => Custo(PeriodicidadeDoCusto.Mensal, 10m, new DateOnly(2026, 5, 1), new DateOnly(2026, 4, 1));
        antes.Should().Throw<DomainException>();
        var semDescricao = () => new CustoDoSistema(" ", CategoriaDeCusto.Outros, PeriodicidadeDoCusto.Mensal, 10m, null, Inicio, null, null);
        semDescricao.Should().Throw<DomainException>();
        var negativo = () => Custo(PeriodicidadeDoCusto.Mensal, -1m, Inicio);
        negativo.Should().Throw<DomainException>();
    }
}
