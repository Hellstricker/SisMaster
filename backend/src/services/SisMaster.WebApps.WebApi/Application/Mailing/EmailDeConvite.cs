
using System.Text;
using SisMaster.WebApps.WebApi.Domain.Mailing;

namespace SisMaster.WebApps.WebApi.Application.Mailing;

/// <summary>Monta o HTML do convite: a mensagem (texto puro, parágrafos pela linha em branco), o botão e o rodapé obrigatório do Mailchimp (endereço e descadastro).</summary>
public static class EmailDeConvite
{
    /// <summary>Endereço do botão, com a origem marcada para medir os cadastros.</summary>
    public static string EnderecoDoBotao(DestinoDoConvite destino, string? enderecoOutro, string urlPublica, Guid campanhaId)
    {
        var baseUrl = urlPublica.TrimEnd('/');
        var alvo = destino switch
        {
            DestinoDoConvite.Campeonatos => baseUrl + "/campeonatos",
            DestinoDoConvite.Entrar => baseUrl + "/entrar",
            _ => enderecoOutro ?? baseUrl,
        };
        var juncao = alvo.Contains('?') ? '&' : '?';
        return $"{alvo}{juncao}utm_source=mailchimp&utm_medium=email&utm_campaign={campanhaId.ToString("N")[..8]}";
    }

    /// <summary>Escapa só o que o HTML exige (&, <, >, aspas), mantendo os acentos como estão.</summary>
    private static string Esc(string t) => t.Replace("&", "&amp;").Replace("<", "&lt;").Replace(">", "&gt;").Replace("\"", "&quot;");

    // Mesmas cores e formas dos e-mails transacionais do sistema (ModeloDeEmailHtml), para o convite parecer da mesma casa.
    private const string Laranja = "#F2661C";
    private const string Quadra = "#0E2A3D";

    /// <summary>Na prévia, troca as duas marcas que só o Mailchimp preenche por um texto que mostra onde elas ficam.</summary>
    public static string ParaPrevia(string html) => html
        .Replace("*|HTML:LIST_ADDRESS_HTML|*", "<em>[endereço da associação, preenchido pelo Mailchimp]</em>")
        .Replace("*|UNSUB|*", "#");

    public static string Montar(string assunto, string mensagem, string textoDoBotao, string enderecoDoBotao, string nomeDaAssociacao)
    {
        var corpo = new StringBuilder();
        foreach (var paragrafo in mensagem.Replace("\r\n", "\n").Split("\n\n", StringSplitOptions.RemoveEmptyEntries))
        {
            var texto = Esc(paragrafo.Trim()).Replace("\n", "<br>");
            corpo.Append("<p style=\"margin:0 0 16px;line-height:1.55\">").Append(texto).Append("</p>");
        }

        return $"""
<!doctype html>
<html lang="pt-BR"><head><meta charset="utf-8"><meta name="viewport" content="width=device-width, initial-scale=1"><title>{Esc(assunto)}</title></head>
<body style="margin:0;padding:0;background:#FBF7F1;font-family:'Segoe UI',Arial,sans-serif;color:#1b2733">
<table role="presentation" width="100%" cellpadding="0" cellspacing="0" style="background:#FBF7F1"><tr><td align="center" style="padding:24px 12px">
<table role="presentation" width="600" cellpadding="0" cellspacing="0" style="max-width:600px;width:100%;background:#ffffff;border-radius:12px;overflow:hidden;border:1px solid #e6ddd0">
<tr><td style="background:{Quadra};color:#ffffff;padding:18px 24px;font-size:18px;font-weight:800">{Esc(nomeDaAssociacao)}</td></tr>
<tr><td style="padding:24px"><h1 style="margin:0 0 18px;font-size:20px;line-height:1.3;color:{Quadra}">{Esc(assunto)}</h1>{corpo}
<p style="margin:20px 0"><a href="{Esc(enderecoDoBotao)}" style="display:inline-block;background:{Laranja};color:#ffffff;text-decoration:none;font-weight:700;padding:12px 22px;border-radius:10px">{Esc(textoDoBotao)}</a></p></td></tr>
<tr><td style="padding:14px 24px;background:#f6f1e9;font-size:12px;line-height:1.5;color:#5b6b7a">
Você recebeu este e-mail porque seu endereço está na lista de contatos de {Esc(nomeDaAssociacao)}.<br>
*|HTML:LIST_ADDRESS_HTML|*<br>
<a href="*|UNSUB|*" style="color:#5b6b7a">Cancelar inscrição</a>
</td></tr>
</table></td></tr></table></body></html>
""";
    }
}
