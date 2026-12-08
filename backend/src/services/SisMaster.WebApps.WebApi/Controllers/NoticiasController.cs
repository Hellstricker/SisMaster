using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SisMaster.Core.DomainObjects;
using SisMaster.WebApi.Core.Autorizacao;
using SisMaster.WebApi.Core.Controllers;
using SisMaster.WebApps.WebApi.Application.Services;
using SisMaster.WebApps.WebApi.Data;
using SisMaster.WebApps.WebApi.Domain.Associacao;
using SisMaster.WebApps.WebApi.Domain.Noticias;

namespace SisMaster.WebApps.WebApi.Controllers;

/// <summary>
/// Notícias da associação (gestão): a diretoria escreve, põe capa, publica e despublica. O acesso por associação é conferido pelo
/// filtro de escopo a partir de {associacaoId}; cada notícia só é alcançada pela associação a que pertence.
/// </summary>
[Route("api/associacoes/{associacaoId:guid}/noticias")]
[Authorize(Policy = Politicas.Gestao)]
public class NoticiasController : MainController
{
    private readonly INoticiaRepository _repository;
    private readonly IAssociacaoRepository _associacoes;
    private readonly CampeonatoDbContext _context;
    private readonly Domain.Auditoria.IAuditoria _auditoria;

    public NoticiasController(INoticiaRepository repository, IAssociacaoRepository associacoes, CampeonatoDbContext context, Domain.Auditoria.IAuditoria auditoria)
    {
        _repository = repository;
        _associacoes = associacoes;
        _context = context;
        _auditoria = auditoria;
    }

    public sealed record NoticiaRequest(string? Titulo, string? Resumo, string? Conteudo);

    private async Task<Noticia?> DaAssociacaoAsync(Guid associacaoId, Guid noticiaId, CancellationToken ct)
    {
        var n = await _repository.ObterPorIdAsync(noticiaId, ct);
        return n is not null && n.AssociacaoId == associacaoId ? n : null;
    }

    [HttpGet]
    public async Task<ActionResult> Listar(Guid associacaoId, CancellationToken ct)
    {
        if (await _associacoes.ObterPorIdAsync(associacaoId, ct) is null) return NotFound();
        // Projeção sem o conteúdo nem a imagem: a lista não carrega arquivos.
        var lista = await _context.Noticias.AsNoTracking().Where(n => n.AssociacaoId == associacaoId)
            .OrderByDescending(n => n.PublicadaEm ?? n.AtualizadaEm)
            .Select(n => new { n.Id, n.Titulo, n.Resumo, Publicada = n.PublicadaEm != null, n.PublicadaEm, n.AtualizadaEm, TemCapa = n.CapaTipo != null })
            .ToListAsync(ct);
        return CustomResponse(lista);
    }

    [HttpGet("{noticiaId:guid}")]
    public async Task<ActionResult> Obter(Guid associacaoId, Guid noticiaId, CancellationToken ct)
    {
        var n = await DaAssociacaoAsync(associacaoId, noticiaId, ct);
        if (n is null) return NotFound();
        return CustomResponse(new
        {
            n.Id, n.Titulo, n.Resumo, n.Conteudo, n.Publicada, n.PublicadaEm, n.AtualizadaEm, n.TemCapa,
            // Só a gestão vê a capa de um rascunho: vai embutida (até 2 MB) para a tela mostrar sem outra chamada.
            CapaEmDados = n.Capa is null ? null : $"data:{n.CapaTipo};base64,{Convert.ToBase64String(n.Capa)}"
        });
    }

    [HttpPost]
    public async Task<ActionResult> Criar(Guid associacaoId, [FromBody] NoticiaRequest corpo, CancellationToken ct)
    {
        if (await _associacoes.ObterPorIdAsync(associacaoId, ct) is null) return NotFound();
        try
        {
            var n = new Noticia(associacaoId, corpo.Titulo, corpo.Resumo, corpo.Conteudo, RelogioLocal.Agora);
            _repository.Adicionar(n);
            _auditoria.Registrar("NoticiaCriada", "Noticia", n.Id, $"Notícia criada: {n.Titulo}");
            await _repository.UnitOfWork.Commit();
            return CustomResponse(new { n.Id });
        }
        catch (DomainException ex) { AdicionarErro(ex.Message); return CustomResponse(); }
    }

