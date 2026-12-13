using FluentAssertions;
using SisMaster.Core.DomainObjects;
using SisMaster.WebApps.WebApi.Application.Services;
using SisMaster.WebApps.WebApi.Domain.Associacao;
using SisMaster.WebApps.WebApi.Domain.Participantes;
using Xunit;

namespace SisMaster.WebApps.Tests.Domain;

/// <summary>
/// Cenários financeiros de uma ficha do começo ao fim: o que se cobra, os descontos, o que foi pago, estornos, anuidade, pago a mais, recálculo e
/// fechamento de contas. Cada teste conta uma história e confere o valor em cada passo; é a rede de segurança de qualquer mudança no razão.
/// </summary>
public class RazaoDaFichaCenariosTests
{
    private static readonly DateOnly Hoje = new(2027, 1, 20);
    private static readonly Guid AssociacaoId = Guid.NewGuid();

    /// <summary>Temporada com duas categorias (R$ 300 e R$ 200) e taxa de inscrição de R$ 100.</summary>
    private sealed class Cenario
    {
        public Temporada Temporada { get; }
        public TemporadaCategoria M40 { get; }
        public TemporadaCategoria M55 { get; }

        public Cenario(decimal valorM40 = 300m, decimal valorM55 = 200m)
        {
            Temporada = new Temporada(Guid.NewGuid(), Guid.NewGuid(), new DateOnly(2027, 12, 31), new DateTime(2027, 1, 1), new DateTime(2027, 2, 1));
            Temporada.DefinirTaxaInscricao(100m);
            M40 = Temporada.AdicionarCategoria(new Categoria(AssociacaoId, "M40+", 40));
            M55 = Temporada.AdicionarCategoria(new Categoria(AssociacaoId, "M55+", 55));
            M40.DefinirValor(valorM40);
            M55.DefinirValor(valorM55);
        }

        /// <summary>Ficha com pedidos nas duas categorias, aprovados, e a taxa de R$ 100 paga (os pedidos ficam efetivados).</summary>
        public Inscricao FichaComTaxaPaga(params TemporadaCategoria[] categorias)
        {
            var f = FichaAprovada(categorias);
            f.RegistrarPagamentoTaxa(100m, Hoje);
            return f;
        }

        public Inscricao FichaAprovada(params TemporadaCategoria[] categorias)
        {
            var f = new Inscricao(Guid.NewGuid(), Temporada.Id, 180, 80, "Ala", false, null, true);
            foreach (var tc in categorias.Length == 0 ? new[] { M40, M55 } : categorias)
            {
                var pedido = f.AdicionarCategoria(tc.Id);
                f.AprovarCategoria(pedido.Id, null, foraDoEsperado: false);
            }
            return f;
        }

        /// <summary>Gera a cobrança final como a diretoria faz: a conta única de <see cref="CalculoDaCobranca"/> e o razão da ficha.</summary>
        public CalculoDaCobranca.Resultado Cobrar(Inscricao ficha, int indicacoes = 0, params DescontoIndividual[] individuais)
        {
            var r = CalculoDaCobranca.Calcular(Temporada, ficha, indicacoes, individuais);
            ficha.GerarCobranca(r.Total, r.PorCombinacao, r.PorIndicacao, r.Individual);
            return r;
        }
    }

    // ---- 1. Pagamento parcial

    [Fact]
    public void Pagamento_parcial_abate_o_saldo_passo_a_passo_ate_quitar()
    {
        var c = new Cenario();
        var ficha = c.FichaComTaxaPaga();
        c.Cobrar(ficha);

        ficha.ValorTotal.Should().Be(500m);
        ficha.ValorFinal.Should().Be(500m);
        ficha.TotalPago.Should().Be(100m, "a taxa já foi paga e abate o valor final");
        ficha.Saldo.Should().Be(400m);

        ficha.RegistrarPagamentoSaldo(150m, Hoje);
        ficha.TotalPago.Should().Be(250m);
        ficha.Saldo.Should().Be(250m);

        var passou = () => ficha.RegistrarPagamentoSaldo(250.01m, Hoje);
        passou.Should().Throw<DomainException>().WithMessage("*maior que o saldo*");
        ficha.Saldo.Should().Be(250m, "pagamento recusado não muda nada");

        ficha.RegistrarPagamentoSaldo(250m, Hoje);
        ficha.Saldo.Should().Be(0m);
        ficha.Pagamentos.Should().HaveCount(3);
    }

