using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SisMaster.WebApps.WebApi.Domain.Associacao;
using SisMaster.WebApps.WebApi.Domain.Faturamento;

namespace SisMaster.WebApps.WebApi.Data.Mappings;

public class CustoDoSistemaMapping : IEntityTypeConfiguration<CustoDoSistema>
{
    public void Configure(EntityTypeBuilder<CustoDoSistema> builder)
    {
        builder.ToTable("CustosDoSistema");
        builder.HasKey(c => c.Id);
        builder.Property(c => c.Descricao).HasMaxLength(150).IsRequired();
        builder.Property(c => c.Categoria).HasConversion<string>().HasMaxLength(20).IsRequired();
        builder.Property(c => c.Periodicidade).HasConversion<string>().HasMaxLength(10).IsRequired();
        builder.Property(c => c.Valor).HasPrecision(12, 2).IsRequired();
        builder.Property(c => c.Observacao).HasMaxLength(200);
        builder.Ignore(c => c.Notificacoes);
    }
}

public class ParametrosDeCobrancaMapping : IEntityTypeConfiguration<ParametrosDeCobranca>
{
    public void Configure(EntityTypeBuilder<ParametrosDeCobranca> builder)
    {
        builder.ToTable("ParametrosDeCobranca");
        builder.HasKey(p => p.Id);
        builder.Property(p => p.MargemPercentual).HasPrecision(7, 2).IsRequired();
        builder.HasOne<PeriodoDaAssociacao>().WithMany().HasForeignKey(p => p.PeriodoId).OnDelete(DeleteBehavior.Cascade);
        builder.HasIndex(p => p.PeriodoId).IsUnique();
        builder.Ignore(p => p.Notificacoes);
    }
}

public class CobrancaDoPeriodoMapping : IEntityTypeConfiguration<CobrancaDoPeriodo>
{
    public void Configure(EntityTypeBuilder<CobrancaDoPeriodo> builder)
    {
        builder.ToTable("CobrancasDoPeriodo");
        builder.HasKey(c => c.Id);
        builder.Property(c => c.GeradaPor).HasMaxLength(100);
        builder.Property(c => c.CustoDoPeriodo).HasPrecision(12, 2).IsRequired();
        builder.Property(c => c.MargemPercentual).HasPrecision(7, 2).IsRequired();
        builder.Property(c => c.ValorBase).HasPrecision(12, 2).IsRequired();
        builder.Property(c => c.ValorCobrado).HasPrecision(12, 2).IsRequired();
        builder.Property(c => c.Observacao).HasMaxLength(200);
        builder.Ignore(c => c.Total);
        builder.HasOne<PeriodoDaAssociacao>().WithMany().HasForeignKey(c => c.PeriodoId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(c => new { c.PeriodoId, c.Numero }).IsUnique();
        builder.Ignore(c => c.Notificacoes);
    }
}

public class PagamentoDaCobrancaMapping : IEntityTypeConfiguration<PagamentoDaCobranca>
{
    public void Configure(EntityTypeBuilder<PagamentoDaCobranca> builder)
    {
        builder.ToTable("PagamentosDaCobranca");
        builder.HasKey(p => p.Id);
        builder.Property(p => p.Forma).HasConversion<string>().HasMaxLength(20).IsRequired();
        builder.Property(p => p.Valor).HasPrecision(12, 2).IsRequired();
        builder.Property(p => p.Observacao).HasMaxLength(200);
        builder.Property(p => p.RegistradoPor).HasMaxLength(100);
        builder.Property(p => p.MotivoEstorno).HasMaxLength(200);
        builder.Ignore(p => p.Ativo);
        builder.HasOne<PeriodoDaAssociacao>().WithMany().HasForeignKey(p => p.PeriodoId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(p => p.PeriodoId);
        builder.Ignore(p => p.Notificacoes);
    }
}
