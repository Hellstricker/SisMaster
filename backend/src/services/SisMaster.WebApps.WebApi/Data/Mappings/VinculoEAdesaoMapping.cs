using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SisMaster.WebApps.WebApi.Domain.Associacao;
using SisMaster.WebApps.WebApi.Domain.Participantes;

namespace SisMaster.WebApps.WebApi.Data.Mappings;

public class AdesaoMapping : IEntityTypeConfiguration<Adesao>
{
    public void Configure(EntityTypeBuilder<Adesao> builder)
    {
        builder.ToTable("Adesoes");
        builder.HasKey(a => a.Id);
        builder.Property(a => a.Status).HasConversion<string>().HasMaxLength(30).IsRequired();
        builder.Property(a => a.MotivoRecusa).HasMaxLength(500);
        builder.HasOne<Pessoa>().WithMany().HasForeignKey(a => a.PessoaId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<PeriodoDaAssociacao>().WithMany().HasForeignKey(a => a.PeriodoId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(a => a.InscricaoId).IsUnique();
        builder.HasIndex(a => new { a.PeriodoId, a.PessoaId });
        builder.Ignore(a => a.Efetivada);
        builder.Ignore(a => a.Notificacoes);
    }
}

public class VinculoMapping : IEntityTypeConfiguration<Vinculo>
{
    public void Configure(EntityTypeBuilder<Vinculo> builder)
    {
        builder.ToTable("Vinculos");
        builder.HasKey(v => v.Id);
        builder.Property(v => v.Origem).HasMaxLength(30).IsRequired();
        builder.HasOne<Pessoa>().WithMany().HasForeignKey(v => v.PessoaId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<PeriodoDaAssociacao>().WithMany().HasForeignKey(v => v.PeriodoId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(v => new { v.PessoaId, v.PeriodoId }).IsUnique();
        builder.Ignore(v => v.Notificacoes);
    }
}
