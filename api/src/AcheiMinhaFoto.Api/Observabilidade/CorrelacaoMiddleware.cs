using AcheiMinhaFoto.Application.Comum;

namespace AcheiMinhaFoto.Api.Observabilidade;

/// <summary>Define o identificador de cada requisição, devolve-o na resposta e o coloca em todos os logs.</summary>
public static class CorrelacaoMiddleware
{
    public static IApplicationBuilder UseCorrelacao(this IApplicationBuilder app)
    {
        var log = app.ApplicationServices.GetRequiredService<ILoggerFactory>().CreateLogger("Correlacao");
        return app.Use(async (contexto, proximo) =>
        {
            var id = Correlacao.Definir(contexto.Request.Headers[Correlacao.Cabecalho]);
            contexto.Response.OnStarting(() =>
            {
                contexto.Response.Headers[Correlacao.Cabecalho] = id;
                return Task.CompletedTask;
            });
            using (log.BeginScope(new Dictionary<string, object> { [Correlacao.Propriedade] = id }))
                await proximo();
        });
    }
}
