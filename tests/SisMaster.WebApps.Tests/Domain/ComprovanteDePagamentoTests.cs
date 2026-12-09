using FluentAssertions;
using SisMaster.Core.DomainObjects;
using SisMaster.WebApps.WebApi.Domain.Participantes;
using Xunit;

namespace SisMaster.WebApps.Tests.Domain;

/// <summary>Comprovante de pagamento: só JPG, PNG ou PDF (conferido pelo conteúdo), até 5 MB, com o SHA-256 para achar arquivo repetido.</summary>
public class ComprovanteDePagamentoTests
{
    private static readonly DateTime Agora = new(2027, 2, 1, 10, 0, 0, DateTimeKind.Utc);
    private static readonly byte[] Jpg = [0xFF, 0xD8, 0xFF, 0xE0, 1, 2, 3];
    private static readonly byte[] Png = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 9];
    private static readonly byte[] Pdf = "%PDF-1.7 conteudo"u8.ToArray();

    [Theory]
    [MemberData(nameof(Arquivos))]
    public void Aceita_jpg_png_e_pdf_pelo_conteudo(byte[] dados, string tipoEsperado)
    {
        new ComprovanteDePagamento(Guid.NewGuid(), dados, "pix.bin", "u", Agora).Tipo.Should().Be(tipoEsperado);
    }

    public static IEnumerable<object[]> Arquivos() =>
    [
        [Jpg, "image/jpeg"], [Png, "image/png"], [Pdf, "application/pdf"],
    ];

    [Fact]
    public void Recusa_arquivo_que_nao_e_imagem_nem_pdf_mesmo_com_nome_de_imagem()
    {
        var criar = () => new ComprovanteDePagamento(Guid.NewGuid(), "MZ executavel"u8.ToArray(), "pix.jpg", "u", Agora);

        criar.Should().Throw<DomainException>().WithMessage("*JPG, PNG ou PDF*");
    }

    [Fact]
    public void Recusa_arquivo_vazio_ou_acima_de_5_mb()
    {
        var vazio = () => new ComprovanteDePagamento(Guid.NewGuid(), [], "a.jpg", "u", Agora);
        var grande = () => new ComprovanteDePagamento(Guid.NewGuid(), [.. Jpg, .. new byte[ComprovanteDePagamento.TamanhoMaximo]], "a.jpg", "u", Agora);

        vazio.Should().Throw<DomainException>();
        grande.Should().Throw<DomainException>().WithMessage("*5 MB*");
    }

    [Fact]
    public void O_mesmo_conteudo_tem_o_mesmo_hash_e_conteudo_diferente_tem_hash_diferente()
    {
        var a = new ComprovanteDePagamento(Guid.NewGuid(), Jpg, "um.jpg", "u", Agora);
        var b = new ComprovanteDePagamento(Guid.NewGuid(), Jpg, "outro-nome.jpg", "u", Agora);
        var c = new ComprovanteDePagamento(Guid.NewGuid(), Png, "um.png", "u", Agora);

        a.Hash.Should().Be(b.Hash).And.HaveLength(64);
        a.Hash.Should().NotBe(c.Hash);
    }

    [Fact]
    public void O_nome_perde_o_caminho_e_os_caracteres_de_controle()
    {
        var c = new ComprovanteDePagamento(Guid.NewGuid(), Jpg, @"C:\Users\x\..\pix\comprovante\n.jpg".Replace("\n", "\n"), "u", Agora);

        c.NomeOriginal.Should().NotContain("\\").And.NotContain("/").And.NotContain("\n");
    }
    [Fact]
    public void Comprovante_enviado_pela_pessoa_guarda_o_valor_informado_e_o_marcador()
    {
        var daPessoa = new ComprovanteDePagamento(Guid.NewGuid(), Png, "pix.png", "conta", Agora, enviadoPelaPessoa: true, valorInformado: 100m);
        var daDiretoria = new ComprovanteDePagamento(Guid.NewGuid(), Png, "pix.png", "u", Agora);

        daPessoa.EnviadoPelaPessoa.Should().BeTrue();
        daPessoa.ValorInformado.Should().Be(100m);
        daDiretoria.EnviadoPelaPessoa.Should().BeFalse();
        daDiretoria.ValorInformado.Should().BeNull();
    }
}
