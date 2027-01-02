using Microsoft.AspNetCore.Authorization;
using SisMaster.WebApi.Core.Autorizacao;
using SisMaster.WebApi.Core.Usuarios;
using SisMaster.WebApps.WebApi.Seguranca;
using Microsoft.AspNetCore.Mvc;
using SisMaster.Core.Communications;
using SisMaster.WebApps.WebApi.Application.Commands;
using SisMaster.WebApps.WebApi.Domain.Associacao;
using SisMaster.WebApi.Core.Controllers;

namespace SisMaster.WebApps.WebApi.Controllers;

[Route("api/associacoes")]
[IdEh(Recurso.Associacao)]
public class AssociacoesController : MainController
{
    private readonly IMediatorHandler _mediator;
    private readonly IAssociacaoRepository _repository;
    private readonly ICategoriaRepository _categoriaRepository;
    private readonly IAcessoDoUsuario _acesso;
    private readonly IPaginaPublicaRepository _paginaRepository;
    private readonly IVersaoLegalRepository _versoesLegais;

    public AssociacoesController(IMediatorHandler mediator, IAssociacaoRepository repository, ICategoriaRepository categoriaRepository,
        IAcessoDoUsuario acesso, IPaginaPublicaRepository paginaRepository, IVersaoLegalRepository versoesLegais)
    {
        _versoesLegais = versoesLegais;
        _paginaRepository = paginaRepository;
        _acesso = acesso;
        _mediator = mediator;
        _repository = repository;
        _categoriaRepository = categoriaRepository;
    }

    [Authorize(Policy = Politicas.Gestao)]
    [HttpGet]
    public async Task<ActionResult> Listar(CancellationToken ct)
    {
        var associacoes = await _repository.ListarAsync(ct);
        // O Administrador vê todas; o Administrador de associação, só as vinculadas.
        var permitidas = _acesso.AssociacoesPermitidas;
        return CustomResponse(associacoes.Where(a => permitidas is null || permitidas.Contains(a.Id)).Select(a => new
        {
            a.Id,
            a.Nome,
            a.Sigla,
            a.Uf,
            a.Ativa,
            TotalCampeonatos = a.Campeonatos.Count
        }));
    }

    [Authorize(Policy = Politicas.Gestao)]
    [HttpGet("{id:guid}")]
    public async Task<ActionResult> ObterPorId(Guid id, CancellationToken ct)
    {
        var a = await _repository.ObterPorIdAsync(id, ct);
        if (a is null) return NotFound();
        return CustomResponse(new
        {
            a.Id,
            a.Nome,
            a.Sigla,
            a.Uf,
            a.Ativa,
            // Ativo = aparece no site público; Situacao = a da temporada mais recente (para a gestão ver o estado sem abrir cada campeonato).
            Campeonatos = a.Campeonatos.Select(c => new
            {
                c.Id,
                c.Nome,
                c.Ativo,
                Situacao = c.Temporadas.OrderByDescending(t => t.DataInicioInscricoes).Select(t => t.Status.ToString()).FirstOrDefault()
            })
        });
    }

    [Authorize(Policy = Politicas.SomenteAdministrador)]
    [HttpPost]
    public async Task<ActionResult> Criar([FromBody] CriarAssociacaoCommand command, CancellationToken ct)
    {
        var result = await _mediator.EnviarComando(command);
        return CustomResponse(result);
    }

    [Authorize(Policy = Politicas.Gestao)]
    [HttpPatch("{id:guid}")]
    public async Task<ActionResult> Editar(Guid id, [FromBody] EditarAssociacaoCommand command, CancellationToken ct)
    {
        command.AssociacaoId = id;
        var result = await _mediator.EnviarComando(command);
        return CustomResponse(result);
    }

    public sealed record PagamentoRequest(TipoDeChavePix? Tipo, string? Chave, string? Favorecido, string? Banco = null);

    /// <summary>Dados para receber a taxa por Pix (chave, tipo, favorecido e banco), usados nos avisos de pagamento. Vazios se ainda não informados.</summary>
    [Authorize(Policy = Politicas.Gestao)]
    [HttpGet("{id:guid}/pagamento")]
    public async Task<ActionResult> ObterPagamento(Guid id, CancellationToken ct)
    {
        var a = await _repository.ObterPorIdAsync(id, ct);
        if (a is null) return NotFound();
        return CustomResponse(new { Tipo = a.TipoChavePix, Chave = a.ChavePix, Favorecido = a.FavorecidoPix, Banco = a.BancoPix });
    }

