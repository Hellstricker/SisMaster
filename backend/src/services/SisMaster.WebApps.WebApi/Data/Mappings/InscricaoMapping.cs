using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SisMaster.WebApps.WebApi.Domain.Associacao;
using SisMaster.WebApps.WebApi.Domain.Participantes;

namespace SisMaster.WebApps.WebApi.Data.Mappings;

public class InscricaoMapping : IEntityTypeConfiguration<Inscricao>
{
    public void Configure(EntityTypeBuilder<Inscricao> builder)
    {
        builder.ToTable("Inscricoes");

        builder.HasKey(i => i.Id);

        builder.Property(i => i.Posicao).HasMaxLength(50);
        builder.Property(i => i.NomePlanoSaude).HasMaxLength(100);
        builder.Property(i => i.DataEnvio).IsRequired();
        builder.Property(i => i.ConsentimentoLgpdEm).IsRequired();
        builder.Property(i => i.VersaoTermos).HasMaxLength(20);
        builder.Property(i => i.Protocolo).HasMaxLength(20);
        builder.Property(i => i.Origem).HasConversion<string>().HasMaxLength(20).IsRequired().HasDefaultValue(OrigemDaInscricao.Diretoria);
        // Protocolo único por temporada; código de envio único (idempotência do envio pelo site).
        builder.HasIndex(i => new { i.TemporadaId, i.Protocolo }).IsUnique().HasFilter("[Protocolo] IS NOT NULL");
        builder.HasIndex(i => i.CodigoDeEnvio).IsUnique().HasFilter("[CodigoDeEnvio] IS NOT NULL");

        builder.HasOne(i => i.Pessoa)
               .WithMany()
               .HasForeignKey(i => i.PessoaId)
               .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(i => i.Temporada)
               .WithMany()
               .HasForeignKey(i => i.TemporadaId)
               .OnDelete(DeleteBehavior.Restrict);

        builder.HasMany(i => i.Categorias)
               .WithOne(c => c.Inscricao)
               .HasForeignKey(c => c.InscricaoId)
               .OnDelete(DeleteBehavior.Cascade);

        builder.Navigation(i => i.Categorias).UsePropertyAccessMode(PropertyAccessMode.Field);

        builder.HasMany(i => i.Lancamentos).WithOne().HasForeignKey(l => l.InscricaoId).OnDelete(DeleteBehavior.Cascade);
        builder.Navigation(i => i.Lancamentos).UsePropertyAccessMode(PropertyAccessMode.Field).AutoInclude();
        builder.Ignore(i => i.ValorTotal);
        builder.Ignore(i => i.ValorDesconto);
        builder.Ignore(i => i.ValorDescontoIndicacao);
        builder.Ignore(i => i.ValorDescontoIndividual);
        builder.Ignore(i => i.CobrancaGeradaEm);
        builder.Property(i => i.IndicadoPorTexto).HasMaxLength(Inscricao.TamanhoMaximoDoTextoDeIndicacao);
        // Quem indicou: outra ficha da mesma tabela. Restrict: apagar a ficha de quem indicou não leva as indicadas junto.
        builder.HasOne<Inscricao>()
               .WithMany()
               .HasForeignKey(i => i.IndicadoPorInscricaoId)
               .OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(i => i.IndicadoPorInscricaoId);
        builder.Ignore(i => i.ContaComoIndicacao);

        builder.HasMany(i => i.Pagamentos)
               .WithOne()
               .HasForeignKey(p => p.InscricaoId)
               .OnDelete(DeleteBehavior.Cascade);
        builder.Navigation(i => i.Pagamentos).UsePropertyAccessMode(PropertyAccessMode.Field);

        builder.Ignore(i => i.TaxaPaga);
        builder.Ignore(i => i.TotalPago);
        builder.Ignore(i => i.CobrancaGerada);
        builder.Ignore(i => i.ValorFinal);
        builder.Ignore(i => i.Saldo);
        builder.Ignore(i => i.CategoriasCobradas);

        builder.HasOne(i => i.Adesao).WithOne().HasForeignKey<Adesao>(a => a.InscricaoId).OnDelete(DeleteBehavior.Cascade);
        builder.Navigation(i => i.Adesao).AutoInclude();
        builder.Ignore(i => i.SoAssociacao);
        builder.Ignore(i => i.StatusAssociacao);
        builder.Ignore(i => i.AssociacaoRecusadaEm);
        builder.Ignore(i => i.MotivoRecusaAssociacao);
        builder.Property(i => i.LinkDePagamento).HasMaxLength(Inscricao.TamanhoMaximoDoLinkDePagamento);
        builder.Property(i => i.PlanoMotivo).HasMaxLength(Inscricao.TamanhoMaximoDoMotivoDoPlano);
        builder.Property(i => i.PlanoDefinidoPor).HasMaxLength(150);
        builder.Ignore(i => i.TemPlanoIndividual);
        builder.Ignore(i => i.AssociacaoEfetivada);

        builder.Property<Guid>("AssociacaoId");   // preenchida ao gravar a ficha nova; sustenta o filtro global por associação
        builder.HasIndex("AssociacaoId");
        builder.HasIndex(i => new { i.TemporadaId, i.PessoaId });

        builder.Ignore(i => i.Notificacoes);
    }
}
