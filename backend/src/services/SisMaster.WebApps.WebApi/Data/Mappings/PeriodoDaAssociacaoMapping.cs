using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SisMaster.WebApps.WebApi.Domain.Associacao;

namespace SisMaster.WebApps.WebApi.Data.Mappings;

public class PeriodoDaAssociacaoMapping : IEntityTypeConfiguration<PeriodoDaAssociacao>
{
    public void Configure(EntityTypeBuilder<PeriodoDaAssociacao> builder)
    {
        builder.ToTable("PeriodosDaAssociacao");
        builder.HasKey(p => p.Id);
        builder.Property(p => p.Nome).HasMaxLength(50).IsRequired();
        builder.Property(p => p.Inicio).IsRequired();
        builder.Property(p => p.Fim).IsRequired();
        builder.Property(p => p.Anuidade).HasPrecision(10, 2);
        builder.Property(p => p.ContasFechadasPor).HasMaxLength(100);
        builder.Ignore(p => p.ContasFechadas);
        builder.Property(p => p.OcultoNoAssocieSe).HasDefaultValue(false);

        builder.HasOne<Mandato>().WithMany().HasForeignKey(p => p.MandatoId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(p => p.MandatoId);
        builder.HasOne(p => p.Associacao).WithMany().HasForeignKey(p => p.AssociacaoId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(p => new { p.AssociacaoId, p.Inicio });

        builder.Ignore(p => p.Notificacoes);
    }
}
