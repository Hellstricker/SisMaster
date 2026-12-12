using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SisMaster.WebApps.WebApi.Domain.Participantes;

namespace SisMaster.WebApps.WebApi.Data.Mappings;

public class PessoaMapping : IEntityTypeConfiguration<Pessoa>
{
    public void Configure(EntityTypeBuilder<Pessoa> builder)
    {
        builder.ToTable("Pessoas");

        builder.HasKey(p => p.Id);

        builder.Property(p => p.Nome).HasMaxLength(150).IsRequired();
        builder.Property(p => p.Nascimento).IsRequired();
        builder.Property(p => p.Sexo).HasConversion<string>().HasMaxLength(20).IsRequired();
        builder.Property(p => p.Email).HasMaxLength(150).IsRequired();
        builder.Property(p => p.Telefone).HasMaxLength(30);
        builder.Property(p => p.TelefoneWhatsapp).HasDefaultValue(false);
        builder.Property(p => p.Apelido).HasMaxLength(Pessoa.TamanhoMaximoDoApelido);
        builder.Property(p => p.Rg).HasMaxLength(20);
        builder.Property(p => p.Instagram).HasMaxLength(30);
        builder.Property(p => p.Cep).HasMaxLength(8);
        builder.Property(p => p.Logradouro).HasMaxLength(150);
        builder.Property(p => p.NumeroEndereco).HasMaxLength(20);
        builder.Property(p => p.Complemento).HasMaxLength(80);
        builder.Property(p => p.Bairro).HasMaxLength(80);
        builder.Property(p => p.Cidade).HasMaxLength(80);
        builder.Property(p => p.Uf).HasMaxLength(2);
        builder.HasOne(p => p.FichaDeSaude).WithOne().HasForeignKey<FichaDeSaude>(f => f.Id).OnDelete(DeleteBehavior.Cascade);
        builder.Navigation(p => p.FichaDeSaude).AutoInclude();
        builder.Property(p => p.ContaId).HasMaxLength(450);
        builder.Property(p => p.EmailAutorizadoParaLigacao).HasMaxLength(150);
        // Uma conta, um cadastro (só vale para os cadastros ligados).
        builder.HasIndex(p => p.ContaId).IsUnique().HasFilter("[ContaId] IS NOT NULL");

        builder.OwnsOne(p => p.Cpf, cpf =>
        {
            cpf.Property(c => c.Numero)
               .HasColumnName("Cpf")
               .HasMaxLength(11)
               .IsRequired();

            cpf.HasIndex(c => c.Numero).IsUnique();
        });

        builder.Ignore(p => p.Notificacoes);
    }
}
