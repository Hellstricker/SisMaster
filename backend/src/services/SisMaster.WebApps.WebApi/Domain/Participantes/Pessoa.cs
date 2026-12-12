using SisMaster.WebApps.WebApi.Domain;
using SisMaster.Core.DomainObjects;
using SisMaster.WebApps.WebApi.Domain.Associacao;

namespace SisMaster.WebApps.WebApi.Domain.Participantes;

/// <summary>
/// Identidade permanente, criada (ou reconhecida por CPF) na primeira inscrição. Qualquer pessoa
/// pode se inscrever; o perfil vira Associado automaticamente quando uma inscrição é paga.
/// </summary>
public class Pessoa : Entity, IAggregateRoot
{
    public string Nome { get; private set; } = string.Empty;
    public Cpf Cpf { get; private set; } = null!;
    public DateOnly Nascimento { get; private set; }
    public Sexo Sexo { get; private set; }
    public string Email { get; private set; } = string.Empty;
    public string? Telefone { get; private set; }

    /// <summary>O telefone informado é WhatsApp. Só quem marca recebe avisos por WhatsApp; sem telefone, é sempre falso.</summary>
    public bool TelefoneWhatsapp { get; private set; }

    /// <summary>Como a pessoa é chamada (opcional). Por enquanto só aparece na gestão.</summary>
    public string? Apelido { get; private set; }

    public const int TamanhoMaximoDoApelido = 30;

    // Dados complementares (todos opcionais; ver DadosComplementaresDaPessoa). Tipo sanguíneo e contato de emergência: só a gestão lê.
    public string? Rg { get; private set; }
    public string? Instagram { get; private set; }
    public string? Cep { get; private set; }
    public string? Logradouro { get; private set; }
    public string? NumeroEndereco { get; private set; }
    public string? Complemento { get; private set; }
    public string? Bairro { get; private set; }
    public string? Cidade { get; private set; }
    public string? Uf { get; private set; }

    /// <summary>Tipo sanguíneo e contato de emergência, em tabela separada (ver <see cref="Participantes.FichaDeSaude"/>).</summary>
    public FichaDeSaude? FichaDeSaude { get; private set; }

    /// <summary>Id da conta do site (Identidade) ligada a este cadastro. Uma conta tem um cadastro e um cadastro tem uma conta.</summary>
    public string? ContaId { get; private set; }

    /// <summary>
    /// E-mail da conta do site que a diretoria autorizou a ligar a este cadastro quando o e-mail do cadastro é outro. A conta continua
    /// provando o e-mail pelo token (confirmado); o CPF digitado também precisa bater. Some depois que a ligação é feita.
    /// </summary>
    public string? EmailAutorizadoParaLigacao { get; private set; }

    protected Pessoa() { }

    public Pessoa(string nome, string cpf, DateOnly nascimento, Sexo sexo, string email, string? telefone = null, bool telefoneWhatsapp = false)
    {
        Validar(nome, nascimento, email);

        Nome = nome.Trim();
        Cpf = new Cpf(Cpf.RemoverFormatacao(cpf));
        Nascimento = nascimento;
        Sexo = sexo;
        Email = email.Trim();
        Telefone = string.IsNullOrWhiteSpace(telefone) ? null : telefone.Trim();
        TelefoneWhatsapp = Telefone is not null && telefoneWhatsapp;
    }

    /// <summary>Define o apelido (vazio apaga).</summary>
    public void DefinirApelido(string? apelido)
    {
        var limpo = string.IsNullOrWhiteSpace(apelido) ? null : apelido.Trim();
        Validacoes.ValidarSeVerdadeiro(limpo is not null && limpo.Length > TamanhoMaximoDoApelido,
            $"O apelido deve ter até {TamanhoMaximoDoApelido} caracteres");
        Apelido = limpo;
    }

