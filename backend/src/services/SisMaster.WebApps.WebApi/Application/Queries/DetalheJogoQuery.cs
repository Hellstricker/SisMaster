using SisMaster.WebApps.WebApi.Domain;
using SisMaster.WebApps.WebApi.Application.Services;
using SisMaster.WebApps.WebApi.Domain.Associacao;
using SisMaster.WebApps.WebApi.Domain.Auditoria;
using SisMaster.WebApps.WebApi.Domain.Equipes;
using SisMaster.WebApps.WebApi.Domain.Fases;
using SisMaster.WebApps.WebApi.Domain.Jogos;
using SisMaster.WebApps.WebApi.Domain.Participantes;
using SisMaster.WebApps.WebApi.Domain.Sumula;

namespace SisMaster.WebApps.WebApi.Application.Queries;

/// <summary>Tela 10: o jogo no campeonato (equipes ou origens, agenda, resultado) com o resumo da súmula.</summary>
public class DetalheJogoQuery
{
    private readonly IJogoRepository _jogoRepository;
    private readonly IFaseRepository _faseRepository;
    private readonly IEquipeRepository _equipeRepository;
    private readonly ISumulaRepository _sumulaRepository;
    private readonly ITemporadaRepository _temporadaRepository;
    private readonly ILocalRepository _localRepository;
    private readonly DesfazerWOServico _desfazerWO;
    private readonly IAuditoria _auditoria;

    public DetalheJogoQuery(IJogoRepository jogoRepository, IFaseRepository faseRepository, IEquipeRepository equipeRepository,
        ISumulaRepository sumulaRepository, ITemporadaRepository temporadaRepository, ILocalRepository localRepository,
        DesfazerWOServico desfazerWO, IAuditoria auditoria)
    {
        _desfazerWO = desfazerWO;
        _auditoria = auditoria;
        _jogoRepository = jogoRepository;
        _faseRepository = faseRepository;
        _equipeRepository = equipeRepository;
        _sumulaRepository = sumulaRepository;
        _temporadaRepository = temporadaRepository;
        _localRepository = localRepository;
    }

