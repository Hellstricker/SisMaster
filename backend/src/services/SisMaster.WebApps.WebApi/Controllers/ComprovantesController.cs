using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SisMaster.Core.DomainObjects;
using SisMaster.WebApi.Core.Autorizacao;
using SisMaster.WebApi.Core.Controllers;
using SisMaster.WebApi.Core.Usuarios;
using SisMaster.WebApps.WebApi.Application.Services;
using SisMaster.WebApps.WebApi.Data;
using SisMaster.WebApps.WebApi.Domain.Participantes;

namespace SisMaster.WebApps.WebApi.Controllers;

/// <summary>
/// Comprovantes de pagamento de uma ficha (JPG, PNG ou PDF, até 5 MB). Só a diretoria envia e vê. O acesso por associação é conferido
/// pelo filtro de escopo a partir de {inscricaoId}.
/// </summary>
[Route("api/inscricoes/{inscricaoId:guid}/comprovantes")]
[Authorize(Policy = Politicas.Gestao)]
public class ComprovantesController(ComprovantesServico servico, CampeonatoDbContext contexto, IAcessoDoUsuario acesso) : MainController
{
    /// <summary>Guarda o arquivo e diz se ele já foi usado em outro pagamento. O comprovante só se liga ao pagamento ao registrá-lo.</summary>
    [HttpPost]
    [RequestSizeLimit(ComprovanteDePagamento.TamanhoMaximo + 100 * 1024)]
    public async Task<ActionResult> Enviar(Guid inscricaoId, IFormFile? arquivo, CancellationToken ct)
    {
        if (arquivo is null || arquivo.Length == 0) { AdicionarErro("Escolha um arquivo"); return CustomResponse(); }
        if (arquivo.Length > ComprovanteDePagamento.TamanhoMaximo) { AdicionarErro("O comprovante deve ter até 5 MB"); return CustomResponse(); }
        try
        {
            using var memoria = new MemoryStream();
            await arquivo.CopyToAsync(memoria, ct);
            var enviado = await servico.EnviarAsync(inscricaoId, memoria.ToArray(), arquivo.FileName, acesso.Id, ct);
            return CustomResponse(new
            {
                enviado.Id,
                enviado.Nome,
                enviado.Tamanho,
                enviado.TipoDoArquivo,
                UsadoAntes = enviado.UsadoAntes.Select(u => new { u.Pessoa, u.Tipo, u.Valor, Data = u.Data.ToString("yyyy-MM-dd"), u.Estornado }),
            });
        }
        catch (DomainException ex) { AdicionarErro(ex.Message); return CustomResponse(); }
    }

    /// <summary>Comprovantes que a pessoa enviou pelo site e esperam conferência: a diretoria escolhe um ao registrar o pagamento.</summary>
    [HttpGet("a-conferir")]
    public async Task<ActionResult> AConferir(Guid inscricaoId, CancellationToken ct)
    {
        var lista = await servico.ListarAConferirAsync(inscricaoId, ct);
        return CustomResponse(lista.Select(c => new
        {
            c.Id,
            c.Nome,
            c.Tamanho,
            c.TipoDoArquivo,
            EnviadoEm = RelogioLocal.DeUtc(c.EnviadoEm),
            c.ValorInformado,
            UsadoAntes = c.UsadoAntes.Select(u => new { u.Pessoa, u.Tipo, u.Valor, Data = u.Data.ToString("yyyy-MM-dd"), u.Estornado }),
        }));
    }

    /// <summary>O arquivo, para abrir na tela (a diretoria vê o comprovante mesmo de pagamento estornado).</summary>
    [HttpGet("{comprovanteId:guid}")]
    public async Task<ActionResult> Obter(Guid inscricaoId, Guid comprovanteId, CancellationToken ct)
    {
        var c = await contexto.ComprovantesDePagamento.AsNoTracking().FirstOrDefaultAsync(x => x.Id == comprovanteId
            && (x.InscricaoId == inscricaoId || contexto.PagamentosInscricao.Any(p => p.ComprovanteId == x.Id && p.InscricaoId == inscricaoId)), ct);
        if (c is null) return NotFound();
        Response.Headers.CacheControl = "private, no-store";
        Response.Headers.XContentTypeOptions = "nosniff";
        return File(c.Dados, c.Tipo);
    }
}
