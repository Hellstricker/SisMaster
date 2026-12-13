using FluentAssertions;
using SisMaster.Core.DomainObjects;
using SisMaster.WebApps.WebApi.Domain.Associacao;
using SisMaster.WebApps.WebApi.Domain.Participantes;
using Xunit;

namespace SisMaster.WebApps.Tests.Domain;

/// <summary>Desconto por indicação: 10% por indicação válida, até 30%, sobre o total das categorias já descontada a combinação.</summary>
public class IndicacaoDeInscritoTests
{
    private static readonly DateOnly Hoje = new(2027, 1, 5);

    private static Temporada TemporadaComIndicacao(decimal percentual = 10m, decimal limite = 30m)
    {
        var t = new Temporada(Guid.NewGuid(), Guid.NewGuid(), new DateOnly(2027, 12, 31), new DateTime(2027, 1, 1), new DateTime(2027, 2, 1));
        t.ConfigurarIndicacao(percentual, limite);
        return t;
    }

    private static Inscricao NovaFicha() => new(Guid.NewGuid(), Guid.NewGuid(), 180, 80, "Ala", false, null, true);

    private static Inscricao FichaEfetivada()
    {
        var f = NovaFicha();
        var pedido = f.AdicionarCategoria(Guid.NewGuid());
        f.AprovarCategoria(pedido.Id, null, foraDoEsperado: false);
        f.RegistrarPagamentoTaxa(100m, Hoje);
        return f;
    }

    // ---- Temporada

    [Fact]
    public void A_indicacao_vem_desligada()
    {
        var t = new Temporada(Guid.NewGuid(), Guid.NewGuid(), new DateOnly(2027, 12, 31), new DateTime(2027, 1, 1), new DateTime(2027, 2, 1));

        t.IndicacaoHabilitada.Should().BeFalse();
        t.PercentualPorIndicacoes(3).Should().Be(0m);
        t.CalcularDescontoPorIndicacao(3, 900m).Should().Be(0m);
    }

    [Theory]
    [InlineData(0, 0)]
    [InlineData(1, 10)]
    [InlineData(2, 20)]
    [InlineData(3, 30)]
    [InlineData(4, 30)]
    [InlineData(9, 30)]
    public void Cada_indicacao_valida_da_10_por_cento_ate_o_limite(int indicacoes, decimal esperado)
    {
        TemporadaComIndicacao().PercentualPorIndicacoes(indicacoes).Should().Be(esperado);
    }

    [Fact]
    public void O_desconto_incide_sobre_a_base_informada()
    {
        // Exemplo do protótipo: categorias R$ 1.000 − combinação R$ 100 = base R$ 900.
        var t = TemporadaComIndicacao();

        t.CalcularDescontoPorIndicacao(2, 900m).Should().Be(180m);
        t.CalcularDescontoPorIndicacao(3, 900m).Should().Be(270m);
        t.CalcularDescontoPorIndicacao(5, 900m).Should().Be(270m, "o teto de 30% vale");
        t.CalcularDescontoPorIndicacao(2, 0m).Should().Be(0m);
    }

    [Theory]
    [InlineData(10, 5)]   // limite menor que o desconto de uma indicação
    [InlineData(-1, 30)]
    [InlineData(101, 100)]
    [InlineData(10, 101)]
    [InlineData(10, 0)]
    public void Valores_invalidos_sao_recusados(double percentual, double limite)
    {
        var t = new Temporada(Guid.NewGuid(), Guid.NewGuid(), new DateOnly(2027, 12, 31), new DateTime(2027, 1, 1), new DateTime(2027, 2, 1));

        var acao = () => t.ConfigurarIndicacao((decimal)percentual, (decimal)limite);

        acao.Should().Throw<DomainException>();
        t.IndicacaoHabilitada.Should().BeFalse();
    }

    [Fact]
    public void Percentual_vazio_ou_zero_desliga_e_apaga_o_limite()
    {
        var t = TemporadaComIndicacao();

        t.ConfigurarIndicacao(null, null);

        t.IndicacaoHabilitada.Should().BeFalse();
        t.IndicacaoPercentual.Should().BeNull();
        t.IndicacaoLimitePercentual.Should().BeNull();
    }

    // ---- Ficha

    [Fact]
    public void Ninguem_indica_a_si_mesmo()
    {
        var ficha = NovaFicha();

        var acao = () => ficha.VincularIndicador(ficha.Id);

        acao.Should().Throw<DomainException>().WithMessage("*si mesmo*");
        ficha.IndicadoPorInscricaoId.Should().BeNull();
    }

    [Fact]
    public void Vincular_e_remover_o_indicador_mantem_o_texto_digitado()
    {
        var ficha = NovaFicha();
        var indicador = Guid.NewGuid();
        ficha.InformarIndicacaoPorTexto("  o Zé da Duke ");

        ficha.VincularIndicador(indicador);
        ficha.IndicadoPorInscricaoId.Should().Be(indicador);

        ficha.RemoverIndicador();
        ficha.IndicadoPorInscricaoId.Should().BeNull();
        ficha.IndicadoPorTexto.Should().Be("o Zé da Duke");
    }

