using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SisMaster.WebApps.WebApi.Domain.Associacao;

namespace SisMaster.WebApps.WebApi.Data.Mappings;

public class MandatoMapping : IEntityTypeConfiguration<Mandato>
{
    public void Configure(EntityTypeBuilder<Mandato> builder)
    {
        builder.ToTable("Mandatos");
        builder.HasKey(m => m.Id);
        builder.Property(m => m.Nome).HasMaxLength(50).IsRequired();
        builder.Property(m => m.Inicio).IsRequired();
        builder.Property(m => m.Fim).IsRequired();
        builder.HasOne<Associacao>().WithMany().HasForeignKey(m => m.AssociacaoId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(m => new { m.AssociacaoId, m.Inicio });
        builder.Ignore(m => m.Notificacoes);
    }
}

public class CargoDoMandatoMapping : IEntityTypeConfiguration<CargoDoMandato>
{
    public void Configure(EntityTypeBuilder<CargoDoMandato> builder)
    {
        builder.ToTable("CargosDoMandato");
        builder.HasKey(c => c.Id);
        builder.Property(c => c.Cargo).HasMaxLength(60).IsRequired();
        builder.Property(c => c.Nome).HasMaxLength(150);
        builder.HasOne<Mandato>().WithMany().HasForeignKey(c => c.MandatoId).OnDelete(DeleteBehavior.Cascade);
        builder.HasIndex(c => new { c.MandatoId, c.Ordem });
        builder.Ignore(c => c.Notificacoes);
    }
}
