using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SisMaster.WebApps.WebApi.Domain.Logs;

namespace SisMaster.WebApps.WebApi.Data.Mappings;

public class RegistroDeErroMapping : IEntityTypeConfiguration<RegistroDeErro>
{
    public void Configure(EntityTypeBuilder<RegistroDeErro> builder)
    {
        builder.ToTable("RegistrosDeErro");
        builder.HasKey(r => r.Id);
        builder.Property(r => r.Em).IsRequired();
        builder.Property(r => r.Gravidade).HasConversion<string>().HasMaxLength(10).IsRequired();
        builder.Property(r => r.Origem).HasMaxLength(60).IsRequired();
        builder.Property(r => r.Modelo).HasMaxLength(300).IsRequired();
        builder.Property(r => r.Mensagem).HasMaxLength(1000).IsRequired();
        builder.Property(r => r.Detalhe).HasMaxLength(2000);
        builder.HasIndex(r => r.Em);
        builder.HasIndex(r => new { r.AssociacaoId, r.Em });
        builder.Ignore(r => r.Notificacoes);
    }
}
