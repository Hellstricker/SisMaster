using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using SisMaster.WebApps.WebApi.Data;
using Xunit;

namespace SisMaster.WebApps.Tests.Infra;

/// <summary>Trava: o modelo do código e o snapshot das migrations têm de andar juntos (não conecta em banco nenhum).</summary>
public class MigracoesTests
{
    [Fact]
    public void O_modelo_nao_tem_mudanca_sem_migration()
    {
        var opcoes = new DbContextOptionsBuilder<CampeonatoDbContext>()
            .UseSqlServer("Server=nao-conecta;Database=nao-existe;User Id=x;Password=x;TrustServerCertificate=True").Options;
        using var contexto = new CampeonatoDbContext(opcoes);

        contexto.Database.HasPendingModelChanges().Should().BeFalse(
            "alguma entidade ou mapeamento mudou sem migration: rode 'dotnet ef migrations add' (ou desfaça a mudança)");
    }
}
