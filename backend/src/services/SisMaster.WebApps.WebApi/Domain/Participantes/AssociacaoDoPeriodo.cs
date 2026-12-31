using SisMaster.Core.DomainObjects;

namespace SisMaster.WebApps.WebApi.Domain.Participantes;

public enum StatusDaAssociacao
{
    Pendente,
    AguardandoPagamento,
    Efetivada,
    Recusada
}

public enum OrigemDaAssociacao
{
    /// <summary>A pessoa pediu só a associação (sem campeonato).</summary>
    PedidoDireto,

    /// <summary>A associação nasceu da inscrição em campeonato para associados.</summary>
    Inscricao
}

/// <summary>Pagamento da anuidade de uma associação sem ficha (pedido direto). A anuidade de quem se inscreve em campeonato continua no pagamento da ficha.</summary>
public class PagamentoDaAssociacao : Entity
{
    public Guid AssociacaoDoPeriodoId { get; private set; }
    public decimal Valor { get; private set; }
    public DateOnly Data { get; private set; }
    public DateTime RegistradoEm { get; private set; }
    public DateTime? EstornadoEm { get; private set; }
    public string? MotivoEstorno { get; private set; }
    /// <summary>O link de pagamento online que originou o pagamento (nulo quando a diretoria registrou à mão). Faz a baixa ser idempotente.</summary>
    public Guid? CobrancaOnlineId { get; private set; }
    public bool Ativo => EstornadoEm is null;

    protected PagamentoDaAssociacao() { }

    internal PagamentoDaAssociacao(Guid associacaoId, decimal valor, DateOnly data, Guid? cobrancaOnlineId = null)
    {
        AssociacaoDoPeriodoId = associacaoId;
        CobrancaOnlineId = cobrancaOnlineId;
        Valor = Math.Round(valor, 2, MidpointRounding.AwayFromZero);
        Data = data;
        RegistradoEm = Relogio.UtcAgora;
    }

    internal void Estornar(string motivo)
    {
        EstornadoEm = Relogio.UtcAgora;
        MotivoEstorno = motivo.Trim();
    }
}

/// <summary>
/// A associação de uma pessoa em um período (uma por pessoa e período): o cadastro central da opção "associação do período".
/// Quando a pessoa se inscreve em campeonato de associados, o registro é uma cópia mantida em dia a partir das fichas (ver <c>SincronizacaoDeVinculos</c>).
/// No pedido direto (<see cref="Direta"/>), sem campeonato e sem ficha, o registro é a fonte: a gestão aprova, recusa e registra o pagamento aqui.
/// </summary>
public class AssociacaoDoPeriodo : Entity
{
    private readonly List<PagamentoDaAssociacao> _pagamentos = [];

    public Guid PessoaId { get; private set; }
    public Guid PeriodoId { get; private set; }
    public StatusDaAssociacao Status { get; private set; }
    public OrigemDaAssociacao Origem { get; private set; }

    /// <summary>Verdadeiro no pedido direto (sem ficha): o registro não é refeito a partir das fichas, é ele quem manda.</summary>
    public bool Direta { get; private set; }

    /// <summary>Desde quando é associada: o primeiro pagamento de taxa, ou o dia em que se efetivou. Vazio enquanto não efetivada.</summary>
    public DateOnly? Desde { get; private set; }

    public string? MotivoRecusa { get; private set; }
    public DateTime CriadaEm { get; private set; }
    public IReadOnlyCollection<PagamentoDaAssociacao> Pagamentos => _pagamentos;

    protected AssociacaoDoPeriodo() { }

    /// <summary>Cópia derivada das fichas.</summary>
    public AssociacaoDoPeriodo(Guid pessoaId, Guid periodoId, StatusDaAssociacao status, OrigemDaAssociacao origem, DateOnly? desde, string? motivoRecusa)
    {
        PessoaId = pessoaId;
        PeriodoId = periodoId;
        CriadaEm = Relogio.UtcAgora;
        Atualizar(status, origem, desde, motivoRecusa);
    }

    /// <summary>Pedido direto, sem campeonato: nasce pendente.</summary>
    public static AssociacaoDoPeriodo NovoPedidoDireto(Guid pessoaId, Guid periodoId) =>
        new(pessoaId, periodoId, StatusDaAssociacao.Pendente, OrigemDaAssociacao.PedidoDireto, null, null) { Direta = true };

    /// <summary>Devolve verdadeiro se algo mudou. Só vale para a cópia derivada das fichas.</summary>
    public bool Atualizar(StatusDaAssociacao status, OrigemDaAssociacao origem, DateOnly? desde, string? motivoRecusa)
    {
        var motivo = status == StatusDaAssociacao.Recusada ? motivoRecusa : null;
        var data = status == StatusDaAssociacao.Efetivada ? Desde ?? desde : null;
        if (Status == status && Origem == origem && Desde == data && MotivoRecusa == motivo && CriadaEm != default) return false;
        Status = status;
        Origem = origem;
        Desde = data;
        MotivoRecusa = motivo;
        return true;
    }

