using AcheiMinhaFoto.Application.Comum;
using OpenTelemetry.Metrics;
using OpenTelemetry.Resources;
using OpenTelemetry.Trace;

namespace AcheiMinhaFoto.Api.Observabilidade;

public static class TelemetriaSetup
{
    public const string Destino = "OTEL_EXPORTER_OTLP_ENDPOINT";

    /// <summary>
    /// Liga traces e métricas somente quando há um coletor OTLP configurado. O endereço, o protocolo e
    /// os cabeçalhos seguem as variáveis padrão do OpenTelemetry, lidas pelo próprio exportador.
    /// </summary>
    public static IServiceCollection AddTelemetria(this IServiceCollection services, IConfiguration configuracao)
    {
        if (string.IsNullOrWhiteSpace(configuracao[Destino]))
            return services;

        services.AddOpenTelemetry()
            .ConfigureResource(recurso => recurso.AddService("acheiminhafoto-api"))
            .WithTracing(traces => traces
                // as verificações de saúde acontecem o tempo todo e só fariam volume
                .AddAspNetCoreInstrumentation(opcoes => opcoes.Filter = contexto => !contexto.Request.Path.StartsWithSegments("/saude"))
                .AddHttpClientInstrumentation()
                // o cliente do RabbitMQ leva o contexto do trace na mensagem, da publicação ao consumo
                .AddSource("RabbitMQ.Client.*")
                .AddSource("Npgsql")
                .AddOtlpExporter())
            .WithMetrics(metricas => metricas
                .AddAspNetCoreInstrumentation()
                .AddHttpClientInstrumentation()
                .AddRuntimeInstrumentation()
                .AddMeter(Metricas.Nome)
                .AddMeter("Npgsql")
                .AddOtlpExporter());
        return services;
    }
}
