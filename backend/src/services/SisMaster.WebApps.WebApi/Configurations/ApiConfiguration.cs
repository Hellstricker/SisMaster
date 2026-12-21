using System.Text.Json.Serialization;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.HttpOverrides;
using SisMaster.WebApi.Core.Configurations;
using SisMaster.WebApps.WebApi.Email;
using SisMaster.WebApps.WebApi.Hubs;

namespace SisMaster.WebApps.WebApi.Configurations;

public static class ApiConfiguration
{
    public static IServiceCollection AddApiConfiguration(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddControllers()
            .AddJsonOptions(o => o.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter()));
        services.AddEmail(configuration);
        // Atrás do nginx: o endereço real do cliente vem em X-Forwarded-For (um único valor; o container só é alcançável pela rede do Docker).
        // Sem isso, os limites por endereço enxergariam só o endereço do nginx, um balde único para todo mundo.
        services.Configure<ForwardedHeadersOptions>(o =>
        {
            o.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
            o.KnownIPNetworks.Clear();
            o.KnownProxies.Clear();
        });
        // Ligar a conta a um cadastro pelo CPF: poucas tentativas por conta (cada CPF recusado revelaria que ele já existe na base).
        var tentativasDeVinculo = configuration.GetValue("Seguranca:LimiteDeVinculosPorHora", 8);
        services.AddRateLimiter(o =>
        {
            o.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            o.AddPolicy("vinculo", contexto => RateLimitPartition.GetFixedWindowLimiter(
                contexto.User.FindFirst("sub")?.Value ?? contexto.Connection.RemoteIpAddress?.ToString() ?? "desconhecido",
                _ => new FixedWindowRateLimiterOptions
                {
                    PermitLimit = contexto.RequestServices.GetRequiredService<IConfiguration>().GetValue("Seguranca:LimiteDeVinculosPorHora", tentativasDeVinculo),
                    Window = TimeSpan.FromHours(1), QueueLimit = 0
                }));
            // Convites de equipe (cada um manda um e-mail): limites por conta, para a conta do público não virar fonte de spam/phishing
            // com o remetente da associação. Todos configuráveis por Seguranca:*.
            o.AddPolicy("equipe-nova", contexto => RateLimitPartition.GetFixedWindowLimiter(
                "equipe:" + (contexto.User.FindFirst("sub")?.Value ?? contexto.Connection.RemoteIpAddress?.ToString() ?? "desconhecido"),
                _ => new FixedWindowRateLimiterOptions
                {
                    PermitLimit = contexto.RequestServices.GetRequiredService<IConfiguration>().GetValue("Seguranca:LimiteDeEquipesPorHora", 10),
                    Window = TimeSpan.FromHours(1), QueueLimit = 0
                }));
            o.AddPolicy("convite-envio", contexto => RateLimitPartition.GetFixedWindowLimiter(
                "envio:" + (contexto.User.FindFirst("sub")?.Value ?? contexto.Connection.RemoteIpAddress?.ToString() ?? "desconhecido"),
                _ => new FixedWindowRateLimiterOptions
                {
                    PermitLimit = contexto.RequestServices.GetRequiredService<IConfiguration>().GetValue("Seguranca:LimiteDeConvitesPorHora", 40),
                    Window = TimeSpan.FromHours(1), QueueLimit = 0
                }));
            // Reenvio: um por convite a cada poucos minutos (não dá para bombardear a caixa de quem foi convidado).
            o.AddPolicy("reenvio", contexto => RateLimitPartition.GetFixedWindowLimiter(
                "reenvio:" + (contexto.User.FindFirst("sub")?.Value ?? "anonimo") + ":" + contexto.Request.RouteValues["conviteId"],
                _ => new FixedWindowRateLimiterOptions
                {
                    PermitLimit = 1,
                    Window = TimeSpan.FromMinutes(contexto.RequestServices.GetRequiredService<IConfiguration>().GetValue("Seguranca:MinutosEntreReenvios", 10)),
                    QueueLimit = 0
                }));
            // Comprovante enviado pela pessoa (arquivo de até 5 MB guardado no banco): poucos por hora por conta.
            o.AddPolicy("comprovante-pessoa", contexto => RateLimitPartition.GetFixedWindowLimiter(
                "comprovante:" + (contexto.User.FindFirst("sub")?.Value ?? contexto.Connection.RemoteIpAddress?.ToString() ?? "desconhecido"),
                _ => new FixedWindowRateLimiterOptions { PermitLimit = contexto.RequestServices.GetRequiredService<IConfiguration>().GetValue("Seguranca:LimiteDeComprovantesPorHora", 10), Window = TimeSpan.FromHours(1), QueueLimit = 0 }));
            // Busca de CEP (serviço externo gratuito): por conta, para ninguém usar o servidor como ponte.
            o.AddPolicy("cep", contexto => RateLimitPartition.GetFixedWindowLimiter(
                "cep:" + (contexto.User.FindFirst("sub")?.Value ?? contexto.Connection.RemoteIpAddress?.ToString() ?? "desconhecido"),
                _ => new FixedWindowRateLimiterOptions { PermitLimit = 60, Window = TimeSpan.FromMinutes(10), QueueLimit = 0 }));
            // Contagem de visitas ao site (sem login): folgada para quem navega, curta para quem tenta inundar o banco.
            o.AddPolicy("visita", contexto => RateLimitPartition.GetFixedWindowLimiter(
                "visita:" + (contexto.Connection.RemoteIpAddress?.ToString() ?? "desconhecido"),
                _ => new FixedWindowRateLimiterOptions { PermitLimit = 120, Window = TimeSpan.FromMinutes(10), QueueLimit = 0 }));
            // Consulta do link de convite (sem login): o código tem 256 bits, o limite só barra abuso.
            o.AddPolicy("convite", contexto => RateLimitPartition.GetFixedWindowLimiter(
                contexto.Connection.RemoteIpAddress?.ToString() ?? "desconhecido",
                _ => new FixedWindowRateLimiterOptions { PermitLimit = 120, Window = TimeSpan.FromMinutes(10), QueueLimit = 0 }));
        });
        // Batimento de 5 s e tolerância de 20 s: a queda de rede na quadra é percebida rápido (o padrão é 15 s / 30 s).
        services.AddSignalR(o =>
        {
            o.KeepAliveInterval = TimeSpan.FromSeconds(5);
            o.ClientTimeoutInterval = TimeSpan.FromSeconds(20);
        });
        // Tudo roda na mesma origem (o nginx serve o front e encaminha /api); CORS só se houver origens configuradas (Cors:Origens).
        var origens = configuration.GetSection("Cors:Origens").Get<string[]>() ?? [];
        if (origens.Length > 0)
            services.AddCors(options => options.AddPolicy("CorsPolicy", builder =>
                builder.WithOrigins(origens).AllowAnyMethod().AllowAnyHeader().AllowCredentials()));
        return services;
    }

    public static WebApplication UseApiConfiguration(this WebApplication app)
    {
        app.UseForwardedHeaders();   // primeiro: tudo que vem depois (limites, auditoria) usa o endereço real
        if (app.Configuration.GetSection("Cors:Origens").Get<string[]>() is { Length: > 0 })
            app.UseCors("CorsPolicy");
        // Com senha temporária nada da API vale até a troca (a troca é na Identidade); só a versão pública do sistema fica liberada.
        app.UseAuthConfiguration("/api/versao");
        app.UseRateLimiter();   // depois da autenticação: o limite do vínculo é por conta
        app.MapControllers();
        // O placar público conecta sem login (só recebe). A conexão é liberada aqui; cada método de escrita do hub exige
        // o perfil de arbitragem por [Authorize] e a associação do jogo (ver SumulaHub).
        app.MapHub<SumulaHub>("/hubs/sumula").AllowAnonymous();
        return app;
    }
}