    [Fact]
    public void Saldo_so_pode_ser_pago_depois_de_gerada_a_cobranca()
    {
        var ficha = new Cenario().FichaComTaxaPaga();

        ficha.CobrancaGerada.Should().BeFalse();
        ficha.Saldo.Should().BeNull();
        var pagar = () => ficha.RegistrarPagamentoSaldo(50m, Hoje);
        pagar.Should().Throw<DomainException>().WithMessage("*cobrança final ainda não foi gerada*");
    }

    [Fact]
    public void Pagamento_de_valor_zero_ou_negativo_e_recusado()
    {
        var c = new Cenario();
        var ficha = c.FichaComTaxaPaga();
        c.Cobrar(ficha);

        var zero = () => ficha.RegistrarPagamentoSaldo(0m, Hoje);
        zero.Should().Throw<DomainException>();
        var negativo = () => ficha.RegistrarPagamentoSaldo(-10m, Hoje);
        negativo.Should().Throw<DomainException>();
        ficha.Pagamentos.Should().HaveCount(1);
    }

    // ---- 2. Estorno

    [Fact]
    public void Estornar_um_pagamento_de_saldo_devolve_o_valor_ao_saldo_e_mantem_o_historico()
    {
        var c = new Cenario();
        var ficha = c.FichaComTaxaPaga();
        c.Cobrar(ficha);
        var saldo = ficha.RegistrarPagamentoSaldo(150m, Hoje);
        ficha.Saldo.Should().Be(250m);

        ficha.EstornarPagamento(saldo.Id, "pago duas vezes", "gestao");

        ficha.Saldo.Should().Be(400m);
        ficha.TotalPago.Should().Be(100m);
        ficha.Pagamentos.Should().HaveCount(2, "o estorno não apaga: fica no histórico");
        var estornado = ficha.Pagamentos.Single(p => p.Id == saldo.Id);
        estornado.Ativo.Should().BeFalse();
        estornado.MotivoEstorno.Should().Be("pago duas vezes");
        estornado.EstornadoPor.Should().Be("gestao");
    }

    [Fact]
    public void Estorno_exige_motivo_e_nao_se_repete()
    {
        var c = new Cenario();
        var ficha = c.FichaComTaxaPaga();
        c.Cobrar(ficha);
        var saldo = ficha.RegistrarPagamentoSaldo(50m, Hoje);

        var semMotivo = () => ficha.EstornarPagamento(saldo.Id, " ", null);
        semMotivo.Should().Throw<DomainException>();
        ficha.EstornarPagamento(saldo.Id, "erro", null);
        var denovo = () => ficha.EstornarPagamento(saldo.Id, "erro de novo", null);
        denovo.Should().Throw<DomainException>().WithMessage("*já foi estornado*");
        var inexistente = () => ficha.EstornarPagamento(Guid.NewGuid(), "x", null);
        inexistente.Should().Throw<DomainException>().WithMessage("*não encontrado*");
    }

