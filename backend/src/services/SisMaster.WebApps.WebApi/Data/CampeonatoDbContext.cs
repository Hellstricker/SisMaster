using Microsoft.EntityFrameworkCore;
using SisMaster.Core.Data;
using SisMaster.WebApps.WebApi.Domain.Associacao;

namespace SisMaster.WebApps.WebApi.Data;

public class CampeonatoDbContext : DbContext, IUnitOfWork
{
    public DbSet<Associacao> Associacoes { get; set; }
    public DbSet<Campeonato> Campeonatos { get; set; }
    public DbSet<Temporada> Temporadas { get; set; }
    public DbSet<PeriodoDaAssociacao> PeriodosDaAssociacao { get; set; }
    public DbSet<Mandato> Mandatos { get; set; }
    public DbSet<CargoDoMandato> CargosDoMandato { get; set; }
    public DbSet<DespesaDoPeriodo> DespesasDoPeriodo { get; set; }
    public DbSet<ComprovanteDeDespesa> ComprovantesDeDespesa { get; set; }
    public DbSet<Categoria> Categorias { get; set; }
    public DbSet<TemporadaCategoria> TemporadaCategorias { get; set; }
    public DbSet<DescontoPorCombinacao> DescontosPorCombinacao { get; set; }
    public DbSet<Domain.Participantes.PagamentoInscricao> PagamentosInscricao { get; set; }
    public DbSet<Domain.Participantes.ComprovanteDePagamento> ComprovantesDePagamento { get; set; }
    public DbSet<Domain.Participantes.Pessoa> Pessoas { get; set; }
    public DbSet<Domain.Participantes.PedidoDeCorrecaoDeDados> PedidosDeCorrecaoDeDados { get; set; }
    public DbSet<Domain.Participantes.Inscricao> Inscricoes { get; set; }
    public DbSet<Domain.Participantes.InscricaoCategoria> InscricoesCategorias { get; set; }
    public DbSet<Domain.Participantes.Adesao> Adesoes { get; set; }
    public DbSet<Domain.Participantes.LancamentoDaFicha> LancamentosDaFicha { get; set; }
    public DbSet<Domain.Participantes.Vinculo> Vinculos { get; set; }
    public DbSet<Domain.Fases.Fase> Fases { get; set; }
    public DbSet<Domain.Equipes.Equipe> Equipes { get; set; }
    public DbSet<Domain.Equipes.Atleta> Atletas { get; set; }
    public DbSet<Domain.Jogos.Local> Locais { get; set; }
    public DbSet<Domain.Jogos.Grupo> Grupos { get; set; }
    public DbSet<Domain.Jogos.FaseEquipe> FaseEquipes { get; set; }
    public DbSet<Domain.Jogos.Confronto> Confrontos { get; set; }
    public DbSet<Domain.Jogos.Jogo> Jogos { get; set; }
    public DbSet<Domain.Jogos.SorteioDeDesempate> SorteiosDeDesempate { get; set; }
    public DbSet<Domain.Sumula.Sumula> Sumulas { get; set; }
    public DbSet<Domain.Sumula.EventoSumula> EventosSumula { get; set; }
    public DbSet<Domain.Sumula.Substituicao> SubstituicoesSumula { get; set; }
    public DbSet<Domain.Sumula.SumulaDadosExternos> SumulaDadosExternos { get; set; }
    public DbSet<Domain.Sumula.Time> SumulaTimes { get; set; }
    public DbSet<Domain.Sumula.Jogador> SumulaJogadores { get; set; }
    public DbSet<Domain.Auditoria.RegistroDeAuditoria> RegistrosDeAuditoria { get; set; }
    public DbSet<PaginaPublica> PaginasPublicas { get; set; }
    public DbSet<Domain.Noticias.Noticia> Noticias { get; set; }
    public DbSet<TipoDeDescontoIndividual> TiposDeDescontoIndividual { get; set; }
    public DbSet<Domain.Participantes.DescontoIndividual> DescontosIndividuais { get; set; }
    public DbSet<VersaoLegal> VersoesLegais { get; set; }
    public DbSet<Domain.Torneio.InscricaoDeEquipe> InscricoesDeEquipe { get; set; }
    public DbSet<Domain.Torneio.ConviteDeAtleta> ConvitesDeAtleta { get; set; }
    public DbSet<Domain.Pagamentos.CobrancaOnline> CobrancasOnline { get; set; }
    public DbSet<Domain.Pagamentos.ItemDaCobranca> ItensDeCobrancaOnline { get; set; }
    public DbSet<Domain.Faturamento.CustoDoSistema> CustosDoSistema { get; set; }
    public DbSet<Domain.Faturamento.ParametrosDeCobranca> ParametrosDeCobranca { get; set; }
    public DbSet<Domain.Faturamento.CobrancaDoPeriodo> CobrancasDoPeriodo { get; set; }
    public DbSet<Domain.Faturamento.PagamentoDaCobranca> PagamentosDaCobranca { get; set; }

    public CampeonatoDbContext(DbContextOptions<CampeonatoDbContext> options) : base(options) { }

    public async Task<bool> Commit() =>
        await SaveChangesAsync() > 0;

    private bool _sincronizandoVinculos;

    /// <summary>Depois de gravar mudanças nas fichas, refaz os vínculos de associado das pessoas afetadas (ver <see cref="SincronizacaoDeVinculos"/>).</summary>
    public override async Task<int> SaveChangesAsync(bool acceptAllChangesOnSuccess, CancellationToken cancellationToken = default)
    {
        if (_sincronizandoVinculos) return await base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
        var afetados = SincronizacaoDeVinculos.Coletar(this);
        var gravados = await base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
        if (afetados.Vazio) return gravados;
        _sincronizandoVinculos = true;
        try
        {
            if (await SincronizacaoDeVinculos.SincronizarAsync(this, afetados, cancellationToken))
                gravados += await base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
        }
        finally { _sincronizandoVinculos = false; }
        return gravados;
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(CampeonatoDbContext).Assembly,
            t => t.Namespace?.Contains("Data.Mappings") == true);

        base.OnModelCreating(modelBuilder);
    }
}