    public async Task<object?> ExecutarAsync(Guid jogoId, CancellationToken ct)
    {
        var jogo = await _jogoRepository.ObterPorIdAsync(jogoId, ct);
        if (jogo is null) return null;

        var fase = (await _faseRepository.ObterPorIdAsync(jogo.FaseId, ct))!;
        var categoria = fase.TemporadaCategoria;
        var temporada = (await _temporadaRepository.ObterPorIdAsync(jogo.TemporadaId, ct))!;

        var fases = await _faseRepository.ListarPorTemporadaCategoriaAsync(categoria.Id, ct);
        var confrontos = await _jogoRepository.ListarConfrontosDaCategoriaAsync(categoria.Id, ct);
        var equipes = (await _equipeRepository.ListarPorTemporadaAsync(temporada.Id, ct)).Where(e => e.TemporadaCategoriaId == categoria.Id).ToList();
        var texto = new TextoDeReferencia(equipes, fases, confrontos);
        var local = jogo.LocalId is null ? null : await _localRepository.ObterPorIdAsync(jogo.LocalId.Value, ct);
        var sumula = jogo.SumulaId is null ? null : await _sumulaRepository.ObterPorJogoAsync(jogo.Id, ct);

        object Lado(FaseEquipe v)
        {
            var equipe = texto.Equipe(v.EquipeId);
            return new { Texto = equipe?.Nome ?? texto.Descrever(v.Origem), Definida = equipe is not null, EquipeId = equipe?.Id, Cor = equipe?.Cor };
        }

        var definidas = jogo.Casa.EquipeId is not null && jogo.Visitante.EquipeId is not null;
        var temporadaAberta = temporada.Status != StatusTemporada.Encerrada;
        var confronto = jogo.ConfrontoId is null ? null : confrontos.FirstOrDefault(c => c.Id == jogo.ConfrontoId);
        var sumulaIniciada = sumula is not null && sumula.Status != Domain.Sumula.Enums.StatusSumula.EmPreparacao;

        string? motivoSemSumula = null;
        if (sumula is null)
        {
            if (!definidas) motivoSemSumula = "As equipes ainda não foram definidas";
            else if (jogo.Status != StatusJogo.Agendado) motivoSemSumula = "O jogo não está mais agendado";
            else if (!temporadaAberta) motivoSemSumula = "A temporada está encerrada";
        }

        // Só um W.O. pode ser desfeito, e só se nada depende do resultado (a tela mostra o motivo quando não pode).
        var motivoSemDesfazerWO = jogo.Status == StatusJogo.WO ? await _desfazerWO.MotivoQueImpedeAsync(jogo, ct) : null;
        // Súmula encerrada pela mesa: pode ser reaberta para correção, salvo se algo já depende do resultado.
        var reabrivel = sumula is { Status: Domain.Sumula.Enums.StatusSumula.Encerrada, CodigoExterno: null } && jogo.Status == StatusJogo.Encerrado;
        var motivoSemReabrir = reabrivel ? await _desfazerWO.MotivoQueImpedeReabrirAsync(jogo, ct) : null;
        var historico = (await _auditoria.ListarAsync("Jogo", jogo.Id, ct)).Select(r => new { r.Em, r.Acao, r.Detalhe }).ToList();

        // Aviso de parcela atrasada: só para a diretoria (esta consulta é da gestão), só informa e nunca impede de jogar.
        var avisosFinanceiros = new List<object>();
        if (temporada.AvisoDeAtrasoNosJogos && temporada.TemPlanoDePagamento)
        {
            var hoje = Relogio.Hoje;
            foreach (var equipe in new[] { jogo.Casa.EquipeId, jogo.Visitante.EquipeId }.Where(id => id is not null).Select(id => equipes.FirstOrDefault(e => e.Id == id)).OfType<Equipe>())
            {
                foreach (var atleta in equipe.Atletas.Where(a => a.Ativo))
                {
                    var ficha = atleta.InscricaoCategoria.Inscricao;
                    var atraso = ParcelasDaFicha.Calcular(temporada, ficha, hoje).Where(p => p.Situacao == SituacaoDaParcela.Atrasada).Select(p => p.DiasEmAtraso).DefaultIfEmpty(0).Max();
                    if (atraso >= temporada.AvisoDeAtrasoDias)
                        avisosFinanceiros.Add(new { Equipe = equipe.Nome, Pessoa = ficha.Pessoa.Nome, DiasEmAtraso = atraso });
                }
            }
        }

        return new
        {
            AvisosFinanceiros = avisosFinanceiros,
            AvisoFinanceiroDias = temporada.AvisoDeAtrasoDias,
            jogo.Id,
            jogo.Numero,
            jogo.Rodada,
            jogo.JogoDaSerie,
            jogo.Opcional,
            Categoria = new { categoria.Id, categoria.Nome },
            Fase = new { fase.Id, fase.Nome, fase.Tipo },
            Etiqueta = confronto is not null ? $"{confronto.Nome} · J{jogo.JogoDaSerie}" : $"R{jogo.Rodada}",
            Temporada = new { temporada.Id, temporada.Ano, temporada.Status },
            AssociacaoId = temporada.Campeonato.AssociacaoId,
            Casa = Lado(jogo.Casa),
            Visitante = Lado(jogo.Visitante),
            jogo.Data,
            jogo.Hora,
            Local = local is null ? null : new { local.Id, local.Nome, local.Cidade, local.Estado },
            jogo.Status,
            jogo.PlacarCasa,
            jogo.PlacarVisitante,
            // W.O.: a equipe ausente é a que ficou com 0.
            WoCasaAusente = jogo.Status == StatusJogo.WO ? jogo.PlacarCasa == 0 : (bool?)null,
            PodeAgendar = jogo.Status == StatusJogo.Agendado && !sumulaIniciada && temporadaAberta,
            PodeRegistrarWO = definidas && jogo.Status == StatusJogo.Agendado && !sumulaIniciada && temporadaAberta,
            PodeDesfazerWO = jogo.Status == StatusJogo.WO && motivoSemDesfazerWO is null,
            MotivoSemDesfazerWO = motivoSemDesfazerWO,
            PodeReabrirSumula = reabrivel && motivoSemReabrir is null,
            MotivoSemReabrirSumula = motivoSemReabrir,
            Historico = historico,
            PodePrepararSumula = sumula is null && motivoSemSumula is null,
            MotivoSemSumula = motivoSemSumula,
            Sumula = sumula is null ? null : new
            {
                sumula.Id,
                sumula.Status,
                sumula.CodigoExterno,
                sumula.ImportadaEm,
                Times = sumula.Times.OrderBy(t => t.Lado).Select(t => new
                {
                    t.Lado,
                    t.Nome,
                    Relacionados = t.Jogadores.Count,
                    t.Tecnico,
                    Capitao = t.Jogadores.FirstOrDefault(j => j.Id == t.CapitaoId)?.Nome
                })
            }
        };
    }
}