    /// <summary>A pessoa se efetivou por uma ficha (inscrição em campeonato) enquanto o pedido direto ainda não: a ficha passa a mandar.</summary>
    internal void PassarAContarComAsFichas() => Direta = false;

    /// <summary>Conversão da ficha "só associação" antiga: o registro passa a mandar sozinho (pedido direto), mantendo situação e data.</summary>
    internal void ConverterEmPedidoDireto() { Direta = true; Origem = OrigemDaAssociacao.PedidoDireto; }

    /// <summary>Leva para o registro um pagamento de anuidade que estava na ficha antiga; não muda a situação (ela já veio da ficha).</summary>
    internal PagamentoDaAssociacao AdicionarPagamentoConvertido(decimal valor, DateOnly data)
    {
        var pagamento = new PagamentoDaAssociacao(Id, valor, data);
        _pagamentos.Add(pagamento);
        return pagamento;
    }

    /// <summary>União de cadastros: o pedido direto passa para a pessoa principal.</summary>
    public void ReatribuirPara(Guid pessoaId) => PessoaId = pessoaId;

    public decimal TotalPago => _pagamentos.Where(p => p.Ativo).Sum(p => p.Valor);

    private void ExigirDireta()
    {
        if (!Direta) throw new DomainException("Esta associação vem de uma inscrição em campeonato: a aprovação e o pagamento são feitos na ficha da inscrição");
    }

    /// <summary>Aprova o pedido: aguarda o pagamento da anuidade, ou já efetiva quando não há anuidade a cobrar.</summary>
    public void Aprovar(decimal anuidade)
    {
        ExigirDireta();
        if (Status != StatusDaAssociacao.Pendente) throw new DomainException("Só é possível aprovar uma associação pendente");
        if (anuidade > 0m) Status = StatusDaAssociacao.AguardandoPagamento;
        else Efetivar(DateOnly.FromDateTime(Relogio.UtcAgora));
    }

    public void Recusar(string motivo)
    {
        ExigirDireta();
        if (Status != StatusDaAssociacao.Pendente) throw new DomainException("Só é possível recusar uma associação pendente");
        Validacoes.ValidarSeVazio(motivo, "Informe o motivo da recusa");
        MotivoRecusa = motivo.Trim();
        Status = StatusDaAssociacao.Recusada;
    }

    public void Reabrir()
    {
        ExigirDireta();
        if (Status != StatusDaAssociacao.Recusada) throw new DomainException("Só é possível reabrir uma associação recusada");
        MotivoRecusa = null;
        Status = StatusDaAssociacao.Pendente;
    }

    public void DesfazerAprovacao()
    {
        ExigirDireta();
        if (Status != StatusDaAssociacao.AguardandoPagamento) throw new DomainException("Só é possível desfazer a aprovação de uma associação que aguarda pagamento");
        Status = StatusDaAssociacao.Pendente;
    }

    /// <summary>Registra o pagamento da anuidade; a pessoa fica associada.</summary>
    public PagamentoDaAssociacao RegistrarPagamento(decimal valor, DateOnly data, Guid? cobrancaOnlineId = null)
    {
        ExigirDireta();
        if (Status != StatusDaAssociacao.AguardandoPagamento) throw new DomainException("A diretoria precisa aprovar o pedido antes de registrar o pagamento");
        if (valor <= 0m) throw new DomainException("Informe o valor pago");
        var pagamento = new PagamentoDaAssociacao(Id, valor, data, cobrancaOnlineId);
        _pagamentos.Add(pagamento);
        Efetivar(data);
        return pagamento;
    }

    /// <summary>Estorna o pagamento; sem nenhum pagamento ativo, a associação volta a aguardar o pagamento.</summary>
    public void EstornarPagamento(Guid pagamentoId, string motivo)
    {
        ExigirDireta();
        var pagamento = _pagamentos.FirstOrDefault(p => p.Id == pagamentoId && p.Ativo) ?? throw new DomainException("Pagamento não encontrado ou já estornado");
        Validacoes.ValidarSeVazio(motivo, "Informe o motivo do estorno");
        pagamento.Estornar(motivo);
        if (!_pagamentos.Any(p => p.Ativo))
        {
            Status = StatusDaAssociacao.AguardandoPagamento;
            Desde = null;
        }
    }

    private void Efetivar(DateOnly desde)
    {
        Status = StatusDaAssociacao.Efetivada;
        Desde ??= desde;
    }
}
