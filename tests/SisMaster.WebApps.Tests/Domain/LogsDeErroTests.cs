using FluentAssertions;
using SisMaster.WebApps.WebApi.Application.Logs;
using Xunit;

namespace SisMaster.WebApps.Tests.Domain;

public class LogsDeErroTests
{
    [Theory]
    [InlineData("Falha ao enviar para maria.souza@exemplo.com.br", "maria.souza@exemplo.com.br", "[e-mail]")]
    [InlineData("CPF 123.456.789-09 inválido", "123.456.789-09", "[CPF]")]
    [InlineData("CPF 12345678909 inválido", "12345678909", "[CPF]")]
    [InlineData("Contato (71) 99999-0000 sem WhatsApp", "99999-0000", "[telefone]")]
    [InlineData("Authorization: Bearer abc.def.ghi falhou", "abc.def.ghi", "[token]")]
    [InlineData("client_secret=superSegredo123 enviado", "superSegredo123", "[oculto]")]
    [InlineData("{\"password\":\"minhaSenha\"}", "minhaSenha", "[oculto]")]
    public void Dado_pessoal_e_segredo_nao_ficam_no_log(string texto, string proibido, string esperado)
    {
        var limpo = SanitizadorDeLog.Limpar(texto);
        limpo.Should().NotContain(proibido).And.Contain(esperado);
    }

    [Fact]
    public void Chave_de_provedor_e_ocultada()
    {
        var chave = "sk_" + "live_AbCdEf123456";   // montada em duas partes para o gitleaks não tomar o texto de teste por credencial
        var limpo = SanitizadorDeLog.Limpar($"chave {chave} recusada");
        limpo.Should().NotContain(chave).And.Contain("[chave]");
    }

    [Fact]
    public void Texto_sem_dado_sensivel_e_ids_ficam_intactos()
    {
        const string t = "A Rede respondeu 401 em POST /v1/create (ficha 6f1f7f0e-9a0c-4f58-8c3e-2f4f1b7b2c11): User is not authorized";
        SanitizadorDeLog.Limpar(t).Should().Be(t);
    }

    [Fact]
    public void Token_jwt_e_sequencia_longa_sao_ocultados()
    {
        SanitizadorDeLog.Limpar("eyJhbGciOiJIUzI1NiJ9.eyJzdWIiOiIxIn0.assinatura_longa-1").Should().Be("[token]");
        SanitizadorDeLog.Limpar("hash " + new string('A', 48)).Should().Be("hash [oculto]");
    }

    [Theory]
    [InlineData("SisMaster.WebApps.WebApi.Application.Pagamentos.ProvedorRede", "A Rede respondeu 401", OrigemDoErro.Rede)]
    [InlineData("SisMaster.WebApps.WebApi.Application.Pagamentos.ProvedorStone", "A Stone respondeu 500", OrigemDoErro.Stone)]
    [InlineData("SisMaster.WebApps.WebApi.Application.Services.CobrancasOnlineServico", "Link da taxa não gerado para a ficha x", OrigemDoErro.LinkDaTaxa)]
    [InlineData("SisMaster.WebApps.WebApi.Application.Services.CobrancasOnlineServico", "Provedor Rede não criou o link", OrigemDoErro.Pagamento)]
    [InlineData("SisMaster.WebApps.WebApi.Application.Services.AvisosDeInscricao", "Falha ao enviar o aviso x", OrigemDoErro.Email)]
    [InlineData("SisMaster.WebApps.WebApi.Application.Mailing.ClienteMailchimp", "Mailchimp: falha", OrigemDoErro.Mailing)]
    [InlineData("SisMaster.WebApps.WebApi.Controllers.OutroController", "Algo", OrigemDoErro.Sistema)]
    public void Origem_vem_da_classe_e_do_texto(string categoria, string mensagem, string esperada) =>
        OrigemDoErro.De(categoria, mensagem).Should().Be(esperada);

    [Fact]
    public void Orientacao_conhecida_para_a_negacao_da_rede_e_nenhuma_para_o_desconhecido()
    {
        OrigemDoErro.Orientacao(OrigemDoErro.Rede, "A Rede negou a permissão para criar links").Should().Contain("Link de pagamento").And.Contain("nunca o Client Secret");
        OrigemDoErro.Orientacao(OrigemDoErro.Sistema, "algo qualquer").Should().BeNull();
    }
}
