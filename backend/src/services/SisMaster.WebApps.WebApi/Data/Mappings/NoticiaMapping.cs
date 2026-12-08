using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SisMaster.WebApps.WebApi.Domain.Associacao;
using SisMaster.WebApps.WebApi.Domain.Noticias;

namespace SisMaster.WebApps.WebApi.Data.Mappings;

public class NoticiaMapping : IEntityTypeConfiguration<Noticia>
{
    public void Configure(EntityTypeBuilder<Noticia> builder)
    {
        builder.ToTable("Noticias");
        builder.HasKey(n => n.Id);
        builder.Property(n => n.Titulo).HasMaxLength(Noticia.TamanhoMaximoDoTitulo).IsRequired();
        builder.Property(n => n.Resumo).HasMaxLength(Noticia.TamanhoMaximoDoResumo);
        builder.Property(n => n.Conteudo).IsRequired();
        builder.Property(n => n.Capa);
        builder.Property(n => n.CapaTipo).HasMaxLength(20);
        builder.HasIndex(n => new { n.AssociacaoId, n.PublicadaEm });
        builder.HasOne<Associacao>().WithMany().HasForeignKey(n => n.AssociacaoId).OnDelete(DeleteBehavior.Cascade);
        builder.Ignore(n => n.Publicada);
        builder.Ignore(n => n.TemCapa);
        builder.Ignore(n => n.Notificacoes);
    }
}
