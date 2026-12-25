using SisMaster.WebApps.WebApi.Domain;
using Microsoft.AspNetCore.Authorization;
using SisMaster.WebApi.Core.Autorizacao;
using SisMaster.WebApps.WebApi.Seguranca;
using Microsoft.AspNetCore.Mvc;
using SisMaster.Core.Communications;
using SisMaster.Core.DomainObjects;
using SisMaster.WebApps.WebApi.Application.Commands;
using SisMaster.WebApps.WebApi.Application.Importacao;
using SisMaster.WebApps.WebApi.Application.Queries;
using SisMaster.WebApps.WebApi.Application.Services;
using SisMaster.WebApps.WebApi.Domain.Excecoes;
using SisMaster.WebApps.WebApi.Domain.Associacao;
using SisMaster.WebApps.WebApi.Domain.Participantes;
using SisMaster.WebApi.Core.Controllers;

namespace SisMaster.WebApps.WebApi.Controllers;

[Route("api")]
[Authorize(Policy = Politicas.Gestao)]
public class InscricoesController : MainController
{
    private readonly IMediatorHandler _mediator;
    private readonly IInscricaoRepository _repository;
    private readonly ITemporadaRepository _temporadaRepository;
    private readonly ExportacaoDeInscricoesQuery _exportacao;
    private readonly ImportacaoDeInscricoes _importacao;
    private readonly UniaoDeCadastros _uniao;
    private readonly IPessoaRepository _pessoas;
    private readonly Domain.Auditoria.IAuditoria _auditoria;
    private readonly IDescontoIndividualRepository _descontos;
    private readonly ComprovantesServico _comprovantes;
    private readonly DevidoDaFichaServico _devido;
    private readonly PeriodosServico _periodos;
    private readonly ConsentimentosServico _consentimentos;
    private readonly CobrancaDaFichaServico _cobrancaDaFicha;
    private readonly CobrancasOnlineServico _cobrancasOnline;

    public InscricoesController(IMediatorHandler mediator, IInscricaoRepository repository, ITemporadaRepository temporadaRepository,
        ExportacaoDeInscricoesQuery exportacao, ImportacaoDeInscricoes importacao, UniaoDeCadastros uniao,
        IPessoaRepository pessoas, Domain.Auditoria.IAuditoria auditoria, IDescontoIndividualRepository descontos, ComprovantesServico comprovantes, DevidoDaFichaServico devido, PeriodosServico periodos, ConsentimentosServico consentimentos, CobrancaDaFichaServico cobrancaDaFicha, CobrancasOnlineServico cobrancasOnline)
    {
        _cobrancasOnline = cobrancasOnline;
        _cobrancaDaFicha = cobrancaDaFicha;
        _consentimentos = consentimentos;
        _periodos = periodos;
        _devido = devido;
        _comprovantes = comprovantes;
        _descontos = descontos;
        _uniao = uniao;
        _pessoas = pessoas;
        _auditoria = auditoria;
        _mediator = mediator;
        _repository = repository;
        _temporadaRepository = temporadaRepository;
        _exportacao = exportacao;
        _importacao = importacao;
    }

