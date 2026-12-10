using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SisMaster.WebApps.WebApi.Domain.Associacao;

namespace SisMaster.WebApps.WebApi.Data.Mappings;

public class PaginaPublicaMapping : IEntityTypeConfiguration<PaginaPublica>
{
    public void Configure(EntityTypeBuilder<PaginaPublica> builder)
    {
        builder.ToTable("PaginasPublicas");
        builder.HasKey(p => p.Id);
        builder.HasIndex(p => p.AssociacaoId).IsUnique();   // uma página por associação
        builder.Property(p => p.Missao).HasMaxLength(160);
        builder.Property(p => p.QuemSomos).HasMaxLength(2000);
        builder.Property(p => p.GestaoDaDiretoria).HasMaxLength(30);
        builder.Property(p => p.Whatsapp).HasMaxLength(30);
        builder.Property(p => p.Instagram).HasMaxLength(60);
        builder.Property(p => p.Email).HasMaxLength(150);
        builder.Property(p => p.OndeJogamos).HasMaxLength(150);
        builder.Property(p => p.Cnpj).HasMaxLength(18);
        builder.Property(p => p.Endereco).HasMaxLength(200);
        builder.Property(p => p.EncarregadoDeDados).HasMaxLength(100);
        builder.Property(p => p.EmailPrivacidade).HasMaxLength(150);
        builder.Property(p => p.ForoCidade).HasMaxLength(100);

        builder.HasOne<Associacao>().WithMany().HasForeignKey(p => p.AssociacaoId).OnDelete(DeleteBehavior.Cascade);
        builder.Ignore(p => p.Notificacoes);
    }
}