    /// <summary>Os dados complementares atuais da pessoa.</summary>
    public DadosComplementaresDaPessoa Complementares() => new()
    {
        Rg = Rg, Instagram = Instagram, Cep = Cep, Logradouro = Logradouro, Numero = NumeroEndereco, Complemento = Complemento, Bairro = Bairro,
        Cidade = Cidade, Uf = Uf, TipoSanguineo = FichaDeSaude?.TipoSanguineoTexto, ContatoEmergenciaNome = FichaDeSaude?.ContatoEmergenciaNome, ContatoEmergenciaTelefone = FichaDeSaude?.ContatoEmergenciaTelefone
    };

    /// <summary>
    /// Combina os dados complementares recebidos com os da pessoa, conforme o modo. Com <paramref name="ignorarInvalidos"/>, o campo inválido é
    /// descartado (e devolvido em avisos) em vez de recusar tudo: usado na importação. Devolve os nomes dos campos que mudaram.
    /// </summary>
    public List<string> DefinirComplementares(DadosComplementaresDaPessoa recebidos, ModoDosComplementares modo, List<string>? avisos = null)
    {
        var (d, erros) = recebidos.Avaliar();
        if (erros.Count > 0)
        {
            if (avisos is null) throw new DomainException(string.Join("; ", erros));
            avisos.AddRange(erros);
        }

        var mudou = new List<string>();
        string? Combinar(string campo, string? atual, string? novo)
        {
            var resultado = modo switch
            {
                ModoDosComplementares.PreencherVazios => atual is null ? novo : atual,
                ModoDosComplementares.SubstituirSeInformado => novo ?? atual,
                _ => novo
            };
            if (resultado != atual) mudou.Add(campo);
            return resultado;
        }
        Rg = Combinar("RG", Rg, d.Rg);
        Instagram = Combinar("Instagram", Instagram, d.Instagram);
        Cep = Combinar("CEP", Cep, d.Cep);
        Logradouro = Combinar("logradouro", Logradouro, d.Logradouro);
        NumeroEndereco = Combinar("número do endereço", NumeroEndereco, d.Numero);
        Complemento = Combinar("complemento", Complemento, d.Complemento);
        Bairro = Combinar("bairro", Bairro, d.Bairro);
        Cidade = Combinar("cidade", Cidade, d.Cidade);
        Uf = Combinar("UF", Uf, d.Uf);
        var tipoSanguineo = Combinar("tipo sanguíneo", FichaDeSaude?.TipoSanguineoTexto, d.TipoSanguineo);
        var contatoNome = Combinar("contato de emergência", FichaDeSaude?.ContatoEmergenciaNome, d.ContatoEmergenciaNome);
        var contatoTelefone = Combinar("telefone de emergência", FichaDeSaude?.ContatoEmergenciaTelefone, d.ContatoEmergenciaTelefone);
        if (FichaDeSaude is not null) FichaDeSaude.Definir(tipoSanguineo, contatoNome, contatoTelefone);
        else if (tipoSanguineo is not null || contatoNome is not null || contatoTelefone is not null)
        {
            FichaDeSaude = new FichaDeSaude(Id);
            FichaDeSaude.Definir(tipoSanguineo, contatoNome, contatoTelefone);
        }
        return mudou;
    }

    /// <summary>Liga o cadastro à conta do site. Nunca troca uma ligação existente (isso é com a diretoria).</summary>
    public void VincularConta(string contaId)
    {
        Validacoes.ValidarSeVazio(contaId, "Conta inválida");
        if (ContaId is not null && ContaId != contaId)
            throw new DomainException("Este cadastro já está ligado a outra conta");
        ContaId = contaId;
        EmailAutorizadoParaLigacao = null;
    }

    /// <summary>Solta a conta do cadastro (usado ao unir duplicidades, antes de a conta passar ao cadastro principal).</summary>
    public string? DesligarConta()
    {
        var anterior = ContaId;
        ContaId = null;
        return anterior;
    }