    [Authorize(Policy = Politicas.Gestao)]
    [HttpPut("{id:guid}/pagamento")]
    public async Task<ActionResult> SalvarPagamento(Guid id, [FromBody] PagamentoRequest corpo, CancellationToken ct)
    {
        var a = await _repository.ObterPorIdAsync(id, ct);
        if (a is null) return NotFound();
        try
        {
            a.DefinirPagamento(corpo.Tipo, corpo.Chave, corpo.Favorecido, corpo.Banco);
            await _repository.UnitOfWork.Commit();
            return NoContent();
        }
        catch (SisMaster.Core.DomainObjects.DomainException ex)
        {
            AdicionarErro(ex.Message);
            return CustomResponse();
        }
    }

    public sealed record PagamentoOnlineRequest(bool Habilitado, int ParcelasAssociacao, int ParcelasTorneio, int ParcelasCustosFinais, int ValidadePadraoEmDias, bool PessoaPodeGerar, bool BaixaAutomatica, bool AceitaCartao, bool AceitaPix);

    /// <summary>Configuração do pagamento online por link. "Disponivel" diz se o ambiente tem provedor configurado.</summary>
    [Authorize(Policy = Politicas.Gestao)]
    [HttpGet("{id:guid}/pagamento-online")]
    public async Task<ActionResult> ObterPagamentoOnline(Guid id, [FromServices] SisMaster.WebApps.WebApi.Application.Pagamentos.ProvedoresDePagamento provedores, CancellationToken ct)
    {
        var a = await _repository.ObterPorIdAsync(id, ct);
        if (a is null) return NotFound();
        var p = await provedores.AtivoAsync(id, ct);
        return CustomResponse(new
        {
            Disponivel = p is not null,
            Provedor = p?.Nome,
            ValidadeMaximaEmDias = p?.ValidadeMaximaEmDias ?? 15,
            ParcelasMaximas = p?.ParcelasMaximas ?? 12,
            Habilitado = a.PagamentoOnlineHabilitado,
            ParcelasAssociacao = a.PagamentoOnlineParcelasAssociacao,
            ParcelasTorneio = a.PagamentoOnlineParcelasTorneio,
            ParcelasCustosFinais = a.PagamentoOnlineParcelasCustosFinais,
            ValidadePadraoEmDias = a.PagamentoOnlineValidadePadraoEmDias,
            PessoaPodeGerar = a.PagamentoOnlinePessoaPodeGerar,
            BaixaAutomatica = a.PagamentoOnlineBaixaAutomatica,
            AceitaCartao = a.PagamentoOnlineAceitaCartao,
            AceitaPix = a.PagamentoOnlineAceitaPix
        });
    }

    [Authorize(Policy = Politicas.Gestao)]
    [HttpPut("{id:guid}/pagamento-online")]
    public async Task<ActionResult> SalvarPagamentoOnline(Guid id, [FromBody] PagamentoOnlineRequest corpo, [FromServices] SisMaster.WebApps.WebApi.Application.Pagamentos.ProvedoresDePagamento provedores, CancellationToken ct)
    {
        var a = await _repository.ObterPorIdAsync(id, ct);
        if (a is null) return NotFound();
        try
        {
            if (corpo.Habilitado && await provedores.AtivoAsync(id, ct) is null)
                throw new SisMaster.Core.DomainObjects.DomainException("Esta associação ainda não tem provedor de pagamento configurado. Salve as credenciais e escolha o provedor em uso acima");
            a.DefinirPagamentoOnline(corpo.Habilitado, corpo.ParcelasAssociacao, corpo.ParcelasTorneio, corpo.ParcelasCustosFinais, corpo.ValidadePadraoEmDias, corpo.PessoaPodeGerar, corpo.BaixaAutomatica, corpo.AceitaCartao, corpo.AceitaPix);
            await _repository.UnitOfWork.Commit();
            return NoContent();
        }
        catch (SisMaster.Core.DomainObjects.DomainException ex)
        {
            AdicionarErro(ex.Message);
            return CustomResponse();
        }
    }

    public sealed record AoVivoNoSiteRequest(bool Habilitado);

