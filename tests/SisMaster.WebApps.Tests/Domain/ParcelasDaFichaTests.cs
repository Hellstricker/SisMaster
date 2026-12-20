using FluentAssertions;
using SisMaster.Core.DomainObjects;
using SisMaster.WebApps.WebApi.Domain.Associacao;
using SisMaster.WebApps.WebApi.Domain.Participantes;
using Xunit;

namespace SisMaster.WebApps.Tests.Domain;

/// <summary>Plano de parcelas: o saldo depois da taxa é dividido em parcelas mensais; o que foi pago quita as parcelas em ordem.</summary>
public class ParcelasDaFichaTests
{
    private static readonly DateOnly Hoje = new(2027, 2, 20);

    private static Temporada TemporadaComPlano(int parcelas = 3)
    {
        var t = new Temporada(Guid.NewGuid(), Guid.NewGuid(), new DateOnly(2027, 12, 31), new DateTime(2027, 1, 1), new DateTime(2027, 2, 1));
        t.DefinirTaxaInscricao(100m);
        t.DefinirPlanoDePagamento(new DateOnly(2027, 2, 15), parcelas, 10);
        return t;
    }

    /// <summary>Cobrança final de R$ 1.000 com a taxa de R$ 100 já paga: sobram R$ 900 para parcelar.</summary>
    private static Inscricao FichaCobrada(decimal total = 1000m)
    {
        var f = new Inscricao(Guid.NewGuid(), Guid.NewGuid(), 180, 80, "Ala", false, null, true);
        var pedido = f.AdicionarCategoria(Guid.NewGuid());
        f.AprovarCategoria(pedido.Id, null, foraDoEsperado: false);
        f.RegistrarPagamentoTaxa(100m, Hoje);
        f.GerarCobranca(total, 0m);
        return f;
    }

    [Fact]
    public void Divide_o_saldo_depois_da_taxa_em_parcelas_mensais_no_dia_fixo()
    {
        var parcelas = ParcelasDaFicha.Calcular(TemporadaComPlano(), FichaCobrada(), Hoje);

        parcelas.Select(p => p.Valor).Should().Equal(300m, 300m, 300m);
        parcelas.Select(p => p.Vencimento).Should().Equal(new DateOnly(2027, 2, 10), new DateOnly(2027, 3, 10), new DateOnly(2027, 4, 10));
    }

    [Fact]
    public void A_ultima_parcela_leva_a_diferenca_do_arredondamento()
    {
        var parcelas = ParcelasDaFicha.Calcular(TemporadaComPlano(), FichaCobrada(total: 1000.01m), Hoje);

        parcelas.Sum(p => p.Valor).Should().Be(900.01m);
        parcelas.Select(p => p.Valor).Should().Equal(300m, 300m, 300.01m);
    }

    [Fact]
    public void Sem_pagamento_a_parcela_vencida_fica_atrasada_com_os_dias()
    {
        var parcelas = ParcelasDaFicha.Calcular(TemporadaComPlano(), FichaCobrada(), Hoje);

        parcelas[0].Situacao.Should().Be(SituacaoDaParcela.Atrasada);
        parcelas[0].DiasEmAtraso.Should().Be(10);
        parcelas[1].Situacao.Should().Be(SituacaoDaParcela.AVencer);
        parcelas[1].DiasEmAtraso.Should().Be(0);
    }

    [Fact]
    public void O_pagamento_adiantado_quita_as_parcelas_seguintes()
    {
        var ficha = FichaCobrada();
        ficha.RegistrarPagamentoSaldo(650m, Hoje);

        var parcelas = ParcelasDaFicha.Calcular(TemporadaComPlano(), ficha, Hoje);

        parcelas.Select(p => p.Situacao).Should().Equal(SituacaoDaParcela.Paga, SituacaoDaParcela.Paga, SituacaoDaParcela.Parcial);
        parcelas[2].Pago.Should().Be(50m);
    }

    [Fact]
    public void Parcela_vencida_so_em_parte_paga_continua_atrasada()
    {
        var ficha = FichaCobrada();
        ficha.RegistrarPagamentoSaldo(100m, Hoje);

        var parcelas = ParcelasDaFicha.Calcular(TemporadaComPlano(), ficha, Hoje);

        parcelas[0].Situacao.Should().Be(SituacaoDaParcela.Atrasada);
        parcelas[0].Pago.Should().Be(100m);
    }