    private static object ProjetarFinanceiro(Inscricao i, Temporada? temporada = null, DevidoDaFicha? devido = null) => new
    {
        i.TaxaPaga,
        i.TotalPago,
        i.TotalAnuidadePaga,
        // O que falta para efetivar: anuidade do período (só de quem ainda não é associado nele) + taxa do torneio.
        TaxaDevida = devido?.Total,
        AnuidadeDevida = devido?.Anuidade,
        TaxaDoTorneio = devido?.Torneio,
        JaAssociadoNoPeriodo = devido?.JaAssociado,
        i.CobrancaGerada,
        i.ValorTotal,
        i.ValorDesconto,
        i.ValorDescontoIndicacao,
        i.ValorDescontoIndividual,
        i.ValorFinal,
        i.Saldo,
        PlanoIndividual = i.TemPlanoIndividual ? new
        {
            PrimeiraParcela = i.PlanoPrimeiraParcela!.Value.ToString("yyyy-MM"),
            NumeroParcelas = i.PlanoNumeroParcelas,
            DiaVencimento = i.PlanoDiaVencimento,
            Motivo = i.PlanoMotivo,
            Por = i.PlanoDefinidoPor,
            Em = i.PlanoDefinidoEm is { } em ? RelogioLocal.DeUtc(em) : (DateTime?)null,
        } : null,
        // Razão da ficha, do mais antigo ao mais novo: o que se cobra, os descontos, os pagamentos recebidos e os estornos (cada um com a sua linha).
        Razao = i.Lancamentos.OrderBy(l => l.LancadoEm).ThenBy(l => l.Geracao)
            .Select(l => new { Data = l.LancadoEm, Lado = l.Lado.ToString(), Natureza = l.Natureza.ToString(), l.Valor, Geracao = l.Geracao > 0 ? (int?)l.Geracao : null, l.PagamentoId }).ToList(),
        Parcelas = temporada is null ? null : ParcelasDaFicha.Calcular(temporada, i, Relogio.Hoje).Select(p => new
        {
            p.Numero, Vencimento = p.Vencimento.ToString("yyyy-MM-dd"), p.Valor, p.Pago, Situacao = p.Situacao.ToString(), p.DiasEmAtraso,
        }).ToList(),
        Pagamentos = i.Pagamentos.OrderBy(p => p.Data).ThenBy(p => p.Id).Select(p => new
        {
            p.Id, p.Tipo, p.Valor, p.ValorAnuidade, Data = p.Data.ToString("yyyy-MM-dd"), p.ComprovanteId, p.ComprovanteNome,
            Estornado = !p.Ativo, p.EstornadoEm, p.MotivoEstorno,
            p.ExcedenteRecebido, ExcedenteEmAberto = p.ExcedenteEmAberto, ExcedenteResolvido = p.ExcedenteResolvidoEm != null, p.ExcedenteNota,
        })
    };

    private static object ProjetarPessoa(Pessoa p, DateOnly dataDeReferenciaDaIdade, ISet<Guid> associados) => new
    {
        p.Id,
        p.Nome,
        Cpf = p.Cpf.ToString(),
        Nascimento = p.Nascimento.ToString("yyyy-MM-dd"),
        Idade = CalculoDeIdade.Em(p.Nascimento, dataDeReferenciaDaIdade),
        p.Sexo,
        Associado = associados.Contains(p.Id),
        p.Email,
        p.Telefone,
        p.TelefoneWhatsapp,
        p.Apelido
    };

