using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SisMaster.WebApps.WebApi.Domain.Participantes;

namespace SisMaster.WebApps.WebApi.Data.Mappings;

public class ComprovanteDePagamentoMapping : IEntityTypeConfiguration<ComprovanteDePagamento>
{
    public void Configure(EntityTypeBuilder<ComprovanteDePagamento> builder)
    {
        builder.ToTable("ComprovantesDePagamento");

        builder.HasKey(c => c.Id);

        builder.Property(c => c.Dados).IsRequired();
        builder.Property(c => c.Tipo).HasMaxLength(40).IsRequired();
        builder.Property(c => c.NomeOriginal).HasMaxLength(150).IsRequired();
        builder.Property(c => c.Hash).HasMaxLength(64).IsRequired();
        builder.Property(c => c.EnviadoPor).HasMaxLength(100);

        builder.Property(c => c.ValorInformado).HasPrecision(10, 2);

        builder.HasIndex(c => c.Hash);
        builder.HasIndex(c => c.InscricaoId);

        builder.Ignore(c => c.Notificacoes);
    }
}