    [Fact]
    public void Pagamento_estornado_volta_a_abrir_a_parcela()
    {
        var ficha = FichaCobrada();
        var pagamento = ficha.RegistrarPagamentoSaldo(300m, Hoje);
        ficha.EstornarPagamento(pagamento.Id, "engano", null);

        ParcelasDaFicha.Calcular(TemporadaComPlano(), ficha, Hoje)[0].Situacao.Should().Be(SituacaoDaParcela.Atrasada);
    }

    [Fact]
    public void Sem_plano_ou_sem_cobranca_nao_ha_parcelas()
    {
        var semPlano = new Temporada(Guid.NewGuid(), Guid.NewGuid(), new DateOnly(2027, 12, 31), new DateTime(2027, 1, 1), new DateTime(2027, 2, 1));
        ParcelasDaFicha.Calcular(semPlano, FichaCobrada(), Hoje).Should().BeEmpty();

        var semCobranca = new Inscricao(Guid.NewGuid(), Guid.NewGuid(), 180, 80, "Ala", false, null, true);
        ParcelasDaFicha.Calcular(TemporadaComPlano(), semCobranca, Hoje).Should().BeEmpty();
    }

    private static Temporada TemporadaSemPlano()
    {
        var t = new Temporada(Guid.NewGuid(), Guid.NewGuid(), new DateOnly(2027, 12, 31), new DateTime(2027, 1, 1), new DateTime(2027, 2, 1));
        t.DefinirTaxaInscricao(100m);
        return t;
    }

    [Fact]
    public void O_plano_individual_vale_no_lugar_do_da_temporada()
    {
        var ficha = FichaCobrada();
        ficha.DefinirPlanoIndividual(new DateOnly(2027, 3, 15), 6, 20, "Acordo com a diretoria", "Maria", DateTime.UtcNow);

        var parcelas = ParcelasDaFicha.Calcular(TemporadaComPlano(), ficha, Hoje);

        parcelas.Should().HaveCount(6);
        parcelas.Select(p => p.Valor).Should().Equal(150m, 150m, 150m, 150m, 150m, 150m);
        parcelas[0].Vencimento.Should().Be(new DateOnly(2027, 3, 20));
        parcelas[5].Vencimento.Should().Be(new DateOnly(2027, 8, 20));
        ficha.TemPlanoIndividual.Should().BeTrue();
        ficha.PlanoDefinidoPor.Should().Be("Maria");
    }

    [Fact]
    public void O_plano_individual_nao_mexe_nos_pagamentos_e_o_pago_quita_em_ordem_no_plano_novo()
    {
        var ficha = FichaCobrada();
        ficha.RegistrarPagamentoSaldo(300m, Hoje);
        var totalAntes = ficha.TotalPago;

        ficha.DefinirPlanoIndividual(new DateOnly(2027, 3, 1), 6, 10, "Acordo", null, DateTime.UtcNow);
        var parcelas = ParcelasDaFicha.Calcular(TemporadaComPlano(), ficha, Hoje);

        ficha.TotalPago.Should().Be(totalAntes);
        parcelas.Select(p => p.Situacao).Should().Equal(SituacaoDaParcela.Paga, SituacaoDaParcela.Paga, SituacaoDaParcela.AVencer, SituacaoDaParcela.AVencer, SituacaoDaParcela.AVencer, SituacaoDaParcela.AVencer);
    }

    [Fact]
    public void Ficha_pode_ter_plano_individual_mesmo_sem_plano_na_temporada()
    {
        var ficha = FichaCobrada();
        ficha.DefinirPlanoIndividual(new DateOnly(2027, 3, 1), 3, 10, "Acordo", null, DateTime.UtcNow);

        ParcelasDaFicha.Calcular(TemporadaSemPlano(), ficha, Hoje).Should().HaveCount(3);
        // e quem não tem plano próprio continua sem parcelas
        ParcelasDaFicha.Calcular(TemporadaSemPlano(), FichaCobrada(), Hoje).Should().BeEmpty();
    }

