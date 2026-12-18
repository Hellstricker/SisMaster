using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SisMaster.WebApi.Core.Autorizacao;
using SisMaster.WebApi.Core.Controllers;
using SisMaster.WebApi.Core.Usuarios;
using SisMaster.WebApps.WebApi.Application.Logs;
using SisMaster.WebApps.WebApi.Data;
using SisMaster.WebApps.WebApi.Domain.Logs;

namespace SisMaster.WebApps.WebApi.Controllers;

/// <summary>
/// Tela de logs, só leitura. Erros do sistema: a gestão (o Administrador de associação só vê os da sua associação; erros sem associação
/// conhecida são só do Administrador). Auditoria: só o Administrador (o registro não guarda a associação).
/// </summary>
[Route("api/logs")]
public class LogsController(CampeonatoDbContext contexto, IAcessoDoUsuario acesso) : MainController
{
    private const int LimiteDeGrupos = 200;
    private const int LinhasLidas = 5000;
    private const int TamanhoDaPagina = 100;

    [HttpGet("erros")]
    [Authorize(Policy = Politicas.Gestao)]
    public async Task<ActionResult> Erros(
        [FromQuery] DateTime? de, [FromQuery] DateTime? ate, [FromQuery] string? gravidade, [FromQuery] string? origem,
        [FromQuery] Guid? associacaoId, [FromQuery] string? busca, CancellationToken ct)
    {
        var consulta = contexto.RegistrosDeErro.AsNoTracking().AsQueryable();

        var permitidas = acesso.AssociacoesPermitidas;
        if (permitidas is not null)
        {
            var lista = permitidas.ToList();
            consulta = consulta.Where(r => r.AssociacaoId != null && lista.Contains(r.AssociacaoId.Value));
        }
        if (associacaoId is Guid a)
        {
            if (!acesso.PodeAcessar(a)) return Forbid();
            consulta = consulta.Where(r => r.AssociacaoId == a);
        }

        if (de is not null) consulta = consulta.Where(r => r.Em >= de.Value.ToUniversalTime());
        if (ate is not null) consulta = consulta.Where(r => r.Em <= ate.Value.ToUniversalTime());
        if (Enum.TryParse<GravidadeDoErro>(gravidade, true, out var g)) consulta = consulta.Where(r => r.Gravidade == g);
        if (!string.IsNullOrWhiteSpace(origem)) consulta = consulta.Where(r => r.Origem == origem);
        if (!string.IsNullOrWhiteSpace(busca))
        {
            var b = busca.Trim();
            consulta = consulta.Where(r => r.Mensagem.Contains(b) || (r.Detalhe != null && r.Detalhe.Contains(b)) || r.Origem.Contains(b));
        }

        var linhas = await consulta.OrderByDescending(r => r.Em).Take(LinhasLidas).ToListAsync(ct);
        var nomes = await contexto.Associacoes.AsNoTracking().ToDictionaryAsync(x => x.Id, x => x.Nome, ct);

        // Erros iguais (mesma origem, gravidade, texto fixo e associação) viram uma linha, com a contagem.
        var grupos = linhas
            .GroupBy(r => (r.Origem, r.Gravidade, r.Modelo, r.AssociacaoId))
            .Select(gr =>
            {
                var ultimo = gr.First();   // já vem do mais recente para o mais antigo
                var texto = $"{ultimo.Mensagem} {ultimo.Detalhe}";
                return new
                {
                    ultimo.Id,
                    Ultima = DateTime.SpecifyKind(ultimo.Em, DateTimeKind.Utc),
                    Primeira = DateTime.SpecifyKind(gr.Last().Em, DateTimeKind.Utc),
                    Gravidade = ultimo.Gravidade.ToString(),
                    ultimo.Origem,
                    ultimo.AssociacaoId,
                    Associacao = ultimo.AssociacaoId is Guid id && nomes.TryGetValue(id, out var n) ? n : null,
                    ultimo.Mensagem,
                    ultimo.Detalhe,
                    Vezes = gr.Count(),
                    Orientacao = OrigemDoErro.Orientacao(ultimo.Origem, texto),
                };
            })
            .OrderByDescending(x => x.Ultima)
            .ToList();

        return CustomResponse(new
        {
            Grupos = grupos.Take(LimiteDeGrupos),
            TotalDeGrupos = grupos.Count,
            TotalDeOcorrencias = grupos.Sum(x => x.Vezes),
            Erros = grupos.Where(x => x.Gravidade == nameof(GravidadeDoErro.Erro)).Sum(x => x.Vezes),
            Origens = OrigemDoErro.Todas,
            Retencao = 90,
        });
    }

    [HttpGet("auditoria")]
    [Authorize(Policy = Politicas.SomenteAdministrador)]
    public async Task<ActionResult> Auditoria(
        [FromQuery] DateTime? de, [FromQuery] DateTime? ate, [FromQuery] string? usuarioId, [FromQuery] string? acao,
        [FromQuery] string? entidade, [FromQuery] string? busca, [FromQuery] int pagina = 1, CancellationToken ct = default)
    {
        var consulta = contexto.RegistrosDeAuditoria.AsNoTracking().AsQueryable();
        if (de is not null) consulta = consulta.Where(r => r.Em >= de.Value.ToUniversalTime());
        if (ate is not null) consulta = consulta.Where(r => r.Em <= ate.Value.ToUniversalTime());
        if (!string.IsNullOrWhiteSpace(usuarioId)) consulta = consulta.Where(r => r.UsuarioId == usuarioId);
        if (!string.IsNullOrWhiteSpace(acao)) consulta = consulta.Where(r => r.Acao == acao);
        if (!string.IsNullOrWhiteSpace(entidade)) consulta = consulta.Where(r => r.Entidade == entidade);
        if (!string.IsNullOrWhiteSpace(busca))
        {
            var b = busca.Trim();
            consulta = consulta.Where(r => r.Detalhe.Contains(b));
        }

        var total = await consulta.CountAsync(ct);
        pagina = Math.Max(1, pagina);
        var itens = await consulta.OrderByDescending(r => r.Em)
            .Skip((pagina - 1) * TamanhoDaPagina).Take(TamanhoDaPagina)
            .Select(r => new { r.Id, Em = r.Em, r.UsuarioId, r.Acao, r.Entidade, r.EntidadeId, r.Detalhe })
            .ToListAsync(ct);

        var acoes = await contexto.RegistrosDeAuditoria.AsNoTracking().Select(r => r.Acao).Distinct().OrderBy(x => x).ToListAsync(ct);
        var entidades = await contexto.RegistrosDeAuditoria.AsNoTracking().Select(r => r.Entidade).Distinct().OrderBy(x => x).ToListAsync(ct);

        return CustomResponse(new
        {
            Itens = itens.Select(i => new { i.Id, Em = DateTime.SpecifyKind(i.Em, DateTimeKind.Utc), i.UsuarioId, i.Acao, i.Entidade, i.EntidadeId, i.Detalhe }),
            Total = total,
            Pagina = pagina,
            TamanhoDaPagina,
            Acoes = acoes,
            Entidades = entidades,
        });
    }
}
