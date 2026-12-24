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
    public string? BancoPix { get; private set; }

    // Pagamento online por link. Desligado por padrão: a diretoria liga por associação, com a conta dela no provedor.
    public bool PagamentoOnlineHabilitado { get; private set; }
    /// <summary>Provedor que gera os novos links desta associação ("Rede" ou "Stone"); nulo = nenhum. As credenciais ficam em <c>ContaDePagamento</c>.</summary>
    public string? PagamentoOnlineProvedor { get; private set; }
    /// <summary>Ambiente do provedor em uso: falso = simulador (testes); verdadeiro = produção. Cada ambiente tem as próprias chaves em <c>ContaDePagamento</c>.</summary>
    public bool PagamentoOnlineProducao { get; private set; }
    /// <summary>
    /// Máximo de parcelas no cartão de cada tipo de cobrança. Taxa de associação (anuidade do período); taxa de torneio e custos finais são o padrão da associação,
    /// que cada temporada pode ajustar. Numa cobrança que junta tipos, vale o menor.
    /// </summary>
    public int PagamentoOnlineParcelasAssociacao { get; private set; } = 12;
    public int PagamentoOnlineParcelasTorneio { get; private set; } = 12;
    public int PagamentoOnlineParcelasCustosFinais { get; private set; } = 12;
    public int PagamentoOnlineValidadePadraoEmDias { get; private set; } = 7;
    /// <summary>A própria pessoa pode gerar o link (site). Falso: só a diretoria gera.</summary>
    public bool PagamentoOnlinePessoaPodeGerar { get; private set; } = true;
    /// <summary>Dar baixa sozinho quando o provedor confirma. Falso: o pagamento confirmado fica "a conferir" para a diretoria lançar.</summary>
    public bool PagamentoOnlineBaixaAutomatica { get; private set; } = true;
    public bool PagamentoOnlineAceitaCartao { get; private set; } = true;
    public bool PagamentoOnlineAceitaPix { get; private set; } = true;

    /// <summary>Mostrar no site o jogo em andamento (bloco "Ao vivo agora", placar e relógio). Falso: o jogo em andamento aparece só como agendado, sem placar.</summary>
    public bool AoVivoNoSite { get; private set; } = true;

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
    public void DefinirPagamento(TipoDeChavePix? tipo, string? chave, string? favorecido, string? banco = null)
    {
        var c = string.IsNullOrWhiteSpace(chave) ? null : chave.Trim();
        if (c is null)
        {
            TipoChavePix = null; ChavePix = null; FavorecidoPix = null; BancoPix = null;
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
        var bco = string.IsNullOrWhiteSpace(banco) ? null : banco.Trim();
        if (bco is { Length: > 100 }) throw new DomainException("O banco deve ter no máximo 100 caracteres");
        TipoChavePix = tipo;
        ChavePix = c;
        FavorecidoPix = fav;
        BancoPix = bco;
    }

    public void DefinirProvedorDePagamento(string? provedor, bool producao)
    {
        PagamentoOnlineProvedor = string.IsNullOrWhiteSpace(provedor) ? null : provedor.Trim();
        PagamentoOnlineProducao = PagamentoOnlineProvedor is not null && producao;
    }

    public const int MaximoDeParcelasNoCartao = 12;

    public void DefinirPagamentoOnline(bool habilitado, int parcelasAssociacao, int parcelasTorneio, int parcelasCustosFinais, int validadePadraoEmDias, bool pessoaPodeGerar, bool baixaAutomatica, bool aceitaCartao, bool aceitaPix)
    {
        if (parcelasAssociacao is < 1 or > MaximoDeParcelasNoCartao) throw new DomainException($"O máximo de parcelas da taxa de associação deve ficar entre 1 e {MaximoDeParcelasNoCartao}");
        if (parcelasTorneio is < 1 or > MaximoDeParcelasNoCartao) throw new DomainException($"O máximo de parcelas da taxa de torneio deve ficar entre 1 e {MaximoDeParcelasNoCartao}");
        if (parcelasCustosFinais is < 1 or > MaximoDeParcelasNoCartao) throw new DomainException($"O máximo de parcelas dos custos finais deve ficar entre 1 e {MaximoDeParcelasNoCartao}");
        if (validadePadraoEmDias is < 1 or > 15) throw new DomainException("A validade padrão do link deve ficar entre 1 e 15 dias");
        if (habilitado && !aceitaCartao && !aceitaPix) throw new DomainException("Escolha ao menos uma forma de pagamento (cartão ou Pix)");
        PagamentoOnlineHabilitado = habilitado;
        PagamentoOnlineParcelasAssociacao = parcelasAssociacao;
        PagamentoOnlineParcelasTorneio = parcelasTorneio;
        PagamentoOnlineParcelasCustosFinais = parcelasCustosFinais;
        PagamentoOnlineValidadePadraoEmDias = validadePadraoEmDias;
        PagamentoOnlinePessoaPodeGerar = pessoaPodeGerar;
        PagamentoOnlineBaixaAutomatica = baixaAutomatica;
        PagamentoOnlineAceitaCartao = aceitaCartao;
        PagamentoOnlineAceitaPix = aceitaPix;
    }

    public void DefinirAoVivoNoSite(bool habilitado) => AoVivoNoSite = habilitado;

    public Campeonato AdicionarCampeonato(string nome)
    {
        var campeonato = new Campeonato(Id, nome);
        _campeonatos.Add(campeonato);
        return campeonato;
    }
}
