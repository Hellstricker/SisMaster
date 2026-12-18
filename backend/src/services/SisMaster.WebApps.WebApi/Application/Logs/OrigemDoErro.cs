namespace SisMaster.WebApps.WebApi.Application.Logs;

/// <summary>Traduz a categoria do log (a classe que escreveu) e o texto para a origem mostrada na tela, e sugere o que fazer.</summary>
public static class OrigemDoErro
{
    public const string Rede = "Pagamento (Rede)";
    public const string Stone = "Pagamento (Stone)";
    public const string Pagamento = "Pagamento online";
    public const string LinkDaTaxa = "Link da taxa";
    public const string Email = "E-mail";
    public const string Mailing = "Mailing (Mailchimp)";
    public const string Cep = "Consulta de CEP";
    public const string Sistema = "Sistema";

    public static readonly string[] Todas = [Rede, Stone, Pagamento, LinkDaTaxa, Email, Mailing, Cep, Sistema];

    public static string De(string categoria, string mensagem)
    {
        var classe = categoria[(categoria.LastIndexOf('.') + 1)..];
        if (classe.StartsWith("ProvedorRede")) return Rede;
        if (classe.StartsWith("ProvedorStone")) return Stone;
        if (classe.StartsWith("ClienteMailchimp") || classe.StartsWith("MailingServico")) return Mailing;
        if (classe.StartsWith("ConsultaDeCep")) return Cep;
        if (mensagem.Contains("link da taxa", StringComparison.OrdinalIgnoreCase)) return LinkDaTaxa;
        if (classe.StartsWith("CobrancasOnline") || classe.StartsWith("VerificadorDeCobrancas") || classe.StartsWith("DiagnosticoDeConexao")) return Pagamento;
        if (mensagem.Contains("e-mail", StringComparison.OrdinalIgnoreCase) || mensagem.Contains("aviso", StringComparison.OrdinalIgnoreCase)) return Email;
        return Sistema;
    }

    /// <summary>Uma orientação curta para os erros que já conhecemos; nulo quando não há o que sugerir.</summary>
    public static string? Orientacao(string origem, string texto)
    {
        bool tem(string s) => texto.Contains(s, StringComparison.OrdinalIgnoreCase);
        if (tem("explicit deny") || tem("negou a permissão"))
            return "O usuário de API da Rede não tem o produto \"Link de pagamento\" liberado. Peça a liberação à Rede (informe o Client ID e o PV, nunca o Client Secret). Enquanto isso, desligue o pagamento online da associação ou aprove sem avisar por e-mail.";
        if (tem("Client ID e o Client Secret") || tem("recusou o pedido de token"))
            return "Confira o Client ID e o Client Secret na tela de pagamento da associação: devem ser do ambiente escolhido (produção ou simulador) e sem espaços.";
        if (tem("sem credenciais salvas") || tem("chave de proteção"))
            return "Abra o pagamento da associação e salve as credenciais de novo para o ambiente em uso.";
        if (tem("timeout") || tem("tempo esgotado") || tem("falha de rede") || tem("TaskCanceled") || tem("HttpRequestException"))
            return "Falha de conexão ou demora do provedor. Tente de novo; se repetir, confira se o provedor está no ar.";
        if (origem == Email)
            return "Confira o endereço do destinatário e a conta de e-mail da associação (SMTP).";
        if (origem == Mailing && (tem("250") || tem("limite")))
            return "Limite do plano do Mailchimp. Reduza a lista ou mude o plano.";
        return null;
    }
}
