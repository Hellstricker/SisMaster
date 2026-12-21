using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SisMaster.WebApps.WebApi.Domain.Visitas;

namespace SisMaster.WebApps.WebApi.Data.Mappings;

public class VisitaAoSiteMapping : IEntityTypeConfiguration<VisitaAoSite>
{
    public void Configure(EntityTypeBuilder<VisitaAoSite> builder)
    {
        builder.ToTable("VisitasAoSite");
        builder.HasKey(v => v.Id);
        builder.Property(v => v.Dia).HasColumnType("date").IsRequired();
        builder.Property(v => v.Pagina).HasMaxLength(60).IsRequired();
        builder.Property(v => v.Codigo).HasColumnType("char(16)").IsRequired();
        builder.HasIndex(v => new { v.Dia, v.AssociacaoId });
        builder.Ignore(v => v.Notificacoes);
    }
}
