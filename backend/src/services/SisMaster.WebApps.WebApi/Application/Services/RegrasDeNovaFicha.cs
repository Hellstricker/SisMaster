using SisMaster.Core.DomainObjects;
using SisMaster.WebApps.WebApi.Domain.Associacao;
using SisMaster.WebApps.WebApi.Domain.Participantes;

namespace SisMaster.WebApps.WebApi.Application.Services;

/// <summary>
/// Regras de criação de uma ficha que valem para qualquer porta de entrada (site, diretoria): quem pode pedir só a associação,
/// quem já tem inscrição ativa e quem já é associado no período. Só o texto muda: o site fala com a própria pessoa ("Você"),
/// a diretoria fala dela. Regras que dependem da porta (inscrições abertas, menor de idade) ficam em cada fluxo.
/// </summary>
public class RegrasDeNovaFicha(IInscricaoRepository inscricoes, DevidoDaFichaServico devido)
{
    /// <summary>Valida o pedido de uma pessoa que já existe. Lança <see cref="DomainException"/> com o motivo.</summary>
    public async Task ValidarAsync(Pessoa pessoa, Temporada temporada, bool soAssociacao, IEnumerable<TemporadaCategoria> categorias, bool pelaDiretoria, CancellationToken ct)
    {
        var quem = pelaDiretoria ? pessoa.Nome : "Você";

        if (soAssociacao && temporada.Aberta)
            throw new DomainException(pelaDiretoria ? "Torneio aberto não tem associação: só há inscrição em categoria" : "Este torneio não tem associação: escolha uma categoria");

        if (soAssociacao && await inscricoes.ExisteInscricaoAtivaNaTemporadaAsync(pessoa.Id, temporada.Id, ct))
            throw new DomainException(pelaDiretoria ? $"{quem} já tem inscrição ativa nesta temporada" : "Você já tem uma inscrição ativa nesta temporada. Veja em Minhas inscrições");

        if (soAssociacao && await devido.JaAssociadoAsync(pessoa.Id, temporada.PeriodoId, null, ct))
            throw new DomainException(pelaDiretoria
                ? $"{pessoa.Nome} já é associado(a) neste período: inclua em uma categoria em vez de pedir só a associação"
                : "Você já é associado neste período: escolha uma categoria para participar do campeonato");

        if (!soAssociacao && await inscricoes.ExisteAssociacaoAtivaAsync(pessoa.Id, temporada.Id, ct))
            throw new DomainException(pelaDiretoria
                ? $"{pessoa.Nome} já tem inscrição só de associação nesta temporada. Use \"Incluir em categoria\" na ficha dela"
                : "Você já tem uma inscrição de associação nesta temporada. Para participar do campeonato, fale com a diretoria");

        foreach (var tc in categorias)
            if (await inscricoes.ExisteAtivaAsync(pessoa.Id, tc.Id, ct))
                throw new DomainException(pelaDiretoria
                    ? $"Já existe uma inscrição ativa de {pessoa.Nome} na categoria {tc.Nome}"
                    : $"Você já tem um pedido ativo na categoria {tc.Nome}. Veja em Minhas inscrições");
    }
}