    /// <summary>Fichas da temporada: uma por envio, com os pedidos de categoria dentro (a tela principal de inscrições).</summary>
    [HttpGet("temporadas/{temporadaId:guid}/inscricoes")]
    public async Task<ActionResult> ListarDaTemporada(Guid temporadaId, CancellationToken ct)
    {
        var temporada = await _temporadaRepository.ObterPorIdAsync(temporadaId, ct);
        if (temporada is null) return NotFound();

        var fichas = await _repository.ListarFichasPorTemporadaAsync(temporadaId, ct);
        var porId = fichas.ToDictionary(f => f.Id);
        var devidos = await _devido.CalcularEmLoteAsync(fichas, temporada, ct);
        var associados = await _periodos.PessoasAssociadasDoPeriodoAsync(temporada.PeriodoId, ct);
        var aConferir = await _comprovantes.ContarAConferirAsync(fichas.Select(f => f.Id).ToList(), ct);
        var estornoAAcertar = await _cobrancasOnline.FichasComEstornoNoCartaoAAcertarAsync(fichas.Select(f => f.Id).ToList(), ct);
        var descontosDasFichas = await _descontos.ListarPorFichasAsync(fichas.Select(f => f.Id).ToList(), ct);
        // Indicações válidas de cada indicador: o indicado já pagou a taxa e tem pedido efetivado.
        var validas = fichas.Where(f => f.IndicadoPorInscricaoId is not null && f.ContaComoIndicacao)
            .GroupBy(f => f.IndicadoPorInscricaoId!.Value).ToDictionary(g => g.Key, g => g.Count());
        var indicadas = fichas.Where(f => f.IndicadoPorInscricaoId is not null)
            .GroupBy(f => f.IndicadoPorInscricaoId!.Value).ToDictionary(g => g.Key, g => g.ToList());
        return CustomResponse(fichas.Select(i => new
        {
            Id = i.Id,
            Indicacao = !temporada.IndicacaoHabilitada ? null : new
            {
                i.IndicadoPorTexto,
                i.IndicadoPorInscricaoId,
                IndicadoPorNome = i.IndicadoPorInscricaoId is { } idIndicador && porId.TryGetValue(idIndicador, out var quem) ? quem.Pessoa.Nome : null,
                Validas = validas.GetValueOrDefault(i.Id),
                Percentual = temporada.PercentualPorIndicacoes(validas.GetValueOrDefault(i.Id)),
                Indicados = indicadas.TryGetValue(i.Id, out var lista)
                    ? lista.Select(x => new { x.Id, x.Pessoa.Nome, Conta = x.ContaComoIndicacao }).OrderBy(x => x.Nome).ToList()
                    : null
            },
            Pessoa = ProjetarPessoa(i.Pessoa, temporada.Regras.DataDeReferenciaDaIdade, associados),
            Dados = new { i.AlturaCm, i.PesoKg, i.Posicao, i.PossuiPlanoSaude, i.NomePlanoSaude },
            i.DataEnvio,
            i.Protocolo,
            i.Origem,
            ContaLigada = i.Pessoa.ContaId != null,
            LigacaoAutorizadaPara = i.Pessoa.EmailAutorizadoParaLigacao,
            // Associado é por temporada: quem tem pedido efetivado (taxa paga) nesta temporada.
            AssociadoNaTemporada = !temporada.Aberta && (i.AssociacaoEfetivada || i.Categorias.Any(c => c.Status == StatusInscricaoCategoria.Efetivada)),
            i.SoAssociacao,
            i.LinkDePagamento,
            Associacao = i.SoAssociacao ? new { Status = i.StatusAssociacao, Motivo = i.MotivoRecusaAssociacao, RecusadaEm = i.AssociacaoRecusadaEm } : null,
            TorneioAberto = temporada.Aberta,
            Autorizacoes = new { Dados = RelogioLocal.DeUtc(i.ConsentimentoLgpdEm), Imagem = RelogioLocal.DeUtc(i.ConsentimentoImagemEm), i.VersaoTermos },
            Financeiro = ProjetarFinanceiro(i, temporada, devidos.GetValueOrDefault(i.Id)),
            ComprovantesAConferir = aConferir.GetValueOrDefault(i.Id),
            EstornoNoCartaoAAcertar = estornoAAcertar.Contains(i.Id),
            Descontos = (descontosDasFichas.GetValueOrDefault(i.Id) ?? []).Select(d => new { d.Id, d.Nome, d.Tipo, d.Valor, d.Teto, d.Observacao, d.CriadoEm }),
            Categorias = i.Categorias
                .OrderBy(c => c.TemporadaCategoria.Nome)
                .Select(c => new
                {
                    c.Id,
                    c.TemporadaCategoriaId,
                    Nome = c.TemporadaCategoria.Nome,
                    c.Status,
                    c.JustificativaExcecao,
                    c.RecusadaEm,
                    c.MotivoRecusa,
                    ForaDoEsperado = c.TemporadaCategoria.DescreverExcecoes(i.Pessoa.Nascimento, i.Pessoa.Sexo, temporada.Regras.DataDeReferenciaDaIdade)
                })
        }));
    }

    [HttpGet("temporadas-categorias/{temporadaCategoriaId:guid}/inscricoes")]
    public async Task<ActionResult> Listar(Guid temporadaCategoriaId, CancellationToken ct)
    {
        var pedidos = await _repository.ListarPorTemporadaCategoriaAsync(temporadaCategoriaId, ct);
        var periodoDaTemporada = pedidos.Select(ic => (Guid?)ic.TemporadaCategoria.Temporada.PeriodoId).FirstOrDefault();
        var associados = periodoDaTemporada is { } pid ? await _periodos.PessoasAssociadasDoPeriodoAsync(pid, ct) : [];
        return CustomResponse(pedidos.Select(ic =>
        {
            var i = ic.Inscricao;
            var p = i.Pessoa;
            var tc = ic.TemporadaCategoria;
            var referencia = tc.Temporada.Regras.DataDeReferenciaDaIdade;
            return new
            {
                ic.Id,
                InscricaoId = i.Id,
                Pessoa = ProjetarPessoa(p, referencia, associados),
                Ficha = new { i.AlturaCm, i.PesoKg, i.Posicao, i.PossuiPlanoSaude, i.NomePlanoSaude },
                i.DataEnvio,
                ic.Status,
                Financeiro = ProjetarFinanceiro(i),
                ic.JustificativaExcecao,
                ic.RecusadaEm,
                ic.MotivoRecusa,
                ForaDoEsperado = tc.DescreverExcecoes(p.Nascimento, p.Sexo, referencia)
            };
        }));
    }

