using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SisMaster.WebApps.WebApi.Domain.Pagamentos;

namespace SisMaster.WebApps.WebApi.Data.Mappings;

public class CobrancaOnlineMapping : IEntityTypeConfiguration<CobrancaOnline>
{
    public void Configure(EntityTypeBuilder<CobrancaOnline> builder)
    {
        builder.ToTable("CobrancasOnline");
        builder.HasKey(c => c.Id);

        builder.Property(c => c.Provedor).HasMaxLength(30).IsRequired();
        builder.Property(c => c.IdExterno).HasMaxLength(100);
        builder.Property(c => c.Url).HasMaxLength(500);
        builder.Property(c => c.Valor).HasPrecision(10, 2);
        builder.Property(c => c.Descricao).HasMaxLength(100).IsRequired();
        builder.Property(c => c.Status).HasConversion<string>().HasMaxLength(20);
        builder.Property(c => c.Formas).HasConversion<int>();
        builder.Property(c => c.CriadaPor).HasMaxLength(100);
        builder.Property(c => c.Atencao).HasMaxLength(300);
        builder.Property(c => c.DetalheDoProvedor).HasMaxLength(4000);
        builder.Property(c => c.OrigemDaBaixa).HasMaxLength(100);
        builder.Property(c => c.OrigemDoEstorno).HasMaxLength(100);

        builder.HasMany(c => c.Itens).WithOne().HasForeignKey(i => i.CobrancaOnlineId).OnDelete(DeleteBehavior.Cascade);
        builder.Navigation(c => c.Itens).UsePropertyAccessMode(PropertyAccessMode.Field);

        builder.HasIndex(c => c.AssociacaoDoPeriodoId);
        builder.HasIndex(c => new { c.Provedor, c.IdExterno });
        builder.HasIndex(c => new { c.AssociacaoId, c.Provedor, c.Status });
        builder.HasIndex(c => new { c.Status, c.ProximaConsultaEm });

        builder.Ignore(c => c.Notificacoes);
    }
}

public class ItemDaCobrancaMapping : IEntityTypeConfiguration<ItemDaCobranca>
{
    public void Configure(EntityTypeBuilder<ItemDaCobranca> builder)
    {
        builder.ToTable("ItensDeCobrancaOnline");
        builder.HasKey(i => i.Id);
        builder.Property(i => i.Tipo).HasConversion<string>().HasMaxLength(10);
        builder.Property(i => i.Valor).HasPrecision(10, 2);
        builder.HasIndex(i => i.InscricaoId);
        builder.Ignore(i => i.Notificacoes);
    }
}

public class ContaDePagamentoMapping : IEntityTypeConfiguration<ContaDePagamento>
{
    public void Configure(EntityTypeBuilder<ContaDePagamento> builder)
    {
        builder.ToTable("ContasDePagamento");
        builder.HasKey(c => c.Id);
        builder.Property(c => c.Provedor).HasMaxLength(30).IsRequired();
        builder.Property(c => c.CredenciaisProtegidas).HasMaxLength(2000).IsRequired();
        builder.Property(c => c.UltimoTesteErro).HasMaxLength(300);
        builder.HasIndex(c => new { c.AssociacaoId, c.Provedor, c.Producao }).IsUnique();
        builder.HasOne<SisMaster.WebApps.WebApi.Domain.Associacao.Associacao>().WithMany().HasForeignKey(c => c.AssociacaoId).OnDelete(DeleteBehavior.Cascade);
        builder.Ignore(c => c.Notificacoes);
    }
}