    /// <summary>A diretoria autoriza (ou, com e-mail vazio, cancela a autorização de) a ligação com a conta do site que tenha este e-mail.</summary>
    public void AutorizarLigacaoComConta(string? email)
    {
        if (string.IsNullOrWhiteSpace(email)) { EmailAutorizadoParaLigacao = null; return; }
        Validacoes.ValidarSeVerdadeiro(ContaId is not null, "Este cadastro já está ligado a uma conta do site");
        Validacoes.ValidarTamanho(email.Trim(), 5, 150, "E-mail deve ter entre 5 e 150 caracteres");
        Validacoes.ValidarSeVerdadeiro(!email.Contains('@'), "E-mail inválido");
        EmailAutorizadoParaLigacao = email.Trim();
    }

    /// <summary>A conta com este e-mail pode se ligar a este cadastro? (e-mail do cadastro igual ao da conta, ou ligação autorizada pela diretoria)</summary>
    public bool AceitaLigacaoDaConta(string emailDaConta) =>
        string.Equals(Email, emailDaConta, StringComparison.OrdinalIgnoreCase)
        || (EmailAutorizadoParaLigacao is not null && string.Equals(EmailAutorizadoParaLigacao, emailDaConta, StringComparison.OrdinalIgnoreCase));

    /// <summary>Menor de 18 anos na data: a inscrição é feita pela diretoria, com o responsável.</summary>
    public static bool EhMenorDeIdade(DateOnly nascimento, DateOnly hoje) => nascimento.AddYears(18) > hoje;

    /// <summary>
    /// Corrige e-mail e telefone (não afetam a elegibilidade). <paramref name="telefoneWhatsapp"/> nulo = não informado: o número igual mantém a marca;
    /// número diferente volta a "não é WhatsApp" até alguém confirmar. Sem telefone, nunca é WhatsApp.
    /// </summary>
    public void AtualizarContato(string email, string? telefone, bool? telefoneWhatsapp = null)
    {
        Validacoes.ValidarSeVazio(email, "E-mail não pode ser vazio");
        Validacoes.ValidarTamanho(email, 5, 150, "E-mail deve ter entre 5 e 150 caracteres");
        Validacoes.ValidarSeVerdadeiro(!email.Contains('@'), "E-mail inválido");
        Email = email.Trim();
        var novo = string.IsNullOrWhiteSpace(telefone) ? null : telefone.Trim();
        var whatsapp = telefoneWhatsapp ?? (novo == Telefone && TelefoneWhatsapp);
        Telefone = novo;
        TelefoneWhatsapp = novo is not null && whatsapp;
    }

    /// <summary>Corrige os dados que definem a elegibilidade nas categorias. Só o Administrador, com registro de auditoria.</summary>
    public void CorrigirIdentificacao(string nome, string cpf, DateOnly nascimento, Sexo sexo)
    {
        Validar(nome, nascimento, Email);
        Nome = nome.Trim();
        Cpf = new Cpf(Cpf.RemoverFormatacao(cpf));
        Nascimento = nascimento;
        Sexo = sexo;
    }

    private static void Validar(string nome, DateOnly nascimento, string email)
    {
        Validacoes.ValidarSeVazio(nome, "Nome da pessoa não pode ser vazio");
        Validacoes.ValidarTamanho(nome, 3, 150, "Nome deve ter entre 3 e 150 caracteres");
        Validacoes.ValidarSemMarcacao(nome, "O nome não pode conter os caracteres < e > nem endereços de internet");
        Validacoes.ValidarSeVerdadeiro(
            nascimento > Relogio.Hoje || nascimento.Year < 1900,
            "Data de nascimento inválida");
        Validacoes.ValidarSeVazio(email, "E-mail não pode ser vazio");
        Validacoes.ValidarTamanho(email, 5, 150, "E-mail deve ter entre 5 e 150 caracteres");
        Validacoes.ValidarSeVerdadeiro(!email.Contains('@'), "E-mail inválido");
    }
}
