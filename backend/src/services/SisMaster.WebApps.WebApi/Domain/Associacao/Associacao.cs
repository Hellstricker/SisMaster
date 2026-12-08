using SisMaster.Core.DomainObjects;

namespace SisMaster.WebApps.WebApi.Domain.Associacao;

public class Associacao : Entity, SisMaster.Core.DomainObjects.IAggregateRoot
{
    public string Nome { get; private set; }
    public string Sigla { get; private set; }
    public string Uf { get; private set; }
    public bool Ativa { get; private set; }

    // Pagamento: a chave Pix é da associação e entra nas mensagens de pagamento (e-mail e WhatsApp).
    public TipoDeChavePix? TipoChavePix { get; private set; }
    public string? ChavePix { get; private set; }
    public string? FavorecidoPix { get; private set; }

    private readonly List<Campeonato> _campeonatos = [];
    public IReadOnlyCollection<Campeonato> Campeonatos => _campeonatos.AsReadOnly();

    protected Associacao() { Nome = string.Empty; Sigla = string.Empty; Uf = string.Empty; }

    public Associacao(string nome, string sigla, string uf)
    {
        Validacoes.ValidarSeVazio(nome, "Nome da associação não pode ser vazio");
        Validacoes.ValidarTamanho(nome, 3, 150, "Nome deve ter entre 3 e 150 caracteres");
        Validacoes.ValidarSeVazio(sigla, "Sigla não pode ser vazia");
        Validacoes.ValidarTamanho(sigla, 1, 10, "Sigla deve ter entre 1 e 10 caracteres");
        Validacoes.ValidarSeVazio(uf, "UF não pode ser vazia");
        Validacoes.ValidarTamanho(uf, 2, 2, "UF deve ter 2 caracteres");

        Nome = nome;
        Sigla = sigla.ToUpper();
        Uf = uf.ToUpper();
        Ativa = true;
    }

    public void Ativar() => Ativa = true;
    public void Desativar() => Ativa = false;

    public void Editar(string nome, string sigla, string uf)
    {
        Validacoes.ValidarSeVazio(nome, "Nome da associação não pode ser vazio");
        Validacoes.ValidarTamanho(nome, 3, 150, "Nome deve ter entre 3 e 150 caracteres");
        Validacoes.ValidarSeVazio(sigla, "Sigla não pode ser vazia");
        Validacoes.ValidarTamanho(sigla, 1, 10, "Sigla deve ter entre 1 e 10 caracteres");
        Validacoes.ValidarSeVazio(uf, "UF não pode ser vazia");
        Validacoes.ValidarTamanho(uf, 2, 2, "UF deve ter 2 caracteres");

        Nome = nome;
        Sigla = sigla.ToUpper();
        Uf = uf.ToUpper();
    }

    /// <summary>Dados de pagamento. Chave vazia limpa tudo; com chave, o tipo é obrigatório e a chave é conferida pelo formato.</summary>
    public void DefinirPagamento(TipoDeChavePix? tipo, string? chave, string? favorecido)
    {
        var c = string.IsNullOrWhiteSpace(chave) ? null : chave.Trim();
        if (c is null)
        {
            TipoChavePix = null; ChavePix = null; FavorecidoPix = null;
            return;
        }
        if (tipo is null) throw new DomainException("Informe o tipo da chave Pix");
        if (c.Length > 100) throw new DomainException("A chave Pix deve ter no máximo 100 caracteres");
        var digitos = c.Count(char.IsDigit);
        var erro = tipo switch
        {
            TipoDeChavePix.Cnpj when digitos != 14 => "O CNPJ da chave Pix deve ter 14 números",
            TipoDeChavePix.Cpf when digitos != 11 => "O CPF da chave Pix deve ter 11 números",
            TipoDeChavePix.Telefone when digitos is < 10 or > 13 => "O telefone da chave Pix deve ter DDD e número",
            TipoDeChavePix.Email when !c.Contains('@') => "O e-mail da chave Pix é inválido",
            TipoDeChavePix.Aleatoria when c.Length < 32 => "A chave aleatória do Pix deve ter 32 caracteres ou mais",
            _ => null
        };
        if (erro is not null) throw new DomainException(erro);
        var fav = string.IsNullOrWhiteSpace(favorecido) ? null : favorecido.Trim();
        if (fav is { Length: > 150 }) throw new DomainException("O favorecido deve ter no máximo 150 caracteres");
        TipoChavePix = tipo;
        ChavePix = c;
        FavorecidoPix = fav;
    }

    public Campeonato AdicionarCampeonato(string nome)
    {
        var campeonato = new Campeonato(Id, nome);
        _campeonatos.Add(campeonato);
        return campeonato;
    }
}
