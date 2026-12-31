using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SisMaster.WebApps.WebApi.Domain.Associacao;
using SisMaster.WebApps.WebApi.Domain.Participantes;

namespace SisMaster.WebApps.WebApi.Data.Mappings;

public class AdesaoMapping : IEntityTypeConfiguration<Adesao>
{
    public void Configure(EntityTypeBuilder<Adesao> builder)
    {
        builder.ToTable("Adesoes");
        builder.HasKey(a => a.Id);
        builder.Property(a => a.Status).HasConversion<string>().HasMaxLength(30).IsRequired();
        builder.Property(a => a.MotivoRecusa).HasMaxLength(500);
        builder.HasOne<Pessoa>().WithMany().HasForeignKey(a => a.PessoaId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<PeriodoDaAssociacao>().WithMany().HasForeignKey(a => a.PeriodoId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(a => a.InscricaoId).IsUnique();
        builder.HasIndex(a => new { a.PeriodoId, a.PessoaId });
        builder.Ignore(a => a.Efetivada);
        builder.Ignore(a => a.Notificacoes);
    }
}

public class VinculoMapping : IEntityTypeConfiguration<Vinculo>
{
    public void Configure(EntityTypeBuilder<Vinculo> builder)
    {
        builder.ToTable("Vinculos");
        builder.HasKey(v => v.Id);
        builder.Property(v => v.Origem).HasConversion<string>().HasMaxLength(30).IsRequired();
        builder.HasOne<Pessoa>().WithMany().HasForeignKey(v => v.PessoaId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<PeriodoDaAssociacao>().WithMany().HasForeignKey(v => v.PeriodoId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(v => new { v.PessoaId, v.PeriodoId }).IsUnique();
        builder.Ignore(v => v.Notificacoes);
    }
}

public class AssociacaoDoPeriodoMapping : IEntityTypeConfiguration<AssociacaoDoPeriodo>
{
    public void Configure(EntityTypeBuilder<AssociacaoDoPeriodo> builder)
    {
        builder.ToTable("AssociacoesDoPeriodo");
        builder.HasKey(a => a.Id);
        builder.Property(a => a.Status).HasConversion<string>().HasMaxLength(30).IsRequired();
        builder.Property(a => a.Origem).HasConversion<string>().HasMaxLength(30).IsRequired();
        builder.Property(a => a.MotivoRecusa).HasMaxLength(500);
        builder.HasOne<Pessoa>().WithMany().HasForeignKey(a => a.PessoaId).OnDelete(DeleteBehavior.Cascade);   // cópia derivada das fichas: acompanha a pessoa
        builder.HasOne<PeriodoDaAssociacao>().WithMany().HasForeignKey(a => a.PeriodoId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(a => new { a.PessoaId, a.PeriodoId }).IsUnique();
        builder.HasMany(a => a.Pagamentos).WithOne().HasForeignKey(p => p.AssociacaoDoPeriodoId).OnDelete(DeleteBehavior.Cascade);
        builder.Navigation(a => a.Pagamentos).UsePropertyAccessMode(PropertyAccessMode.Field);
        builder.Ignore(a => a.TotalPago);
        builder.Ignore(a => a.Notificacoes);
    }
}

public class PagamentoDaAssociacaoMapping : IEntityTypeConfiguration<PagamentoDaAssociacao>
{
    public void Configure(EntityTypeBuilder<PagamentoDaAssociacao> builder)
    {
        builder.ToTable("PagamentosDaAssociacao");
        builder.HasKey(p => p.Id);
        builder.Property(p => p.Valor).HasPrecision(10, 2);
        builder.Property(p => p.MotivoEstorno).HasMaxLength(500);
        builder.HasIndex(p => p.CobrancaOnlineId);
        builder.Ignore(p => p.Ativo);
        builder.Ignore(p => p.Notificacoes);
    }
}

public class LancamentoDaFichaMapping : IEntityTypeConfiguration<LancamentoDaFicha>
{
    public void Configure(EntityTypeBuilder<LancamentoDaFicha> builder)
    {
        builder.ToTable("LancamentosDaFicha");
        builder.HasKey(l => l.Id);
        builder.Property(l => l.Lado).HasConversion<string>().HasMaxLength(10).IsRequired();
        builder.Property(l => l.Natureza).HasConversion<string>().HasMaxLength(30).IsRequired();
        builder.Property(l => l.Valor).HasPrecision(10, 2);
        builder.HasIndex(l => new { l.InscricaoId, l.Geracao });
        builder.HasIndex(l => l.PagamentoId);
        builder.Ignore(l => l.Notificacoes);
    }
}

public class FichaDeSaudeMapping : IEntityTypeConfiguration<FichaDeSaude>
{
    public void Configure(EntityTypeBuilder<FichaDeSaude> builder)
    {
        builder.ToTable("FichasDeSaude");
        builder.HasKey(f => f.Id);
        builder.Property(f => f.Id).ValueGeneratedNever();   // a chave é a da pessoa: sempre entra como nova ao ser ligada a uma pessoa já carregada
        builder.Property(f => f.TipoSanguineo).HasMaxLength(10)
            .HasConversion(t => t == null ? null : t.Value.ComoTexto(), s => TiposSanguineos.DoTexto(s));
        builder.Property(f => f.ContatoEmergenciaNome).HasMaxLength(100);
        builder.Property(f => f.ContatoEmergenciaTelefone).HasMaxLength(11);
        builder.Ignore(f => f.PessoaId);
        builder.Ignore(f => f.Notificacoes);
    }
}

public class ConsentimentoRegistradoMapping : IEntityTypeConfiguration<ConsentimentoRegistrado>
{
    public void Configure(EntityTypeBuilder<ConsentimentoRegistrado> builder)
    {
        builder.ToTable("ConsentimentosRegistrados");
        builder.HasKey(c => c.Id);
        builder.Property(c => c.Finalidade).HasConversion<string>().HasMaxLength(30).IsRequired();
        builder.Property(c => c.Versao).HasMaxLength(20).IsRequired();
        builder.HasOne<Pessoa>().WithMany().HasForeignKey(c => c.PessoaId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne<PeriodoDaAssociacao>().WithMany().HasForeignKey(c => c.PeriodoId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(c => new { c.PessoaId, c.PeriodoId, c.Finalidade });
        builder.HasIndex(c => c.InscricaoId);
        builder.Ignore(c => c.Notificacoes);
    }
}
