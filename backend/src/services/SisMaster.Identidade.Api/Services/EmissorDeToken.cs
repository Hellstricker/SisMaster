using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using SisMaster.Identidade.Api.Models;
using SisMaster.WebApi.Core.Autorizacao;
using SisMaster.WebApi.Core.Identities;

namespace SisMaster.Identidade.Api.Services;

/// <summary>Monta a resposta de login (token JWT e dados do usuário). Usado pelo login, pela troca de senha e pela confirmação de e-mail.</summary>
public class EmissorDeToken
{
    private readonly UserManager<IdentityUser> _userManager;
    private readonly JwtSettings _jwtSettings;

    public EmissorDeToken(UserManager<IdentityUser> userManager, IOptions<JwtSettings> jwtSettings)
    {
        _userManager = userManager;
        _jwtSettings = jwtSettings.Value;
    }

    /// <summary>Grava o último acesso (login, confirmação de e-mail e renovação do token passam por aqui), no máximo uma vez a cada 5 minutos.</summary>
    private async Task RegistrarAcessoAsync(IdentityUser user, IList<Claim> claims)
    {
        var agora = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        var atual = claims.FirstOrDefault(c => c.Type == TiposDeClaim.UltimoAcesso);
        if (atual is not null && long.TryParse(atual.Value, out var antes) && agora - antes < 300) return;
        var novo = new Claim(TiposDeClaim.UltimoAcesso, agora.ToString());
        if (atual is null) await _userManager.AddClaimAsync(user, novo); else await _userManager.ReplaceClaimAsync(user, atual, novo);
    }

    /// <param name="perfil">O perfil da sessão. Uma conta pode ter vários, mas cada token leva um só (o escolhido na porta de entrada); assim um perfil nunca amplia o poder de outro.</param>
    /// <param name="area">A porta em que a sessão começou (site, gestao ou arbitros); fica no token e define entre quais perfis a pessoa pode trocar. Nula em clientes antigos.</param>
    /// <param name="sessaoIniciadaEm">Quando a sessão começou. Login e troca de senha deixam em branco (agora); a renovação repassa o valor do token atual.</param>
    public async Task<UsuarioRespostaLogin> GerarAsync(IdentityUser user, string perfil, string? area = null, DateTimeOffset? sessaoIniciadaEm = null)
    {
        var claimsDoUsuario = await _userManager.GetClaimsAsync(user);
        await RegistrarAcessoAsync(user, claimsDoUsuario);
        var perfisDaConta = await _userManager.GetRolesAsync(user);
        if (!perfisDaConta.Contains(perfil)) throw new InvalidOperationException("A conta não tem o perfil pedido.");
        // O token leva só o perfil da sessão.
        IList<string> perfis = [perfil];

        var claims = new List<Claim>
        {
            new(JwtRegisteredClaimNames.Sub, user.Id),
            new(JwtRegisteredClaimNames.Email, user.Email!),
            new(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString()),
            new(TiposDeClaim.Nome, claimsDoUsuario.FirstOrDefault(c => c.Type == TiposDeClaim.Nome)?.Value ?? user.Email!),
            new(TiposDeClaim.Carimbo, await _userManager.GetSecurityStampAsync(user)),
            new(TiposDeClaim.SessaoIniciadaEm, (sessaoIniciadaEm ?? DateTimeOffset.UtcNow).ToUnixTimeSeconds().ToString()),
        };
        claims.AddRange(perfis.Select(p => new Claim(TiposDeClaim.Papel, p)));
        if (Areas.Valida(area)) claims.Add(new Claim(TiposDeClaim.Area, area!));
        // O Administrador acessa todas as associações; os outros levam no token só as vinculadas.
        if (!perfis.Contains(Perfis.Administrador))
            claims.AddRange(claimsDoUsuario.Where(c => c.Type == TiposDeClaim.Associacao).Select(c => new Claim(TiposDeClaim.Associacao, c.Value)));
        var trocarSenha = claimsDoUsuario.Any(c => c.Type == TiposDeClaim.TrocarSenha && c.Value == "1");
        if (trocarSenha) claims.Add(new Claim(TiposDeClaim.TrocarSenha, "1"));

        // Árbitro e Transmissão: sessão longa (cobre um jogo inteiro). Administradores e participantes: curta, renovada enquanto usam o sistema.
        var duracao = perfis.Contains(Perfis.Arbitro) || perfis.Contains(Perfis.Transmissao)
            ? TimeSpan.FromHours(_jwtSettings.HorasParaExpirarArbitro)
            : TimeSpan.FromMinutes(_jwtSettings.MinutosParaExpirar);

        var token = new JwtSecurityTokenHandler().WriteToken(new JwtSecurityToken(
            issuer: _jwtSettings.Emissor,
            audience: _jwtSettings.Audiencia,
            claims: claims,
            notBefore: DateTime.UtcNow,
            expires: DateTime.UtcNow.Add(duracao),
            signingCredentials: new SigningCredentials(
                new SymmetricSecurityKey(Encoding.UTF8.GetBytes(_jwtSettings.Segredo!)), SecurityAlgorithms.HmacSha256)));

        return new UsuarioRespostaLogin
        {
            AccessToken = token,
            ExpiresIn = duracao.TotalSeconds,
            UserToken = new UsuarioToken
            {
                Id = user.Id,
                Email = user.Email,
                Nome = claims.First(c => c.Type == TiposDeClaim.Nome).Value,
                Perfil = perfil,
                PerfisDaArea = Areas.Valida(area) ? Perfis.DaArea(area, perfisDaConta) : [perfil],
                Associacoes = claims.Where(c => c.Type == TiposDeClaim.Associacao).Select(c => c.Value).ToList(),
                TrocarSenha = trocarSenha,
                TermosVersao = claimsDoUsuario.FirstOrDefault(c => c.Type == TiposDeClaim.TermosVersao)?.Value
            }
        };
    }
}