    [Fact]
    public void Estornar_a_taxa_devolve_os_pedidos_efetivados_para_aguardando_pagamento()
    {
        var c = new Cenario();
        var ficha = c.FichaAprovada();
        var taxa = ficha.RegistrarPagamentoTaxa(100m, Hoje);
        ficha.TaxaPaga.Should().BeTrue();
        ficha.Categorias.Should().OnlyContain(x => x.Status == StatusInscricaoCategoria.Efetivada);

        ficha.EstornarPagamento(taxa.Id, "cheque devolvido", null);

        ficha.TaxaPaga.Should().BeFalse();
        ficha.TotalPago.Should().Be(0m);
        ficha.Categorias.Should().OnlyContain(x => x.Status == StatusInscricaoCategoria.AguardandoPagamento);
        // e a taxa pode ser paga de novo
        ficha.RegistrarPagamentoTaxa(100m, Hoje);
        ficha.Categorias.Should().OnlyContain(x => x.Status == StatusInscricaoCategoria.Efetivada);
    }

    [Fact]
    public void A_taxa_so_pode_ser_paga_uma_vez_enquanto_estiver_ativa()
    {
        var ficha = new Cenario().FichaComTaxaPaga();

        var denovo = () => ficha.RegistrarPagamentoTaxa(100m, Hoje);
        denovo.Should().Throw<DomainException>().WithMessage("*já foi paga*");
    }

    // ---- 3. Anuidade

    [Fact]
    public void A_anuidade_vai_junto_com_a_taxa_mas_nao_abate_o_valor_final()
    {
        var c = new Cenario();
        var ficha = c.FichaAprovada();
        ficha.RegistrarPagamentoTaxa(400m, 300m, Hoje);   // R$ 100 da taxa do torneio + R$ 300 de anuidade do período
        c.Cobrar(ficha);

        ficha.TotalPago.Should().Be(100m, "só a parte do torneio conta como pago da ficha");
        ficha.TotalAnuidadePaga.Should().Be(300m);
        ficha.ValorFinal.Should().Be(500m);
        ficha.Saldo.Should().Be(400m, "a anuidade não abate o valor final");
    }

    [Fact]
    public void A_anuidade_nao_pode_ser_maior_que_o_pagamento()
    {
        var ficha = new Cenario().FichaAprovada();

        var absurdo = () => ficha.RegistrarPagamentoTaxa(100m, 150m, Hoje);
        absurdo.Should().Throw<DomainException>().WithMessage("*anuidade não pode ser maior*");
        ficha.Pagamentos.Should().BeEmpty();
    }

    [Fact]
    public void Estornar_o_pagamento_com_anuidade_tira_tambem_a_anuidade_paga()
    {
        var c = new Cenario();
        var ficha = c.FichaAprovada();
        var pagamento = ficha.RegistrarPagamentoTaxa(400m, 300m, Hoje);
        ficha.TotalAnuidadePaga.Should().Be(300m);

        ficha.EstornarPagamento(pagamento.Id, "lançado por engano", null);

        ficha.TotalAnuidadePaga.Should().Be(0m);
        ficha.TotalPago.Should().Be(0m);
    }

    // ---- 4. Pago a mais

    [Fact]
    public void Quando_a_cobranca_final_fica_abaixo_do_que_ja_foi_pago_o_saldo_fica_negativo()
    {
        var c = new Cenario(valorM40: 80m);
        var ficha = c.FichaComTaxaPaga(c.M40);
        c.Cobrar(ficha);

        ficha.ValorFinal.Should().Be(80m);
        ficha.Saldo.Should().Be(-20m, "a pessoa pagou R$ 20 a mais do que a cobrança final");
        var pagarMais = () => ficha.RegistrarPagamentoSaldo(1m, Hoje);
        pagarMais.Should().Throw<DomainException>("não se paga mais nada quando já está pago");
    }

