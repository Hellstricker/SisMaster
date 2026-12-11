using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SisMaster.WebApps.WebApi.Domain.Participantes;

namespace SisMaster.WebApps.WebApi.Data.Mappings;

public class PedidoDeCorrecaoDeDadosMapping : IEntityTypeConfiguration<PedidoDeCorrecaoDeDados>
{
    public void Configure(EntityTypeBuilder<PedidoDeCorrecaoDeDados> builder)
    {
        builder.ToTable("PedidosDeCorrecaoDeDados");
        builder.HasKey(p => p.Id);
        builder.Property(p => p.Campo).HasConversion<string>().HasMaxLength(20).IsRequired();
        builder.Property(p => p.Situacao).HasConversion<string>().HasMaxLength(20).IsRequired();
        builder.Property(p => p.ValorAtual).HasMaxLength(150).IsRequired();
        builder.Property(p => p.ValorNovo).HasMaxLength(150).IsRequired();
        builder.Property(p => p.Motivo).HasMaxLength(300).IsRequired();
        builder.Property(p => p.DecididoPor).HasMaxLength(100);
        builder.Property(p => p.MotivoDaDecisao).HasMaxLength(300);
        builder.HasOne<Pessoa>().WithMany().HasForeignKey(p => p.PessoaId).OnDelete(DeleteBehavior.Cascade);
        builder.HasIndex(p => new { p.PessoaId, p.Situacao });
        builder.Ignore(p => p.Notificacoes);
    }
}