    [HttpPost("inscricoes")]
    public async Task<ActionResult> Enviar([FromBody] EnviarInscricaoCommand command)
    {
        command.PelaDiretoria = true; // esta rota é da gestão (política Gestao); a inscrição pública terá rota própria
        var result = await _mediator.EnviarComando(command);
        return CustomResponse(result);
    }

    [IdEh(Recurso.InscricaoCategoria)]
    [HttpPatch("inscricoes-categorias/{id:guid}/aprovar")]
    public async Task<ActionResult> Aprovar(Guid id, [FromBody] AprovarInscricaoCategoriaCommand command)
    {
        command.InscricaoCategoriaId = id;
        var result = await _mediator.EnviarComando(command);
        return CustomResponse(result);
    }

    [IdEh(Recurso.InscricaoCategoria)]
    [HttpPatch("inscricoes-categorias/{id:guid}/recusar")]
    public async Task<ActionResult> Recusar(Guid id, [FromBody] RecusarInscricaoCategoriaCommand command)
    {
        command.InscricaoCategoriaId = id;
        var result = await _mediator.EnviarComando(command);
        return CustomResponse(result);
    }

    [HttpPost("inscricoes/{inscricaoId:guid}/pagamentos/taxa")]
    public async Task<ActionResult> RegistrarPagamentoTaxa(Guid inscricaoId, [FromBody] RegistrarPagamentoTaxaCommand command)
    {
        command.InscricaoId = inscricaoId;
        var result = await _mediator.EnviarComando(command);
        return CustomResponse(result);
    }

    /// <summary>Corrige altura, peso, posição, plano de saúde, e-mail e telefone da ficha.</summary>
    [HttpPatch("inscricoes/{inscricaoId:guid}/dados")]
    public async Task<ActionResult> EditarDados(Guid inscricaoId, [FromBody] EditarDadosFichaCommand command)
    {
        command.InscricaoId = inscricaoId;
        return CustomResponse(await _mediator.EnviarComando(command));
    }

    public sealed record DadosComplementaresDaFicha(DadosComplementaresDaPessoa Complementares, int? UltimoAnoBasquete);

    /// <summary>
    /// RG, Instagram, endereço, tipo sanguíneo, contato de emergência e último ano jogando. Tipo sanguíneo e contato de emergência são
    /// dados de saúde: a leitura fica na auditoria e eles só saem por aqui (nunca na lista, no site público nem em e-mails).
    /// </summary>
    /// <summary>As autorizações (LGPD) da pessoa desta ficha, com versão, data e período de validade. Não são revogáveis.</summary>
    [HttpGet("inscricoes/{inscricaoId:guid}/consentimentos")]
    public async Task<ActionResult> ListarConsentimentos(Guid inscricaoId, CancellationToken ct)
    {
        var lista = await _consentimentos.ListarDaFichaAsync(inscricaoId, ct);
        return lista is null ? NotFound() : CustomResponse(lista);
    }

    [HttpGet("inscricoes/{inscricaoId:guid}/dados-complementares")]
    public async Task<ActionResult> ObterComplementares(Guid inscricaoId, CancellationToken ct)
    {
        var ficha = await _repository.ObterPorIdAsync(inscricaoId, ct);
        if (ficha is null) return NotFound();
        var c = ficha.Pessoa.Complementares();
        if (c.TipoSanguineo is not null || c.ContatoEmergenciaNome is not null || c.ContatoEmergenciaTelefone is not null)
            await _auditoria.RegistrarEGravarAsync("LeituraDeDadosDeSaude", "Inscricao", ficha.Id, "Consulta a tipo sanguíneo e contato de emergência", ct);
        return CustomResponse(new { Complementares = c, ficha.UltimoAnoBasquete });
    }

