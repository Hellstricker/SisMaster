using SisMaster.Core.DomainObjects;

namespace SisMaster.WebApps.WebApi.Domain.Participantes;

/// <summary>
/// Dados de saúde e emergência da pessoa (tipo sanguíneo e contato de emergência), fora do cadastro geral: tabela própria, uma por pessoa
/// (a chave é a da pessoa). Só a gestão lê, e cada leitura pela gestão fica na auditoria.
/// </summary>
public class FichaDeSaude : Entity
{
    public string? TipoSanguineo { get; private set; }
    public string? ContatoEmergenciaNome { get; private set; }
    public string? ContatoEmergenciaTelefone { get; private set; }

    protected FichaDeSaude() { }

    public FichaDeSaude(Guid pessoaId)
    {
        Id = pessoaId;
    }

    public Guid PessoaId => Id;

    public void Definir(string? tipoSanguineo, string? contatoEmergenciaNome, string? contatoEmergenciaTelefone)
    {
        TipoSanguineo = tipoSanguineo;
        ContatoEmergenciaNome = contatoEmergenciaNome;
        ContatoEmergenciaTelefone = contatoEmergenciaTelefone;
    }
}