    [Fact]
    public void Remover_o_plano_individual_volta_ao_plano_da_temporada()
    {
        var ficha = FichaCobrada();
        ficha.DefinirPlanoIndividual(new DateOnly(2027, 3, 1), 6, 10, "Acordo", "Maria", DateTime.UtcNow);

        ficha.RemoverPlanoIndividual();

        ficha.TemPlanoIndividual.Should().BeFalse();
        ficha.PlanoMotivo.Should().BeNull();
        ficha.PlanoDefinidoPor.Should().BeNull();
        ParcelasDaFicha.Calcular(TemporadaComPlano(), ficha, Hoje).Should().HaveCount(3);
    }

    [Theory]
    [InlineData(0, 10, "Acordo")]
    [InlineData(25, 10, "Acordo")]
    [InlineData(3, 0, "Acordo")]
    [InlineData(3, 29, "Acordo")]
    [InlineData(3, 10, "")]
    [InlineData(3, 10, "abc")]
    public void O_plano_individual_valida_parcelas_dia_e_exige_motivo(int parcelas, int dia, string motivo)
    {
        var ficha = FichaCobrada();

        var acao = () => ficha.DefinirPlanoIndividual(new DateOnly(2027, 3, 1), parcelas, dia, motivo, null, DateTime.UtcNow);

        acao.Should().Throw<DomainException>();
        ficha.TemPlanoIndividual.Should().BeFalse();
    }

    [Fact]
    public void O_plano_individual_exige_a_cobranca_final_gerada()
    {
        var ficha = new Inscricao(Guid.NewGuid(), Guid.NewGuid(), 180, 80, "Ala", false, null, true);

        var acao = () => ficha.DefinirPlanoIndividual(new DateOnly(2027, 3, 1), 3, 10, "Acordo", null, DateTime.UtcNow);

        acao.Should().Throw<DomainException>().WithMessage("*cobrança*");
    }

    [Theory]
    [InlineData(0, 10)]
    [InlineData(25, 10)]
    [InlineData(3, 0)]
    [InlineData(3, 29)]
    public void O_plano_valida_numero_de_parcelas_e_dia(int parcelas, int dia)
    {
        var t = new Temporada(Guid.NewGuid(), Guid.NewGuid(), new DateOnly(2027, 12, 31), new DateTime(2027, 1, 1), new DateTime(2027, 2, 1));

        var acao = () => t.DefinirPlanoDePagamento(new DateOnly(2027, 2, 1), parcelas, dia);

        acao.Should().Throw<DomainException>();
    }

    [Fact]
    public void Tudo_vazio_remove_o_plano_e_dado_incompleto_e_recusado()
    {
        var t = TemporadaComPlano();
        t.DefinirPlanoDePagamento(null, null, null);
        t.TemPlanoDePagamento.Should().BeFalse();

        var acao = () => t.DefinirPlanoDePagamento(new DateOnly(2027, 2, 1), null, 10);
        acao.Should().Throw<DomainException>();
    }
}

/// <summary>Aviso de atraso nos jogos: vem ligado, com 30 dias, e só aceita limites razoáveis.</summary>
public class AvisoDeAtrasoTests
{
    [Fact]
    public void Por_padrao_avisa_nos_jogos_apos_30_dias()
    {
        var t = new Temporada(Guid.NewGuid(), Guid.NewGuid(), new DateOnly(2027, 12, 31), new DateTime(2027, 1, 1), new DateTime(2027, 2, 1));

        t.AvisoDeAtrasoNosJogos.Should().BeTrue();
        t.AvisoDeAtrasoDias.Should().Be(30);
    }

    [Fact]
    public void Permite_desligar_e_mudar_os_dias()
    {
        var t = new Temporada(Guid.NewGuid(), Guid.NewGuid(), new DateOnly(2027, 12, 31), new DateTime(2027, 1, 1), new DateTime(2027, 2, 1));

        t.DefinirAvisoDeAtraso(false, 45);

        t.AvisoDeAtrasoNosJogos.Should().BeFalse();
        t.AvisoDeAtrasoDias.Should().Be(45);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(366)]
    public void Valida_os_dias(int dias)
    {
        var t = new Temporada(Guid.NewGuid(), Guid.NewGuid(), new DateOnly(2027, 12, 31), new DateTime(2027, 1, 1), new DateTime(2027, 2, 1));

        var acao = () => t.DefinirAvisoDeAtraso(true, dias);

        acao.Should().Throw<DomainException>();
    }
}