    [Fact]
    public void O_valor_recebido_a_mais_pelo_provedor_fica_em_aberto_ate_ser_resolvido_e_nao_conta_como_pago()
    {
        var ficha = new Cenario().FichaAprovada();
        var pagamento = ficha.RegistrarPagamentoTaxa(100m, Hoje);
        pagamento.ExcedenteEmAberto.Should().BeFalse();

        pagamento.RegistrarExcedente(33.335m);

        pagamento.ExcedenteRecebido.Should().Be(33.34m, "arredonda para centavos");
        pagamento.ExcedenteEmAberto.Should().BeTrue();
        ficha.TotalPago.Should().Be(100m, "o excedente não é pagamento da ficha");

        var semNota = () => ficha.ResolverExcedente(pagamento.Id, " ");
        semNota.Should().Throw<DomainException>();
        ficha.ResolverExcedente(pagamento.Id, "devolvido por Pix");
        pagamento.ExcedenteEmAberto.Should().BeFalse();
        pagamento.ExcedenteNota.Should().Be("devolvido por Pix");
        var denovo = () => ficha.ResolverExcedente(pagamento.Id, "de novo");
        denovo.Should().Throw<DomainException>().WithMessage("*já foi marcado como resolvido*");
    }

    [Fact]
    public void Pagamento_sem_excedente_nao_pode_ter_excedente_resolvido_e_valor_zero_e_ignorado()
    {
        var ficha = new Cenario().FichaAprovada();
        var pagamento = ficha.RegistrarPagamentoTaxa(100m, Hoje);

        pagamento.RegistrarExcedente(0m);
        pagamento.ExcedenteRecebido.Should().Be(0m);
        var resolver = () => ficha.ResolverExcedente(pagamento.Id, "nada a resolver");
        resolver.Should().Throw<DomainException>().WithMessage("*não tem valor pago a mais*");
    }

    [Fact]
    public void Excedente_de_pagamento_estornado_deixa_de_estar_em_aberto()
    {
        var ficha = new Cenario().FichaAprovada();
        var pagamento = ficha.RegistrarPagamentoTaxa(100m, Hoje);
        pagamento.RegistrarExcedente(20m);
        pagamento.ExcedenteEmAberto.Should().BeTrue();

        ficha.EstornarPagamento(pagamento.Id, "cobrança em duplicidade", null);

        pagamento.ExcedenteEmAberto.Should().BeFalse("o pagamento inteiro foi estornado");
    }

    // ---- 5. Descontos

    [Fact]
    public void Descontos_de_combinacao_indicacao_e_individual_somam_sobre_a_base_cada_um_no_seu_lancamento()
    {
        var c = new Cenario();
        c.Temporada.DefinirDesconto([c.M40.Id, c.M55.Id], TipoDesconto.Percentual, 10);   // 10% de 500 = 50
        c.Temporada.ConfigurarIndicacao(10m, 30m);                                       // 2 indicações = 20% da base
        var ficha = c.FichaComTaxaPaga();
        var individual = new DescontoIndividual(ficha.Id, null, "ABABAS CAMP", TipoDesconto.Valor, 25m, null, null);

        var r = c.Cobrar(ficha, indicacoes: 2, individual);

        r.Total.Should().Be(500m);
        r.PorCombinacao.Should().Be(50m);
        r.PorIndicacao.Should().Be(90m, "20% da base de 450, que já descontou a combinação");
        r.Individual.Should().Be(25m);
        ficha.ValorDesconto.Should().Be(165m);
        ficha.ValorFinal.Should().Be(335m);
        ficha.Saldo.Should().Be(235m, "335 menos a taxa de 100 já paga");

        // cada desconto é um crédito com a sua natureza, e as categorias são o débito
        ficha.Lancamentos.Where(l => l.Lado == LadoDoLancamento.Debito).Sum(l => l.Valor).Should().Be(500m);
        ficha.Lancamentos.Single(l => l.Natureza == NaturezaDoLancamento.DescontoPorCombinacao).Valor.Should().Be(50m);
        ficha.Lancamentos.Single(l => l.Natureza == NaturezaDoLancamento.DescontoPorIndicacao).Valor.Should().Be(90m);
        ficha.Lancamentos.Single(l => l.Natureza == NaturezaDoLancamento.DescontoIndividual).Valor.Should().Be(25m);
    }

