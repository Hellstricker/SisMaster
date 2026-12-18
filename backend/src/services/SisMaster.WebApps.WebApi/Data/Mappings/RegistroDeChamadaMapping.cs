using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SisMaster.WebApps.WebApi.Domain.Logs;

namespace SisMaster.WebApps.WebApi.Data.Mappings;

public class RegistroDeChamadaMapping : IEntityTypeConfiguration<RegistroDeChamada>
{
    public void Configure(EntityTypeBuilder<RegistroDeChamada> builder)
    {
        builder.ToTable("RegistrosDeChamada");
        builder.HasKey(r => r.Id);
        builder.Property(r => r.Em).IsRequired();
        builder.Property(r => r.Provedor).HasMaxLength(20).IsRequired();
        builder.Property(r => r.Operacao).HasMaxLength(40).IsRequired();
        builder.Property(r => r.Metodo).HasMaxLength(10).IsRequired();
        builder.Property(r => r.Url).HasMaxLength(500).IsRequired();
        builder.Property(r => r.Requisicao).HasMaxLength(RegistroDeChamada.LimiteDoTexto + 20).IsRequired();
        builder.Property(r => r.Resposta).HasMaxLength(RegistroDeChamada.LimiteDoTexto + 20).IsRequired();
        builder.HasIndex(r => r.Em);
        builder.HasIndex(r => new { r.AssociacaoId, r.Em });
        builder.Ignore(r => r.Notificacoes);
    }
}
