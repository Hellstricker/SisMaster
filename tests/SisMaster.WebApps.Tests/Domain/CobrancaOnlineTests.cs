using FluentAssertions;
using SisMaster.Core.DomainObjects;
using SisMaster.WebApps.WebApi.Application.Pagamentos;
using SisMaster.WebApps.WebApi.Application.Services;
using SisMaster.WebApps.WebApi.Domain.Associacao;
using SisMaster.WebApps.WebApi.Domain.Pagamentos;
using SisMaster.WebApps.WebApi.Domain.Participantes;
using Xunit;

namespace SisMaster.WebApps.Tests.Domain;

/// <summary>Cobrança por link de pagamento: regras da validade (a mais curta), da cobrança e do provedor falso.</summary>
public class CobrancaOnlineTests
{
    private static readonly DateTime Agora = new(2027, 1, 10, 12, 0, 0, DateTimeKind.Utc);
    private static readonly DateOnly Hoje = new(2027, 1, 10);

    private static CobrancaOnline Nova(params (Guid, TipoPagamento, decimal)[] itens) =>
        new(Guid.NewGuid(), "Falso", false, itens, 1, FormasDePagamento.Cartao | FormasDePagamento.Pix, "Taxa de inscrição", Hoje.AddDays(7), "u", false, Agora);

    [Theory]
    [InlineData(7, 15, null, "2027-01-17")]                 // validade escolhida
    [InlineData(20, 15, null, "2027-01-25")]                // o provedor limita a 15 dias
    [InlineData(7, 15, "2027-01-12", "2027-01-12")]         // a data limite da taxa é mais curta
    [InlineData(7, 15, "2027-02-28", "2027-01-17")]         // a data limite é mais longa: vale a escolhida
    [InlineData(15, 15, "2027-01-10", "2027-01-10")]        // data limite hoje: o link vale só hoje
    public void Validade_e_a_mais_curta_entre_as_tres(int dias, int maximo, string? limite, string esperado) =>
        CobrancasOnlineServico.ValidadeDoLink(Hoje, dias, maximo, limite is null ? null : DateOnly.Parse(limite))
            .Should().Be(DateOnly.Parse(esperado));

    [Fact]
    public void Soma_os_itens_e_comeca_aguardando_com_a_primeira_consulta_em_5_minutos()
    {
        var c = Nova((Guid.NewGuid(), TipoPagamento.Taxa, 50m), (Guid.NewGuid(), TipoPagamento.Taxa, 50m));
        c.Valor.Should().Be(100m);
        c.Status.Should().Be(StatusDaCobranca.Criada);
        c.ProximaConsultaEm.Should().Be(Agora.AddMinutes(5));
        c.Ativa(Hoje).Should().BeTrue();
        c.Ativa(Hoje.AddDays(8)).Should().BeFalse();
    }

    [Fact]
    public void Nao_aceita_a_mesma_taxa_duas_vezes_nem_cobranca_sem_itens()
    {
        var ficha = Guid.NewGuid();
        var duplicada = () => Nova((ficha, TipoPagamento.Taxa, 50m), (ficha, TipoPagamento.Taxa, 50m));
        duplicada.Should().Throw<DomainException>();
        var vazia = () => Nova();
        vazia.Should().Throw<DomainException>();
    }

    [Fact]
    public void Sem_cartao_o_pagamento_e_a_vista()
    {
        var item = new[] { (Guid.NewGuid(), TipoPagamento.Saldo, 100m) };
        var criar = () => new CobrancaOnline(Guid.NewGuid(), "Falso", false, item, 3, FormasDePagamento.Pix, "Saldo", Hoje, null, false, Agora);
        criar.Should().Throw<DomainException>();
    }

