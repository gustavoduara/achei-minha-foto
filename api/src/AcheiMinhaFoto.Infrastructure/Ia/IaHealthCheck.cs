using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace AcheiMinhaFoto.Infrastructure.Ia;

/// <summary>Pergunta ao serviço de IA se ele está pronto (modelo carregado e banco acessível).</summary>
public sealed class IaHealthCheck(IHttpClientFactory clientes) : IHealthCheck
{
    public const string Cliente = "ia-saude";

    public async Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext contexto, CancellationToken ct = default)
    {
        try
        {
            using var resposta = await clientes.CreateClient(Cliente).GetAsync("saude/pronta", ct);
            return resposta.IsSuccessStatusCode
                ? HealthCheckResult.Healthy()
                : new HealthCheckResult(contexto.Registration.FailureStatus, $"O serviço de IA respondeu {(int)resposta.StatusCode}.");
        }
        catch (Exception erro) when (erro is HttpRequestException or TaskCanceledException)
        {
            return new HealthCheckResult(contexto.Registration.FailureStatus, "Serviço de IA inacessível.", erro);
        }
    }
}