    [HttpPut("{noticiaId:guid}")]
    public async Task<ActionResult> Atualizar(Guid associacaoId, Guid noticiaId, [FromBody] NoticiaRequest corpo, CancellationToken ct)
    {
        var n = await DaAssociacaoAsync(associacaoId, noticiaId, ct);
        if (n is null) return NotFound();
        try
        {
            n.Atualizar(corpo.Titulo, corpo.Resumo, corpo.Conteudo, RelogioLocal.Agora);
            _auditoria.Registrar("NoticiaAtualizada", "Noticia", n.Id, $"Notícia atualizada: {n.Titulo}");
            await _repository.UnitOfWork.Commit();
            return NoContent();
        }
        catch (DomainException ex) { AdicionarErro(ex.Message); return CustomResponse(); }
    }

    [HttpPost("{noticiaId:guid}/publicar")]
    public async Task<ActionResult> Publicar(Guid associacaoId, Guid noticiaId, CancellationToken ct)
    {
        var n = await DaAssociacaoAsync(associacaoId, noticiaId, ct);
        if (n is null) return NotFound();
        n.Publicar(RelogioLocal.Agora);
        _auditoria.Registrar("NoticiaPublicada", "Noticia", n.Id, $"Notícia publicada: {n.Titulo}");
        await _repository.UnitOfWork.Commit();
        return NoContent();
    }

    [HttpPost("{noticiaId:guid}/despublicar")]
    public async Task<ActionResult> Despublicar(Guid associacaoId, Guid noticiaId, CancellationToken ct)
    {
        var n = await DaAssociacaoAsync(associacaoId, noticiaId, ct);
        if (n is null) return NotFound();
        n.Despublicar(RelogioLocal.Agora);
        _auditoria.Registrar("NoticiaDespublicada", "Noticia", n.Id, $"Notícia despublicada: {n.Titulo}");
        await _repository.UnitOfWork.Commit();
        return NoContent();
    }

    [HttpPut("{noticiaId:guid}/capa")]
    [RequestSizeLimit(Noticia.TamanhoMaximoDaCapa + 100 * 1024)]
    public async Task<ActionResult> DefinirCapa(Guid associacaoId, Guid noticiaId, IFormFile? arquivo, CancellationToken ct)
    {
        var n = await DaAssociacaoAsync(associacaoId, noticiaId, ct);
        if (n is null) return NotFound();
        if (arquivo is null || arquivo.Length == 0) { AdicionarErro("Escolha uma imagem"); return CustomResponse(); }
        if (arquivo.Length > Noticia.TamanhoMaximoDaCapa) { AdicionarErro("A imagem deve ter até 2 MB"); return CustomResponse(); }
        try
        {
            using var memoria = new MemoryStream();
            await arquivo.CopyToAsync(memoria, ct);
            n.DefinirCapa(memoria.ToArray(), RelogioLocal.Agora);
            _auditoria.Registrar("NoticiaCapaDefinida", "Noticia", n.Id, "Imagem de capa definida");
            await _repository.UnitOfWork.Commit();
            return NoContent();
        }
        catch (DomainException ex) { AdicionarErro(ex.Message); return CustomResponse(); }
    }

    [HttpDelete("{noticiaId:guid}/capa")]
    public async Task<ActionResult> RemoverCapa(Guid associacaoId, Guid noticiaId, CancellationToken ct)
    {
        var n = await DaAssociacaoAsync(associacaoId, noticiaId, ct);
        if (n is null) return NotFound();
        n.RemoverCapa(RelogioLocal.Agora);
        _auditoria.Registrar("NoticiaCapaRemovida", "Noticia", n.Id, "Imagem de capa removida");
        await _repository.UnitOfWork.Commit();
        return NoContent();
    }

    [HttpDelete("{noticiaId:guid}")]
    public async Task<ActionResult> Excluir(Guid associacaoId, Guid noticiaId, CancellationToken ct)
    {
        var n = await DaAssociacaoAsync(associacaoId, noticiaId, ct);
        if (n is null) return NotFound();
        _repository.Remover(n);
        _auditoria.Registrar("NoticiaExcluida", "Noticia", n.Id, $"Notícia excluída: {n.Titulo}");
        await _repository.UnitOfWork.Commit();
        return NoContent();
    }
}
