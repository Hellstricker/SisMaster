using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SisMaster.WebApi.Core.Autorizacao;
using SisMaster.WebApi.Core.Controllers;
using SisMaster.WebApi.Core.Usuarios;
using SisMaster.WebApps.WebApi.Data;
using SisMaster.WebApps.WebApi.Domain.Associacao;
using SisMaster.WebApps.WebApi.Domain.Logs;
using SisMaster.WebApps.WebApi.Domain.Participantes;

namespace SisMaster.WebApps.WebApi.Controllers;

/// <summary>
/// Números do menu lateral da Gestão. Dois contadores, ambos baratos (uma contagem cada):
/// "inicio" = pedidos de inscrição esperando análise nas associações da pessoa (temporadas não encerradas);
/// "logs" = erros (não avisos) das últimas 24 horas, só para o Administrador (null para os demais).
/// </summary>
[Route("api/gestao/contadores")]
public class ContadoresDaGestaoController(CampeonatoDbContext contexto, IAcessoDoUsuario acesso) : MainController
{
    [HttpGet]
    [Authorize(Policy = Politicas.Gestao)]
    public async Task<ActionResult> Obter(CancellationToken ct)
    {
        var permitidas = acesso.AssociacoesPermitidas?.ToList();

        var temporadas = from t in contexto.Temporadas.AsNoTracking()
                         join c in contexto.Campeonatos.AsNoTracking() on t.CampeonatoId equals c.Id
                         where t.Status != StatusTemporada.Encerrada && (permitidas == null || permitidas.Contains(c.AssociacaoId))
                         select t.Id;

        var pendentes = await contexto.InscricoesCategorias.AsNoTracking()
            .CountAsync(c => c.Status == StatusInscricaoCategoria.Pendente && temporadas.Contains(c.Inscricao.TemporadaId), ct);

        int? erros = null;
        if (acesso.EhAdministrador)
        {
            var desde = DateTime.UtcNow.AddHours(-24);
            erros = await contexto.RegistrosDeErro.AsNoTracking().CountAsync(r => r.Gravidade == GravidadeDoErro.Erro && r.Em >= desde, ct);
        }

        return CustomResponse(new { Inicio = pendentes, Logs = erros });
    }
}
