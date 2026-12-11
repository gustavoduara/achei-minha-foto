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
            return ligacao.IsOpen
                ? HealthCheckResult.Healthy()
                : new HealthCheckResult(contexto.Registration.FailureStatus, "Conexão fechada.");
        }
        catch (Exception erro)
        {
            // a gravidade vem do registro: aqui é "degradada", porque o upload funciona sem o broker
            return new HealthCheckResult(contexto.Registration.FailureStatus, "RabbitMQ inacessível.", erro);
        }
    }
}
