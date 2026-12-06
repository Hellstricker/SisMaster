using SisMaster.WebApi.Core.Configurations;

namespace SisMaster.Identidade.Api.Configurations
{
    public static class ApiConfiguration
    {
        public static IServiceCollection AddApiConfiguration(this IServiceCollection services, IConfiguration configuration)
        {
            services.AddControllers();
            return services;
        }

        public static WebApplication UseApiConfiguration(this WebApplication app)
        {
            // O HTTPS é do nginx na frente; o container só fala HTTP dentro da rede do Docker.
            app.UseRateLimiter();
            // Com senha temporária só vale trocar a senha e renovar o token (o resto fica bloqueado até a troca).
            app.UseAuthConfiguration("/api/identidade/trocar-senha", "/api/identidade/renovar");
            app.MapControllers();

            return app;
        }
    }
}
