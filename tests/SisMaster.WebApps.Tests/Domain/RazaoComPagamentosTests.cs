using FluentAssertions;
using SisMaster.WebApps.WebApi.Application.Services;
using SisMaster.WebApps.WebApi.Domain.Associacao;
using SisMaster.WebApps.WebApi.Domain.Participantes;
using Xunit;

namespace SisMaster.WebApps.Tests.Domain;

/// <summary>
/// O razão da ficha guarda também o dinheiro que entra e sai: cada pagamento vira linhas de crédito e cada estorno, linhas de débito, ligadas ao
/// pagamento de origem. O total pago e o saldo saem do razão, e têm de dar sempre o mesmo que a conta feita pelos pagamentos.
/// </summary>
public class RazaoComPagamentosTests
{
    private static readonly DateOnly Hoje = new(2027, 1, 20);
    private static readonly Guid AssociacaoId = Guid.NewGuid();

    private static (Temporada Temporada, Inscricao Ficha) FichaAprovada()
    {
        var t = new Temporada(Guid.NewGuid(), Guid.NewGuid(), new DateOnly(2027, 12, 31), new DateTime(2027, 1, 1), new DateTime(2027, 2, 1));
        t.DefinirTaxaInscricao(100m);
        var tc = t.AdicionarCategoria(new Categoria(AssociacaoId, "M40+", 40));
        tc.DefinirValor(300m);
        var f = new Inscricao(Guid.NewGuid(), t.Id, 180, 80, "Ala", false, null, true);
        var pedido = f.AdicionarCategoria(tc.Id);
        f.AprovarCategoria(pedido.Id, null, foraDoEsperado: false);
        return (t, f);
    }

    /// <summary>A conta que a ficha fazia antes, direto dos pagamentos. O razão precisa dar o mesmo.</summary>
    private static void ConferirComOsPagamentos(Inscricao f)
    {
        f.TotalPago.Should().Be(f.Pagamentos.Where(p => p.Ativo).Sum(p => p.Valor - p.ValorAnuidade), "o razão e os pagamentos contam o mesmo");
        f.TotalAnuidadePaga.Should().Be(f.Pagamentos.Where(p => p.Ativo).Sum(p => p.ValorAnuidade));
    }

    [Fact]
    public void O_pagamento_da_taxa_vira_um_credito_ligado_ao_pagamento()
    {
        var (_, f) = FichaAprovada();

        var pagamento = f.RegistrarPagamentoTaxa(100m, Hoje);

        var linha = f.Lancamentos.Should().ContainSingle().Which;
        linha.Natureza.Should().Be(NaturezaDoLancamento.PagamentoDaTaxa);
        linha.Lado.Should().Be(LadoDoLancamento.Credito);
        linha.Valor.Should().Be(100m);
        linha.Geracao.Should().Be(0, "dinheiro que entra não pertence a nenhuma geração da cobrança");
        linha.PagamentoId.Should().Be(pagamento.Id);
        f.CobrancaGerada.Should().BeFalse("só pagamentos no razão não é cobrança final gerada");
        f.CobrancaGeradaEm.Should().BeNull();
        ConferirComOsPagamentos(f);
    }

    [Fact]
    public void Taxa_com_anuidade_gera_duas_linhas_e_so_a_taxa_abate_o_valor_final()
    {
        var (_, f) = FichaAprovada();

        var pagamento = f.RegistrarPagamentoTaxa(400m, 300m, Hoje);

        f.Lancamentos.Should().HaveCount(2);
        f.Lancamentos.Single(l => l.Natureza == NaturezaDoLancamento.PagamentoDaTaxa).Valor.Should().Be(100m);
        f.Lancamentos.Single(l => l.Natureza == NaturezaDoLancamento.PagamentoDaAnuidade).Valor.Should().Be(300m);
        f.Lancamentos.Should().OnlyContain(l => l.PagamentoId == pagamento.Id);
        f.TotalPago.Should().Be(100m);
        f.TotalAnuidadePaga.Should().Be(300m);
        ConferirComOsPagamentos(f);
    }

