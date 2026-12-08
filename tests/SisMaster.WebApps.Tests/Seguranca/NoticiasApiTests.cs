using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using FluentAssertions;
using Xunit;

namespace SisMaster.WebApps.Tests.Seguranca;

/// <summary>Notícias pela API de verdade: rascunho não aparece no público, publicar/despublicar, capa e isolamento entre associações. Exigem SQL Server.</summary>
[Collection(ColecaoApi.Nome)]
public class NoticiasApiTests
{
    private static readonly bool SemBanco = Environment.GetEnvironmentVariable("SISMASTER_TESTE_SEM_BANCO") == "1";
    private static readonly byte[] Png = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 1, 2, 3, 4];
    private readonly ApiFactory _fabrica;

    public NoticiasApiTests(ApiFactory fabrica) => _fabrica = fabrica;

    private HttpClient Admin() => _fabrica.ClienteCom(ApiFactory.Token("Administrador"));

    private static async Task<(HttpStatusCode Status, string Corpo)> Chamar(HttpClient c, HttpMethod m, string url, object? corpo = null)
    {
        var req = new HttpRequestMessage(m, url);
        if (corpo is not null) req.Content = JsonContent.Create(corpo);
        var resp = await c.SendAsync(req);
        return (resp.StatusCode, await resp.Content.ReadAsStringAsync());
    }

    private static async Task<Guid> Criar(HttpClient admin, Guid assoc, string titulo, string html)
    {
        var r = await Chamar(admin, HttpMethod.Post, $"/api/associacoes/{assoc}/noticias", new { titulo, resumo = "Resumo", conteudo = html });
        r.Status.Should().Be(HttpStatusCode.OK, r.Corpo);
        return JsonDocument.Parse(r.Corpo).RootElement.GetProperty("id").GetGuid();
    }

    [Fact]
    public async Task Rascunho_nao_aparece_no_publico_e_publicada_sim_ate_despublicar()
    {
        if (SemBanco) return;
        var admin = Admin();
        var e = await DadosDeTeste.CriarAsync(admin, "NotPub");
        var id = await Criar(admin, e.AssociacaoId, "Abertas as inscrições", "<p>Texto <b>forte</b><script>alert(1)</script></p>");
        var anonimo = _fabrica.ClienteCom(null);

        (await Chamar(anonimo, HttpMethod.Get, $"/api/publico/associacoes/NotPub/noticias/{id}")).Status.Should().Be(HttpStatusCode.NotFound);
        (await Chamar(anonimo, HttpMethod.Get, "/api/publico/associacoes/NotPub/noticias")).Corpo.Should().NotContain("Abertas as inscrições");

        (await Chamar(admin, HttpMethod.Post, $"/api/associacoes/{e.AssociacaoId}/noticias/{id}/publicar")).Status.Should().Be(HttpStatusCode.NoContent);
        var lista = await Chamar(anonimo, HttpMethod.Get, "/api/publico/associacoes/NotPub/noticias");
        lista.Corpo.Should().Contain("Abertas as inscrições");
        var uma = await Chamar(anonimo, HttpMethod.Get, $"/api/publico/associacoes/NotPub/noticias/{id}");
        uma.Status.Should().Be(HttpStatusCode.OK);
        uma.Corpo.Should().Contain("<b>forte</b>").And.NotContain("script");

        await Chamar(admin, HttpMethod.Post, $"/api/associacoes/{e.AssociacaoId}/noticias/{id}/despublicar");
        (await Chamar(anonimo, HttpMethod.Get, $"/api/publico/associacoes/NotPub/noticias/{id}")).Status.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Capa_so_sai_de_noticia_publicada_e_arquivo_falso_e_recusado()
    {
        if (SemBanco) return;
        var admin = Admin();
        var e = await DadosDeTeste.CriarAsync(admin, "NotCapa");
        var id = await Criar(admin, e.AssociacaoId, "Com capa", "<p>x</p>");
        var url = $"/api/associacoes/{e.AssociacaoId}/noticias/{id}/capa";

        HttpResponseMessage Enviar(byte[] bytes, string nome)
        {
            var form = new MultipartFormDataContent();
            var arq = new ByteArrayContent(bytes);
            arq.Headers.ContentType = new MediaTypeHeaderValue("image/png");
            form.Add(arq, "arquivo", nome);
            return admin.PutAsync(url, form).Result;
        }

        var falso = Enviar("<svg onload=alert(1)>"u8.ToArray(), "x.png");
        falso.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        Enviar(Png, "x.png").StatusCode.Should().Be(HttpStatusCode.NoContent);

        var anonimo = _fabrica.ClienteCom(null);
        (await anonimo.GetAsync($"/api/publico/noticias/{id}/capa")).StatusCode.Should().Be(HttpStatusCode.NotFound);   // rascunho

        await Chamar(admin, HttpMethod.Post, $"/api/associacoes/{e.AssociacaoId}/noticias/{id}/publicar");
        var capa = await anonimo.GetAsync($"/api/publico/noticias/{id}/capa");
        capa.StatusCode.Should().Be(HttpStatusCode.OK);
        capa.Content.Headers.ContentType!.MediaType.Should().Be("image/png");
        (await capa.Content.ReadAsByteArrayAsync()).Should().Equal(Png);

        (await Chamar(admin, HttpMethod.Delete, url)).Status.Should().Be(HttpStatusCode.NoContent);
        (await anonimo.GetAsync($"/api/publico/noticias/{id}/capa")).StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Administrador_de_outra_associacao_nao_alcanca_as_noticias()
    {
        if (SemBanco) return;
        var admin = Admin();
        var e = await DadosDeTeste.CriarAsync(admin, "NotIsol");
        var id = await Criar(admin, e.AssociacaoId, "Só da minha", "<p>x</p>");
        var alheio = _fabrica.ClienteCom(ApiFactory.Token("AdministradorDeAssociacao", Guid.NewGuid()));

        (await Chamar(alheio, HttpMethod.Get, $"/api/associacoes/{e.AssociacaoId}/noticias")).Status.Should().Be(HttpStatusCode.Forbidden);
        (await Chamar(alheio, HttpMethod.Post, $"/api/associacoes/{e.AssociacaoId}/noticias", new { titulo = "x", conteudo = "<p>x</p>" })).Status.Should().Be(HttpStatusCode.Forbidden);
        (await Chamar(alheio, HttpMethod.Post, $"/api/associacoes/{e.AssociacaoId}/noticias/{id}/publicar")).Status.Should().Be(HttpStatusCode.Forbidden);

        // Uma notícia não é alcançada por outra associação, mesmo com acesso a ela.
        var outra = await DadosDeTeste.CriarAsync(admin, "NotIsol2");
        var gestorDaOutra = _fabrica.ClienteCom(ApiFactory.Token("AdministradorDeAssociacao", outra.AssociacaoId));
        (await Chamar(gestorDaOutra, HttpMethod.Get, $"/api/associacoes/{outra.AssociacaoId}/noticias/{id}")).Status.Should().Be(HttpStatusCode.NotFound);

        // Quem só tem o perfil de mesário/árbitro não gerencia notícias.
        var arbitro = _fabrica.ClienteCom(ApiFactory.Token("Arbitro", e.AssociacaoId));
        (await Chamar(arbitro, HttpMethod.Get, $"/api/associacoes/{e.AssociacaoId}/noticias")).Status.Should().Be(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task Titulo_e_texto_sao_obrigatorios_na_api()
    {
        if (SemBanco) return;
        var admin = Admin();
        var e = await DadosDeTeste.CriarAsync(admin, "NotVal");
        var r = await Chamar(admin, HttpMethod.Post, $"/api/associacoes/{e.AssociacaoId}/noticias", new { titulo = "", conteudo = "<p>x</p>" });
        r.Status.Should().Be(HttpStatusCode.BadRequest);
        r.Corpo.Should().Contain("título");
    }
}
