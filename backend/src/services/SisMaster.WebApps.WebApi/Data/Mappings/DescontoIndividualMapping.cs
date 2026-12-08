using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SisMaster.WebApps.WebApi.Domain.Associacao;
using SisMaster.WebApps.WebApi.Domain.Participantes;

namespace SisMaster.WebApps.WebApi.Data.Mappings;

public class TipoDeDescontoIndividualMapping : IEntityTypeConfiguration<TipoDeDescontoIndividual>
{
    public void Configure(EntityTypeBuilder<TipoDeDescontoIndividual> builder)
    {
        builder.ToTable("TiposDeDescontoIndividual");
        builder.HasKey(t => t.Id);
        builder.Property(t => t.Nome).HasMaxLength(TipoDeDescontoIndividual.TamanhoMaximoDoNome).IsRequired();
        builder.Property(t => t.Tipo).HasConversion<string>().HasMaxLength(20).IsRequired();
        builder.Property(t => t.Valor).HasPrecision(10, 2);
        builder.Property(t => t.Teto).HasPrecision(10, 2);
        builder.HasIndex(t => t.TemporadaId);
        builder.HasOne<Temporada>().WithMany().HasForeignKey(t => t.TemporadaId).OnDelete(DeleteBehavior.Cascade);
        builder.Ignore(t => t.Notificacoes);
    }
}

public class DescontoIndividualMapping : IEntityTypeConfiguration<DescontoIndividual>
{
    public void Configure(EntityTypeBuilder<DescontoIndividual> builder)
    {
        builder.ToTable("DescontosIndividuais");
        builder.HasKey(d => d.Id);
        builder.Property(d => d.Nome).HasMaxLength(TipoDeDescontoIndividual.TamanhoMaximoDoNome).IsRequired();
        builder.Property(d => d.Tipo).HasConversion<string>().HasMaxLength(20).IsRequired();
        builder.Property(d => d.Valor).HasPrecision(10, 2);
        builder.Property(d => d.Teto).HasPrecision(10, 2);
        builder.Property(d => d.Observacao).HasMaxLength(DescontoIndividual.TamanhoMaximoDaObservacao);
        builder.HasIndex(d => d.InscricaoId);
        builder.HasOne<Inscricao>().WithMany().HasForeignKey(d => d.InscricaoId).OnDelete(DeleteBehavior.Cascade);
        builder.Ignore(d => d.Notificacoes);
    }
}