    [Fact]
    public void Pagamento_so_de_anuidade_nao_cria_linha_de_taxa()
    {
        var (_, f) = FichaAprovada();

        f.RegistrarPagamentoTaxa(300m, 300m, Hoje);

        f.Lancamentos.Should().ContainSingle().Which.Natureza.Should().Be(NaturezaDoLancamento.PagamentoDaAnuidade);
        f.TotalPago.Should().Be(0m);
        f.TotalAnuidadePaga.Should().Be(300m);
        ConferirComOsPagamentos(f);
    }

    [Fact]
    public void O_estorno_e_um_debito_que_desfaz_o_credito_e_as_duas_linhas_ficam_no_historico()
    {
        var (_, f) = FichaAprovada();
        var pagamento = f.RegistrarPagamentoTaxa(400m, 300m, Hoje);

        f.EstornarPagamento(pagamento.Id, "pago em duplicidade", "diretoria");

        f.Lancamentos.Should().HaveCount(4);
        f.Lancamentos.Where(l => l.Lado == LadoDoLancamento.Credito).Sum(l => l.Valor).Should().Be(400m, "os créditos originais continuam");
        f.Lancamentos.Where(l => l.Lado == LadoDoLancamento.Debito).Sum(l => l.Valor).Should().Be(400m);
        f.Lancamentos.Should().Contain(l => l.Natureza == NaturezaDoLancamento.EstornoDaTaxa && l.Valor == 100m);
        f.Lancamentos.Should().Contain(l => l.Natureza == NaturezaDoLancamento.EstornoDaAnuidade && l.Valor == 300m);
        f.TotalPago.Should().Be(0m);
        f.TotalAnuidadePaga.Should().Be(0m);
        ConferirComOsPagamentos(f);
    }

    [Fact]
    public void Pagamentos_do_saldo_entram_no_razao_junto_da_cobranca_sem_se_misturar_com_ela()
    {
        var (t, f) = FichaAprovada();
        f.RegistrarPagamentoTaxa(100m, Hoje);
        var r = CalculoDaCobranca.Calcular(t, f, 0, []);
        f.GerarCobranca(r.Total, r.PorCombinacao, r.PorIndicacao, r.Individual);

        var parcial = f.RegistrarPagamentoSaldo(80m, Hoje);

        f.CobrancaGerada.Should().BeTrue();
        f.ValorFinal.Should().Be(300m);
        f.TotalPago.Should().Be(180m, "a taxa de 100 mais 80 do saldo");
        f.Saldo.Should().Be(120m);
        f.Lancamentos.Where(l => l.Geracao > 0).Should().ContainSingle(l => l.Natureza == NaturezaDoLancamento.Categorias);
        f.Lancamentos.Should().Contain(l => l.Natureza == NaturezaDoLancamento.PagamentoDoSaldo && l.PagamentoId == parcial.Id && l.Valor == 80m);
        ConferirComOsPagamentos(f);

        f.EstornarPagamento(parcial.Id, "valor errado", "diretoria");

        f.TotalPago.Should().Be(100m);
        f.Saldo.Should().Be(200m);
        f.Lancamentos.Should().Contain(l => l.Natureza == NaturezaDoLancamento.EstornoDoSaldo && l.Valor == 80m && l.PagamentoId == parcial.Id);
        ConferirComOsPagamentos(f);
    }

    [Fact]
    public void Recalcular_a_cobranca_nao_mexe_nas_linhas_de_pagamento()
    {
        var (t, f) = FichaAprovada();
        f.RegistrarPagamentoTaxa(100m, Hoje);
        var r = CalculoDaCobranca.Calcular(t, f, 0, []);
        f.GerarCobranca(r.Total, r.PorCombinacao, r.PorIndicacao, r.Individual);
        f.RegistrarPagamentoSaldo(50m, Hoje);

        f.GerarCobranca(r.Total, r.PorCombinacao, r.PorIndicacao, 40m);

        f.Lancamentos.Where(l => l.Geracao == 0).Should().HaveCount(2, "a taxa e o pagamento do saldo seguem no razão, sem repetir");
        f.Lancamentos.Where(l => l.Geracao > 0).Select(l => l.Geracao).Distinct().Should().Equal(1, 2);
        f.TotalPago.Should().Be(150m);
        f.ValorDescontoIndividual.Should().Be(40m);
        f.Saldo.Should().Be(110m, "300 de valor final − 40 de desconto − 150 já pagos");
        ConferirComOsPagamentos(f);
    }
}
