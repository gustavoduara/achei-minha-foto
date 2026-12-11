using System.Net;
using Microsoft.AspNetCore.HttpOverrides;

namespace AcheiMinhaFoto.Api.Seguranca;

/// <summary>
/// Atrás de um proxy reverso o IP de quem chama vem em <c>X-Forwarded-For</c>, e o limite de requisições
/// precisa dele. Só se confia no cabeçalho de proxies listados em <c>Proxy:Confiaveis</c>: aceitar de
/// qualquer um deixaria o cliente escolher o próprio IP e escapar do limite.
/// </summary>
public static class ProxySetup
{
    public static IServiceCollection AddProxyConfiavel(this IServiceCollection services, IConfiguration configuracao)
    {
        var confiaveis = configuracao.GetSection("Proxy:Confiaveis").Get<string[]>() ?? [];
        if (confiaveis.Length == 0)
            return services;

        services.Configure<ForwardedHeadersOptions>(opcoes =>
        {
            opcoes.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
            opcoes.KnownIPNetworks.Clear();
            opcoes.KnownProxies.Clear();
            foreach (var texto in confiaveis)
            {
                if (!IPAddress.TryParse(texto.Trim(), out var ip))
                    throw new InvalidOperationException($"Proxy:Confiaveis tem um IP inválido: '{texto}'.");
                opcoes.KnownProxies.Add(ip);
            }
        });
        services.AddSingleton<ProxyConfigurado>();
        return services;
    }

    public static IApplicationBuilder UseProxyConfiavel(this IApplicationBuilder app)
    {
        if (app.ApplicationServices.GetService<ProxyConfigurado>() is not null)
            app.UseForwardedHeaders();
        return app;
    }

    private sealed class ProxyConfigurado;
}
