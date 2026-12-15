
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

    /// <summary>Escapa só o que o HTML exige (    public static string Montar(, <, >, aspas), mantendo os acentos como estão.</summary>
    private static string Esc(string t) => t.Replace("&", "&amp;").Replace("<", "&lt;").Replace(">", "&gt;").Replace("\"", "&quot;");

    public static string Montar(string assunto, string mensagem, string textoDoBotao, string enderecoDoBotao, string nomeDaAssociacao)
    {
        var corpo = new StringBuilder();
        foreach (var paragrafo in mensagem.Replace("\r\n", "\n").Split("\n\n", StringSplitOptions.RemoveEmptyEntries))
        {
            var texto = Esc(paragrafo.Trim()).Replace("\n", "<br>");
            corpo.Append("<p style=\"margin:0 0 14px;font-size:16px;line-height:1.5;color:#1f2937\">").Append(texto).Append("</p>");
        }

        return $"""
<!doctype html>
<html lang="pt-BR"><head><meta charset="utf-8"><meta name="viewport" content="width=device-width, initial-scale=1"><title>{Esc(assunto)}</title></head>
<body style="margin:0;padding:0;background:#f1f5f9;font-family:Arial,Helvetica,sans-serif">
<table role="presentation" width="100%" cellpadding="0" cellspacing="0" style="background:#f1f5f9"><tr><td align="center" style="padding:24px 12px">
<table role="presentation" width="560" cellpadding="0" cellspacing="0" style="max-width:560px;width:100%;background:#ffffff;border-radius:8px">
<tr><td style="padding:24px 28px 8px;font-size:13px;font-weight:bold;letter-spacing:.5px;color:#4f46e5">{Esc(nomeDaAssociacao)}</td></tr>
<tr><td style="padding:8px 28px 4px">{corpo}</td></tr>
<tr><td style="padding:4px 28px 28px"><a href="{Esc(enderecoDoBotao)}" style="display:inline-block;background:#4f46e5;color:#ffffff;text-decoration:none;font-weight:bold;font-size:16px;padding:12px 22px;border-radius:6px">{Esc(textoDoBotao)}</a></td></tr>
<tr><td style="padding:16px 28px;border-top:1px solid #e5e7eb;font-size:12px;line-height:1.5;color:#6b7280">
Você recebeu este e-mail porque seu endereço está na lista de contatos de {Esc(nomeDaAssociacao)}.<br>
*|LIST:ADDRESSREQUIRED|*<br>
<a href="*|UNSUB|*" style="color:#6b7280">Cancelar inscrição</a>
</td></tr>
</table></td></tr></table></body></html>
""";
    }
}