    [Fact]
    public void Link_pago_nao_pode_ser_cancelado_e_cancelado_nao_vira_pago()
    {
        var paga = Nova((Guid.NewGuid(), TipoPagamento.Saldo, 10m));
        paga.MarcarPaga(Agora);
        paga.Invoking(c => c.MarcarCancelada()).Should().Throw<DomainException>();

        var cancelada = Nova((Guid.NewGuid(), TipoPagamento.Saldo, 10m));
        cancelada.MarcarCancelada();
        cancelada.Invoking(c => c.MarcarPaga(Agora)).Should().Throw<DomainException>();
    }

    [Fact]
    public void Expirar_so_vale_para_link_aguardando()
    {
        var paga = Nova((Guid.NewGuid(), TipoPagamento.Saldo, 10m));
        paga.MarcarPaga(Agora);
        paga.MarcarExpirada();
        paga.Status.Should().Be(StatusDaCobranca.Paga);
    }

    [Theory]
    [InlineData("PAID", StatusDaCobranca.Paga)]
    [InlineData("paid", StatusDaCobranca.Paga)]
    [InlineData("CANCELED", StatusDaCobranca.Cancelada)]
    [InlineData("REJECTED", StatusDaCobranca.Rejeitada)]
    [InlineData("REVERSED", StatusDaCobranca.Estornada)]
    [InlineData("CREATED", StatusDaCobranca.Criada)]
    [InlineData("algo-novo", StatusDaCobranca.Criada)]
    [InlineData(null, StatusDaCobranca.Criada)]
    public void Rede_traduz_os_status(string? status, StatusDaCobranca esperado) =>
        ProvedorRede.Traduzir(status).Should().Be(esperado);

    [Fact]
    public async Task Provedor_falso_cria_consulta_paga_e_cancela()
    {
        var p = new ProvedorFalso();
        var link = await p.CriarLinkAsync(new PedidoDeLink(50m, Hoje, 1, FormasDePagamento.Pix, "x", null, "u"), default);
        (await p.ConsultarAsync(link.IdExterno, default)).Status.Should().Be(StatusDaCobranca.Criada);

        ProvedorFalso.Pagar(link.IdExterno);
        var s = await p.ConsultarAsync(link.IdExterno, default);
        s.Status.Should().Be(StatusDaCobranca.Paga);
        s.PagaEmUtc.Should().NotBeNull();
        await p.Invoking(x => x.CancelarAsync(link.IdExterno, default)).Should().ThrowAsync<ProvedorDePagamentoException>();
    }

    [Fact]
    public void Temporada_nao_aceita_data_limite_no_passado_mas_mantem_a_ja_gravada()
    {
        var t = new Temporada(Guid.NewGuid(), Guid.NewGuid(), new DateOnly(2027, 12, 31), new DateTime(2027, 1, 1), new DateTime(2027, 2, 1));
        t.DefinirDataLimiteDaTaxa(Hoje.AddDays(5), Hoje);
        t.Invoking(x => x.DefinirDataLimiteDaTaxa(Hoje.AddDays(-1), Hoje)).Should().Throw<DomainException>();
        t.DefinirDataLimiteDaTaxa(null, Hoje);
        t.DataLimiteDaTaxa.Should().BeNull();
    }

    [Fact]
    public void Associacao_valida_os_limites_do_pagamento_online()
    {
        var a = new Associacao("Associação Teste", "AT", "BA");
        a.Invoking(x => x.DefinirPagamentoOnline(true, 13, 7, true, true, true, true)).Should().Throw<DomainException>();
        a.Invoking(x => x.DefinirPagamentoOnline(true, 12, 16, true, true, true, true)).Should().Throw<DomainException>();
        a.Invoking(x => x.DefinirPagamentoOnline(true, 12, 7, true, true, false, false)).Should().Throw<DomainException>();
        a.DefinirPagamentoOnline(true, 6, 3, false, false, true, false);
        a.PagamentoOnlineHabilitado.Should().BeTrue();
        a.PagamentoOnlineMaximoDeParcelas.Should().Be(6);
    }
}
