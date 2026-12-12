using Microsoft.EntityFrameworkCore;
using SisMaster.Core.Data;
using SisMaster.WebApi.Core.Usuarios;
using SisMaster.WebApps.WebApi.Domain.Associacao;
using SisMaster.WebApps.WebApi.Domain.Participantes;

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
    public DbSet<Domain.Participantes.ConsentimentoRegistrado> ConsentimentosRegistrados { get; set; }
    public DbSet<Domain.Participantes.FichaDeSaude> FichasDeSaude { get; set; }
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

    private readonly IAcessoDoUsuario? _acesso;

    public CampeonatoDbContext(DbContextOptions<CampeonatoDbContext> options, IAcessoDoUsuario? acesso = null) : base(options) => _acesso = acesso;

    /// <summary>
    /// Associações a que o usuário da requisição está limitado (filtro global das fichas). Nulo = sem limite: Administrador, conta do público
    /// (Participante, que só alcança as próprias fichas por rota própria), chamadas anônimas e tarefas de fundo.
    /// </summary>
    public Guid[]? EscopoDeAssociacoes => _acesso is { Autenticado: true, EhAdministrador: false, EhParticipante: false } ? _acesso.Associacoes.ToArray() : null;

    public async Task<bool> Commit() =>
        await SaveChangesAsync() > 0;

    /// <summary>
    /// Ficha nova: grava a associação dela (do campeonato da temporada) e registra as autorizações que a pessoa deu no envio
    /// (tratamento de dados e, se aceitou, uso de imagem), com a versão do texto.
    /// </summary>
    private async Task PrepararFichasNovasAsync(CancellationToken ct)
    {
        var novas = ChangeTracker.Entries<Inscricao>().Where(e => e.State == EntityState.Added).ToList();
        if (novas.Count == 0) return;
        var temporadas = novas.Select(e => e.Entity.TemporadaId).Distinct().ToList();
        var associacoes = await Temporadas.AsNoTracking().Where(t => temporadas.Contains(t.Id))
            .Select(t => new { t.Id, t.Campeonato.AssociacaoId }).ToDictionaryAsync(x => x.Id, x => x.AssociacaoId, ct);
        foreach (var e in novas)
        {
            var ficha = e.Entity;
            if (associacoes.TryGetValue(ficha.TemporadaId, out var associacaoId)) e.Property("AssociacaoId").CurrentValue = associacaoId;
            ConsentimentosRegistrados.Add(new ConsentimentoRegistrado(ficha.PessoaId, ficha.Id, FinalidadeDoConsentimento.TratamentoDeDados, ficha.VersaoTermos ?? "?", ficha.ConsentimentoLgpdEm));
            if (ficha.ConsentimentoImagemEm is { } imagem)
                ConsentimentosRegistrados.Add(new ConsentimentoRegistrado(ficha.PessoaId, ficha.Id, FinalidadeDoConsentimento.UsoDeImagem, ficha.VersaoTermos ?? "?", imagem));
        }
    }

    private bool _sincronizandoVinculos;

    /// <summary>Depois de gravar mudanças nas fichas, refaz os vínculos de associado das pessoas afetadas (ver <see cref="SincronizacaoDeVinculos"/>).</summary>
    public override async Task<int> SaveChangesAsync(bool acceptAllChangesOnSuccess, CancellationToken cancellationToken = default)
    {
        if (_sincronizandoVinculos) return await base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
        await PrepararFichasNovasAsync(cancellationToken);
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

        // Defesa em profundidade: mesmo que uma rota esqueça de conferir a associação, o usuário de uma associação não lê ficha de outra.
        modelBuilder.Entity<Inscricao>().HasQueryFilter(i => EscopoDeAssociacoes == null || EscopoDeAssociacoes.Contains(EF.Property<Guid>(i, "AssociacaoId")));

        base.OnModelCreating(modelBuilder);
    }
}
