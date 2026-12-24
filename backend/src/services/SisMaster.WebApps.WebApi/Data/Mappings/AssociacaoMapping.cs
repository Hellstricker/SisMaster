using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SisMaster.WebApps.WebApi.Domain.Associacao;

namespace SisMaster.WebApps.WebApi.Data.Mappings;

public class AssociacaoMapping : IEntityTypeConfiguration<Associacao>
{
    public void Configure(EntityTypeBuilder<Associacao> builder)
    {
        builder.ToTable("Associacoes");

        builder.HasKey(a => a.Id);

        builder.Property(a => a.Nome).HasMaxLength(150).IsRequired();
        builder.Property(a => a.Sigla).HasMaxLength(10).IsRequired();
        builder.Property(a => a.Uf).HasMaxLength(2).IsRequired();
        builder.Property(a => a.Ativa).IsRequired();
        builder.Property(a => a.ChavePix).HasMaxLength(100);
        builder.Property(a => a.FavorecidoPix).HasMaxLength(150);
        builder.Property(a => a.BancoPix).HasMaxLength(100);
        builder.Property(a => a.PagamentoOnlineProvedor).HasMaxLength(30);
        builder.Property(a => a.PagamentoOnlineParcelasAssociacao).HasDefaultValue(12);
        builder.Property(a => a.PagamentoOnlineParcelasTorneio).HasDefaultValue(12);
        builder.Property(a => a.PagamentoOnlineParcelasCustosFinais).HasDefaultValue(12);
        builder.Property(a => a.PagamentoOnlineValidadePadraoEmDias).HasDefaultValue(7);
        builder.Property(a => a.PagamentoOnlinePessoaPodeGerar).HasDefaultValue(true);
        builder.Property(a => a.PagamentoOnlineBaixaAutomatica).HasDefaultValue(true);
        builder.Property(a => a.PagamentoOnlineAceitaCartao).HasDefaultValue(true);
        builder.Property(a => a.PagamentoOnlineAceitaPix).HasDefaultValue(true);
        builder.Property(a => a.AoVivoNoSite).HasDefaultValue(true);

        builder.HasMany(a => a.Campeonatos)
               .WithOne(c => c.Associacao)
               .HasForeignKey(c => c.AssociacaoId);

        builder.Ignore(a => a.Notificacoes);
    }
}