    /// <summary>Se o site mostra o jogo ao vivo (bloco "Ao vivo agora", placar e relógio) desta associação.</summary>
    [Authorize(Policy = Politicas.Gestao)]
    [HttpGet("{id:guid}/ao-vivo-no-site")]
    public async Task<ActionResult> ObterAoVivoNoSite(Guid id, CancellationToken ct)
    {
        var a = await _repository.ObterPorIdAsync(id, ct);
        if (a is null) return NotFound();
        return CustomResponse(new { Habilitado = a.AoVivoNoSite });
    }

    [Authorize(Policy = Politicas.Gestao)]
    [HttpPut("{id:guid}/ao-vivo-no-site")]
    public async Task<ActionResult> SalvarAoVivoNoSite(Guid id, [FromBody] AoVivoNoSiteRequest corpo, CancellationToken ct)
    {
        var a = await _repository.ObterPorIdAsync(id, ct);
        if (a is null) return NotFound();
        a.DefinirAoVivoNoSite(corpo.Habilitado);
        await _repository.UnitOfWork.Commit();
        return NoContent();
    }

    public sealed record PeriodoRequest(string? Nome, DateOnly Inicio, DateOnly Fim, decimal? Anuidade, Guid? MandatoId = null, bool OcultoNoAssocieSe = false);

    /// <summary>Períodos da associação (o ano dela), do mais recente ao mais antigo.</summary>
    [Authorize(Policy = Politicas.Gestao)]
    [HttpGet("{id:guid}/periodos")]
    public async Task<ActionResult> ListarPeriodos(Guid id, [FromServices] Application.Services.PeriodosServico periodos, CancellationToken ct) =>
        CustomResponse(await periodos.ListarAsync(id, ct));

    /// <summary>O quadro de associados do período.</summary>
    [Authorize(Policy = Politicas.Gestao)]
    [HttpGet("{id:guid}/periodos/{periodoId:guid}/associados")]
    public async Task<ActionResult> AssociadosDoPeriodo(Guid id, Guid periodoId, [FromServices] Application.Services.PeriodosServico periodos, CancellationToken ct)
    {
        var r = await periodos.AssociadosAsync(id, periodoId, ct);
        return r is null ? NotFound() : CustomResponse(r);
    }

    /// <summary>CSV do quadro de associados do período. CPF e contato só saem se pedidos; cada exportação é registrada.</summary>
    [Authorize(Policy = Politicas.Gestao)]
    [HttpGet("{id:guid}/periodos/{periodoId:guid}/associados/exportar")]
    public async Task<IActionResult> ExportarAssociadosDoPeriodo(Guid id, Guid periodoId, [FromServices] Application.Queries.ExportacaoDeAssociadosDoPeriodoQuery exportacao,
        [FromQuery] bool cpf = false, [FromQuery] bool contato = false, CancellationToken ct = default)
    {
        var arquivo = await exportacao.ExecutarAsync(id, periodoId, new Application.Queries.ColunasDosAssociados(cpf, contato), ct);
        return arquivo is null ? NotFound() : File(arquivo.Conteudo, "text/csv; charset=utf-8", arquivo.Nome);
    }

    [Authorize(Policy = Politicas.Gestao)]
    [HttpPost("{id:guid}/periodos")]
    public async Task<ActionResult> CriarPeriodo(Guid id, [FromBody] PeriodoRequest c, [FromServices] Application.Services.PeriodosServico periodos, CancellationToken ct)
    {
        try
        {
            var p = await periodos.CriarAsync(id, c.Nome, c.Inicio, c.Fim, c.Anuidade, ct, c.MandatoId, c.OcultoNoAssocieSe);
            return CustomResponse(new { p.Id });
        }
        catch (SisMaster.Core.DomainObjects.DomainException ex) { AdicionarErro(ex.Message); return CustomResponse(); }
    }

    [Authorize(Policy = Politicas.Gestao)]
    [HttpPut("{id:guid}/periodos/{periodoId:guid}")]
    public async Task<ActionResult> AtualizarPeriodo(Guid id, Guid periodoId, [FromBody] PeriodoRequest c, [FromServices] Application.Services.PeriodosServico periodos, CancellationToken ct)
    {
        try
        {
            await periodos.AtualizarAsync(id, periodoId, c.Nome, c.Inicio, c.Fim, c.Anuidade, c.MandatoId, ct, c.OcultoNoAssocieSe);
            return NoContent();
        }
        catch (SisMaster.Core.DomainObjects.DomainException ex) { AdicionarErro(ex.Message); return CustomResponse(); }
    }

