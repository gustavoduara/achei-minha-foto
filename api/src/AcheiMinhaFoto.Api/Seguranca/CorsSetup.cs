namespace AcheiMinhaFoto.Api.Seguranca;

/// <summary>
/// CORS com lista explícita de origens em <c>Cors:Origens</c>. Vazia (o padrão), nenhuma origem de outro
/// site é aceita: o navegador bloqueia as respostas. Nunca é "qualquer origem".
/// </summary>
public static class CorsSetup
{
    public const string Politica = "front-end";

    public static string[] LerOrigens(IConfiguration configuracao) =>
        [.. (configuracao.GetSection("Cors:Origens").Get<string[]>() ?? [])
            .Select(o => o.Trim().TrimEnd('/'))
            .Where(o => o.Length > 0)];

    public static IServiceCollection AddCorsDoFrontEnd(this IServiceCollection services, IConfiguration configuracao)
    {
        var origens = LerOrigens(configuracao);
        foreach (var origem in origens)
        {
            if (origem == "*" || !Uri.TryCreate(origem, UriKind.Absolute, out var uri) || uri.Scheme is not ("http" or "https"))
                throw new InvalidOperationException($"Cors:Origens tem um valor inválido: '{origem}'. Use origens completas, como https://app.exemplo.com.");
        }

        services.AddCors(opcoes => opcoes.AddPolicy(Politica, politica =>
        {
            if (origens.Length == 0)
                return;
            politica.WithOrigins(origens)
                .WithMethods("GET", "POST", "PUT", "DELETE")
                .WithHeaders("Authorization", "Content-Type", "X-Consentimento", "X-Pedido", "X-Requested-With", "X-Correlation-Id", "X-SignalR-User-Agent")
                .WithExposedHeaders("Retry-After", "X-Correlation-Id")
                // o cliente do SignalR negocia a conexão com credenciais; as origens já são explícitas
                .AllowCredentials()
                .SetPreflightMaxAge(TimeSpan.FromMinutes(10));
        }));
        return services;
    }
}
