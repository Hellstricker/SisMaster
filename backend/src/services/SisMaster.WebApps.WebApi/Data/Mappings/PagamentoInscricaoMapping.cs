using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SisMaster.WebApps.WebApi.Domain.Participantes;

namespace SisMaster.WebApps.WebApi.Data.Mappings;

public class PagamentoInscricaoMapping : IEntityTypeConfiguration<PagamentoInscricao>
{
    public void Configure(EntityTypeBuilder<PagamentoInscricao> builder)
    {
        builder.ToTable("PagamentosInscricao");

        builder.HasKey(p => p.Id);

        builder.Property(p => p.Tipo).HasConversion<string>().HasMaxLength(20).IsRequired();
        builder.Property(p => p.Valor).HasPrecision(10, 2).IsRequired();
        builder.Property(p => p.ValorAnuidade).HasPrecision(10, 2).HasDefaultValue(0m);
        builder.Property(p => p.ExcedenteRecebido).HasPrecision(10, 2).HasDefaultValue(0m);
        builder.Property(p => p.ExcedenteNota).HasMaxLength(200);
        builder.Ignore(p => p.ExcedenteEmAberto);
        builder.Property(p => p.Data).IsRequired();
        builder.Property(p => p.ComprovanteNome).HasMaxLength(150);

        builder.HasIndex(p => p.InscricaoId);

        builder.Ignore(p => p.Notificacoes);
    }
}
