using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SisMaster.WebApps.WebApi.Domain.Associacao;

namespace SisMaster.WebApps.WebApi.Data.Mappings;

public class TemporadaMapping : IEntityTypeConfiguration<Temporada>
{
    public void Configure(EntityTypeBuilder<Temporada> builder)
    {
        builder.ToTable("Temporadas");

        builder.HasKey(t => t.Id);

        builder.Ignore(t => t.Ano);
        builder.Ignore(t => t.Rotulo);
        builder.Property(t => t.PeriodoId).IsRequired();
        builder.HasOne(t => t.Periodo).WithMany().HasForeignKey(t => t.PeriodoId).OnDelete(DeleteBehavior.Restrict);
        builder.Navigation(t => t.Periodo).AutoInclude();
        builder.Property(t => t.Edicao).HasMaxLength(Temporada.TamanhoMaximoDaEdicao);
        builder.HasIndex(t => t.PeriodoId);
        builder.Property(t => t.Status).IsRequired();
        builder.Property(t => t.DataInicioInscricoes).IsRequired();
        builder.Property(t => t.DataFimInscricoes).IsRequired();
        builder.Property(t => t.DataInicioCompeticao);
        builder.Property(t => t.DataFimCompeticao);
        builder.Property(t => t.InscricoesHabilitadas).IsRequired();
        builder.Ignore(t => t.CadastroFasesEncerrado);
        builder.Ignore(t => t.TabelaJogosGerada);
        builder.Property(t => t.TaxaInscricao).HasPrecision(10, 2);
        builder.Property(t => t.PlanoPrimeiraParcela);
        builder.Property(t => t.PlanoNumeroParcelas);
        builder.Property(t => t.PlanoDiaVencimento);
        builder.Property(t => t.ParcelasNoCartaoTorneio);
        builder.Property(t => t.ParcelasNoCartaoCustosFinais);
        builder.Ignore(t => t.TemPlanoDePagamento);
        builder.Property(t => t.AvisoDeAtrasoNosJogos).IsRequired().HasDefaultValue(true);
        builder.Property(t => t.AvisoDeAtrasoDias).IsRequired().HasDefaultValue(30);
        builder.Property(t => t.IndicacaoPercentual).HasPrecision(5, 2);
        builder.Property(t => t.IndicacaoLimitePercentual).HasPrecision(5, 2);
        builder.Ignore(t => t.IndicacaoHabilitada);
        builder.Property(t => t.Publico).IsRequired().HasDefaultValue(TipoDePublico.Associados);
        // Regras agrupadas: as mesmas colunas da tabela Temporadas, só vistas como um grupo no código.
        builder.OwnsOne(t => t.Regras, r =>
        {
            r.Property(x => x.DataDeReferenciaDaIdade).HasColumnName("DataDeReferenciaDaIdade").IsRequired();
            r.Property(x => x.ValorBonificacaoPorAtleta).HasColumnName("ValorBonificacaoPorAtleta").HasPrecision(6, 2).IsRequired();
            r.Property(x => x.DuracaoDoQuartoMinutos).HasColumnName("DuracaoDoQuartoMinutos").IsRequired().HasDefaultValue(10);
            r.Property(x => x.DuracaoDaProrrogacaoMinutos).HasColumnName("DuracaoDaProrrogacaoMinutos").IsRequired().HasDefaultValue(5);
            r.Property(x => x.MinimoAtletasPorEquipe).HasColumnName("MinimoAtletasPorEquipe").IsRequired().HasDefaultValue(5);
            r.Property(x => x.MaximoAtletasPorEquipe).HasColumnName("MaximoAtletasPorEquipe").IsRequired().HasDefaultValue(15);
            r.Property(x => x.UsaCoringa).HasColumnName("UsaCoringa").IsRequired().HasDefaultValue(false);
        });
        builder.Navigation(t => t.Regras).IsRequired();

        builder.HasMany(t => t.Descontos)
               .WithOne()
               .HasForeignKey(d => d.TemporadaId)
               .OnDelete(DeleteBehavior.Cascade);
        builder.Navigation(t => t.Descontos).UsePropertyAccessMode(PropertyAccessMode.Field);

        builder.HasOne(t => t.Campeonato)
               .WithMany(c => c.Temporadas)
               .HasForeignKey(t => t.CampeonatoId);

        builder.Ignore(t => t.Notificacoes);
    }
}
