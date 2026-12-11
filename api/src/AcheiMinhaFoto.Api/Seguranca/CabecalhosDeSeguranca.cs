namespace AcheiMinhaFoto.Api.Seguranca;

/// <summary>
/// Cabeçalhos que fecham as portas mais comuns. A API só devolve JSON, então a política de conteúdo é
/// a mais restritiva possível; só o Swagger (desenvolvimento) precisa de scripts e estilos próprios.
/// </summary>
public static class CabecalhosDeSeguranca
{
    private const string PoliticaDaApi = "default-src 'none'; frame-ancestors 'none'";
    private const string PoliticaDoSwagger = "default-src 'self'; script-src 'self' 'unsafe-inline'; style-src 'self' 'unsafe-inline'; img-src 'self' data:; frame-ancestors 'none'";

    public static IApplicationBuilder UseCabecalhosDeSeguranca(this IApplicationBuilder app) =>
        app.Use(async (contexto, proximo) =>
        {
            var resposta = contexto.Response;
            resposta.OnStarting(() =>
            {
                var cabecalhos = resposta.Headers;
                cabecalhos["X-Content-Type-Options"] = "nosniff";
                cabecalhos["X-Frame-Options"] = "DENY";
                cabecalhos["Referrer-Policy"] = "no-referrer";
                cabecalhos["Permissions-Policy"] = "camera=(), microphone=(), geolocation=(), payment=()";
                cabecalhos["Cross-Origin-Resource-Policy"] = "same-site";
                cabecalhos["Content-Security-Policy"] = contexto.Request.Path.StartsWithSegments("/swagger") ? PoliticaDoSwagger : PoliticaDaApi;
                // sessão, comprovante e resultados da busca não devem ficar em cache de proxy nem do navegador
                if (contexto.Request.Path.StartsWithSegments("/api") && !cabecalhos.ContainsKey("Cache-Control"))
                    cabecalhos["Cache-Control"] = "no-store";
                return Task.CompletedTask;
            });
            await proximo();
        });
}