    /// <summary>Corrige os dados complementares da pessoa (o que vem vazio apaga) e o último ano jogando da ficha.</summary>
    [HttpPut("inscricoes/{inscricaoId:guid}/dados-complementares")]
    public async Task<ActionResult> SalvarComplementares(Guid inscricaoId, [FromBody] DadosComplementaresDaFicha corpo, CancellationToken ct)
    {
        var ficha = await _repository.ObterPorIdAsync(inscricaoId, ct);
        if (ficha is null) return NotFound();
        try
        {
            var mudou = ficha.Pessoa.DefinirComplementares(corpo.Complementares ?? new DadosComplementaresDaPessoa(), ModoDosComplementares.Substituir);
            var anoAntes = ficha.UltimoAnoBasquete;
            ficha.InformarUltimoAnoBasquete(corpo.UltimoAnoBasquete);
            if (anoAntes != ficha.UltimoAnoBasquete) mudou.Add("último ano jogando");
            if (mudou.Count > 0)
                _auditoria.Registrar("CorrecaoDeDadosComplementares", "Inscricao", ficha.Id, $"Campos corrigidos: {string.Join(", ", mudou)}");
            await _repository.UnitOfWork.Commit();
            return NoContent();
        }
        catch (DomainException ex)
        {
            AdicionarErro(ex.Message);
            return CustomResponse();
        }
    }

    public sealed record CorpoDoIndicador(Guid? IndicadorInscricaoId);

    /// <summary>
    /// Liga esta ficha à de quem indicou (ou desfaz o vínculo, com o id vazio). O indicador precisa ter ficha nesta temporada, ninguém
    /// indica a si mesmo e duas pessoas não se indicam uma à outra. Vale para as cobranças geradas a partir daí.
    /// </summary>
    [HttpPut("inscricoes/{inscricaoId:guid}/indicador")]
    public async Task<ActionResult> DefinirIndicador(Guid inscricaoId, [FromBody] CorpoDoIndicador corpo, CancellationToken ct)
    {
        var ficha = await _repository.ObterPorIdAsync(inscricaoId, ct);
        if (ficha is null) return NotFound();
        var temporada = await _temporadaRepository.ObterPorIdAsync(ficha.TemporadaId, ct);
        if (temporada is null) return NotFound();
        try
        {
            if (!temporada.IndicacaoHabilitada)
                throw new DomainException("Esta temporada não tem desconto por indicação");
            if (temporada.Status == StatusTemporada.Encerrada)
                throw new DomainException("Temporada encerrada não aceita alteração de indicação");

            if (corpo.IndicadorInscricaoId is null)
            {
                ficha.RemoverIndicador();
                _auditoria.Registrar("IndicacaoRemovida", "Inscricao", ficha.Id, "Vínculo de indicação removido");
            }
            else
            {
                var indicador = await _repository.ObterPorIdAsync(corpo.IndicadorInscricaoId.Value, ct);
                if (indicador is null || indicador.TemporadaId != ficha.TemporadaId)
                    throw new DomainException("O indicador precisa estar inscrito nesta temporada");
                if (indicador.IndicadoPorInscricaoId == ficha.Id)
                    throw new DomainException("Essa pessoa foi indicada por este inscrito: duas pessoas não podem se indicar");
                ficha.VincularIndicador(indicador.Id);
                _auditoria.Registrar("IndicacaoVinculada", "Inscricao", ficha.Id, $"Indicação vinculada à ficha {indicador.Id}");
            }
            await _repository.UnitOfWork.Commit();
            return NoContent();
        }
        catch (DomainException ex) { AdicionarErro(ex.Message); return CustomResponse(); }
    }

    /// <summary>O que a cobrança desta ficha seria hoje (e o que ela tem agora), com o motivo se não pode gerar ou recalcular.</summary>
    [HttpGet("inscricoes/{inscricaoId:guid}/cobranca/previa")]
    public async Task<ActionResult> PreviaDaCobranca(Guid inscricaoId, CancellationToken ct)
    {
        var previa = await _cobrancaDaFicha.PreviaAsync(inscricaoId, ct);
        return previa is null ? NotFound() : CustomResponse(previa);
    }