    [Fact]
    public void O_desconto_nunca_passa_do_total_e_o_valor_final_nao_fica_negativo()
    {
        var c = new Cenario();
        var ficha = c.FichaComTaxaPaga();
        var tudo = new DescontoIndividual(ficha.Id, null, "Bolsa integral", TipoDesconto.Valor, 5000m, null, null);

        var r = c.Cobrar(ficha, 0, tudo);

        r.Individual.Should().Be(500m, "limitado à base");
        ficha.ValorDesconto.Should().Be(500m);
        ficha.ValorFinal.Should().Be(0m);
    }

    [Fact]
    public void Sem_desconto_configurado_so_existe_o_debito_das_categorias()
    {
        var c = new Cenario();
        var ficha = c.FichaComTaxaPaga();

        c.Cobrar(ficha);

        ficha.Lancamentos.Where(l => l.Geracao > 0).Should().ContainSingle().Which.Natureza.Should().Be(NaturezaDoLancamento.Categorias);
        ficha.ValorDesconto.Should().Be(0m);
    }

    [Fact]
    public void Desconto_individual_percentual_respeita_o_teto()
    {
        var c = new Cenario();
        var ficha = c.FichaComTaxaPaga();
        var d = new DescontoIndividual(ficha.Id, null, "Sócio", TipoDesconto.Percentual, 50m, 120m, null);   // 50% de 500 = 250, teto 120

        var r = c.Cobrar(ficha, 0, d);

        r.Individual.Should().Be(120m);
        ficha.ValorFinal.Should().Be(380m);
    }

    // ---- 6. Recalcular a cobrança

    [Fact]
    public void Recalcular_cria_outra_geracao_e_so_a_ultima_vale_sem_perder_o_historico_nem_os_pagamentos()
    {
        var c = new Cenario();
        var ficha = c.FichaComTaxaPaga();
        c.Cobrar(ficha);
        ficha.RegistrarPagamentoSaldo(150m, Hoje);
        ficha.Saldo.Should().Be(250m);

        // a pessoa saiu de uma categoria e ganhou um desconto: nova cobrança de R$ 300 com R$ 30 de desconto
        ficha.GerarCobranca(300m, 30m);

        ficha.ValorTotal.Should().Be(300m);
        ficha.ValorDesconto.Should().Be(30m);
        ficha.ValorFinal.Should().Be(270m);
        ficha.TotalPago.Should().Be(250m, "o que já foi pago continua");
        ficha.Saldo.Should().Be(20m);
        ficha.Lancamentos.Where(l => l.Geracao > 0).Select(l => l.Geracao).Distinct().Should().Equal(1, 2);
        ficha.Lancamentos.Where(l => l.Geracao == 1).Sum(l => l.Valor).Should().Be(500m, "a geração antiga fica intacta no histórico");
        ficha.Lancamentos.Where(l => l.Geracao > 0).Should().HaveCount(3);
    }

    [Fact]
    public void Recalcular_com_pagamento_acima_do_novo_valor_deixa_a_pessoa_com_credito()
    {
        var c = new Cenario();
        var ficha = c.FichaComTaxaPaga();
        c.Cobrar(ficha);
        ficha.RegistrarPagamentoSaldo(400m, Hoje);
        ficha.Saldo.Should().Be(0m);

        ficha.GerarCobranca(200m, 0m);

        ficha.Saldo.Should().Be(-300m, "pagou 500 e a cobrança agora é 200");
    }

    [Fact]
    public void Cobranca_com_valores_negativos_e_recusada_sem_gravar_nada()
    {
        var ficha = new Cenario().FichaComTaxaPaga();

        ((Action)(() => ficha.GerarCobranca(-1m, 0m))).Should().Throw<DomainException>();
        ((Action)(() => ficha.GerarCobranca(100m, -1m))).Should().Throw<DomainException>();
        ((Action)(() => ficha.GerarCobranca(100m, 0m, -5m))).Should().Throw<DomainException>();
        ((Action)(() => ficha.GerarCobranca(100m, 0m, 0m, -5m))).Should().Throw<DomainException>();
        ficha.Lancamentos.Where(l => l.Geracao > 0).Should().BeEmpty();
        ficha.CobrancaGerada.Should().BeFalse();
    }

