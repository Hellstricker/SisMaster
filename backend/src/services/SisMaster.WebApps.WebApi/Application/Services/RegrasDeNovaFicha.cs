using SisMaster.Core.DomainObjects;
using SisMaster.WebApps.WebApi.Domain.Associacao;
using SisMaster.WebApps.WebApi.Domain.Participantes;

namespace SisMaster.WebApps.WebApi.Application.Services;

/// <summary>
/// Regras de criação de uma ficha que valem para qualquer porta de entrada (site, diretoria): quem já tem pedido ativo na categoria.
/// Só o texto muda: o site fala com a própria pessoa ("Você"), a diretoria fala dela. Regras que dependem da porta (inscrições abertas, menor de idade)
/// ficam em cada fluxo. Quem só quer se associar usa o pedido direto de associação (Pedidos de associação / Associe-se).
/// </summary>
public class RegrasDeNovaFicha(IInscricaoRepository inscricoes)
{
    /// <summary>Valida o pedido de uma pessoa que já existe. Lança <see cref="DomainException"/> com o motivo.</summary>
    public async Task ValidarAsync(Pessoa pessoa, Temporada temporada, IEnumerable<TemporadaCategoria> categorias, bool pelaDiretoria, CancellationToken ct)
    {
        foreach (var tc in categorias)
            if (await inscricoes.ExisteAtivaAsync(pessoa.Id, tc.Id, ct))
                throw new DomainException(pelaDiretoria
                    ? $"Já existe uma inscrição ativa de {pessoa.Nome} na categoria {tc.Nome}"
                    : $"Você já tem um pedido ativo na categoria {tc.Nome}. Veja em Minhas inscrições");
    }
}