    /// <summary>Gera a cobrança só desta ficha (ou a recalcula, se já tinha), com a conta e as travas da geração da temporada.</summary>
    [HttpPost("inscricoes/{inscricaoId:guid}/cobranca")]
    public async Task<ActionResult> GerarCobrancaDaFicha(Guid inscricaoId, CancellationToken ct)
    {
        try
        {
            if (!await _cobrancaDaFicha.GerarAsync(inscricaoId, User.FindFirst(TiposDeClaim.Nome)?.Value, ct)) return NotFound();
            return NoContent();
        }
        catch (DomainException ex) { AdicionarErro(ex.Message); return CustomResponse(); }
    }

    /// <param name="PrimeiraParcela">Mês da primeira parcela, no formato aaaa-mm.</param>
    public sealed record PlanoIndividualRequest(string? PrimeiraParcela, int? NumeroParcelas, int? DiaVencimento, string? Motivo);

    /// <summary>Define (ou troca) o plano de parcelas só desta ficha. Não altera pagamentos; fica na auditoria, com o motivo.</summary>
    [HttpPut("inscricoes/{inscricaoId:guid}/plano-individual")]
    public async Task<ActionResult> DefinirPlanoIndividual(Guid inscricaoId, [FromBody] PlanoIndividualRequest corpo, CancellationToken ct)
    {
        var ficha = await _repository.ObterPorIdAsync(inscricaoId, ct);
        if (ficha is null) return NotFound();
        var temporada = await _temporadaRepository.ObterPorIdAsync(ficha.TemporadaId, ct);
        if (temporada is null) return NotFound();
        try
        {
            if (temporada.Status == StatusTemporada.Encerrada) throw new DomainException("Temporada encerrada não aceita alteração do plano de parcelas");
            if (corpo.NumeroParcelas is null || corpo.DiaVencimento is null || string.IsNullOrWhiteSpace(corpo.PrimeiraParcela)
                || !DateOnly.TryParseExact(corpo.PrimeiraParcela.Trim() + "-01", "yyyy-MM-dd", out var primeira))
                throw new DomainException("Informe o mês da primeira parcela (aaaa-mm), o número de parcelas e o dia do vencimento");
            var tinha = ficha.TemPlanoIndividual;
            ficha.DefinirPlanoIndividual(primeira, corpo.NumeroParcelas.Value, corpo.DiaVencimento.Value, corpo.Motivo, User.FindFirst(TiposDeClaim.Nome)?.Value, DateTime.UtcNow);
            _auditoria.Registrar(tinha ? "PlanoIndividualAlterado" : "PlanoIndividualDefinido", "Inscricao", ficha.Id,
                $"{corpo.NumeroParcelas}x a partir de {primeira:MM/yyyy}, dia {corpo.DiaVencimento}. Motivo: {ficha.PlanoMotivo}");
            await _repository.UnitOfWork.Commit();
            return NoContent();
        }
        catch (DomainException ex) { AdicionarErro(ex.Message); return CustomResponse(); }
    }

    /// <summary>A ficha volta a seguir o plano da temporada. Não altera pagamentos.</summary>
    [HttpDelete("inscricoes/{inscricaoId:guid}/plano-individual")]
    public async Task<ActionResult> RemoverPlanoIndividual(Guid inscricaoId, CancellationToken ct)
    {
        var ficha = await _repository.ObterPorIdAsync(inscricaoId, ct);
        if (ficha is null) return NotFound();
        var temporada = await _temporadaRepository.ObterPorIdAsync(ficha.TemporadaId, ct);
        if (temporada is null) return NotFound();
        try
        {
            if (temporada.Status == StatusTemporada.Encerrada) throw new DomainException("Temporada encerrada não aceita alteração do plano de parcelas");
            if (!ficha.TemPlanoIndividual) return NoContent();
            ficha.RemoverPlanoIndividual();
            _auditoria.Registrar("PlanoIndividualRemovido", "Inscricao", ficha.Id, "A ficha voltou a seguir o plano da temporada");
            await _repository.UnitOfWork.Commit();
            return NoContent();
        }
        catch (DomainException ex) { AdicionarErro(ex.Message); return CustomResponse(); }
    }

    public sealed record ExcedenteResolvidoRequest(string? Nota);