    [Fact]
    public void O_texto_de_quem_indicou_e_opcional_e_tem_limite()
    {
        var ficha = NovaFicha();

        ficha.InformarIndicacaoPorTexto("   ");
        ficha.IndicadoPorTexto.Should().BeNull();

        var acao = () => ficha.InformarIndicacaoPorTexto(new string('a', Inscricao.TamanhoMaximoDoTextoDeIndicacao + 1));
        acao.Should().Throw<DomainException>();
    }

    [Fact]
    public void So_conta_como_indicacao_quem_pagou_a_taxa_e_tem_pedido_efetivado()
    {
        var semTaxa = NovaFicha();
        var pedido = semTaxa.AdicionarCategoria(Guid.NewGuid());
        semTaxa.ContaComoIndicacao.Should().BeFalse("ainda não foi aprovada");

        semTaxa.AprovarCategoria(pedido.Id, null, foraDoEsperado: false);
        semTaxa.ContaComoIndicacao.Should().BeFalse("aprovada, mas a taxa não foi paga");

        FichaEfetivada().ContaComoIndicacao.Should().BeTrue();
    }

    [Fact]
    public void Estornar_a_taxa_do_indicado_tira_a_indicacao()
    {
        var ficha = FichaEfetivada();
        ficha.ContaComoIndicacao.Should().BeTrue();

        ficha.EstornarPagamento(ficha.Pagamentos.Single().Id, "lançada na ficha errada", null);

        ficha.ContaComoIndicacao.Should().BeFalse();
    }

    // ---- Cobrança

    [Fact]
    public void A_cobranca_soma_combinacao_e_indicacao_e_a_taxa_continua_abatida()
    {
        // Categorias R$ 1.000, combinação −R$ 100, 2 indicações (20% de R$ 900 = R$ 180), taxa de R$ 100 já paga.
        var ficha = FichaEfetivada();

        ficha.GerarCobranca(1000m, 100m, 180m);

        ficha.ValorDesconto.Should().Be(280m);
        ficha.ValorDescontoIndicacao.Should().Be(180m);
        ficha.ValorFinal.Should().Be(720m);
        ficha.Saldo.Should().Be(620m, "a taxa de R$ 100 já paga é abatida do valor final");
    }

    [Fact]
    public void O_razao_guarda_cada_geracao_da_cobranca_e_so_a_ultima_vale()
    {
        var ficha = FichaEfetivada();

        var primeira = ficha.GerarCobranca(1000m, 100m, 180m);
        primeira.Should().Contain(l => l.Natureza == NaturezaDoLancamento.Categorias && l.Lado == LadoDoLancamento.Debito && l.Valor == 1000m);
        primeira.Should().Contain(l => l.Natureza == NaturezaDoLancamento.DescontoPorIndicacao && l.Lado == LadoDoLancamento.Credito && l.Valor == 180m);

        // recálculo (ex.: desconto individual novo): uma geração nova; a anterior fica no histórico
        ficha.GerarCobranca(1000m, 100m, 180m, 50m);

        ficha.Lancamentos.Where(l => l.Geracao > 0).Select(l => l.Geracao).Distinct().Should().BeEquivalentTo(new[] { 1, 2 });
        ficha.ValorTotal.Should().Be(1000m);
        ficha.ValorDescontoIndividual.Should().Be(50m);
        ficha.ValorDesconto.Should().Be(330m);
        ficha.ValorFinal.Should().Be(670m);
    }

    [Fact]
    public void Ficha_sem_cobranca_tem_o_razao_vazio_e_valores_nulos()
    {
        var ficha = FichaEfetivada();

        ficha.CobrancaGerada.Should().BeFalse();
        ficha.Lancamentos.Where(l => l.Geracao > 0).Should().BeEmpty();
        ficha.ValorTotal.Should().BeNull();
        ficha.ValorFinal.Should().BeNull();
        ficha.Saldo.Should().BeNull();
    }

    [Fact]
    public void Sem_indicacao_a_cobranca_e_a_de_antes()
    {
        var ficha = FichaEfetivada();

        ficha.GerarCobranca(1000m, 100m);

        ficha.ValorDesconto.Should().Be(100m);
        ficha.ValorDescontoIndicacao.Should().Be(0m);
        ficha.ValorFinal.Should().Be(900m);
    }

    [Fact]
    public void O_desconto_nunca_passa_do_total()
    {
        var ficha = FichaEfetivada();

        ficha.GerarCobranca(100m, 80m, 80m);

        ficha.ValorDesconto.Should().Be(100m);
        ficha.ValorFinal.Should().Be(0m);
    }

    [Fact]
    public void Desconto_maior_que_o_ja_pago_deixa_saldo_negativo_para_devolver()
    {
        var ficha = FichaEfetivada(); // taxa de R$ 100 paga

        ficha.GerarCobranca(300m, 0m, 210m); // valor final R$ 90

        ficha.ValorFinal.Should().Be(90m);
        ficha.Saldo.Should().Be(-10m, "pagou a mais: a diretoria devolve");
    }
}
