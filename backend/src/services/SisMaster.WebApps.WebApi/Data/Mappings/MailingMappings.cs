using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SisMaster.WebApps.WebApi.Domain.Associacao;
using SisMaster.WebApps.WebApi.Domain.Mailing;

namespace SisMaster.WebApps.WebApi.Data.Mappings;

public class ConfiguracaoDeMailingMapping : IEntityTypeConfiguration<ConfiguracaoDeMailing>
{
    public void Configure(EntityTypeBuilder<ConfiguracaoDeMailing> builder)
    {
        builder.ToTable("ConfiguracoesDeMailing");
        builder.HasKey(c => c.Id);
        builder.Property(c => c.ChaveProtegida).HasMaxLength(500).IsRequired();
        builder.Property(c => c.Servidor).HasMaxLength(20).IsRequired();
        builder.Property(c => c.IdDoPublico).HasMaxLength(50);
        builder.Property(c => c.NomeDoRemetente).HasMaxLength(ConfiguracaoDeMailing.TamanhoMaximoDoNome).IsRequired();
        builder.Property(c => c.EmailDoRemetente).HasMaxLength(254).IsRequired();
        builder.HasIndex(c => c.AssociacaoId).IsUnique();
        builder.HasOne<Associacao>().WithMany().HasForeignKey(c => c.AssociacaoId).OnDelete(DeleteBehavior.Cascade);
        builder.Ignore(c => c.Notificacoes);
    }
}

public class CampanhaDeMailingMapping : IEntityTypeConfiguration<CampanhaDeMailing>
{
    public void Configure(EntityTypeBuilder<CampanhaDeMailing> builder)
    {
        builder.ToTable("CampanhasDeMailing");
        builder.HasKey(c => c.Id);
        builder.Property(c => c.Assunto).HasMaxLength(CampanhaDeMailing.TamanhoMaximoDoAssunto).IsRequired();
        builder.Property(c => c.Mensagem).HasMaxLength(CampanhaDeMailing.TamanhoMaximoDaMensagem).IsRequired();
        builder.Property(c => c.TextoDoBotao).HasMaxLength(CampanhaDeMailing.TamanhoMaximoDoBotao).IsRequired();
        builder.Property(c => c.Destino).HasConversion<string>().HasMaxLength(20);
        builder.Property(c => c.EnderecoDoDestino).HasMaxLength(CampanhaDeMailing.TamanhoMaximoDoEndereco);
        builder.Property(c => c.IdNoMailchimp).HasMaxLength(50).IsRequired();
        builder.Property(c => c.Situacao).HasConversion<string>().HasMaxLength(20);
        builder.Property(c => c.DisparadaPor).HasMaxLength(150);
        builder.HasIndex(c => new { c.AssociacaoId, c.CriadaEm });
        builder.HasOne<Associacao>().WithMany().HasForeignKey(c => c.AssociacaoId).OnDelete(DeleteBehavior.Cascade);
        builder.Ignore(c => c.Notificacoes);
    }
}

public class SaidaDoMailingMapping : IEntityTypeConfiguration<SaidaDoMailing>
{
    public void Configure(EntityTypeBuilder<SaidaDoMailing> builder)
    {
        builder.ToTable("SaidasDoMailing");
        builder.HasKey(s => s.Id);
        builder.Property(s => s.Email).HasMaxLength(254).IsRequired();
        builder.Property(s => s.Motivo).HasConversion<string>().HasMaxLength(20);
        builder.HasIndex(s => new { s.AssociacaoId, s.Email }).IsUnique();
        builder.HasOne<Associacao>().WithMany().HasForeignKey(s => s.AssociacaoId).OnDelete(DeleteBehavior.Cascade);
        builder.Ignore(s => s.Notificacoes);
    }
}
