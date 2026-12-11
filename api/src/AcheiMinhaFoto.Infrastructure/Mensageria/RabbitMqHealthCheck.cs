using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace AcheiMinhaFoto.Infrastructure.Mensageria;

public sealed class RabbitMqHealthCheck(ConexaoRabbitMq conexao) : IHealthCheck
{
    public async Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext contexto, CancellationToken ct = default)
    {
        try
        {
            using var limite = CancellationTokenSource.CreateLinkedTokenSource(ct);
            limite.CancelAfter(TimeSpan.FromSeconds(3));
            var ligacao = await conexao.ObterAsync(limite.Token);
            return ligacao.IsOpen ? HealthCheckResult.Healthy() : HealthCheckResult.Unhealthy("Conexão fechada.");
        }
        catch (Exception erro)
        {
            return HealthCheckResult.Unhealthy("RabbitMQ inacessível.", erro);
        }
    }
}
