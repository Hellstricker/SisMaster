using System.Globalization;
using System.Text;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using SisMaster.WebApps.WebApi.Data;
using SisMaster.WebApps.WebApi.Domain.Auditoria;

namespace SisMaster.WebApps.WebApi.Application.Queries;

/// <summary>CPF e contato são opcionais: o padrão não leva dado pessoal além do nome.</summary>
public sealed record ColunasDosAssociados(bool Cpf, bool Contato);

/// <summary>
/// Exporta o quadro de associados do período em CSV (mesmo formato da exportação de inscrições: UTF-8 com marca, ";" e decimais com vírgula).
/// As linhas vêm do próprio quadro da tela, então lista e arquivo nunca divergem. Cada exportação fica registrada na auditoria.
/// </summary>
public class ExportacaoDeAssociadosDoPeriodoQuery(Services.PeriodosServico periodos, CampeonatoDbContext contexto, IAuditoria auditoria)
{
    private static readonly CultureInfo Pt = new("pt-BR");

    public async Task<ArquivoExportado?> ExecutarAsync(Guid associacaoId, Guid periodoId, ColunasDosAssociados colunas, CancellationToken ct = default)
    {
        var quadro = await periodos.AssociadosAsync(associacaoId, periodoId, ct);
        if (quadro is null) return null;
        var json = JsonSerializer.SerializeToElement(quadro);
        var periodo = json.GetProperty("Periodo");
        var associados = json.GetProperty("Associados").EnumerateArray().ToList();

        var contatos = new Dictionary<Guid, (string Email, string? Telefone, bool Whatsapp)>();
        if (colunas.Contato)
        {
            var ids = associados.Select(a => a.GetProperty("PessoaId").GetGuid()).ToList();
            contatos = await contexto.Pessoas.AsNoTracking().Where(p => ids.Contains(p.Id))
                .Select(p => new { p.Id, p.Email, p.Telefone, p.TelefoneWhatsapp }).ToDictionaryAsync(p => p.Id, p => (p.Email, p.Telefone, p.TelefoneWhatsapp), ct);
        }

        var cabecalho = new List<string> { "Nome" };
        if (colunas.Cpf) cabecalho.Add("CPF");
        if (colunas.Contato) cabecalho.AddRange(["E-mail", "Telefone", "Telefone é WhatsApp"]);
        cabecalho.AddRange(["Situação", "Associado desde", "Primeiro período", "Origem", "Pago"]);

        var linhas = new List<string> { string.Join(';', cabecalho) };
        foreach (var a in associados)
        {
            var campos = new List<string> { ExportacaoDeInscricoesQuery.Texto(a.GetProperty("Nome").GetString()) };
            if (colunas.Cpf) campos.Add(ExportacaoDeInscricoesQuery.Texto(a.GetProperty("Cpf").GetString()));
            if (colunas.Contato)
            {
                contatos.TryGetValue(a.GetProperty("PessoaId").GetGuid(), out var c);
                campos.AddRange([ExportacaoDeInscricoesQuery.Texto(c.Email), ExportacaoDeInscricoesQuery.Texto(c.Telefone), c.Telefone is null ? "" : c.Whatsapp ? "Sim" : "Não"]);
            }
            campos.Add(a.GetProperty("Renovou").GetBoolean() ? "Renovou" : "Novo");
            campos.Add(Data(a.GetProperty("Desde").GetString()));
            campos.Add(ExportacaoDeInscricoesQuery.Texto(a.GetProperty("PrimeiroPeriodo").GetString()));
            campos.Add(ExportacaoDeInscricoesQuery.Texto(a.GetProperty("Origem").GetString()));
            campos.Add(a.GetProperty("Pago").GetDecimal().ToString("0.00", Pt));
            linhas.Add(string.Join(';', campos));
        }

        var total = linhas.Count - 1;
        await auditoria.RegistrarEGravarAsync("ExportacaoDeAssociadosDoPeriodo", "PeriodoDaAssociacao", periodoId,
            $"{total} linhas. Colunas: nome/situação/origem{(colunas.Cpf ? ", CPF" : "")}{(colunas.Contato ? ", e-mail e telefone" : "")}", ct);

        var conteudo = Encoding.UTF8.GetPreamble().Concat(Encoding.UTF8.GetBytes(string.Join("\r\n", linhas) + "\r\n")).ToArray();
        return new ArquivoExportado(conteudo, $"associados-{periodo.GetProperty("Nome").GetString()?.Replace(' ', '-').Replace('/', '-')}.csv", total);
    }

    private static string Data(string? iso) => DateOnly.TryParseExact(iso, "yyyy-MM-dd", out var d) ? d.ToString("dd/MM/yyyy", Pt) : "";
}