    /// <summary>Marca como resolvido o valor que o provedor recebeu a mais (devolvido ou compensado), com a observação da diretoria.</summary>
    [HttpPost("inscricoes/{inscricaoId:guid}/pagamentos/{pagamentoId:guid}/excedente-resolvido")]
    public async Task<ActionResult> ResolverExcedente(Guid inscricaoId, Guid pagamentoId, [FromBody] ExcedenteResolvidoRequest corpo)
    {
        var ficha = await _repository.ObterPorIdAsync(inscricaoId);
        if (ficha is null) return NotFound();
        try
        {
            var p = ficha.ResolverExcedente(pagamentoId, corpo.Nota ?? string.Empty);
            _auditoria.Registrar("ExcedenteResolvido", "Inscricao", ficha.Id, $"Pago a mais de {p.ExcedenteRecebido:N2} resolvido: {p.ExcedenteNota}");
            await _repository.UnitOfWork.Commit();
        }
        catch (DomainException ex) { AdicionarErro(ex.Message); }
        return CustomResponse();
    }

    /// <summary>Estorna um pagamento (fica no histórico, com motivo).</summary>
    [HttpPost("inscricoes/{inscricaoId:guid}/pagamentos/{pagamentoId:guid}/estornar")]
    public async Task<ActionResult> Estornar(Guid inscricaoId, Guid pagamentoId, [FromBody] EstornarPagamentoCommand command)
    {
        command.InscricaoId = inscricaoId;
        command.PagamentoId = pagamentoId;
        return CustomResponse(await _mediator.EnviarComando(command));
    }

    [IdEh(Recurso.InscricaoCategoria)]
    [HttpPatch("inscricoes-categorias/{id:guid}/desfazer-aprovacao")]
    public async Task<ActionResult> DesfazerAprovacao(Guid id, [FromBody] DesfazerAprovacaoCommand command)
    {
        command.InscricaoCategoriaId = id;
        return CustomResponse(await _mediator.EnviarComando(command));
    }

    [IdEh(Recurso.InscricaoCategoria)]
    [HttpPatch("inscricoes-categorias/{id:guid}/reabrir")]
    public async Task<ActionResult> Reabrir(Guid id)
    {
        return CustomResponse(await _mediator.EnviarComando(new ReabrirPedidoCommand { InscricaoCategoriaId = id }));
    }

    /// <summary>Nome, CPF, nascimento e sexo definem a elegibilidade: só o Administrador corrige, com registro de auditoria.</summary>
    [Authorize(Policy = Politicas.SomenteAdministrador)]
    [HttpPatch("pessoas/{pessoaId:guid}/identificacao")]
    public async Task<ActionResult> CorrigirIdentificacao(Guid pessoaId, [FromBody] CorrigirIdentificacaoCommand command)
    {
        command.PessoaId = pessoaId;
        return CustomResponse(await _mediator.EnviarComando(command));
    }

    public sealed record CorpoDaAutorizacaoDeConta(string? Email);

    /// <summary>
    /// Autoriza a ligação deste cadastro com a conta do site que tenha o e-mail informado (para quando o e-mail do cadastro é outro). A pessoa
    /// ainda precisa entrar com a conta confirmada e digitar o CPF certo. E-mail vazio cancela a autorização. Só o Administrador.
    /// </summary>
    [Authorize(Policy = Politicas.SomenteAdministrador)]
    [HttpPost("pessoas/{pessoaId:guid}/autorizar-conta")]
    public async Task<ActionResult> AutorizarConta(Guid pessoaId, [FromBody] CorpoDaAutorizacaoDeConta corpo, CancellationToken ct)
    {
        var pessoa = await _pessoas.ObterPorIdAsync(pessoaId, ct);
        if (pessoa is null) return NotFound();
        try
        {
            pessoa.AutorizarLigacaoComConta(corpo.Email);
            _auditoria.Registrar("AutorizacaoDeLigacaoDeConta", "Pessoa", pessoa.Id,
                pessoa.EmailAutorizadoParaLigacao is null ? "Autorização de ligação com conta do site cancelada" : $"Ligação do cadastro autorizada para a conta {pessoa.EmailAutorizadoParaLigacao}");
            await _pessoas.UnitOfWork.Commit();
            return CustomResponse();
        }
        catch (DomainException ex) { AdicionarErro(ex.Message); return CustomResponse(); }
    }