    public sealed record PaginaPublicaRequest(string? Missao, string? QuemSomos, string? GestaoDaDiretoria, string? Whatsapp, string? Instagram,
        string? Email, string? OndeJogamos, string? Cnpj = null, string? Endereco = null, string? EncarregadoDeDados = null,
        string? EmailPrivacidade = null, string? ForoCidade = null);

    /// <summary>O conteúdo das páginas "A associação" e "Contato" do site público (vazio se ainda não preenchido).</summary>
    [Authorize(Policy = Politicas.Gestao)]
    [HttpGet("{id:guid}/pagina-publica")]
    public async Task<ActionResult> ObterPaginaPublica(Guid id, CancellationToken ct)
    {
        if (await _repository.ObterPorIdAsync(id, ct) is null) return NotFound();
        var p = await _paginaRepository.ObterDaAssociacaoAsync(id, ct);
        return CustomResponse(new
        {
            Missao = p?.Missao,
            QuemSomos = p?.QuemSomos,
            GestaoDaDiretoria = p?.GestaoDaDiretoria,
            Whatsapp = p?.Whatsapp,
            Instagram = p?.Instagram,
            Email = p?.Email,
            OndeJogamos = p?.OndeJogamos,
            Cnpj = p?.Cnpj,
            Endereco = p?.Endereco,
            EncarregadoDeDados = p?.EncarregadoDeDados,
            EmailPrivacidade = p?.EmailPrivacidade,
            ForoCidade = p?.ForoCidade
        });
    }

    /// <summary>Grava o conteúdo (substitui o anterior; a diretoria é por período, em Períodos › Diretoria). Administrador ou Administrador da associação.</summary>
    [Authorize(Policy = Politicas.Gestao)]
    [HttpPut("{id:guid}/pagina-publica")]
    public async Task<ActionResult> SalvarPaginaPublica(Guid id, [FromBody] PaginaPublicaRequest corpo, CancellationToken ct)
    {
        if (await _repository.ObterPorIdAsync(id, ct) is null) return NotFound();
        try
        {
            var pagina = await _paginaRepository.ObterDaAssociacaoAsync(id, ct);
            var nova = pagina is null;
            pagina ??= new PaginaPublica(id);
            pagina.Atualizar(corpo.Missao, corpo.QuemSomos, corpo.GestaoDaDiretoria, corpo.Whatsapp, corpo.Instagram,
                corpo.Email, corpo.OndeJogamos,
                new DadosLegais(corpo.Cnpj, corpo.Endereco, corpo.EncarregadoDeDados, corpo.EmailPrivacidade, corpo.ForoCidade));

            if (nova) _paginaRepository.Adicionar(pagina);
            await _paginaRepository.UnitOfWork.Commit();
            return NoContent();
        }
        catch (SisMaster.Core.DomainObjects.DomainException ex)
        {
            AdicionarErro(ex.Message);
            return CustomResponse();
        }
    }

    public sealed record PublicarVersaoLegalRequest(bool Relevante, string? Resumo, string? TextoPrivacidade, string? TextoTermos, DateOnly? VigenteDesde);

    /// <summary>O histórico de versões dos textos legais (política de privacidade e termos de uso), da mais nova à mais antiga.</summary>
    [Authorize(Policy = Politicas.Gestao)]
    [HttpGet("{id:guid}/textos-legais")]
    public async Task<ActionResult> ListarTextosLegais(Guid id, CancellationToken ct)
    {
        if (await _repository.ObterPorIdAsync(id, ct) is null) return NotFound();
        var versoes = await _versoesLegais.ListarAsync(id, ct);
        return CustomResponse(new
        {
            Vigente = versoes.FirstOrDefault()?.Versao ?? VersaoLegal.VersaoInicial,
            Versoes = versoes.Select(v => new
            {
                v.Versao, v.Relevante, v.Resumo, VigenteDesde = v.VigenteDesde.ToString("yyyy-MM-dd"), v.PublicadaPor,
                PublicadaEm = Application.Services.RelogioLocal.DeUtc(v.PublicadaEm),
                TemTextoPrivacidade = v.TextoPrivacidade != null, TemTextoTermos = v.TextoTermos != null,
                v.TextoPrivacidade, v.TextoTermos
            })
        });
    }

