using FluentAssertions;
using SisMaster.WebApps.WebApi.Domain.Faturamento;
using Xunit;

namespace SisMaster.WebApps.Tests.Domain;

/// <summary>Domínio 2.0, etapa 3: o custo pesa no período da COMPETÊNCIA, não no da data do pagamento.</summary>
public class CustoComCompetenciaTests
{
    private static readonly DateOnly Ini2027 = new(2027, 1, 1);
    private static readonly DateOnly Fim2027 = new(2027, 12, 31);
    private static readonly DateOnly Ini2026 = new(2026, 1, 1);
    private static readonly DateOnly Fim2026 = new(2026, 12, 31);

    [Fact]
    public void Custo_unico_pago_em_dezembro_de_2026_para_2027_pesa_em_2027()
    {
        var c = new CustoDoSistema("Ajuste", CategoriaDeCusto.Desenvolvimento, PeriodicidadeDoCusto.Unico, 900m, new DateOnly(2026, 12, 15), Ini2027, null, null);
        c.ValorNoPeriodo(Ini2027, Fim2027).Should().Be(900m);
        c.ValorNoPeriodo(Ini2026, Fim2026).Should().Be(0m);
    }

    [Fact]
    public void Custo_anual_paga_antes_conta_so_nos_meses_da_competencia()
    {
        var c = new CustoDoSistema("Domínio", CategoriaDeCusto.Dominio, PeriodicidadeDoCusto.Anual, 480m, new DateOnly(2026, 12, 20), Ini2027, Fim2027, null);
        c.ValorNoPeriodo(Ini2027, Fim2027).Should().Be(480m);
        c.ValorNoPeriodo(Ini2026, Fim2026).Should().Be(0m);
    }

    [Fact]
    public void Custo_mensal_sem_fim_vale_a_partir_da_competencia_e_a_data_do_pagamento_e_opcional()
    {
        var c = new CustoDoSistema("VPS", CategoriaDeCusto.Hospedagem, PeriodicidadeDoCusto.Mensal, 100m, null, Ini2027, null, null);
        c.DataDoPagamento.Should().BeNull();
        c.ValorNoPeriodo(Ini2027, Fim2027).Should().Be(1200m);
        c.ValorNoPeriodo(Ini2026, Fim2026).Should().Be(0m);
    }

    [Fact]
    public void Fim_da_competencia_antes_do_inicio_e_recusado()
    {
        var criar = () => new CustoDoSistema("X", CategoriaDeCusto.Outros, PeriodicidadeDoCusto.Mensal, 10m, null, Ini2027, Ini2026, null);
        criar.Should().Throw<SisMaster.Core.DomainObjects.DomainException>();
    }
}