    public sealed record CorpoDaUniao(string? CpfDuplicada);

    /// <summary>Une um cadastro duplicado (pelo CPF) a este: as fichas e a conta do site passam para este, e o duplicado é apagado. Só o Administrador.</summary>
    [Authorize(Policy = Politicas.SomenteAdministrador)]
    [HttpPost("pessoas/{pessoaId:guid}/unir")]
    public async Task<ActionResult> Unir(Guid pessoaId, [FromBody] CorpoDaUniao corpo, CancellationToken ct)
    {
        try
        {
            await _uniao.UnirAsync(pessoaId, corpo.CpfDuplicada ?? string.Empty, ct);
            return CustomResponse();
        }
        catch (DomainException ex) { AdicionarErro(ex.Message); return CustomResponse(); }
    }

    /// <summary>CSV das fichas do filtro atual. CPF, contato e dados da ficha só saem se pedidos; cada exportação é registrada.</summary>
    [HttpGet("temporadas/{temporadaId:guid}/inscricoes/exportar")]
    public async Task<IActionResult> Exportar(Guid temporadaId, [FromQuery] string? status, [FromQuery] Guid? categoriaId, [FromQuery] string? busca,
        [FromQuery] bool soAssociacao = false, [FromQuery] bool cpf = false, [FromQuery] bool contato = false, [FromQuery] bool ficha = true, CancellationToken ct = default)
    {
        StatusInscricaoCategoria? situacao = null;
        if (!string.IsNullOrWhiteSpace(status) && !status.Equals("Todas", StringComparison.OrdinalIgnoreCase))
        {
            if (!Enum.TryParse<StatusInscricaoCategoria>(status, true, out var s)) return BadRequest("Situação inválida.");
            situacao = s;
        }
        var arquivo = await _exportacao.ExecutarAsync(temporadaId, new FiltroDeExportacao(situacao, categoriaId, busca, soAssociacao), new ColunasDeExportacao(cpf, contato, ficha), ct);
        if (arquivo is null) return NotFound();
        return File(arquivo.Conteudo, "text/csv; charset=utf-8", arquivo.Nome);
    }

    public sealed record CorpoDaImportacao(string? Csv, bool ConsentimentoConfirmado = false);

    /// <summary>Confere a planilha sem gravar nada: o que seria criado, ignorado ou tem erro.</summary>
    [HttpPost("temporadas/{temporadaId:guid}/inscricoes/importacao/previa")]
    public async Task<ActionResult> PreviaDaImportacao(Guid temporadaId, [FromBody] CorpoDaImportacao corpo, CancellationToken ct)
    {
        try
        {
            var previa = await _importacao.PreviaAsync(temporadaId, corpo.Csv ?? string.Empty, ct);
            return previa is null ? NotFound() : CustomResponse(previa);
        }
        catch (DomainException ex) { AdicionarErro(ex.Message); return CustomResponse(); }
    }

    /// <summary>Cria as fichas das linhas sem erro. Exige a confirmação de que a diretoria tem o consentimento LGPD das pessoas.</summary>
    [HttpPost("temporadas/{temporadaId:guid}/inscricoes/importacao")]
    public async Task<ActionResult> Importar(Guid temporadaId, [FromBody] CorpoDaImportacao corpo, CancellationToken ct)
    {
        if (!corpo.ConsentimentoConfirmado)
        {
            AdicionarErro("Confirme que a associação tem o consentimento LGPD das pessoas da planilha.");
            return CustomResponse();
        }
        try
        {
            var resultado = await _importacao.ImportarAsync(temporadaId, corpo.Csv ?? string.Empty, ct);
            return resultado is null ? NotFound() : CustomResponse(resultado);
        }
        catch (DomainException ex) { AdicionarErro(ex.Message); return CustomResponse(); }
    }

    [HttpPost("inscricoes/{inscricaoId:guid}/pagamentos/saldo")]
    public async Task<ActionResult> RegistrarPagamentoSaldo(Guid inscricaoId, [FromBody] RegistrarPagamentoSaldoCommand command)
    {
        command.InscricaoId = inscricaoId;
        var result = await _mediator.EnviarComando(command);
        return CustomResponse(result);
    }
}
