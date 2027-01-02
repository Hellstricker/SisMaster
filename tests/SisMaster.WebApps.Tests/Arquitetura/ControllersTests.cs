using System.Reflection;
using FluentAssertions;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SisMaster.Core.Communications;
using SisMaster.WebApps.WebApi.Controllers;
using Xunit;

namespace SisMaster.WebApps.Tests.Arquitetura;

/// <summary>
/// Regra de arquitetura (documents/plano-modulos-associacao.md, seção 13): o controller fala só com o serviço de aplicação e DTOs.
/// Não pode depender de DbContext, repositório/entidade, mediator, comando nem consulta. As violações de hoje estão numa lista que
/// só pode DIMINUIR: violação nova falha o teste, e violação corrigida obriga a tirar a linha da lista.
/// </summary>
public class ControllersTests
{
    private static readonly string[] Categorias = ["DbContext", "Mediator", "Dominio", "Dados", "Comando", "Consulta"];

    [Fact]
    public void Controller_nao_ganha_dependencia_proibida_nova()
    {
        var novas = Violacoes().Except(Baseline).OrderBy(x => x).ToList();
        novas.Should().BeEmpty("o controller deve usar só o serviço de aplicação (ver plano de módulos, seção 13). Violação nova: {0}", string.Join(", ", novas));
    }

    [Fact]
    public void Lista_de_violacoes_antigas_so_diminui()
    {
        var corrigidas = Baseline.Except(Violacoes()).OrderBy(x => x).ToList();
        corrigidas.Should().BeEmpty("já foram corrigidas: tire da lista ControllersTests.Baseline para a regra apertar: {0}", string.Join(", ", corrigidas));
    }

    private static HashSet<string> Violacoes()
    {
        var resultado = new HashSet<string>();
        var controllers = typeof(AssociacoesController).Assembly.GetTypes()
            .Where(t => t.Namespace == typeof(AssociacoesController).Namespace && !t.IsAbstract && typeof(ControllerBase).IsAssignableFrom(t));
        foreach (var c in controllers)
        {
            var tipos = c.GetConstructors().SelectMany(k => k.GetParameters()).Select(p => p.ParameterType)
                .Concat(c.GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly).SelectMany(m => m.GetParameters()).Select(p => p.ParameterType));
            foreach (var tipo in tipos)
            {
                var categoria = Categoria(tipo);
                if (categoria is not null) resultado.Add($"{c.Name}:{categoria}");
            }
        }
        return resultado;
    }

    private static string? Categoria(Type tipo)
    {
        if (tipo.IsGenericType) tipo = tipo.GetGenericArguments().FirstOrDefault() ?? tipo;
        if (typeof(DbContext).IsAssignableFrom(tipo)) return "DbContext";
        if (tipo == typeof(IMediatorHandler)) return "Mediator";
        var ns = tipo.Namespace ?? "";
        if (ns.StartsWith("SisMaster.WebApps.WebApi.Application.Commands")) return "Comando";
        if (ns.StartsWith("SisMaster.WebApps.WebApi.Application.Queries")) return "Consulta";
        if (ns.StartsWith("SisMaster.WebApps.WebApi.Data")) return "Dados";
        if (ns.StartsWith("SisMaster.WebApps.WebApi.Domain")) return "Dominio";
        return null;
    }

    // Gerada pela própria regra em 2027-01-02. Só apagar linhas, nunca acrescentar.
    private static readonly HashSet<string> Baseline = new()
    {
        "AcessosAoSiteController:DbContext",
        "ArbitrosController:Consulta",
        "AssociacoesController:Comando",
        "AssociacoesController:Consulta",
        "AssociacoesController:Dominio",
        "AssociacoesController:Mediator",
        "AssociacoesDoPeriodoController:DbContext",
        "AssociacoesDoPeriodoController:Dominio",
        "AvisoDePagamentoController:Dominio",
        "CampeonatosController:Comando",
        "CampeonatosController:Dominio",
        "CampeonatosController:Mediator",
        "CobrancaDoSistemaController:DbContext",
        "CobrancaDoSistemaController:Dominio",
        "ComprovantesController:DbContext",
        "ContadoresDaGestaoController:DbContext",
        "ContasDoSiteController:DbContext",
        "DescontosIndividuaisController:Dominio",
        "EquipesController:Comando",
        "EquipesController:Dominio",
        "EquipesController:Mediator",
        "EquipesInscritasController:Mediator",
        "FasesController:Comando",
        "FasesController:Consulta",
        "FasesController:Dominio",
        "FasesController:Mediator",
        "InscricoesController:Comando",
        "InscricoesController:Consulta",
        "InscricoesController:Dominio",
        "InscricoesController:Mediator",
        "JogosController:Comando",
        "JogosController:Consulta",
        "JogosController:Dominio",
        "JogosController:Mediator",
        "LogsController:DbContext",
        "MailingController:Dominio",
        "MandatosController:DbContext",
        "MandatosController:Dominio",
        "MinhaAssociacaoController:DbContext",
        "MinhaAssociacaoController:Dominio",
        "NoticiasController:DbContext",
        "NoticiasController:Dominio",
        "PagamentosDaAssociacaoController:Dominio",
        "PedidosDeCorrecaoController:Dominio",
        "PeriodosController:DbContext",
        "PeriodosController:Dominio",
        "PublicoController:Consulta",
        "SumulasController:Comando",
        "SumulasController:Consulta",
        "SumulasController:Dominio",
        "SumulasController:Mediator",
        "TemporadaCategoriasController:Dominio",
        "TemporadasController:Comando",
        "TemporadasController:Consulta",
        "TemporadasController:Dominio",
        "TemporadasController:Mediator",
        "TransmissaoController:Consulta",
        "VisitasController:DbContext",
    };
}
