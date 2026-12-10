using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SisMaster.WebApps.WebApi.Domain.Associacao;

namespace SisMaster.WebApps.WebApi.Data.Mappings;

public class CargoDoPeriodoMapping : IEntityTypeConfiguration<CargoDoPeriodo>
{
    public void Configure(EntityTypeBuilder<CargoDoPeriodo> builder)
    {
        builder.ToTable("CargosDoPeriodo");
        builder.HasKey(c => c.Id);
        builder.Property(c => c.Cargo).HasMaxLength(60).IsRequired();
        builder.Property(c => c.Nome).HasMaxLength(150);
        builder.HasOne<PeriodoDaAssociacao>().WithMany().HasForeignKey(c => c.PeriodoId).OnDelete(DeleteBehavior.Cascade);
        builder.HasIndex(c => new { c.PeriodoId, c.Ordem });
        builder.Ignore(c => c.Notificacoes);
    }
}

public class DespesaDoPeriodoMapping : IEntityTypeConfiguration<DespesaDoPeriodo>
{
    public void Configure(EntityTypeBuilder<DespesaDoPeriodo> builder)
    {
        builder.ToTable("DespesasDoPeriodo");
        builder.HasKey(d => d.Id);
        builder.Property(d => d.Descricao).HasMaxLength(150).IsRequired();
        builder.Property(d => d.Categoria).HasConversion<string>().HasMaxLength(20).IsRequired();
        builder.Property(d => d.Valor).HasPrecision(12, 2).IsRequired();
        builder.Property(d => d.Referencia).HasMaxLength(100);
        builder.HasOne<PeriodoDaAssociacao>().WithMany().HasForeignKey(d => d.PeriodoId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne<Temporada>().WithMany().HasForeignKey(d => d.TemporadaId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(d => new { d.PeriodoId, d.Data });
        builder.Ignore(d => d.Notificacoes);
    }
}

public class ComprovanteDeDespesaMapping : IEntityTypeConfiguration<ComprovanteDeDespesa>
{
    public void Configure(EntityTypeBuilder<ComprovanteDeDespesa> builder)
    {
        builder.ToTable("ComprovantesDeDespesa");
        builder.HasKey(c => c.Id);
        builder.Property(c => c.Dados).IsRequired();
        builder.Property(c => c.Tipo).HasMaxLength(30).IsRequired();
        builder.Property(c => c.NomeOriginal).HasMaxLength(150).IsRequired();
        builder.Property(c => c.EnviadoPor).HasMaxLength(100);
        builder.HasOne<DespesaDoPeriodo>().WithMany().HasForeignKey(c => c.DespesaId).OnDelete(DeleteBehavior.Cascade);
        builder.HasIndex(c => c.DespesaId);
        builder.Ignore(c => c.Notificacoes);
    }
}