    /// <summary>Publica uma versão nova dos textos legais. Não edita nem apaga as anteriores. Administrador ou Administrador da associação.</summary>
    [Authorize(Policy = Politicas.Gestao)]
    [HttpPost("{id:guid}/textos-legais")]
    public async Task<ActionResult> PublicarTextoLegal(Guid id, [FromBody] PublicarVersaoLegalRequest corpo, CancellationToken ct)
    {
        if (await _repository.ObterPorIdAsync(id, ct) is null) return NotFound();
        try
        {
            var vigente = await _versoesLegais.ObterVigenteAsync(id, ct);
            var autor = User.FindFirst("nome")?.Value ?? User.FindFirst("email")?.Value ?? "?";
            var nova = new VersaoLegal(id, vigente, corpo.Relevante, corpo.Resumo ?? string.Empty, corpo.TextoPrivacidade, corpo.TextoTermos,
                corpo.VigenteDesde ?? Application.Services.RelogioLocal.Hoje, autor);
            _versoesLegais.Adicionar(nova);
            await _versoesLegais.UnitOfWork.Commit();
            return CustomResponse(new { nova.Versao });
        }
        catch (SisMaster.Core.DomainObjects.DomainException ex)
        {
            AdicionarErro(ex.Message);
            return CustomResponse();
        }
    }

    [Authorize(Policy = Politicas.SomenteAdministrador)]
    [HttpPatch("{id:guid}/status")]
    public async Task<ActionResult> AlterarStatus(Guid id, [FromBody] AlterarStatusAssociacaoCommand command, CancellationToken ct)
    {
        command.AssociacaoId = id;
        var result = await _mediator.EnviarComando(command);
        return CustomResponse(result);
    }

    [Authorize(Policy = Politicas.Gestao)]
    [HttpGet("{id:guid}/categorias")]
    public async Task<ActionResult> ListarCategorias(Guid id, CancellationToken ct)
    {
        var categorias = await _categoriaRepository.ObterPorAssociacaoAsync(id, ct);
        var uso = await _categoriaRepository.ContarUsoPorAssociacaoAsync(id, ct);
        return CustomResponse(categorias.OrderBy(c => c.IdadeMinima).ThenBy(c => c.Nome).Select(c => new
        {
            c.Id,
            c.Nome,
            Uso = uso.GetValueOrDefault(c.Id),
            c.IdadeMinima,
            c.Sexo,
            c.AceitaAbaixoIdadeMinima,
            c.MinimoPeriodosEmQuadra,
            c.MinimoPeriodosForaQuadra
        }));
    }

    [Authorize(Policy = Politicas.Gestao)]
    [HttpPatch("{id:guid}/categorias/{categoriaId:guid}")]
    public async Task<ActionResult> EditarCategoria(Guid id, Guid categoriaId, [FromBody] EditarCategoriaCommand command, CancellationToken ct)
    {
        command.AssociacaoId = id;
        command.CategoriaId = categoriaId;
        var result = await _mediator.EnviarComando(command);
        return CustomResponse(result);
    }

    [Authorize(Policy = Politicas.Gestao)]
    [HttpDelete("{id:guid}/categorias/{categoriaId:guid}")]
    public async Task<ActionResult> ExcluirCategoria(Guid id, Guid categoriaId, CancellationToken ct)
    {
        var result = await _mediator.EnviarComando(new ExcluirCategoriaCommand { AssociacaoId = id, CategoriaId = categoriaId });
        return CustomResponse(result);
    }

    [Authorize(Policy = Politicas.Gestao)]
    [HttpPost("{id:guid}/categorias")]
    public async Task<ActionResult> CriarCategoria(Guid id, [FromBody] CriarCategoriaCommand command, CancellationToken ct)
    {
        command.AssociacaoId = id;
        var result = await _mediator.EnviarComando(command);
        return CustomResponse(result);
    }

    [Authorize(Policy = Politicas.Gestao)]
    [HttpPost("{id:guid}/campeonatos")]
    public async Task<ActionResult> CriarCampeonato(Guid id, [FromBody] CriarCampeonatoCommand command, CancellationToken ct)
    {
        command.AssociacaoId = id;
        var result = await _mediator.EnviarComando(command);
        return CustomResponse(result);
    }
}
