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
    /// <summary>Quem é associado: as associações do período efetivadas (substitui o antigo vínculo).</summary>
    public IQueryable<Domain.Participantes.AssociacaoDoPeriodo> AssociadosEfetivados => AssociacoesDoPeriodo.Where(a => a.Status == Domain.Participantes.StatusDaAssociacao.Efetivada);
    public DbSet<Domain.Participantes.AssociacaoDoPeriodo> AssociacoesDoPeriodo { get; set; }
    public DbSet<Domain.Participantes.PagamentoDaAssociacao> PagamentosDaAssociacao { get; set; }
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
    public DbSet<Domain.Logs.RegistroDeErro> RegistrosDeErro { get; set; }
    public DbSet<Domain.Visitas.VisitaAoSite> VisitasAoSite { get; set; }
    public DbSet<Domain.Logs.RegistroDeChamada> RegistrosDeChamada { get; set; }
    public DbSet<PaginaPublica> PaginasPublicas { get; set; }
    public DbSet<Domain.Noticias.Noticia> Noticias { get; set; }
    public DbSet<Domain.Mailing.ConfiguracaoDeMailing> ConfiguracoesDeMailing { get; set; }
    public DbSet<Domain.Mailing.CampanhaDeMailing> CampanhasDeMailing { get; set; }
    public DbSet<Domain.Mailing.SaidaDoMailing> SaidasDoMailing { get; set; }
    public DbSet<TipoDeDescontoIndividual> TiposDeDescontoIndividual { get; set; }
    public DbSet<Domain.Participantes.DescontoIndividual> DescontosIndividuais { get; set; }
    public DbSet<VersaoLegal> VersoesLegais { get; set; }
    public DbSet<Domain.Torneio.InscricaoDeEquipe> InscricoesDeEquipe { get; set; }
    public DbSet<Domain.Torneio.ConviteDeAtleta> ConvitesDeAtleta { get; set; }
    public DbSet<Domain.Pagamentos.CobrancaOnline> CobrancasOnline { get; set; }
    public DbSet<Domain.Pagamentos.ContaDePagamento> ContasDePagamento { get; set; }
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
    /// (tratamento de dados e, se aceitou, uso de imagem), com a versão do texto, valendo para o período da temporada.
    /// </summary>
    private async Task PrepararFichasNovasAsync(CancellationToken ct)
    {
        var novas = ChangeTracker.Entries<Inscricao>().Where(e => e.State == EntityState.Added).ToList();
        if (novas.Count == 0) return;
        var temporadas = novas.Select(e => e.Entity.TemporadaId).Distinct().ToList();
        var dados = await Temporadas.AsNoTracking().Where(t => temporadas.Contains(t.Id))
            .Select(t => new { t.Id, t.Campeonato.AssociacaoId, t.PeriodoId }).ToDictionaryAsync(x => x.Id, ct);
        foreach (var e in novas)
        {
            var ficha = e.Entity;
            if (!dados.TryGetValue(ficha.TemporadaId, out var da)) continue;
            e.Property("AssociacaoId").CurrentValue = da.AssociacaoId;
            ConsentimentosRegistrados.Add(new ConsentimentoRegistrado(ficha.PessoaId, da.PeriodoId, ficha.Id, FinalidadeDoConsentimento.TratamentoDeDados, ficha.VersaoTermos ?? "?", ficha.ConsentimentoLgpdEm));
            if (ficha.ConsentimentoImagemEm is { } imagem)
                ConsentimentosRegistrados.Add(new ConsentimentoRegistrado(ficha.PessoaId, da.PeriodoId, ficha.Id, FinalidadeDoConsentimento.UsoDeImagem, ficha.VersaoTermos ?? "?", imagem));
        }
    }

    /// <summary>
    /// Linhas do razão criadas pela ficha (pagamento, estorno) quando ela já estava carregada: como a chave é um Guid gerado pelo código, o EF as
    /// trataria como linhas existentes alteradas. Aqui elas são marcadas como novas, para o INSERT acontecer.
    /// </summary>
    private void MarcarLancamentosNovos()
    {
        ChangeTracker.DetectChanges();
        foreach (var e in ChangeTracker.Entries<LancamentoDaFicha>().Where(e => e.State == EntityState.Modified && e.Entity.NaoGravada).ToList())
            e.State = EntityState.Added;
    }

    private bool _sincronizandoAssociacoes;

    /// <summary>
    /// Depois de gravar mudanças nas fichas, refaz os vínculos de associado das pessoas afetadas (ver <see cref="SincronizacaoDeAssociacoes"/>).
    /// A mudança da ficha e o ajuste do vínculo valem juntos: ou os dois são gravados, ou nenhum (uma transação só; se quem chamou já abriu
    /// uma transação, as duas gravações entram nela).
    /// </summary>
    public override async Task<int> SaveChangesAsync(bool acceptAllChangesOnSuccess, CancellationToken cancellationToken = default)
    {
        if (_sincronizandoAssociacoes) return await base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
        MarcarLancamentosNovos();
        await PrepararFichasNovasAsync(cancellationToken);
        var afetados = SincronizacaoDeAssociacoes.Coletar(this);
        if (afetados.Vazio) return await base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);

        var transacaoPropria = Database.CurrentTransaction is null ? await Database.BeginTransactionAsync(cancellationToken) : null;
        try
        {
            var gravados = await base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
            _sincronizandoAssociacoes = true;
            try
            {
                if (await SincronizacaoDeAssociacoes.SincronizarAsync(this, afetados, cancellationToken))
                    gravados += await base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
            }
            finally { _sincronizandoAssociacoes = false; }
            if (transacaoPropria is not null) await transacaoPropria.CommitAsync(cancellationToken);
            return gravados;
        }
        finally
        {
            if (transacaoPropria is not null) await transacaoPropria.DisposeAsync();
        }
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(CampeonatoDbContext).Assembly,
            t => t.Namespace?.Contains("Data.Mappings") == true);

        // Defesa em profundidade: mesmo que uma rota esqueça de conferir a associação, o usuário de uma associação não lê dados de outra.
        // Sem limite (null) para Administrador, conta do público, chamadas anônimas e tarefas de fundo. O filtro das rotas (EscopoDeAssociacaoFilter) continua.
        modelBuilder.Entity<Inscricao>().HasQueryFilter(i => EscopoDeAssociacoes == null || EscopoDeAssociacoes.Contains(EF.Property<Guid>(i, "AssociacaoId")));
        // Entidades da associação: dono direto.
        modelBuilder.Entity<Campeonato>().HasQueryFilter(c => EscopoDeAssociacoes == null || EscopoDeAssociacoes.Contains(c.AssociacaoId));
        modelBuilder.Entity<Categoria>().HasQueryFilter(c => EscopoDeAssociacoes == null || EscopoDeAssociacoes.Contains(c.AssociacaoId));
        modelBuilder.Entity<Domain.Jogos.Local>().HasQueryFilter(l => EscopoDeAssociacoes == null || EscopoDeAssociacoes.Contains(l.AssociacaoId));
        modelBuilder.Entity<Domain.Noticias.Noticia>().HasQueryFilter(n => EscopoDeAssociacoes == null || EscopoDeAssociacoes.Contains(n.AssociacaoId));
        modelBuilder.Entity<Domain.Mailing.ConfiguracaoDeMailing>().HasQueryFilter(c => EscopoDeAssociacoes == null || EscopoDeAssociacoes.Contains(c.AssociacaoId));
        modelBuilder.Entity<Domain.Pagamentos.ContaDePagamento>().HasQueryFilter(c => EscopoDeAssociacoes == null || EscopoDeAssociacoes.Contains(c.AssociacaoId));
        modelBuilder.Entity<Domain.Mailing.CampanhaDeMailing>().HasQueryFilter(c => EscopoDeAssociacoes == null || EscopoDeAssociacoes.Contains(c.AssociacaoId));
        modelBuilder.Entity<Domain.Mailing.SaidaDoMailing>().HasQueryFilter(s => EscopoDeAssociacoes == null || EscopoDeAssociacoes.Contains(s.AssociacaoId));
        // Abaixo do campeonato: a associação vem do campeonato da temporada.
        modelBuilder.Entity<Temporada>().HasQueryFilter(t => EscopoDeAssociacoes == null || EscopoDeAssociacoes.Contains(t.Campeonato.AssociacaoId));
        modelBuilder.Entity<TemporadaCategoria>().HasQueryFilter(tc => EscopoDeAssociacoes == null || EscopoDeAssociacoes.Contains(tc.Temporada.Campeonato.AssociacaoId));
        modelBuilder.Entity<Domain.Equipes.Equipe>().HasQueryFilter(e => EscopoDeAssociacoes == null || EscopoDeAssociacoes.Contains(e.TemporadaCategoria.Temporada.Campeonato.AssociacaoId));
        modelBuilder.Entity<Domain.Jogos.Jogo>().HasQueryFilter(j => EscopoDeAssociacoes == null || Temporadas.Any(t => t.Id == j.TemporadaId));
        modelBuilder.Entity<Domain.Sumula.Sumula>().HasQueryFilter(s => EscopoDeAssociacoes == null || Jogos.Any(j => j.Id == s.JogoId));
        // Competição: cada parte segue o dono que já tem filtro (fase → categoria da temporada; equipe; súmula).
        modelBuilder.Entity<Domain.Fases.Fase>().HasQueryFilter(f => EscopoDeAssociacoes == null || TemporadaCategorias.Any(tc => tc.Id == f.TemporadaCategoriaId));
        modelBuilder.Entity<Domain.Jogos.Grupo>().HasQueryFilter(g => EscopoDeAssociacoes == null || Fases.Any(f => f.Id == g.FaseId));
        modelBuilder.Entity<Domain.Jogos.Confronto>().HasQueryFilter(c => EscopoDeAssociacoes == null || Fases.Any(f => f.Id == c.FaseId));
        modelBuilder.Entity<Domain.Jogos.FaseEquipe>().HasQueryFilter(v => EscopoDeAssociacoes == null || Fases.Any(f => f.Id == v.FaseId));
        modelBuilder.Entity<Domain.Jogos.SorteioDeDesempate>().HasQueryFilter(s => EscopoDeAssociacoes == null || Fases.Any(f => f.Id == s.FaseId));
        modelBuilder.Entity<Domain.Equipes.Atleta>().HasQueryFilter(a => EscopoDeAssociacoes == null || Equipes.Any(e => e.Id == a.EquipeId));
        modelBuilder.Entity<Domain.Sumula.Time>().HasQueryFilter(t => EscopoDeAssociacoes == null || Sumulas.Any(s => s.Id == t.SumulaId));
        modelBuilder.Entity<Domain.Sumula.Jogador>().HasQueryFilter(j => EscopoDeAssociacoes == null || SumulaTimes.Any(t => t.Id == j.TimeId));
        modelBuilder.Entity<Domain.Sumula.EventoSumula>().HasQueryFilter(e => EscopoDeAssociacoes == null || Sumulas.Any(s => s.Id == e.SumulaId));
        modelBuilder.Entity<Domain.Sumula.Substituicao>().HasQueryFilter(x => EscopoDeAssociacoes == null || Sumulas.Any(s => s.Id == x.SumulaId));
        modelBuilder.Entity<Domain.Sumula.SumulaDadosExternos>().HasQueryFilter(x => EscopoDeAssociacoes == null || Sumulas.Any(s => s.Id == x.SumulaId));
        // Inscrição de equipe pelo site: da temporada.
        modelBuilder.Entity<Domain.Torneio.InscricaoDeEquipe>().HasQueryFilter(i => EscopoDeAssociacoes == null || Temporadas.Any(t => t.Id == i.TemporadaId));
        modelBuilder.Entity<Domain.Torneio.ConviteDeAtleta>().HasQueryFilter(c => EscopoDeAssociacoes == null || InscricoesDeEquipe.Any(i => i.Id == c.InscricaoDeEquipeId));
        // Período e o que depende dele: associados (vínculo, adesão, consentimento), mandato, diretoria, despesas e cobranças.
        modelBuilder.Entity<PeriodoDaAssociacao>().HasQueryFilter(p => EscopoDeAssociacoes == null || EscopoDeAssociacoes.Contains(p.AssociacaoId));
        modelBuilder.Entity<Mandato>().HasQueryFilter(m => EscopoDeAssociacoes == null || EscopoDeAssociacoes.Contains(m.AssociacaoId));
        modelBuilder.Entity<CargoDoMandato>().HasQueryFilter(c => EscopoDeAssociacoes == null || Mandatos.Any(m => m.Id == c.MandatoId));
        modelBuilder.Entity<AssociacaoDoPeriodo>().HasQueryFilter(a => EscopoDeAssociacoes == null || PeriodosDaAssociacao.Any(p => p.Id == a.PeriodoId));
        modelBuilder.Entity<PagamentoDaAssociacao>().HasQueryFilter(p => EscopoDeAssociacoes == null || AssociacoesDoPeriodo.Any(a => a.Id == p.AssociacaoDoPeriodoId));
        modelBuilder.Entity<Adesao>().HasQueryFilter(a => EscopoDeAssociacoes == null || PeriodosDaAssociacao.Any(p => p.Id == a.PeriodoId));
        modelBuilder.Entity<ConsentimentoRegistrado>().HasQueryFilter(c => EscopoDeAssociacoes == null || PeriodosDaAssociacao.Any(p => p.Id == c.PeriodoId));
        modelBuilder.Entity<DespesaDoPeriodo>().HasQueryFilter(d => EscopoDeAssociacoes == null || PeriodosDaAssociacao.Any(p => p.Id == d.PeriodoId));
        modelBuilder.Entity<Domain.Faturamento.ParametrosDeCobranca>().HasQueryFilter(x => EscopoDeAssociacoes == null || PeriodosDaAssociacao.Any(p => p.Id == x.PeriodoId));
        modelBuilder.Entity<Domain.Faturamento.CobrancaDoPeriodo>().HasQueryFilter(x => EscopoDeAssociacoes == null || PeriodosDaAssociacao.Any(p => p.Id == x.PeriodoId));
        modelBuilder.Entity<Domain.Faturamento.PagamentoDaCobranca>().HasQueryFilter(x => EscopoDeAssociacoes == null || PeriodosDaAssociacao.Any(p => p.Id == x.PeriodoId));
        // Conteúdo e termos da associação.
        modelBuilder.Entity<PaginaPublica>().HasQueryFilter(p => EscopoDeAssociacoes == null || EscopoDeAssociacoes.Contains(p.AssociacaoId));
        modelBuilder.Entity<VersaoLegal>().HasQueryFilter(v => EscopoDeAssociacoes == null || EscopoDeAssociacoes.Contains(v.AssociacaoId));

        base.OnModelCreating(modelBuilder);
    }
}