    // ---- 7. Aprovação e recusa

    [Fact]
    public void So_entram_na_cobranca_os_pedidos_que_nao_foram_recusados()
    {
        var c = new Cenario();
        var ficha = new Inscricao(Guid.NewGuid(), c.Temporada.Id, 180, 80, "Ala", false, null, true);
        var p40 = ficha.AdicionarCategoria(c.M40.Id);
        var p55 = ficha.AdicionarCategoria(c.M55.Id);
        ficha.AprovarCategoria(p40.Id, null, foraDoEsperado: false);

        // o pedido de M55+ foi recusado: a cobrança só vê M40+
        p55.Recusar("fora da faixa de idade");
        var r = c.Cobrar(ficha);

        r.Total.Should().Be(300m);
        ficha.CategoriasCobradas.Should().ContainSingle().Which.TemporadaCategoriaId.Should().Be(c.M40.Id);
    }

    [Fact]
    public void Categoria_sem_valor_impede_gerar_a_cobranca()
    {
        var c = new Cenario();
        c.M55.DefinirValor(null);
        var ficha = c.FichaComTaxaPaga();

        var gerar = () => CalculoDaCobranca.Calcular(c.Temporada, ficha, 0, []);

        gerar.Should().Throw<DomainException>().WithMessage("*M55+*");
    }

    [Fact]
    public void Pedido_pendente_ou_com_aprovacao_desfeita_continua_na_cobranca_e_so_o_recusado_sai()
    {
        var c = new Cenario();
        var ficha = new Inscricao(Guid.NewGuid(), c.Temporada.Id, 180, 80, "Ala", false, null, true);
        var p40 = ficha.AdicionarCategoria(c.M40.Id);
        var p55 = ficha.AdicionarCategoria(c.M55.Id);
        ficha.AprovarCategoria(p40.Id, null, foraDoEsperado: false);
        ficha.AprovarCategoria(p55.Id, null, foraDoEsperado: false);
        CalculoDaCobranca.Calcular(c.Temporada, ficha, 0, []).Total.Should().Be(500m);

        // aprovação desfeita: o pedido volta a pendente e a diretoria ainda não decidiu; ele segue na conta
        ficha.DesfazerAprovacao(p55.Id);
        p55.Status.Should().Be(StatusInscricaoCategoria.Pendente);
        CalculoDaCobranca.Calcular(c.Temporada, ficha, 0, []).Total.Should().Be(500m);

        // recusado de vez: sai da conta
        p55.Recusar("fora da faixa de idade");
        CalculoDaCobranca.Calcular(c.Temporada, ficha, 0, []).Total.Should().Be(300m);
    }

    // ---- 8. Fechamento de contas do período

    [Fact]
    public void Fechar_as_contas_trava_o_periodo_e_so_a_reabertura_libera()
    {
        var periodo = PeriodoDaAssociacao.DoAno(AssociacaoId, 2027, 300m);
        periodo.ContasFechadas.Should().BeFalse();
        periodo.ExigirContasAbertas();

        periodo.FecharContas(new DateTime(2027, 12, 31, 12, 0, 0, DateTimeKind.Utc), "gestao");

        periodo.ContasFechadas.Should().BeTrue();
        periodo.ContasFechadasPor.Should().Be("gestao");
        ((Action)periodo.ExigirContasAbertas).Should().Throw<DomainException>().WithMessage("*fechadas*");
        ((Action)(() => periodo.FecharContas(DateTime.UtcNow, "outra"))).Should().Throw<DomainException>().WithMessage("*já estão fechadas*");

        periodo.ReabrirContas();
        periodo.ContasFechadas.Should().BeFalse();
        periodo.ExigirContasAbertas();
        ((Action)periodo.ReabrirContas).Should().Throw<DomainException>().WithMessage("*não estão fechadas*");
    }
}
